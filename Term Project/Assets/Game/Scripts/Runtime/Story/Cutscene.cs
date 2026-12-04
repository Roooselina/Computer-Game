using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 순차 연출 실행기 (Timeline 대신 코드 기반 — 기존 이벤트 코루틴과 같은 방식으로 유지보수).
    /// - 본문 코루틴을 직접 한 단계씩 실행하므로 도중에 안전하게 멈출 수 있다.
    /// - Enter 를 한 번 누르면 건너뛰고, finalize 로 그 장면의 완료 상태(플래그·인물·장치·카메라)를 적용한다.
    ///   오른쪽 아래에 'Enter · 연출 건너뛰기' 안내가 상시 보인다. 선택지가 열려 있는 동안에는 건너뛰기를 받지 않는다
    ///   (중요한 선택은 사용자가 고른다). 건너뛴 뒤 카메라·입력·시간 속도·화면 페이드·인물 위치를 정상으로 되돌린다.
    ///   finalize 는 끝까지 본 경우에도 실행되며 여러 번 실행해도 결과가 같아야 한다.
    /// - 연출 중 필드 입력은 차단되고, 끝나면 이동 입력·카메라 추적이 복구된다.
    /// - '렉 걸리는 느낌'은 HitStop(timeScale 일시 0)으로 만든다. 메인 스레드를 멈추지 않으며 UI·소리는 계속 동작한다.
    /// </summary>
    public static class Cutscene
    {
        public const float SkipHoldSeconds = 0f;   // 옛 길게 누르기 (사용 안 함)
        public static bool Running { get; private set; }
        public static string CurrentId { get; private set; }
        /// <summary>마지막 컷신이 건너뛰어졌는지 (테스트·확인용).</summary>
        public static bool LastSkipped { get; private set; }
        /// <summary>마지막 컷신이 안전장치 시간 초과로 끝났는지 (테스트, 확인용).</summary>
        public static bool LastTimedOut { get; private set; }
        static readonly List<Coroutine> parallel = new List<Coroutine>();
        static readonly List<IEnumerator> parallelBodies = new List<IEnumerator>();
        static readonly List<GameObject> temporary = new List<GameObject>();

        /// <summary>플레이 모드 재진입(도메인 재시작 없음) 때 이전 세션의 정지 상태가 남지 않게.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { ResetState(); }
        public static void ResetState() { depth = 0; Running = false; CurrentId = null; LastSkipped = false; parallel.Clear(); parallelBodies.Clear(); temporary.Clear(); TimeCtl.Clear("hitstop"); }

        /// <summary>겹쳐 실행된 연출 수 (연출 본문 안에서 다른 연출을 부르면 2). 0 이 되어야 Running 이 꺼진다.</summary>
        static int depth;
        /// <summary>마지막 연출이 끝난 시각 (unscaled). 조작 복귀 안전장치(Game.ControlWatchdog)가 쓴다.</summary>
        public static float LastEndedAt { get; private set; } = -100f;
        /// <summary>마지막 연출이 끝날 때 루가 연출 조종(ScriptControl/Frozen) 상태였는가. 안전장치가 이 경우만 푼다.</summary>
        public static bool LeftPlayerHeld;
        /// <summary>건너뛰기 기록 (테스트용): 연출 id, 건너뛴 시점의 경과 초.</summary>
        public static readonly List<KeyValuePair<string, float>> SkipLog = new List<KeyValuePair<string, float>>();

        /// <summary>테스트 훅 (스킵 스윕): 0 이상이면 각 연출을 자연 재생 시간(TestNatural, 없으면 TestDefaultSeconds)의 이 비율 시점에 건너뛴다.</summary>
        public static float TestSkipFraction = -1f;
        public static readonly Dictionary<string, float> TestNatural = new Dictionary<string, float>();
        public const float TestDefaultSeconds = 2f;
        /// <summary>연출 기록 (테스트용): id, 걸린 초, 건너뜀, 이 연출(마무리 포함)이 새로 켠 플래그.</summary>
        public class Record { public string id; public float seconds; public bool skipped; public string mapAtEnd, mapAtStart, eventId, venelleAtStart, ravielAtStart; public Vector2 posAtStart; public List<string> added = new List<string>(), flagsAtStart = new List<string>(); }
        public static readonly List<Record> Records = new List<Record>();
        public static bool RecordFlags;

        /// <summary>
        /// 2026-11-28 6차 0번: 연출 끝의 공통 정리. 자연 종료, 건너뛰기, 시간 초과, 예외, 바깥 코루틴이 멈춘 경우 모두 이 경로를 지난다 (try/finally).
        /// 건너뛰면 본문 코루틴 스택을 위에서부터 Dispose 해서 본문 안의 finally (StageBeat 입력 상태, 선택지 상태 등)가 반드시 실행되게 한다.
        /// 예전에는 스택을 버리기만 해서 StageBeat.Run 이 연 연출 입력 상태가 남아, 건너뛴 뒤 아무 조작도 되지 않았다.
        /// </summary>
        public static IEnumerator Play(Game g, string id, IEnumerator body, Action<Game> finalize, bool skippable = true, float timeout = 0f)
        {
            depth++;
            Running = true; CurrentId = id; LastSkipped = false; LastTimedOut = false;
            int soundSerial = SoundDirector.I != null ? SoundDirector.I.PlaybackSerial : 0;
            int legacySoundSerial = AudioManager.I != null ? AudioManager.I.PlaybackSerial : 0;
            SoundDirector.Fire("cut:" + id);
            g.Block("cutscene");
            int ctx = GameInput.Push(InputCtx.Cutscene);
            var stack = new Stack<IEnumerator>();
            bool skipped = false;
            float tStart = Time.unscaledTime, tDlg = 0;
            HashSet<string> flagsBefore = RecordFlags && g.State != null ? new HashSet<string>(g.State.D.flags) : null;
            string mapStart = g.CurrentMapId, evStart = StoryEvents.LastRunId;
            string venStart = g.State != null ? g.State.D.venelleState : "", ravStart = g.State != null ? g.State.D.ravielState : "";
            Vector2 posStart = g.Player != null ? (Vector2)g.Player.transform.position : Vector2.zero;
            float skipAt = TestSkipFraction >= 0f ? TestSkipFraction * (TestNatural.TryGetValue(id, out var nat) ? nat : TestDefaultSeconds) : -1f;
            try
            {
            if (g.Player != null && g.Player.Skills != null) g.Player.Skills.CancelTargeting();
            g.UI.HidePrompt();
            stack.Push(body);
            float waitUntil = 0;
            while (stack.Count > 0)
            {
                if (g.UI.dialogue.Open) tDlg += Time.unscaledDeltaTime;
                // ---- 건너뛰기 (Enter 한 번). 선택지가 열려 있으면 받지 않는다.
                if (skippable)
                {
                    bool choiceOpen = Game.ChoiceOpen;
                    g.UI.ShowSkip(choiceOpen ? -1 : 0);
                    if (!choiceOpen && (GameInput.SkipDown || (skipAt >= 0f && Time.unscaledTime - tStart >= skipAt))) { skipped = true; GameInput.Consume(Act.Skip); SkipLog.Add(new KeyValuePair<string, float>(id, Time.unscaledTime - tStart)); break; }
                }
                // 2026-11-27 플레이 메모 3차 12: 안전장치. 정한 시간 안에 끝나지 않으면 건너뛰기처럼 마무리(finalize)하고 다음으로 넘어간다
                if (timeout > 0 && Time.unscaledTime - tStart > timeout) { skipped = true; LastTimedOut = true; Debug.LogWarning("[EW] 컷신 시간 초과로 다음 단계로: " + id); break; }
                if (Time.time < waitUntil) { yield return null; continue; }
                var top = stack.Peek();
                bool moved;
                try { moved = top.MoveNext(); }
                catch (Exception e) { Debug.LogException(e); moved = false; }
                if (!moved) { DisposeQuiet(stack.Pop()); continue; }
                var cur = top.Current;
                if (cur == null) yield return null;
                else if (cur is IEnumerator ie) stack.Push(ie);
                else if (cur is WaitForSeconds ws) { waitUntil = Time.time + SecondsOf(ws); yield return null; }
                else if (cur is Coroutine co) yield return co;
                else yield return null;
            }
            }
            finally
            {
            // 끊긴 본문 정리: 남은 코루틴을 안쪽부터 Dispose (각자의 finally 실행)
            while (stack.Count > 0) DisposeQuiet(stack.Pop());
            g.UI.ShowSkip(-1);
            g.UI.ClearFlash();
            if(PixelScreen.I!=null)PixelScreen.I.SetSignalDistortion(0);
            LogTiming(id, Time.unscaledTime - tStart, tDlg, skipped);
            if (skipped)
            {
                LastSkipped = true;
                Debug.Log("[EW] 컷신 건너뜀: " + id);
                TimeCtl.Clear("hitstop");
                SoundDirector.I?.CancelScheduledActions();
                SoundDirector.I?.StopTransientEffectsSince(soundSerial);
                AudioManager.I?.StopTransientEffectsSince(legacySoundSerial);
                SoundDirector.I?.StopChannel("heels", 0f);
                SoundDirector.I?.StopChannel("lu_walk", 0f);
                SoundDirector.I?.StopChannel("lu_knock", 0f);
            }
            // 6차 0번: 자연 종료에도 남은 동시 동작을 멈춘다. 연출용 임시 오브젝트(Temp)는 곧 지워지므로, 계속 돌면 지워진 오브젝트를 만지며 예외가 났다
            // (예: 4초짜리 감지 상자가 연출보다 길었다). StopCoroutine 은 finally 를 실행하지 않으므로 직접 Dispose (걷기 도우미의 자세 복구, 퇴장 마무리)
            foreach (var c in parallel) if (c != null) g.StopCoroutine(c);
            foreach (var b in parallelBodies) DisposeQuiet(b);
            parallel.Clear(); parallelBodies.Clear();
            foreach (var o in temporary) if (o != null) UnityEngine.Object.Destroy(o);
            temporary.Clear();
            // 공통 정리: 대화창·스탠딩·레터박스·연출용 조종 해제
            g.UI.dialogue.Show(false);
            g.UI.portraits.HideAll();
            g.UI.Letterbox(0);
            if (g.Player != null)
            {
                g.Player.ScriptControl = false; g.Player.ScriptMoveX = 0; g.Player.ScriptSpeed = 0;
                g.Player.ScriptJump = false; g.Player.ScriptJumpVelocity = 0f; g.Player.AnimOverride = null; g.Player.Frozen = false;
                // 2026-11-26 플레이 메모 B15: 회상 맵의 작은 루(heroScale)를 연출이 끝날 때 원래 크기로 되돌려 갑자기 커지던 문제
                float hs = g.Map != null && g.Map.heroScale > 0.01f ? g.Map.heroScale : 1f;
                if (g.Player.View != null) { g.Player.View.transform.localPosition = Vector3.zero; g.Player.View.transform.localRotation = Quaternion.identity; g.Player.View.SetSceneScale(hs); g.Player.View.sr.enabled = true; }
                g.Player.transform.localScale = Vector3.one;
                if (g.Player.View != null) { g.Player.View.SetVisible(true); g.Player.View.sr.color = Color.white; }
            }
            try { finalize?.Invoke(g); }
            catch (Exception e) { Debug.LogException(e); }
            if (SoundDirector.IsJunkyard(g.CurrentMapId) && id != "f2_started" && id != "f2_end" &&
                ChaseWall.Current == null && SoundDirector.Active)
                SoundDirector.I?.RestoreJunkyardMusic();
            var rig = CameraRig.Main;
            if (rig != null) { rig.Release(); rig.SetZoom(1); if (skipped) { rig.ClearShake(); rig.Snap(); } }
            if (skipped && g.UI.FadeAlpha > 0.01f && g.UI.FadeAlpha < 0.99f) g.UI.SetFade(0);
            TimeCtl.Clear("hitstop");
            GameInput.Pop(ctx);
            if (flagsBefore != null)
            {
                var rec = new Record { id = id, seconds = Time.unscaledTime - tStart, skipped = skipped, mapAtEnd = g.CurrentMapId, mapAtStart = mapStart, eventId = evStart, venelleAtStart = venStart, ravielAtStart = ravStart, posAtStart = posStart, flagsAtStart = new List<string>(flagsBefore) };
                foreach (var f in g.State.D.flags) if (!flagsBefore.Contains(f)) rec.added.Add(f);
                Records.Add(rec);
            }
            depth = Mathf.Max(0, depth - 1);
            if (depth == 0)
            {
                g.Unblock("cutscene");
                Running = false; CurrentId = null;
                SoundDirector.Fire("cutend:" + id);
                LastEndedAt = Time.unscaledTime;
                // 마무리(finalize)가 루를 연출 조종 상태로 남겼는가 (보스 잡기 같은 전투 중 조종과 구별하려고 연출 끝에서만 기록)
                LeftPlayerHeld = g.Player != null && (g.Player.ScriptControl || g.Player.Frozen);
            }
            }
        }

        static void DisposeQuiet(IEnumerator e)
        {
            try { (e as IDisposable)?.Dispose(); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        /// <summary>연출 시간 기록: 전체 / 대화창이 열린 시간(읽기·타자) / 자동 연출(나머지). Temp/EWBridge/cuts.txt</summary>
        static void LogTiming(string id, float total, float dlg, bool skipped)
        {
            string line = id + " total=" + total.ToString("0.0") + " dialogue=" + dlg.ToString("0.0") + " auto=" + (total - dlg).ToString("0.0") + (skipped ? " SKIPPED" : "");
            Debug.Log("[EW] 컷신 시간 " + line);
#if UNITY_EDITOR
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(Application.dataPath, "../Temp/EWBridge/cuts.txt"), line + System.Environment.NewLine); } catch { }
#endif
        }

        static float SecondsOf(WaitForSeconds w)
        {
            var f = typeof(WaitForSeconds).GetField("m_Seconds", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return f != null ? (float)f.GetValue(w) : 0.5f;
        }

        /// <summary>동시에 진행할 동작 (건너뛰면 함께 멈춘다).</summary>
        public static Coroutine Parallel(Game g, IEnumerator e)
        {
            var c = g.StartCoroutine(e);
            parallel.Add(c); parallelBodies.Add(e);
            return c;
        }

        /// <summary>연출이 끝나면 지울 임시 오브젝트 (효과 등).</summary>
        public static GameObject Temp(GameObject o) { if (o != null) temporary.Add(o); return o; }

        // ============================================================ 시간
        public static IEnumerator Wait(float s)
        {
            for (float t = 0; t < s; t += Time.deltaTime) yield return null;
        }

        /// <summary>전투 타격감용 짧은 정지 (코루틴 없이 호출). 화면 흔들림 줄이기 설정이면 생략.</summary>
        public static void HitStopSoft(float s)
        {
            if (Game.I == null || GameSettings.Shake <= 0.01f) return;
            Game.I.StartCoroutine(HitStop(s));
        }

        /// <summary>짧은 정지 연출 (히트스톱·렉 느낌). 실제 시간 기준으로 기다리며 UI·소리는 계속된다.</summary>
        public static IEnumerator HitStop(float s)
        {
            TimeCtl.Set("hitstop", 0f);
            for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null;
            TimeCtl.Clear("hitstop");
        }

        // ============================================================ 인물
        /// <summary>등장인물(Actor)을 x 까지 걷게 한다.</summary>
        public static IEnumerator Walk(Actor a, float x, float speed, string anim = "Walk", string after = "Idle")
        {
            if (a == null) yield break;
            var v = a.view;
            int dir = x > a.transform.position.x ? 1 : -1;
            // 2026-11-27 5차 2-2, 3: 동료(베넬)를 연출로 걷게 할 때는 따라가기를 멈춘다. 예전에는 따라가기가 매 프레임 루의 발자취 쪽으로 되돌려
            // 제자리걸음처럼 천천히 움직였다. 도착하면 원래 자세로 돌려놓고 지금 자리에서 다시 따라가기 시작한다.
            var comp = a.GetComponent<Companion>();
            string prevHold = comp != null ? comp.HoldPose : null;
            if (comp != null) comp.HoldPose = anim;
            if (v != null) { v.Face(dir); v.Play(anim); }
            // 2026-11-28 6차 0번: 건너뛰면 (Dispose) 도착 지점에 바로 놓고 자세를 복구한다 (finally)
            try
            {
                while (a != null && Mathf.Abs(a.transform.position.x - x) > 0.03f)
                {
                    var p = a.transform.position;
                    p.x = Mathf.MoveTowards(p.x, x, speed * SceneWalk.Multiplier * Time.deltaTime);
                    a.transform.position = p;
                    yield return null;
                }
            }
            finally
            {
                if (a != null)      // 맵이 바뀌어 인물이 사라졌으면 할 일 없음 (병렬 걷기)
                {
                    var q = a.transform.position; q.x = x; a.transform.position = q;
                    if (v != null && after != null) v.Play(after);
                    if (comp != null) { comp.HoldPose = prevHold == anim ? after : prevHold; comp.ResyncFollow(); }
                }
            }
        }

        /// <summary>WalkOffScreen 의 마지막 결과 (테스트용): 걸린 시간, 최대 시간에 걸려 강제로 끝났는가, 퇴장한 인물 id.</summary>
        public static float LastWalkOffSeconds; public static bool LastWalkOffForced; public static string LastWalkOffId;
        /// <summary>퇴장 기록 (테스트용): 인물 id, 걸린 시간, 강제 종료 여부, 멈춘 뒤 그림 상태.</summary>
        public static readonly System.Collections.Generic.List<(string id, float secs, bool forced, string animAfter)> WalkOffLog = new System.Collections.Generic.List<(string, float, bool, string)>();
        /// <summary>퇴장 연출 기본 최대 시간 (초). 넘기면 강제로 숨긴다.</summary>
        public const float WalkOffMaxSeconds = 8f;

        /// <summary>
        /// 2026-11-27 4차 4번: 맵에서 걸어서 퇴장하는 연출의 공통 도우미.
        /// dir 쪽(1 = 오른쪽, -1 = 왼쪽)으로 충돌을 무시하고 카메라 화면 바깥까지 걷고, 화면 밖으로 나가면 걷기 그림을 멈추고 인물을 숨긴 뒤
        /// 그림 오브젝트를 비활성화한다. maxTime 을 넘기면 그 자리에서 강제로 숨긴다. 걷기 그림은 이동 중에만 돈다.
        /// 예전 퇴장(제자리 걷기로 남던 F)은 정한 거리만 걷고 숨김 플래그가 없는 인물은 그대로 남았다.
        /// </summary>
        public static IEnumerator WalkOffScreen(Game g, Actor a, int dir, float speed = 2.6f, string anim = null, float maxTime = WalkOffMaxSeconds)
            => WalkOut(g, a, dir, speed, anim, maxTime, null);

        /// <summary>
        /// 2026-11-27 5차 1번: 공통 퇴장 도우미의 파이프 버전. mouthX (파이프 입구) 쪽으로 걸어가 입구를 지나 파이프 안으로 들어가며 사라진다.
        /// 입구를 지나면 앞에 그려지는 파이프 몸통에 가려지고, 들어가는 동안 조금씩 흐려진다. 끝나면 WalkOffScreen 과 같이 숨기고 기록한다.
        /// </summary>
        public static IEnumerator WalkIntoPipe(Game g, Actor a, float mouthX, float speed = 2.6f, string anim = null, float maxTime = WalkOffMaxSeconds)
        {
            if (a == null) yield break;
            int dir = mouthX >= a.transform.position.x ? 1 : -1;
            float inside = mouthX + dir * PipeEnterDepth;
            var sr = a.view != null ? a.view.sr : null;
            yield return WalkOut(g, a, dir, speed, anim, maxTime, () =>
            {
                float x = a.transform.position.x;
                if (sr != null && dir * (x - mouthX) > 0) { var col = sr.color; col.a = Mathf.Clamp01(1f - dir * (x - mouthX) / PipeEnterDepth); sr.color = col; }
                return dir * (x - inside) >= 0;
            });
            if (sr != null) { var col = sr.color; col.a = 1f; sr.color = col; }
        }
        /// <summary>파이프 입구를 지나 이만큼 더 들어가면 다 들어간 것으로 본다 (유닛).</summary>
        public const float PipeEnterDepth = 0.9f;

        static IEnumerator WalkOut(Game g, Actor a, int dir, float speed, string anim, float maxTime, System.Func<bool> arrived)
        {
            if (a == null) yield break;
            dir = dir >= 0 ? 1 : -1;
            var v = a.view;
            var comp = a.GetComponent<Companion>();
            if (anim == null) anim = v != null && v.HasState("Walk") ? "Walk" : v != null && v.HasState("Limp") ? "Limp" : "Idle";
            if (comp != null) comp.HoldPose = anim;   // 따라가기가 위치와 그림을 되돌리지 않게
            foreach (var c in a.GetComponentsInChildren<Collider2D>()) c.enabled = false;
            if (v != null) { v.Face(dir); v.Play(anim); }
            float t = 0; bool forced = true, done = false;
            try
            {
                while (a != null && t < maxTime)
                {
                    if (arrived != null ? arrived() : OutsideCamera(a, dir)) { forced = false; break; }
                    var p = a.transform.position; p.x += dir * speed * SceneWalk.Multiplier * Time.deltaTime; a.transform.position = p;
                    t += Time.deltaTime;
                    yield return null;
                }
                done = true;
            }
            finally
            {
                // 2026-11-28 6차 0번: 퇴장 도중 건너뛰면 퇴장의 끝 상태(숨김)를 바로 적용한다
                if (!done && a != null) { if (comp != null) comp.HoldPose = "Idle"; Hide(a); }
            }
            LastWalkOffSeconds = t; LastWalkOffForced = forced; LastWalkOffId = a != null ? a.actorId : null;
            if (a == null) yield break;
            if (v != null) v.Play(v.HasState("Idle") ? "Idle" : anim);   // 걷기 그림을 멈춘다
            if (comp != null) comp.HoldPose = "Idle";
            WalkOffLog.Add((a.actorId, t, forced, v != null ? v.Current : null));
            Hide(a);
            if (forced) Debug.LogWarning("[EW] 퇴장 최대 시간 초과로 강제로 숨김: " + a.actorId);
        }

        /// <summary>인물 그림 전체가 카메라 화면 dir 쪽 바깥으로 나갔는가.</summary>
        public static bool OutsideCamera(Actor a, int dir)
        {
            var rig = CameraRig.Main;
            if (rig == null || a == null) return true;
            float left = rig.Position.x - rig.HalfW, right = rig.Position.x + rig.HalfW;
            var sr = a.view != null ? a.view.sr : null;
            float minX = sr != null ? sr.bounds.min.x : a.transform.position.x - 0.6f, maxX = sr != null ? sr.bounds.max.x : a.transform.position.x + 0.6f;
            return dir > 0 ? minX > right + 0.1f : maxX < left - 0.1f;
        }

        /// <summary>퇴장한 인물을 숨긴다: 숨김 플래그, 이 맵에서 다시 나오지 않게 표시, 그림 오브젝트 비활성화.</summary>
        public static void Hide(Actor a)
        {
            if (a == null) return;
            // 동료(베넬 등)는 맵마다 새로 만들어지므로 숨김 플래그를 남기지 않는다 (다른 맵의 같은 id 인물까지 숨기지 않게)
            if (!string.IsNullOrEmpty(a.actorId) && a.GetComponent<Companion>() == null) StoryEvents.ShowActor(a.actorId, false);
            var sp = a.GetComponent<ActorSpawn>(); if (sp != null) { sp.exited = true; sp.ForceRefresh(); }
            if (a.view != null) { a.view.SetVisible(false); a.view.gameObject.SetActive(false); }
            a.enabled = false;
        }

        /// <summary>루를 연출로 x 까지 이동 (지형 충돌·중력 유지). anim 을 주면 그 동작으로.</summary>
        public static IEnumerator LuMove(Game g, float x, float speed, string anim = "Walk", float timeout = 15f, float jumpVelocity = 0f)
        {
            var p = g.Player;
            if (p == null) yield break;
            p.ScriptControl = true; p.ScriptSpeed = speed; p.AnimOverride = anim;
            p.ScriptJumpVelocity = jumpVelocity;
            float t = 0, stuck = 0, lastX = p.transform.position.x;
            while (p != null && (Mathf.Abs(p.transform.position.x - x) > 0.05f || !p.Grounded) && t < timeout)
            {
                float dx = x - p.transform.position.x;
                p.ScriptMoveX = Mathf.Abs(dx) > 0.05f ? Mathf.Sign(dx) : 0f;
                if (p.Grounded && p.ScriptMoveX != 0f && stuck >= 0f &&
                    p.ScriptObstacleAhead(p.ScriptMoveX, 0.35f))
                {
                    p.ScriptJump = true;
                    stuck = -0.4f;
                }
                p.AnimOverride = p.ScriptJump || !p.Grounded
                    ? (p.Velocity.y >= 0f ? "Jump" : "Fall")
                    : anim;
                t += Time.deltaTime;
                // 2026-11-26 플레이 메모 B2, B3: 낮은 턱(쓰레기 더미, 계단)에 막혀 제자리걸음을 하지 않게, 막히면 뛰어 넘는다
                float px = p.transform.position.x;
                if (Mathf.Abs(px - lastX) < speed * Time.deltaTime * 0.2f) stuck += Time.deltaTime; else stuck = 0;
                lastX = px;
                if (stuck > 0.12f && p.Grounded) { p.ScriptJump = true; stuck = -0.4f; }
                yield return null;
            }
            if (p == null) yield break;
            p.ScriptMoveX = 0; p.ScriptSpeed = 0;
            p.ScriptJump = false; p.ScriptJumpVelocity = 0f;
            // 2026-11-26 플레이 메모 A2: 도착하면 걷기 그림을 내려 서 있는 그림으로 (예전에는 연출이 끝날 때까지 걷기 그림이 돌았다)
            if (p.AnimOverride == anim || p.AnimOverride == "Jump" || p.AnimOverride == "Fall") p.AnimOverride = null;
        }

        /// <summary>
        /// 다친 다리로 절뚝이며 걷기: 성한 발로 디딤(빠름) → 다친 발 끌기(느림, 몸 기울임) → 가끔 짧게 멈춤.
        /// 동작은 임시 그림 'Limp' 6프레임.
        /// </summary>
        public static IEnumerator LuLimp(Game g, float x, float pauseEvery = 3f, float timeout = 40f)
        {
            var p = g.Player;
            if (p == null) yield break;
            p.ScriptControl = true; p.AnimOverride = "Limp";
            float t = 0, cycle = 0, sincePause = 0;
            int lastPhase = -1;
            while (Mathf.Abs(p.transform.position.x - x) > 0.05f && t < timeout)
            {
                float dt = Time.deltaTime;
                t += dt; cycle += dt; sincePause += dt;
                float c = (cycle % 1.1f) / 1.1f;
                int phase = c < 0.32f ? 0 : c < 0.72f ? 1 : 2;
                p.ScriptSpeed = phase == 0 ? 1.45f : phase == 1 ? 0.35f : 0.9f;
                if (phase != lastPhase)
                {
                    if (phase == 0) Sfx.Play("sfx_step", 0.55f, 0.9f);
                    if (phase == 1) Sfx.Play("sfx_step_drag", 0.5f);
                    lastPhase = phase;
                }
                p.ScriptMoveX = Mathf.Sign(x - p.transform.position.x);
                if (sincePause > pauseEvery)
                {
                    // 짧은 멈춤: 숨 고르기
                    sincePause = 0;
                    p.ScriptMoveX = 0; p.AnimOverride = "LimpIdle";
                    yield return Wait(0.7f);
                    p.AnimOverride = "Limp";
                    continue;
                }
                yield return null;
            }
            p.ScriptMoveX = 0; p.ScriptSpeed = 0; p.AnimOverride = "LimpIdle";
        }

        public static void LuAnim(Game g, string anim) { if (g.Player != null) g.Player.AnimOverride = anim; }
        public static void LuFace(Game g, int dir) { if (g.Player != null) g.Player.SetFacing(dir); }

        // ============================================================ 카메라
        public static IEnumerator Pan(Vector2 to, float time, bool ease = true)
        {
            var rig = CameraRig.Main;
            if (rig == null) yield break;
            yield return rig.Pan(to, time, ease);
        }

        public static void CamSnap(Vector2 to)
        {
            var rig = CameraRig.Main;
            if (rig == null) return;
            rig.Scripted = true;
            rig.SnapTo(to);
        }

        public static void Shake(float amp, float time) { var rig = CameraRig.Main; if (rig != null) rig.Shake(amp, time); }

        // ============================================================ 효과
        /// <summary>오브젝트를 일정 시간 동안 이동 (파편 낙하·밀려남 등).</summary>
        public static IEnumerator MoveObj(Transform t, Vector3 to, float time, bool easeOut = true)
        {
            if (t == null) yield break;
            Vector3 from = t.position;
            for (float k = 0; k < time; k += Time.deltaTime)
            {
                if (t == null) yield break;
                float e = k / time;
                if (easeOut) e = 1 - (1 - e) * (1 - e);
                t.position = Vector3.Lerp(from, to, e);
                yield return null;
            }
            if (t != null) t.position = to;
        }

        /// <summary>포물선으로 날아가 떨어짐 (밀려나 쓰러짐).</summary>
        public static IEnumerator Arc(Transform t, Vector3 to, float height, float time)
        {
            if (t == null) yield break;
            Vector3 from = t.position;
            for (float k = 0; k < time; k += Time.deltaTime)
            {
                if (t == null) yield break;
                float e = k / time;
                t.position = Vector3.Lerp(from, to, e) + Vector3.up * (4 * height * e * (1 - e));
                yield return null;
            }
            if (t != null) t.position = to;
        }

        /// <summary>
        /// 2026-11-27 플레이 메모 3차 15: "오른쪽에서 등장" 위치. 맵 끝이 아니라 지금 카메라 화면의 오른쪽 끝에서 margin 만큼 바깥.
        /// 맵이 화면보다 짧아 그 자리가 맵 밖이면 맵 오른쪽 끝 안쪽.
        /// </summary>
        public static float OffscreenRightX(Game g, float margin = 0.8f)
        {
            var rig = CameraRig.Main;
            float x = rig != null ? rig.Position.x + rig.HalfW + margin : (g != null && g.Map != null ? g.Map.bounds.xMax + 2f : 0);
            if (g != null && g.Map != null) x = Mathf.Min(x, g.Map.bounds.xMax + margin);
            return x;
        }

        /// <summary>가산 혼합 빛 (반지름 유닛). 연출 종료 시 지우려면 Temp 로 등록.</summary>
        public static SpriteRenderer Glow(Vector3 pos, float radius, Color c, int order = 41)
        {
            var cfg = GameConfig.Load();
            var set = cfg != null ? cfg.GetSet("FX_Glow") : null;
            if (set == null || set.frames == null || set.frames.Length == 0) return null;
            var go = new GameObject("Glow");
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = set.frames[0];
            sr.color = c;
            sr.sortingOrder = order;
            if (cfg.additive != null) sr.sharedMaterial = cfg.additive;
            float size = set.frames[0].bounds.size.x;
            go.transform.localScale = Vector3.one * (radius * 2f / Mathf.Max(0.01f, size));
            return sr;
        }

        public static IEnumerator FadeSprite(SpriteRenderer sr, float toAlpha, float time)
        {
            if (sr == null) yield break;
            float from = sr.color.a;
            for (float k = 0; k < time; k += Time.deltaTime)
            {
                if (sr == null) yield break;
                var c = sr.color; c.a = Mathf.Lerp(from, toAlpha, k / time); sr.color = c;
                yield return null;
            }
            if (sr != null) { var c = sr.color; c.a = toAlpha; sr.color = c; }
        }

        public static IEnumerator ScaleTo(Transform t, Vector3 to, float time)
        {
            if (t == null) yield break;
            Vector3 from = t.localScale;
            for (float k = 0; k < time; k += Time.deltaTime)
            {
                if (t == null) yield break;
                t.localScale = Vector3.Lerp(from, to, k / time);
                yield return null;
            }
            if (t != null) t.localScale = to;
        }
    }
}
