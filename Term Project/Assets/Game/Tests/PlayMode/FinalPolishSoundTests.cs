using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EW.Tests
{
    /// <summary>
    /// 2026-11-30 사운드 설정 (Docs/설정/사운드 설정.md) 경로 추적. 자동 시험이며 사람이 듣는 확인을 대신하지 않는다:
    /// 신호가 그 장면에서 실제로 실행됐는지(타이밍과 음량이 좋은지는 사람이 들어야 한다)만 본다.
    /// 결과는 Temp/EWBridge/sound_trace.txt.
    /// </summary>
    public class FinalPolishSoundTests
    {
        const string Out = "Temp/EWBridge/sound_trace.txt";

        static void Write(string line)
        {
            Debug.Log("[EW] " + line);
            try { Directory.CreateDirectory("Temp/EWBridge"); File.AppendAllText(Out, line + Environment.NewLine); } catch { }
        }

        /// <summary>
        /// 세 베넬 갈래(초콜릿 동행 / 도망 / 처치)를 연출을 건너뛰지 않고 실험실부터 엔딩까지 진행하며 실행된 신호를 모은다.
        /// 경로 시험은 보스를 쓰러뜨린 것으로 처리하고 걷기 조작을 하지 않으므로 보스 스킬, 발소리, 순찰 신호는 여기서 나오지 않는다 (따로 시험).
        /// 반드시 나와야 하는 이야기 신호 목록이 모든 갈래(또는 그 갈래)에서 실행됐는지 확인한다.
        /// </summary>
        [UnityTest, Timeout(5400000)]
        public IEnumerator FP_Sound_RouteTrace_AllRoutes()
        {
            try { File.Delete(Out); } catch { }
            var ran = new Dictionary<string, HashSet<string>>();
            var errors = new List<string>();
            var helped = new Dictionary<string, bool>();
            foreach (var route in new[] { "ally", "flee", "kill" })
            {
                SoundDirector.TraceRan = new HashSet<string>();
                SoundDirector.TraceTriggers = new HashSet<string>();
                var rt = new RebuildRouteTests();
                rt.SetUp();
                GameInput.Virtual.Skip = false;
                RebuildRouteTests.TimeoutScale = 6f;
                float t0 = Time.realtimeSinceStartup;
                string err = null;
                var stack = new Stack<IEnumerator>(); stack.Push(rt.Route(route));
                while (stack.Count > 0)
                {
                    bool moved;
                    try { moved = stack.Peek().MoveNext(); }
                    catch (Exception ex) { err = ex.Message.Split('\n')[0]; break; }
                    if (!moved) { stack.Pop(); continue; }
                    var cur = stack.Peek().Current;
                    if (cur is IEnumerator ie) stack.Push(ie); else yield return cur;
                }
                ran[route] = SoundDirector.TraceRan;
                // 수용소에서 구하러 간 갈래: 구하기 대사(n_n_help_v / _solo)가 나왔는가 (엔딩 뒤에는 진행 상태가 남지 않아 대사로 판단)
                helped[route] = SoundDirector.TraceTriggers.Contains("say:n_n_help_v") || SoundDirector.TraceTriggers.Contains("say:n_n_help_solo");
                SoundDirector.TraceTriggers = null;
                SoundDirector.TraceRan = null;
                rt.TearDown();
                RebuildRouteTests.TimeoutScale = 1f;
                Write(route + ": " + (err ?? "끝까지") + ", " + (int)(Time.realtimeSinceStartup - t0) + "초, 실행된 신호 " + ran[route].Count + ": " + string.Join(" ", ran[route].OrderBy(x => x)));
                if (err != null) errors.Add(route + ": " + err);
                yield return null;
            }
            var bank = SoundBank.I;
            var all = new HashSet<string>(ran.Values.SelectMany(x => x));
            Write("어느 갈래에서도 실행되지 않은 신호: " + string.Join(" ", bank.cues.Select(c => c.id).Where(id => !all.Contains(id)).OrderBy(x => x)));
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            // 이야기 줄기 신호 (경로 시험이 지나가는 장면)
            string[] every = { "c01_door", "c01_suspicion", "c01_alarm", "m58_alarm_half", "c02_shake", "c02_heels", "c02_snap", "m48_run", "m16_quiet", "lift1", "lift2", "lift3",
                "lift_impact", "gate_hack", "m20_bgm", "m20_light", "pred_q", "pred_run", "m49_after_chase", "m17_punch", "net_stop", "m17_out", "f_joins", "lure_shout", "lure_alarm",
                "m51_alarm_off", "caged", "m52_run", "m28_in", "cctv_off",
                "ravi_ready", "ravi_name", "ravi_reunion", "lockdown", "lockdown_shake2", "exit_error", "shaft_jump", "lac_enter", "lac_bots", "aur_hand", "to_analyzer", "to_analyzer_fade",
                "analyzer_error", "m44_start", "m44_thrown", "aur1_bgm", "aur3_bgm", "aur_end_bgm", "aur_happy", "countdown", "final_boom", "crash" };
            var missing = new List<string>();
            // 같은 장면의 혼자 대사 갈래는 신호 id 가 "_solo" 로 끝난다 (lift1 / lift1_solo)
            foreach (var r in ran) foreach (var id in every) if (!r.Value.Contains(id) && !r.Value.Contains(id + "_solo")) missing.Add(r.Key + ":" + id);
            // 베넬 동행에서만 있는 장면: 베넬 방 문 해킹, 메이린 1차 뒤 경보, CCTV 의 베넬과 메이린
            foreach (var id in new[] { "venelle_door", "venelle_door_hack", "meilin_alarm", "monitor_blood" })
            {
                if (!ran["ally"].Contains(id)) missing.Add("ally:" + id);
                foreach (var r in new[] { "flee", "kill" }) if (ran[r].Contains(id)) missing.Add(r + ":" + id + " (이 갈래에 없는 장면인데 울림)");
            }
            // 수용소: 구하러 간 갈래에서만 경보와 철문 (구하지 않은 갈래에서는 울리면 안 된다)
            foreach (var r in ran) foreach (var id in new[] { "n2_alarm", "n2_open" })
                if (helped[r.Key] != r.Value.Contains(id)) missing.Add(r.Key + ":" + id + (helped[r.Key] ? "" : " (구하지 않았는데 울림)"));
            Write("수용소에서 구한 갈래: " + string.Join(", ", helped.Where(x => x.Value).Select(x => x.Key)));
            // 베넬 동행에서만 나오는 신호
            foreach (var id in new[] { "brother", "pred_bass_in", "meilin_drop", "meilin_drop_land", "venelle_run_in", "venelle_throw", "venelle_throw_hit" })
                if (!ran["ally"].Contains(id)) missing.Add("ally:" + id);
            if (!ran["flee"].Contains("m15_flee")) missing.Add("flee:m15_flee");
            Write("빠진 이야기 신호: " + (missing.Count == 0 ? "없음" : string.Join(" ", missing)));
            Assert.That(missing, Is.Empty, string.Join(" ", missing));
        }

        /// <summary>
        /// 보스전 신호: 실제 보스 AI 가 스킬을 고르면 code:boss:보스.스킬 이 오고, 판정 순간 code:bosshit 이 온다 (Hazard 멈춤 없이 20초 관찰, 루가 쓰러지면 그대로 다시 시작).
        /// 신호가 있는 스킬이 한 번이라도 나오면 그 신호가 실행된다. 전투 음악 신호(시작)도 확인한다.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator FP_Sound_BossSkillCues()
        {
            var report = new List<string>();
            var fails = new List<string>();
            foreach (var preset in new[] { "ch7_meilin", "ch9_lacrimosa", "ch10_analyzer", "ch10_final" })
            {
                var fp = new FinalPolishTests(); fp.SetUp();
                SoundDirector.TraceRan = new HashSet<string>();
                yield return FinalPolishTests.Boot(preset);
                GameInput.AutoAdvance = true; GameInput.Virtual.Skip = true;
                // 등장 연출을 건너뛰고 첫 스킬 신호가 올 때까지 (보스 활성 여부는 스킬 신호로 판단한다)
                SoundDirector.FiredTriggers.Clear();
                for (float t = 0; t < 60f && !SoundDirector.FiredTriggers.Any(x => x.StartsWith("code:boss:")); t += Time.unscaledDeltaTime) yield return null;
                GameInput.Virtual.Skip = false;
                SoundDirector.FiredTriggers.Clear();
                for (float k = 0; k < 20f; k += Time.unscaledDeltaTime) yield return null;   // 루가 쓰러져 다시 시작해도 신호는 계속 모인다
                var skills = SoundDirector.FiredTriggers.Where(x => x.StartsWith("code:boss:") || x.StartsWith("code:bosshit:")).Distinct().ToList();
                var cueRan = SoundDirector.TraceRan.Where(id => SoundBank.I.cues.Any(c => c.id == id && (c.trigger.StartsWith("code:boss") ))).ToList();
                var boss = UnityEngine.Object.FindAnyObjectByType<PatternBoss>();
                report.Add(preset + ": 보스 " + (boss != null ? boss.GetType().Name : "없음") + ", 스킬 신호 " + string.Join(",", skills) + " / 실행된 신호 " + string.Join(",", cueRan));
                if (skills.Count == 0) fails.Add(preset + ": 스킬 신호 없음");
                else if (cueRan.Count == 0) fails.Add(preset + ": 20초 동안 소리 신호가 있는 스킬이 나오지 않음 (" + string.Join(",", skills) + ")");
                SoundDirector.TraceRan = null;
                fp.TearDown();
                yield return null;
            }
            foreach (var r in report) Write("보스 " + r);
            Assert.That(fails, Is.Empty, string.Join("\n", fails));
        }
            /// <summary>
        /// 갈래·걷기 구역 신호: 계단 중간 걷기 구역(p_climb) 따발총, 베넬 방 문(해킹 -> 문 열림).
        /// 경로 시험은 걷기 구역에 들어가지 않으므로 그 구역의 사건을 직접 부른다 (구역에 들어갈 때와 같은 사건).
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator FP_Sound_BranchAndZoneCues()
        {
            var report = new List<string>(); var fails = new List<string>();
            foreach (var (preset, ev, cues) in new[] {
                ("ch7_observation", "p_climb", new[] { "stairs_gun" }),
                ("cut_m_hack", "", new[] { "venelle_door_hack", "venelle_door" }) })
            // (CCTV 핏자국과 '도망치기' 선택은 실제 선택이 필요해 경로 추적 시험 FP_Sound_RouteTrace_AllRoutes 에서 확인한다)
            {
                var fp = new FinalPolishTests(); fp.SetUp();
                SoundDirector.TraceRan = new HashSet<string>();
                if (preset == "cut_d_flee") MenuList.ScriptedChoices.Enqueue(0);   // 도망치기
                yield return FinalPolishTests.Boot(preset);
                GameInput.AutoAdvance = true; GameInput.AutoReadDelay = 0;
                yield return new WaitForSecondsRealtime(0.5f);
                for (float t = 0; t < 40f && (Cutscene.Running || Game.I.InEvent || Game.ChoiceOpen); t += Time.unscaledDeltaTime) yield return null;
                if (!string.IsNullOrEmpty(ev))
                {
                    Game.I.RunEvent(StoryEvents.Run(Game.I, ev));
                    yield return null;
                    for (float t = 0; t < 30f && (Cutscene.Running || Game.I.InEvent); t += Time.unscaledDeltaTime) yield return null;
                }
                var got = cues.Where(c => SoundDirector.TraceRan.Contains(c)).ToList();
                report.Add(preset + (ev != "" ? " + " + ev : "") + ": " + string.Join(",", got) + " / 기대 " + string.Join(",", cues));
                foreach (var c in cues) if (!SoundDirector.TraceRan.Contains(c)) fails.Add(preset + ": " + c);
                SoundDirector.TraceRan = null;
                fp.TearDown();
                yield return null;
            }
            foreach (var r in report) Write("갈래 " + r);
            Assert.That(fails, Is.Empty, string.Join("\n", fails));
        }

        /// <summary>
        /// UI 와 피격 소리 (2026-11-30 추가 지시):
        /// - 선택지에서 D 를 1.2초 누르고 있어도 이동음은 0.15초에 한 번까지, 선택이 바뀔 때만
        /// - 확정음 한 번. 대화창 여는 소리는 빠르게 여러 번 열고 닫아도 0.3초에 한 번까지
        /// - 루 피격: 실제로 다친 경우만, 무적 시간 안의 두 번째 공격은 소리 없음
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator FP_Sound_UiChoiceDialogueAndHurt()
        {
            var fp = new FinalPolishTests(); fp.SetUp();
            yield return FinalPolishTests.Boot("ch3_net");
            GameInput.AutoAdvance = true; GameInput.Virtual.Skip = true;
            for (float t = 0; t < 90f && !(!Cutscene.Running && Game.I.FieldInputAllowed); t += Time.unscaledDeltaTime) yield return null;
            GameInput.Virtual.Skip = false;
            var g = Game.I;
            SoundDirector.FiredTriggers.Clear();
            // ---- 선택지: 실제 A/D 입력 경로
            int m0 = ChoiceBar.MoveSounds, c0 = ChoiceBar.ConfirmSounds;
            bool askDone = false;
            g.StartCoroutine(AskThen(g, "n_j_ask", () => askDone = true));
            for (float t = 0; t < 15f && !Game.ChoiceOpen; t += Time.unscaledDeltaTime) yield return null;   // 앞 대사는 자동으로 넘긴다
            Assert.That(Game.ChoiceOpen, Is.True, "선택지 열림");
            GameInput.AutoAdvance = false;   // 선택지는 실제 A/D 와 확정 입력으로
            yield return new WaitForSecondsRealtime(0.4f);
            GameInput.Virtual.Hold(Act.Right, true);
            yield return new WaitForSecondsRealtime(1.2f);
            GameInput.Virtual.Hold(Act.Right, false);
            int moves = ChoiceBar.MoveSounds - m0;
            int moveCues = SoundDirector.FiredTriggers.Count(x => x == "code:ui_move");
            yield return new WaitForSecondsRealtime(0.2f);
            GameInput.Virtual.Tap(Act.Interact);
            for (float t = 0; t < 5f && !askDone; t += Time.unscaledDeltaTime) yield return null;
            int confirms = ChoiceBar.ConfirmSounds - c0;
            // ---- 대화창: 빠르게 다섯 번 열고 닫기
            int o0 = DialogueBox.OpenSounds;
            for (int i = 0; i < 5; i++) { g.UI.dialogue.Show(true); yield return null; g.UI.dialogue.Show(false); yield return null; }
            int quickOpens = DialogueBox.OpenSounds - o0;
            yield return new WaitForSecondsRealtime(0.35f);
            g.UI.dialogue.Show(true); yield return null; g.UI.dialogue.Show(false);
            int laterOpens = DialogueBox.OpenSounds - o0 - quickOpens;
            // ---- 피격: 실제로 다친 경우만, 연속 피격
            var p = g.Player;
            yield return new WaitForSecondsRealtime(0.5f);
            int h0 = PlayerController.HurtSounds;
            int hp0 = g.State.D.lu.hp;
            bool first = p.Hurt(1, (Vector2)p.transform.position + Vector2.left);
            bool second = p.Hurt(1, (Vector2)p.transform.position + Vector2.left);   // 무적 시간 안
            int hurts = PlayerController.HurtSounds - h0;
            bool hurtCue = SoundDirector.FiredTriggers.Contains("code:lu_hurt");
            Write("UI: 선택지 이동음 " + moves + "회 (신호 " + moveCues + ") / 1.2초 누름, 확정음 " + confirms + ", 대화창 빠른 여닫기 5번 -> 소리 " + quickOpens + ", 0.35초 뒤 다시 -> " + laterOpens
                + " | 피격: 첫 공격 " + first + ", 무적 중 두 번째 " + second + ", 피격음 " + hurts + "회, hp " + hp0 + " -> " + g.State.D.lu.hp);
            Assert.That(moves, Is.GreaterThan(0), "A/D 이동음");
            Assert.That(moves, Is.LessThanOrEqualTo(Mathf.CeilToInt(1.2f / ChoiceBar.MoveSoundGap) + 1), "누르고 있어도 이동음이 과하게 반복되지 않는다");
            Assert.That(moveCues, Is.EqualTo(moves), "이동음은 SoundBank 신호 (ui_move)");
            Assert.That(confirms, Is.EqualTo(1), "확정음 한 번");
            Assert.That(quickOpens, Is.EqualTo(1), "빠르게 여닫아도 대화창 소리 한 번");
            Assert.That(laterOpens, Is.EqualTo(1), "0.3초 뒤에는 다시 난다");
            Assert.That(first, Is.True); Assert.That(second, Is.False, "무적 시간 안의 두 번째 공격은 다치지 않는다");
            Assert.That(hurts, Is.EqualTo(1), "실제로 다친 한 번만 피격음");
            Assert.That(hurtCue, Is.True, "피격음은 SoundBank 신호 (lu_hurt)");
            fp.TearDown();
        }

        static IEnumerator AskThen(Game g, string id, Action done) { yield return g.AskEx(id, null, true); done(); }
            /// <summary>
        /// 회귀: 일시정지 중에도 배경음 채널은 계속 돌고 재개 뒤에도 그대로, 음악/UI 볼륨 설정이 실제 소스 음량에 곱해진다,
        /// 저장 -> 이어하기 뒤에도 설정 값이 그대로이고 기본 환경음이 다시 돈다. (설정 값은 시험 뒤 원래 값으로 되돌린다.)
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator FP_Sound_PauseVolumeAndSaveLoad()
        {
            var fp = new FinalPolishTests(); fp.SetUp();
            float music0 = GameSettings.Music, ui0 = GameSettings.Ui;
            yield return FinalPolishTests.Boot("ch3_net");
            GameInput.AutoAdvance = true; GameInput.Virtual.Skip = true;
            for (float t = 0; t < 90f && !(!Cutscene.Running && Game.I.FieldInputAllowed); t += Time.unscaledDeltaTime) yield return null;
            GameInput.Virtual.Skip = false;
            var g = Game.I; var d = SoundDirector.I;
            // 일시정지
            Assert.That(d.IsPlaying("lab"), Is.True, "기본 환경음");
            GameInput.Virtual.Tap(Act.Cancel);
            for (float t = 0; t < 5f && GameInput.Context != InputCtx.Pause; t += Time.unscaledDeltaTime) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            bool labInPause = d.IsPlaying("lab");
            GameInput.Virtual.Tap(Act.Cancel);
            for (float t = 0; t < 5f && GameInput.Context != InputCtx.Gameplay; t += Time.unscaledDeltaTime) yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
            bool labAfter = d.IsPlaying("lab");
            // 볼륨: 음악 채널과 UI 소리
            d.PlayChannel("bgm", "bgm_junkyard", true, 1f, 1f, 0f, 0f);
            GameSettings.Music = 1f; yield return new WaitForSecondsRealtime(0.2f);
            float vFull = d.ChannelVolume("bgm");
            GameSettings.Music = 0.5f; yield return new WaitForSecondsRealtime(0.2f);
            float vHalf = d.ChannelVolume("bgm");
            GameSettings.Music = 0f; yield return new WaitForSecondsRealtime(0.2f);
            float vZero = d.ChannelVolume("bgm");
            GameSettings.Music = music0;
            GameSettings.Ui = 0.25f;
            float uiSet = GameSettings.Ui;
            // 저장 -> 이어하기
            g.SaveNow("fp_sound", false);
            yield return null;
            string msg;
            bool ok = g.ContinueGame(out msg);
            for (float t = 0; t < 40f && (g.Loading || !g.FieldInputAllowed); t += Time.unscaledDeltaTime) yield return null;
            yield return new WaitForSecondsRealtime(1.5f);
            float uiAfterLoad = GameSettings.Ui;
            bool labAfterLoad = SoundDirector.I != null && SoundDirector.I.IsPlaying("lab");
            bool bgmCleared = SoundDirector.I != null && SoundDirector.I.ChannelSound("bgm") != "bgm_junkyard" || !SoundDirector.I.IsPlaying("bgm");
            GameSettings.Ui = ui0; GameSettings.Music = music0;
            Write("회귀: 일시정지 중 환경음 " + labInPause + ", 재개 뒤 " + labAfter + " | 음악 볼륨 1 -> " + vFull.ToString("0.000") + ", 0.5 -> " + vHalf.ToString("0.000") + ", 0 -> " + vZero.ToString("0.000")
                + " | UI 볼륨 설정 " + uiSet + " -> 이어하기 뒤 " + uiAfterLoad + ", 이어하기 " + ok + ", 환경음 " + labAfterLoad + ", 이전 장면 음악 끊김 " + bgmCleared);
            Assert.That(labInPause && labAfter, Is.True, "일시정지 중과 재개 뒤 환경음");
            Assert.That(vFull, Is.GreaterThan(0.01f));
            Assert.That(vHalf, Is.EqualTo(vFull * 0.5f).Within(0.02f), "음악 볼륨 절반");
            Assert.That(vZero, Is.LessThan(0.001f), "음악 볼륨 0");
            Assert.That(ok, Is.True, "이어하기 " + msg);
            Assert.That(uiAfterLoad, Is.EqualTo(0.25f).Within(1e-4f), "이어하기 뒤 UI 볼륨 설정 유지");
            Assert.That(labAfterLoad, Is.True, "이어하기 뒤 기본 환경음");
            Assert.That(bgmCleared, Is.True, "이어하기는 이전 장면 음악을 끊는다");
            fp.TearDown();
        }
    }
}
