using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-30 최종 정리: 사운드 설정 문서의 지시를 실행한다. 설정은 SoundBank (인스펙터) 에 있고 코드에는 "언제" 신호만 있다.
    /// 채널: 이름 붙은 반복 재생 자리 (bgm, lab, alarm, suspicion, predator_bass ...). 채널마다 두 소스로 서서히 바꾸며, 음원 안의 반복 구간을 지킨다.
    /// 음량 = 음원 음량 x 동작 음량 x 코드 배율(게이지, 높이) x 버스 설정(음악, 환경음, 효과음, UI) x 전체. 환경음 버스는 대사 중 낮아진다 (AudioManager 와 같은 값).
    /// </summary>
    public class SoundDirector : MonoBehaviour
    {
        public static SoundDirector I { get; private set; }
        public static SoundBank Bank => SoundBank.I;
        public static bool Active => Bank != null && Bank.useBank;
        public static bool IsJunkyard(string mapId) =>
            mapId == "M20" || mapId == "M21" || mapId == "M22" || mapId == "M23" || mapId == "M24";
        float junkyardPosition;

        class Src { public AudioSource s; public AudioLowPassFilter lowPass; public float vol, target, speed; public SoundEntry e; public bool manualLoop, stopAtZero; public int playback, serial; }
        class Channel { public string name; public Src a, b; public string sound; public float actionVol = 1f, scale = 1f; public int cur; public Src Cur => cur == 0 ? a : b; public Src Other => cur == 0 ? b : a; }
        readonly Dictionary<string, Channel> channels = new Dictionary<string, Channel>();
        readonly List<Src> oneShots = new List<Src>();
        int session;
        public int PlaybackSerial { get; private set; }
        float impactRecoveryEnd;

        public void BeginFinalImpact()
        {
            impactRecoveryEnd = Time.unscaledTime + Bank.finalAudioRecovery;
            if (Bank.finalTinnitusDuration <= 0f || Bank.Get("dawn_tinnitus")?.clip == null) return;
            var fade = Mathf.Min(Bank.finalTinnitusFadeOut, Bank.finalTinnitusDuration);
            var duration = Mathf.Max(0.01f, Bank.finalTinnitusDuration - fade);
            PlayChannel("dawn_tinnitus", "dawn_tinnitus", false, Bank.finalTinnitusVolume, offset: Bank.finalTinnitusOffset,
                fadeIn: 0.06f, cutAfter: duration, cutFade: fade);
        }

        public void ClearFinalImpact()
        {
            impactRecoveryEnd = 0f;
            StopChannel("dawn_tinnitus", 0f);
        }

        /// <summary>시험, 확인용: 실행한 동작 기록 (시각, 신호 id, 동작, 소리, 채널).</summary>
        public static readonly List<string> Log = new List<string>();
        public static readonly List<string> FiredTriggers = new List<string>();
        /// <summary>시험용: null 이 아니면 실제로 실행된 신호 id 를 모두 모은다 (경로 전체 추적).</summary>
        public static HashSet<string> TraceRan;
        /// <summary>시험용: null 이 아니면 받은 신호 이름을 모두 모은다.</summary>
        public static HashSet<string> TraceTriggers;

        public static SoundDirector Ensure()
        {
            if (I != null) return I;
            var am = AudioManager.Ensure();
            I = am.GetComponent<SoundDirector>();
            if (I == null) I = am.gameObject.AddComponent<SoundDirector>();
            return I;
        }

        void Awake() { if (I != null && I != this) { Destroy(this); return; } I = this; }

        static float Bus(SoundBus b) => (b == SoundBus.Bgm ? GameSettings.Music : b == SoundBus.Ambience ? GameSettings.Ambience * (AudioManager.I != null ? AudioManager.I.AmbienceDuck : 1f) : b == SoundBus.Ui ? GameSettings.Ui : GameSettings.Sfx) * GameSettings.Master;

        // ------------------------------------------------------------ 신호
        /// <summary>신호 보내기. trigger 는 SoundCue.trigger 와 같은 형식 (map:M17, code:lu_jump ...).</summary>
        public static void Fire(string trigger)
        {
            if (!Active || string.IsNullOrEmpty(trigger) || !Application.isPlaying) return;   // 편집 모드(EditMode 시험 등)에서는 소리 오브젝트를 만들지 않는다
            // 소리 오브젝트가 없으면 만들지 않는다 (장면을 닫는 중 OnDisable 등에서 새로 만들면 정리되지 않은 오브젝트로 남는다)
            if (I == null && AudioManager.I == null) return;
            var d = Ensure();
            FiredTriggers.Add(trigger); if (FiredTriggers.Count > 400) FiredTriggers.RemoveAt(0);
            if (TraceTriggers != null) TraceTriggers.Add(trigger);
            foreach (var c in Bank.cues) if (c != null && c.enabled && c.trigger == trigger) d.Run(c);
        }

        /// <summary>이 trigger 를 받는 켜진 신호가 있는가 (있으면 예전 합성음 대신 신호를 쓴다).</summary>
        public static bool HasCue(string trigger)
        {
            if (!Active) return false;
            foreach (var c in Bank.cues) if (c != null && c.enabled && c.trigger == trigger && FlagsOk(c)) return true;
            return false;
        }

        /// <summary>이 신호의 첫 재생 동작이 끝나기까지의 시간 (지연 + 음원 길이 또는 cutAfter). 기다리는 연출에 쓴다. 없으면 0.</summary>
        public static float CueSeconds(string trigger)
        {
            if (!Active) return 0f;
            foreach (var c in Bank.cues)
            {
                if (c == null || !c.enabled || c.trigger != trigger || c.actions == null) continue;
                foreach (var a in c.actions)
                {
                    if (a == null || (a.op != CueOp.PlayOnce && a.op != CueOp.PlayChannel && a.op != CueOp.Loop)) continue;
                    var e = Bank.Get(a.sound);
                    if (e == null || e.clip == null) continue;
                    float len = Mathf.Max(0f, e.clip.length - a.offset) / Mathf.Max(0.05f, e.pitch * a.pitch);
                    if (a.cutAfter > 0) len = Mathf.Min(len, a.cutAfter);
                    return a.delay + len;
                }
            }
            return 0f;
        }

        /// <summary>신호가 있으면 보내고 true, 없으면 false (호출한 쪽이 예전 소리를 낸다).</summary>
        public static bool FireIf(string trigger) { if (!HasCue(trigger)) return false; Fire(trigger); return true; }

        /// <summary>대사 줄이 나올 때 (Game.Say): line:id#번호, 그리고 text: 신호 (줄의 글에 들어 있으면).</summary>
        /// <summary>마지막으로 화면에 나온 대사 줄 (id#번호). 연출 검사 시험이 등장 시점을 대사에 맞춰 기록할 때 쓴다.</summary>
        public static string LastLine;
        public static void OnLine(string dialogueId, int index, string text)
        {
            LastLine = dialogueId + "#" + index;
            if (!Active || !Application.isPlaying || (I == null && AudioManager.I == null)) return;
            if (index == 0) Fire("say:" + dialogueId);
            Fire("line:" + dialogueId + "#" + index);
            if (string.IsNullOrEmpty(text)) return;
            var d = Ensure();
            foreach (var c in Bank.cues)
                if (c != null && c.enabled && c.trigger != null && c.trigger.StartsWith("text:") && c.trigger.Length > 5 && text.Contains(c.trigger.Substring(5)))
                { FiredTriggers.Add(c.trigger); d.Run(c); }
        }

        bool OnceDone(SoundCue c)
        {
            if (!c.once) return false;
            var s = Game.I != null ? Game.I.State : null;
            if (s == null) return false;
            string k = "snd_" + c.id;
            if (s.Has(k)) return true;
            s.Set(k);
            return false;
        }

        readonly Dictionary<SoundCue, int> lastRunFrame = new Dictionary<SoundCue, int>();
        void Run(SoundCue c)
        {
            if (!FlagsOk(c)) return;
            if (lastRunFrame.TryGetValue(c, out int fr) && fr == Time.frameCount) return;   // 같은 프레임에 두 번 (예: 양쪽 파동) 은 한 번만
            lastRunFrame[c] = Time.frameCount;
            if (OnceDone(c)) return;
            if (TraceRan != null) TraceRan.Add(c.id);
            foreach (var a in c.actions) if (a != null) { if (a.delay > 0) StartCoroutine(Later(c, a, session)); else Do(c, a); }
        }

        static bool FlagsOk(SoundCue c)
        {
            var st = Game.I != null ? Game.I.State : null;
            if (!string.IsNullOrEmpty(c.ifFlags)) foreach (var f in c.ifFlags.Split(',')) { var k = f.Trim(); if (k.Length > 0 && (st == null || !st.Has(k))) return false; }
            if (!string.IsNullOrEmpty(c.unlessFlags) && st != null) foreach (var f in c.unlessFlags.Split(',')) { var k = f.Trim(); if (k.Length > 0 && st.Has(k)) return false; }
            return true;
        }

        IEnumerator Later(SoundCue c, CueAction a, int generation)
        {
            for (float t = 0; t < a.delay; t += Time.unscaledDeltaTime)
            {
                if (generation != session) yield break;
                yield return null;
            }
            if (generation == session) Do(c, a);
        }

        void Do(SoundCue c, CueAction a)
        {
            if (a.sound == "bgm_intro" && Game.I?.CurrentMapId != "P01") return;
            Log.Add(Time.unscaledTime.ToString("0.00") + " " + c.id + " " + a.op + " " + a.sound + " " + a.channel);
            if (Log.Count > 400) Log.RemoveAt(0);
            string ch = string.IsNullOrEmpty(a.channel) ? a.sound : a.channel;
            switch (a.op)
            {
                case CueOp.PlayOnce: PlayOnce(a.sound, a.volume, a.pitch, a.offset, a.cutAfter, a.fadeIn); break;
                case CueOp.Loop: PlayChannel(ch, a.sound, true, a.volume, a.pitch, a.offset, a.fadeIn); break;
                case CueOp.PlayChannel: PlayChannel(ch, a.sound, false, a.volume, a.pitch, a.offset, a.fadeIn, a.cutAfter); break;
                case CueOp.Stop: StopChannel(ch, a.fadeOut); break;
                case CueOp.SetVolume: SetChannelVolume(ch, a.volume, a.fadeIn); break;
                case CueOp.StopAll: StopAllChannels(a.fadeOut); break;
            }
        }

        // ------------------------------------------------------------ 재생
        Src NewSrc()
        {
            var emitter = new GameObject("SoundDirector Source");
            emitter.transform.SetParent(transform, false);
            var s = emitter.AddComponent<AudioSource>(); s.playOnAwake = false;
            return new Src { s = s };
        }

        /// <summary>효과음 한 번. offset 은 음원 안 시작 위치, cutAfter 는 그 시간 뒤 끊기.</summary>
        public void PlayOnce(string sound, float volume = 1f, float pitch = 1f, float offset = 0f, float cutAfter = 0f, float fadeIn = 0f)
        {
            var e = Bank != null ? Bank.Get(sound) : null;
            if (e == null || e.clip == null) { Log.Add("없는 소리 " + sound); return; }
            Src src = null;
            foreach (var o in oneShots) if (!o.s.isPlaying) { src = o; break; }
            if (src == null) { if (oneShots.Count >= 16) src = oneShots[0]; else { src = NewSrc(); oneShots.Add(src); } }
            src.playback++;
            src.serial = ++PlaybackSerial;
            src.e = e; src.s.clip = e.clip; src.s.loop = false; src.s.pitch = e.pitch * pitch; src.s.spatialBlend = e.spatialBlend;
            src.s.time = Mathf.Clamp(offset, 0f, Mathf.Max(0f, e.clip.length - 0.01f));
            src.target = e.volume * volume; src.vol = fadeIn > 0 ? 0f : src.target; src.speed = fadeIn > 0 ? src.target / fadeIn : 0f; src.stopAtZero = false;
            src.s.volume = src.vol * Bus(e.bus);
            src.s.Play();
            TracePlayback("play", sound, src);
            if (cutAfter > 0) StartCoroutine(Cut(src, src.playback, cutAfter));
        }

        IEnumerator Cut(Src src, int playback, float after, float fade = 0.15f)
        {
            for (float t = 0; t < after; t += Time.unscaledDeltaTime) yield return null;
            // 딱 끊으면 '틱' 소리가 나므로 0.15초 동안 줄이고 끈다
            if (src.playback == playback && src.s.isPlaying && !src.stopAtZero) { src.target = 0f; src.speed = Mathf.Max(0.01f, src.vol) / Mathf.Max(0.02f, fade); src.stopAtZero = true; }
        }

        Channel Get(string name, bool make)
        {
            if (channels.TryGetValue(name, out var c)) return c;
            if (!make) return null;
            c = new Channel { name = name, a = NewSrc(), b = NewSrc() };
            channels[name] = c;
            return c;
        }

        /// <summary>채널에서 재생 (loop 가 참이면 반복). 같은 소리가 이미 그 채널에서 나고 있으면 다시 틀지 않고 음량만 맞춘다.</summary>
        public void PlayChannel(string channel, string sound, bool loop, float volume = 1f, float pitch = 1f, float offset = 0f, float fadeIn = 0.5f, float cutAfter = 0f, float cutFade = 0.15f)
        {
            var e = Bank != null ? Bank.Get(sound) : null;
            if (e == null || e.clip == null) { Log.Add("없는 소리 " + sound); return; }
            var c = Get(channel, true);
            if (channel == "bgm" && c.sound == "bgm_junkyard" && sound != c.sound && c.Cur.s.isPlaying)
                junkyardPosition = c.Cur.s.time;
            c.actionVol = volume;
            if (c.sound == sound && c.Cur.s.isPlaying) { var k = c.Cur; k.target = e.volume * volume; k.speed = fadeIn > 0 ? Mathf.Abs(k.target - k.vol) / fadeIn : 1000f; k.stopAtZero = false; return; }
            // 지금 소리는 서서히 줄이고, 다른 소스에서 새 소리를 연다
            var old = c.Cur;
            if (old.s.isPlaying) { old.target = 0f; old.speed = Mathf.Max(0.01f, old.vol) / Mathf.Max(0.05f, fadeIn); old.stopAtZero = true; }
            c.cur = 1 - c.cur; c.sound = sound;
            var n = c.Cur;
            n.playback++;
            n.serial = ++PlaybackSerial;
            n.e = e; n.s.clip = e.clip; n.s.pitch = e.pitch * pitch; n.s.spatialBlend = e.spatialBlend;
            n.manualLoop = loop && (e.loopStart > 0f || e.loopEnd > 0f);
            n.s.loop = loop && !n.manualLoop;
            n.s.time = Mathf.Clamp(offset > 0 ? offset : 0f, 0f, Mathf.Max(0f, e.clip.length - 0.01f));
            n.target = e.volume * volume; n.vol = fadeIn > 0 ? 0f : n.target; n.speed = fadeIn > 0 ? n.target / fadeIn : 1000f; n.stopAtZero = false;
            n.s.volume = n.vol * c.scale * Bus(e.bus);
            n.s.Play();
            TracePlayback("play", sound, n, channel);
            if (cutAfter > 0f) StartCoroutine(Cut(n, n.playback, cutAfter, cutFade));
        }

        public void StopChannel(string channel, float fadeOut = 0.5f)
        {
            var c = Get(channel, false); if (c == null) return;
            if (channel == "bgm" && c.sound == "bgm_junkyard" && c.Cur.s.isPlaying) junkyardPosition = c.Cur.s.time;
            foreach (var s in new[] { c.a, c.b })
            {
                if (!s.s.isPlaying && !s.manualLoop) continue;
                if (fadeOut <= 0f)
                {
                    s.manualLoop = false;
                    s.stopAtZero = false;
                    s.s.Stop();
                    continue;
                }
                s.target = 0f;
                s.speed = Mathf.Max(0.01f, s.vol) / fadeOut;
                s.stopAtZero = true;
            }
            c.sound = null;
        }

        public void StopNamedChannelSound(string channel, string sound)
        {
            var c = Get(channel, false);
            var clip = Bank != null ? Bank.Get(sound)?.clip : null;
            if (c == null || clip == null) return;
            foreach (var slot in new[] { c.a, c.b })
            {
                if (slot.s.clip != clip || slot.e?.id != sound) continue;
                slot.playback++;
                slot.manualLoop = slot.stopAtZero = false;
                slot.s.Stop();
                TracePlayback("stop", sound, slot, channel);
            }
            if (c.sound == sound) c.sound = null;
        }

        public static System.Action<string> PlaybackTrace { get; set; }

        void TracePlayback(string action, string sound, Src slot, string channel = "")
        {
            PlaybackTrace?.Invoke($"{Time.frameCount},{Time.realtimeSinceStartup:F3},{Time.time:F3}," +
                $"{Game.I?.CurrentMapId},{Cutscene.CurrentId},{action},{sound},{channel}," +
                $"{slot.s.GetEntityId()},{slot.serial},{slot.s.isPlaying},{slot.s.timeSamples},{slot.s.volume:F3}");
        }

        public void RestoreJunkyardMusic()
        {
            if (!IsPlaying("bgm") || ChannelSound("bgm") != "bgm_junkyard")
                PlayChannel("bgm", "bgm_junkyard", true, offset: junkyardPosition, fadeIn: 1.2f);
        }

        public void LeaveJunkyard()
        {
            if (HasPlayingSound("bgm", "bgm_junkyard") || ChannelSound("bgm") == "emergency_bass") StopChannel("bgm", 0.65f);
            junkyardPosition = 0f;
        }

        public void CancelScheduledActions() => session++;

        public void StopTransientEffectsSince(int serial)
        {
            foreach (var s in oneShots) StopTransient(s, serial);
            foreach (var c in channels.Values)
            {
                StopTransient(c.a, serial);
                StopTransient(c.b, serial);
            }
        }

        static void StopTransient(Src s, int serial)
        {
            if (s.serial <= serial || s.e?.bus != SoundBus.Sfx || s.s.loop || s.manualLoop) return;
            s.playback++;
            s.stopAtZero = false;
            s.s.Stop();
        }

        /// <summary>채널 음량 배율 (동작 음량). 예: 경고등 소리 절반 = 0.5.</summary>
        public void SetChannelVolume(string channel, float volume, float time = 0.5f)
        {
            var c = Get(channel, false); if (c == null) return;
            c.actionVol = volume;
            var s = c.Cur; if (s.e == null) return;
            s.target = s.e.volume * volume; s.speed = time > 0 ? Mathf.Abs(s.target - s.vol) / time : 1000f;
        }

        /// <summary>코드가 매 프레임 정하는 채널 배율 (의심 게이지, 높이에 따른 페이드 등). 1 이 기본.</summary>
        public void SetChannelScale(string channel, float scale) { var c = Get(channel, false); if (c != null) c.scale = Mathf.Max(0f, scale); }
        public void SetChannelPitch(string channel, float pitch) { var c = Get(channel, false); if (c != null && c.Cur.e != null) c.Cur.s.pitch = c.Cur.e.pitch * pitch; }

        /// <summary>모든 채널, 그리고 아직 울리는 한 번 재생 소리도 fadeOut 초 동안 줄여 끈다 (장면 끝 "전부 페이드아웃", 이어하기, 타이틀).</summary>
        public void StopAllChannels(float fadeOut = 1f)
        {
            foreach (var k in new List<string>(channels.Keys)) StopChannel(k, fadeOut);
            foreach (var o in oneShots) if (o.s.isPlaying) { o.target = 0f; o.speed = Mathf.Max(0.01f, o.vol) / Mathf.Max(0.02f, fadeOut); o.stopAtZero = true; }
        }

        public bool IsPlaying(string channel) { var c = Get(channel, false); return c != null && c.sound != null && c.Cur.s.isPlaying; }
        public string ChannelSound(string channel) { var c = Get(channel, false); return c != null ? c.sound : null; }
        public bool HasPlayingSound(string channel, string sound)
        {
            var c = Get(channel, false);
            return c != null && ((c.a.e?.id == sound && c.a.s.isPlaying) || (c.b.e?.id == sound && c.b.s.isPlaying));
        }
        public float ChannelVolume(string channel) { var c = Get(channel, false); return c != null && c.Cur.s.isPlaying ? c.Cur.s.volume : 0f; }
        public IEnumerable<string> PlayingChannels() { foreach (var kv in channels) if (kv.Value.sound != null && kv.Value.Cur.s.isPlaying) yield return kv.Key; }
        public int ActiveSourceCount { get { int n = 0; foreach (var kv in channels) { if (kv.Value.a.s.isPlaying) n++; if (kv.Value.b.s.isPlaying) n++; } foreach (var o in oneShots) if (o.s.isPlaying) n++; return n; } }

        // ------------------------------------------------------------ 경비봇 (사운드 설정: 돌아다니는 소리 0.5~1초 반복, 멈추면 멈춤 / 의심 게이지에 맞춘 소리 / 많아지면 게이지 소리 없음)
        struct GuardRep { public bool moving; public float susp, dist; }
        static readonly List<GuardRep> guards = new List<GuardRep>();
        static int guardFrame = -1;
        float lastSusp; bool patrolOn, suspOn;
        /// <summary>SoundBank 의 게임 감각값 (Inspector 에서 조정).</summary>
        static float GuardHearRange => Bank != null ? Bank.guardHearRange : 12f;
        static int GuardSuspMax => Bank != null ? Bank.guardSuspMax : 3;
        public static void ReportGuard(Vector2 pos, bool moving, float susp, float distToPlayer)
        {
            if (Time.frameCount != guardFrame) { guardFrame = Time.frameCount; guards.Clear(); }
            guards.Add(new GuardRep { moving = moving, susp = susp, dist = distToPlayer });
        }

        // ------------------------------------------------------------ 레이저 가까이 (임시 수용소: 포식자 예열음이 커진다)
        static float LaserHearRange => Bank != null ? Mathf.Max(0.1f, Bank.laserHearRange) : 5f;
        static float laserMin = 999f; static int laserFrame = -10; bool laserOn;
        /// <summary>레이저(바닥 레이저, 레이저 드론)가 매 프레임 루와의 가로 거리를 알린다.</summary>
        public static void ReportLaser(float dist)
        {
            if (laserFrame != Time.frameCount) { laserFrame = Time.frameCount; laserMin = dist; } else laserMin = Mathf.Min(laserMin, dist);
        }
        void LaserAudio()
        {
            if (!Active) return;
            bool fresh = laserFrame >= Time.frameCount - 1 && laserMin < LaserHearRange;
            if (fresh && !laserOn) { laserOn = true; Fire("code:laser_near"); }
            if (!fresh && laserOn && laserFrame < Time.frameCount - 10) { laserOn = false; Fire("code:laser_far"); }
            if (laserOn) SetChannelScale("laser_warm", Mathf.Clamp01(1f - laserMin / LaserHearRange) * 0.85f + 0.15f);
        }

        // ------------------------------------------------------------ 높이에 따라 줄이기 (SoundBank.heightFades)
        string hfMap;
        void HeightFade()
        {
            var g = Game.I;
            if (!Active || g == null || g.Map == null || g.Player == null || Bank.heightFades == null) return;
            if (g.Map.mapId != hfMap)
            {
                // 맵이 바뀌면 높이로 줄였던 채널을 원래 크기로 (계단을 벗어나도 작게 남지 않게)
                foreach (var h in Bank.heightFades) if (h != null && h.map == hfMap) SetChannelScale(h.channel, 1f);
                hfMap = g.Map.mapId;
            }
            foreach (var h in Bank.heightFades)
            {
                if (h == null || h.map != g.Map.mapId) continue;
                var b = g.Map.bounds;
                float k = Mathf.InverseLerp(b.yMin + h.bottomPad, b.yMax - h.topPad, g.Player.transform.position.y);
                SetChannelScale(h.channel, Mathf.Lerp(1f, h.topScale, k));
            }
        }

        void GuardAudio()
        {
            if (!Active) return;
            bool fresh = guardFrame >= Time.frameCount - 1;
            bool moving = false; float maxSusp = 0f; int rising = 0;
            if (fresh) foreach (var g in guards) { if (g.moving && g.dist < GuardHearRange) moving = true; if (g.dist < GuardHearRange * 1.5f) { maxSusp = Mathf.Max(maxSusp, g.susp); if (g.susp > 0.05f) rising++; } }
            bool paused = Time.timeScale <= 0f || Hazard.Paused;
            bool pOn = moving && !paused;
            if (pOn && !patrolOn) Fire("code:bot_patrol");
            if (!pOn && patrolOn) StopChannel("bot_patrol", 0.15f);
            patrolOn = pOn;
            bool up = maxSusp > 0.05f && maxSusp < 0.999f && maxSusp >= lastSusp - 0.001f && rising <= GuardSuspMax && !paused;
            if (up && !suspOn) Fire("code:bot_suspicion");
            if (!up && suspOn) StopChannel("bot_suspicion", 0.3f);
            suspOn = up;
            if (up) SetChannelScale("bot_suspicion", Mathf.Clamp01(maxSusp));
            lastSusp = maxSusp;
        }

        void Update()
        {
            GuardAudio();
            LaserAudio();
            HeightFade();
            float dt = Time.unscaledDeltaTime;
            foreach (var kv in channels)
            {
                var c = kv.Value;
                foreach (var s in new[] { c.a, c.b }) Step(s, c.scale, dt);
            }
            foreach (var o in oneShots) Step(o, 1f, dt);
        }

        void Step(Src s, float scale, float dt)
        {
            float impact = Active && impactRecoveryEnd > Time.unscaledTime && s.e != null &&
                (s.e.bus == SoundBus.Bgm || s.e.bus == SoundBus.Ambience)
                ? Mathf.Clamp01((impactRecoveryEnd - Time.unscaledTime) / Mathf.Max(0.01f, Bank.finalAudioRecovery)) : 0f;
            if (impact > 0f && s.s.isPlaying)
            {
                if (s.lowPass == null) s.lowPass = s.s.gameObject.AddComponent<AudioLowPassFilter>();
                s.lowPass.enabled = true;
                s.lowPass.cutoffFrequency = Mathf.Lerp(22000f, Bank.finalLowPassCutoff, Mathf.Sqrt(impact));
            }
            else if (s.lowPass != null) s.lowPass.enabled = false;
            if (!s.s.isPlaying && !s.manualLoop) return;
            if (s.vol != s.target) s.vol = Mathf.MoveTowards(s.vol, s.target, (s.speed > 0 ? s.speed : 1000f) * dt);
            if (s.stopAtZero && s.vol <= 0.0001f) { s.s.Stop(); s.stopAtZero = false; s.manualLoop = false; return; }
            if (s.e != null) s.s.volume = s.vol * scale * Bus(s.e.bus) * (1f - 0.55f * impact);
            // 음원 안의 반복 구간
            if (s.manualLoop && s.e != null && s.s.clip != null)
            {
                float end = s.e.loopEnd > 0f ? Mathf.Min(s.e.loopEnd, s.s.clip.length) : s.s.clip.length;
                if (!s.s.isPlaying || s.s.time >= end - 0.005f) { s.s.time = Mathf.Clamp(s.e.loopStart, 0f, end - 0.02f); if (!s.s.isPlaying) s.s.Play(); }
            }
        }

        /// <summary>새 게임, 타이틀로 돌아가기: 모든 채널을 끈다.</summary>
        public static void ResetAll(float fade = 0.3f)
        {
            if (I == null) return;
            I.session++;
            I.StopAllChannels(fade);
            I.ClearFinalImpact();
            I.junkyardPosition = 0f;
        }
    }
}
