using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EW.Tests
{
    /// <summary>
    /// 2026-11-28 여섯 번째 플레이 메모. 자동 테스트이며 사람 플레이가 아니다.
    /// 측정값은 Temp/EWBridge/r6_report.txt 에 한 줄씩 남긴다.
    /// </summary>
    public class PlaytestRound6Tests
    {
        string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "ew_r6_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.OverrideDirectory = dir;
            GameInput.AutoAdvance = true; GameInput.AutoReadDelay = 0;
            GameInput.Virtual.ReleaseAll(); GameInput.Virtual.Skip = false;
            GameInput.ClearContexts();
            MenuList.ScriptedChoices.Clear();
            TimeCtl.ClearAll();
            Hazard.ForcePause = false;
            Cutscene.WalkOffLog.Clear();
            Cutscene.TestSkipFraction = -1f; Cutscene.RecordFlags = false; Cutscene.Records.Clear(); Cutscene.SkipLog.Clear();
            Game.WatchdogLog.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= OnLog; LogAssert.ignoreFailingMessages = false;
            Cutscene.TestSkipFraction = -1f; Cutscene.RecordFlags = false;
            RebuildRouteTests.TimeoutScale = 1f;
            if (monitor != null) UnityEngine.Object.Destroy(monitor.gameObject);
            if (Game.I != null) UnityEngine.Object.DestroyImmediate(Game.I.gameObject);
            if (PixelScreen.I != null) UnityEngine.Object.DestroyImmediate(PixelScreen.I.gameObject);
            if (AudioManager.I != null) UnityEngine.Object.DestroyImmediate(AudioManager.I.gameObject);
            ReviewMode.OnReturnToTitle();
            GameInput.ResetTestHooks();
            GameInput.ClearContexts();
            Hazard.ForcePause = false;
            Game.SkipMapEnterEvents = false;
            SceneWalk.Reset();
            SaveSystem.OverrideDirectory = null;
            try { Directory.Delete(dir, true); } catch { }
        }

        static Game G => Game.I;
        static IEnumerator Until(Func<bool> c, float t, string what) => Stage3Tests.Until(c, t, what);
        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        internal static void Report(string line)
        {
            Debug.Log("[EW] " + line);
            try { Directory.CreateDirectory("Temp/EWBridge"); File.AppendAllText("Temp/EWBridge/r6_report.txt", DateTime.Now.ToString("HH:mm:ss") + " " + line + Environment.NewLine); } catch { }
        }

        IEnumerator Title()
        {
            SceneManager.LoadScene("Title");
            yield return Until(() => Game.I != null, 10, "Game 생성");
            yield return null;
        }

        // ============================================================ 0 연출 스킵 스윕
        SkipSweepMonitor monitor;

        /// <summary>조작 복귀 감시: 이벤트, 연출, 대화, 선택지, 맵 전환이 모두 없는 '조용한' 상태에서 조작이 막혀 있거나 카메라가 연출 상태로 남거나, 이벤트 없이 대화창만 열려 있으면 기록한다.</summary>
        public class SkipSweepMonitor : MonoBehaviour
        {
            public readonly List<string> Problems = new List<string>();
            public string Tag = "";
            public int QuietChecks;
            float stuckT, camT, dlgT; bool stuckRep, camRep, dlgRep; string lastCut = "-";
            void Update()
            {
                var g = Game.I;
                if (g == null || g.State == null || g.Map == null) return;
                if (Cutscene.Running) lastCut = Cutscene.CurrentId;
                var ctx = GameInput.Context;
                var p = g.Player;
                bool quiet = !g.Loading && !g.InEvent && !Cutscene.Running && !g.UI.dialogue.Open && !Game.ChoiceOpen && StageBeat.Active == 0
                    && ctx != InputCtx.Menu && ctx != InputCtx.Pause && !g.IsBlockedBy("down") && !g.IsBlockedBy("fall") && SceneManager.GetActiveScene().name != "Title";
                bool ctrl = g.FieldInputAllowed && (ctx == InputCtx.Gameplay || ctx == InputCtx.Targeting) && p != null && !p.ScriptControl && !p.Frozen;
                float dt = Time.unscaledDeltaTime;
                if (quiet && !ctrl) { stuckT += dt; if (stuckT > 0.9f && !stuckRep) { stuckRep = true; Problems.Add(Tag + " 조작 막힘 map=" + g.CurrentMapId + " 직전 연출=" + lastCut + " ctx=" + ctx + " allowed=" + g.FieldInputAllowed + (p != null ? " script=" + p.ScriptControl + " frozen=" + p.Frozen : " noplayer")); } }
                else { stuckT = 0; stuckRep = false; }
                var rig = CameraRig.Main;
                if (quiet && rig != null && (rig.Scripted || rig.FocusOverride.HasValue || rig.ZoomLevel != 1)) { camT += dt; if (camT > 0.6f && !camRep) { camRep = true; Problems.Add(Tag + " 카메라 연출 상태 map=" + g.CurrentMapId + " 직전 연출=" + lastCut + " scripted=" + rig.Scripted + " focus=" + rig.FocusOverride + " zoom=" + rig.ZoomLevel); } }
                else { camT = 0; camRep = false; }
                if (g.UI.dialogue.Open && !g.InEvent && !Cutscene.Running && !Game.ChoiceOpen && StageBeat.Active == 0) { dlgT += dt; if (dlgT > 1.5f && !dlgRep) { dlgRep = true; Problems.Add(Tag + " 대화창이 남음 map=" + g.CurrentMapId + " 직전 연출=" + lastCut); } }
                else { dlgT = 0; dlgRep = false; }
                if (quiet && ctrl) QuietChecks++;
            }
        }

        void EnsureMonitor(string tag)
        {
            if (monitor == null) { var go = new GameObject("SkipSweepMonitor"); UnityEngine.Object.DontDestroyOnLoad(go); monitor = go.AddComponent<SkipSweepMonitor>(); }
            monitor.Tag = tag;
        }

        static readonly float[] Fractions = { 0f, 0.25f, 0.5f, 0.75f };

        /// <summary>스윕 동안 예외, 오류 로그를 테스트를 멈추지 않고 문제 목록으로 모은다 (한 번에 전체 목록을 얻으려고).</summary>
        readonly List<string> logErrors = new List<string>();
        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error)
                logErrors.Add((monitor != null ? monitor.Tag : "") + " " + type + ": " + msg.Split('\n')[0] + " @ " + (stack ?? "").Split('\n').FirstOrDefault(l => l.Contains("EW.")));
        }
        void CaptureLogs(bool on)
        {
            LogAssert.ignoreFailingMessages = on;
            if (on) { logErrors.Clear(); Application.logMessageReceived += OnLog; } else Application.logMessageReceived -= OnLog;
        }
        const string NaturalFile = "Temp/EWBridge/r6_natural.txt";

        static void SaveNatural()
        {
            try { File.WriteAllLines(NaturalFile, Cutscene.TestNatural.Select(kv => kv.Key + "\t" + kv.Value.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture))); } catch { }
        }
        static void LoadNatural()
        {
            if (!File.Exists(NaturalFile)) return;
            foreach (var l in File.ReadAllLines(NaturalFile))
            {
                var s = l.Split('\t'); if (s.Length != 2) continue;
                if (float.TryParse(s[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && !Cutscene.TestNatural.ContainsKey(s[0])) Cutscene.TestNatural[s[0]] = v;
            }
        }

        /// <summary>검수(Esc) 도구와 같은 경로(ReviewMode.GoEvent)로 사건 프리셋을 시작한다.</summary>
        IEnumerator BootReview(WorldLayout.Event e)
        {
            if (Game.I != null) UnityEngine.Object.DestroyImmediate(Game.I.gameObject);
            ReviewMode.OnReturnToTitle();
            GameInput.ClearContexts(); GameInput.Virtual.ReleaseAll();
            MenuList.ScriptedChoices.Clear();
            yield return Title();
            G.State = new GameState(SaveData.NewGame(), G.Db);
            var opts = ReviewMode.VenelleOptions(e);
            ReviewMode.GoEvent(G, e, opts.Count > 0 ? opts[0] : "keep");
            yield return Until(() => G.CurrentMapId == e.map && !G.Loading, 40, "프리셋 " + e.id);
        }

        /// <summary>프리셋에서 시작해 '조용한' 상태(조작 가능)가 1.5초 이어지거나, 선택지가 열리거나, 시간이 다 될 때까지 진행한다. 결과: 끝난 이유.</summary>
        IEnumerator RunWindow(float maxSeconds, string[] result)
        {
            float t = 0, quiet = 0;
            result[0] = "시간";
            while (t < maxSeconds)
            {
                var g = G;
                if (g == null) { result[0] = "게임 없음"; yield break; }
                if (Game.ChoiceOpen) { result[0] = "선택지"; yield break; }
                if (SceneManager.GetActiveScene().name == "Title" && g.State == null) { result[0] = "타이틀"; yield break; }
                bool q = !g.Loading && !g.InEvent && !Cutscene.Running && !g.UI.dialogue.Open;
                quiet = q ? quiet + Time.unscaledDeltaTime : 0;
                if (quiet > 1.5f) { result[0] = "조작 가능"; yield break; }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        static HashSet<string> Flags() => G != null && G.State != null ? new HashSet<string>(G.State.D.flags) : new HashSet<string>();

        /// <summary>
        /// 0: 모든 사건 프리셋(검수 도구 경로)에서 시작하는 연출을 자연 종료, 0%, 25%, 50%, 75% 시점 건너뛰기로 재생하고
        /// 조작 복귀, 대화창 닫힘, 카메라 정상, 끝난 상태(맵, 플래그)가 자연 종료와 같음, 안전장치가 개입하지 않음을 검사한다.
        /// </summary>
        [UnityTest, Timeout(7200000)]
        public IEnumerator R6_0_SkipSweep_AllPresets_ReviewTool()
        {
            CaptureLogs(true);
            Cutscene.RecordFlags = true;
            EnsureMonitor("");
            var failures = new List<string>();
            var lines = new List<string>();
            int cutCount = 0;
            var seenIds = new HashSet<string>();
            foreach (var e in WorldLayout.I.Events)
            {
                if (e.id == "ch10_credits") continue;   // 크레딧 화면은 연출이 아니다 (7번 테스트에서 따로)
                // ---- 자연 종료
                Cutscene.TestSkipFraction = -1f; Cutscene.Records.Clear(); Game.WatchdogLog.Clear();
                monitor.Tag = e.id + " 자연"; monitor.Problems.Clear();
                yield return BootReview(e);
                var res = new string[1];
                yield return RunWindow(90f, res);
                var natRecs = Cutscene.Records.ToList();
                var natFlags = Flags(); string natMap = G != null ? G.CurrentMapId : "-"; string natEnd = res[0];
                foreach (var r in natRecs) { if (!r.skipped && !Cutscene.TestNatural.ContainsKey(r.id)) Cutscene.TestNatural[r.id] = r.seconds; seenIds.Add(r.id); }
                try { File.AppendAllLines("Temp/EWBridge/r6_cut_records.txt", natRecs.Select(r => "preset\t" + e.id + "\t" + r.id + "\t" + r.mapAtStart + "\t" + r.eventId + "\t" + r.seconds.ToString("0.0"))); } catch { }
                failures.AddRange(monitor.Problems); failures.AddRange(Game.WatchdogLog.Select(w => e.id + " 자연 안전장치 개입 " + w));
                if (natRecs.Count == 0) { lines.Add(e.id + ": 시작 연출 없음 (끝=" + natEnd + ", 맵 " + natMap + ")"); continue; }
                cutCount += natRecs.Count;
                var sb = new System.Text.StringBuilder();
                sb.Append(e.id + ": 연출 " + string.Join(",", natRecs.Select(r => r.id + "(" + r.seconds.ToString("0.0") + "s)")) + " 자연 끝=" + natEnd + " 맵 " + natMap);
                foreach (var f in Fractions)
                {
                    Cutscene.TestSkipFraction = f; Cutscene.Records.Clear(); Game.WatchdogLog.Clear();
                    monitor.Tag = e.id + " " + (int)(f * 100) + "%"; monitor.Problems.Clear();
                    yield return BootReview(e);
                    yield return RunWindow(90f, res);
                    var recs = Cutscene.Records.ToList();
                    var flags = Flags(); string map = G != null ? G.CurrentMapId : "-";
                    failures.AddRange(monitor.Problems); failures.AddRange(Game.WatchdogLog.Select(w => monitor.Tag + " 안전장치 개입 " + w));
                    var missing = natFlags.Where(x => !flags.Contains(x)).ToList();
                    if (res[0] != natEnd && !(natEnd == "시간" || res[0] == "시간")) failures.Add(monitor.Tag + " 끝난 상태가 다름: 자연 " + natEnd + " / 건너뜀 " + res[0]);
                    if (res[0] == "시간" && natEnd != "시간") failures.Add(monitor.Tag + " 시간 안에 조작 가능 상태로 돌아오지 않음 (자연은 " + natEnd + ")");
                    if (map != natMap) failures.Add(monitor.Tag + " 끝난 맵이 다름: 자연 " + natMap + " / 건너뜀 " + map);
                    if (missing.Count > 0) failures.Add(monitor.Tag + " 자연 종료에 있던 플래그가 없음: " + string.Join(",", missing));
                    sb.Append(" | " + (int)(f * 100) + "%: 건너뜀 " + recs.Count(r => r.skipped) + "/" + recs.Count + " 끝=" + res[0] + " 맵 " + map + (missing.Count > 0 ? " 플래그 누락 " + missing.Count : ""));
                    if (res[0] == "선택지") { MenuList.ScriptedChoices.Enqueue(0); yield return Frames(5); }
                }
                lines.Add(sb.ToString());
            }
            SaveNatural();
            CaptureLogs(false);
            failures.AddRange(logErrors.Distinct());
            Report("0 스킵 스윕 (검수 도구 프리셋 " + WorldLayout.I.Events.Count + "개, 연출 " + cutCount + "건, 고유 연출 " + seenIds.Count + "개, 문제 " + failures.Count + "건)");
            foreach (var l in lines) Report("0   " + l);
            foreach (var f in failures) Report("0   문제: " + f);
            Assert.That(failures, Is.Empty, string.Join("\n", failures.Take(30)));
        }

        /// <summary>
        /// 0: 세 루트(초콜릿, 도망, 처치)를 처음부터 엔딩까지 진행하며 모든 연출을 자연 종료, 0%, 25%, 50%, 75% 시점에 건너뛴다 (중간에 시작되는 연출 포함).
        /// 루트가 끝까지(타이틀) 가면 다음 맵 진행이 막히지 않은 것. 연출마다 켠 플래그를 자연 종료와 비교한다.
        /// </summary>
        [UnityTest, Timeout(10800000)]
        public IEnumerator R6_0_SkipSweep_Routes()
        {
            CaptureLogs(true);
            LoadNatural();
            Cutscene.RecordFlags = true;
            EnsureMonitor("");
            var failures = new List<string>();
            var natural = new Dictionary<string, Dictionary<string, HashSet<string>>>();
            foreach (var route in new[] { "ally", "flee", "kill" })
            {
                foreach (var f in new[] { -1f }.Concat(Fractions))
                {
                    string tag = route + " " + (f < 0 ? "자연" : (int)(f * 100) + "%");
                    Cutscene.TestSkipFraction = f; Cutscene.Records.Clear(); Game.WatchdogLog.Clear();
                    monitor.Tag = tag; monitor.Problems.Clear();
                    var rt = new RebuildRouteTests();
                    rt.SetUp();
                    GameInput.Virtual.Skip = false;
                    RebuildRouteTests.TimeoutScale = f < 0 ? 6f : 3f;
                    float t0 = Time.realtimeSinceStartup;
                    string err = null;
                    var run = rt.Route(route);
                    var stack = new Stack<IEnumerator>(); stack.Push(run);
                    while (stack.Count > 0)
                    {
                        bool moved;
                        try { moved = stack.Peek().MoveNext(); }
                        catch (Exception ex) { err = ex.Message.Split('\n')[0]; break; }
                        if (!moved) { stack.Pop(); continue; }
                        var cur = stack.Peek().Current;
                        if (cur is IEnumerator ie) stack.Push(ie); else yield return cur;
                    }
                    var recs = Cutscene.Records.ToList();
                    failures.AddRange(monitor.Problems); failures.AddRange(Game.WatchdogLog.Select(w => tag + " 안전장치 개입 " + w));
                    if (err != null) failures.Add(tag + " 루트가 끝까지 가지 못함: " + err);
                    var byId = new Dictionary<string, HashSet<string>>();
                    foreach (var r in recs) { if (!byId.TryGetValue(r.id, out var hs)) byId[r.id] = hs = new HashSet<string>(); hs.UnionWith(r.added); }
                    if (f < 0)
                    {
                        try { File.AppendAllLines("Temp/EWBridge/r6_cut_records.txt", recs.Select(r => "route\t" + route + "\t" + r.id + "\t" + r.mapAtStart + "\t" + r.eventId + "\t" + r.seconds.ToString("0.0"))); } catch { }
                        try { File.AppendAllLines("Temp/EWBridge/r6_cut_snap.txt", recs.Select(r => route + "|" + r.id + "|" + r.mapAtStart + "|" + r.eventId + "|" + r.venelleAtStart + "|" + r.ravielAtStart + "|" + r.posAtStart.x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "," + r.posAtStart.y.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "|" + string.Join(",", r.flagsAtStart))); } catch { }
                        natural[route] = byId;
                        foreach (var r in recs) if (!r.skipped) Cutscene.TestNatural[r.id] = r.seconds;
                        SaveNatural();
                    }
                    else if (natural.TryGetValue(route, out var nat))
                    {
                        foreach (var kv in nat)
                        {
                            if (!byId.TryGetValue(kv.Key, out var got)) { failures.Add(tag + " 자연 종료에서 나온 연출이 없음: " + kv.Key); continue; }
                            var miss = kv.Value.Where(x => !got.Contains(x)).ToList();
                            if (miss.Count > 0) failures.Add(tag + " " + kv.Key + " 건너뛰면 플래그 누락: " + string.Join(",", miss));
                        }
                    }
                    Report("0 루트 " + tag + ": " + (err == null ? "끝까지 (타이틀)" : "실패") + " " + (Time.realtimeSinceStartup - t0).ToString("0") + "초, 연출 " + recs.Count + "건 (건너뜀 " + recs.Count(r => r.skipped) + "), 고유 " + byId.Count + ", 조용한 확인 프레임 " + monitor.QuietChecks);
                    rt.TearDown();
                    if (monitor != null) monitor.QuietChecks = 0;
                    yield return Frames(3);
                }
            }
            CaptureLogs(false);
            failures.AddRange(logErrors.Distinct());
            foreach (var f in failures) Report("0   문제: " + f);
            Assert.That(failures, Is.Empty, string.Join("\n", failures.Take(30)));
        }

        /// <summary>0: 처치 루트를 75% 시점 건너뛰기로 엔딩까지 진행한 뒤 (같은 프로세스) 새로 시작한 프리셋에서 베넬 동행이 정상인지 (정적 상태 누수 검사).</summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator R6_0z_AfterKillRoute_NextGameState()
        {
            LoadNatural();
            Cutscene.TestSkipFraction = 0.75f;
            var rt = new RebuildRouteTests(); rt.SetUp(); GameInput.Virtual.Skip = false; RebuildRouteTests.TimeoutScale = 3f;
            var stack = new Stack<IEnumerator>(); stack.Push(rt.Route("kill")); string err = null;
            while (stack.Count > 0)
            {
                bool moved; try { moved = stack.Peek().MoveNext(); } catch (Exception ex) { err = ex.Message.Split('\n')[0]; break; }
                if (!moved) { stack.Pop(); continue; }
                var cur = stack.Peek().Current; if (cur is IEnumerator ie) stack.Push(ie); else yield return cur;
            }
            rt.TearDown(); Cutscene.TestSkipFraction = -1f; RebuildRouteTests.TimeoutScale = 1f;
            yield return Frames(3);
            yield return Boot("ch3_meet_008");
            yield return Frames(30);
            var st = G.State.D;
            string diag = "venelleState=" + st.venelleState + " venelle.state=" + st.venelle.state + " carried=" + G.State.Has("venelle_carried") + " companion=" + (G.Companion != null) + " InvertX=" + PlayerController.InvertX + " ctx=" + GameInput.Context + " map=" + G.CurrentMapId + " route err=" + err;
            Report("0 처치 루트 75% 뒤 새 프리셋: " + diag);
            Assert.That(G.Companion, Is.Not.Null, diag);
        }

        /// <summary>0: 건너뛰기 키 연타와 맵 전환 중 누름. 연출 도중 매 프레임 건너뛰기를 누르고, 맵 전환 중에도 누르며, 끝난 뒤 조작 가능한지.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator R6_0_SkipMash_AndDuringMapChange()
        {
            EnsureMonitor("연타");
            var e = WorldLayout.I.Events.First(x => x.id == "ch4_tent");
            yield return BootReview(e);
            int presses = 0;
            for (float t = 0; t < 25f; t += Time.unscaledDeltaTime)
            {
                GameInput.Virtual.Skip = (Time.frameCount % 2) == 0; if (GameInput.Virtual.Skip) presses++;
                if (Game.ChoiceOpen) MenuList.ScriptedChoices.Enqueue(0);
                yield return null;
            }
            GameInput.Virtual.Skip = false;
            var res = new string[1];
            yield return RunWindow(40f, res);
            Report("0 연타: 건너뛰기 " + presses + "회 누름, 맵 " + G.CurrentMapId + ", 끝 " + res[0] + ", 문제 " + monitor.Problems.Count + ", 안전장치 " + Game.WatchdogLog.Count);
            Assert.That(monitor.Problems, Is.Empty, string.Join("\n", monitor.Problems));
            Assert.That(Game.WatchdogLog, Is.Empty, string.Join("\n", Game.WatchdogLog));
            Assert.That(res[0], Is.EqualTo("조작 가능").Or.EqualTo("선택지"));
        }

        /// <summary>0: 안전장치. 연출이 끝난 뒤 연출 입력 상태가 남으면 1초 뒤 경고하고 풀어 준다.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator R6_0_Watchdog_ReleasesLeftoverLock()
        {
            var e = WorldLayout.I.Events.First(x => x.id == "ch3_dark");
            yield return BootReview(e);
            var res = new string[1];
            yield return RunWindow(60f, res);
            Assert.That(res[0], Is.EqualTo("조작 가능"));
            Game.WatchdogLog.Clear();
            GameInput.Push(InputCtx.Cutscene);   // 일부러 남긴 잠금
            float t = 0;
            while (Game.WatchdogLog.Count == 0 && t < 5f) { t += Time.unscaledDeltaTime; yield return null; }
            Report("0 안전장치: 남긴 연출 입력 상태를 " + t.ToString("0.00") + "초 뒤 풀었다 (" + string.Join(";", Game.WatchdogLog) + ")");
            Assert.That(Game.WatchdogLog.Count, Is.EqualTo(1));
            Assert.That(t, Is.InRange(0.9f, 1.6f));
            Assert.That(GameInput.Context, Is.EqualTo(InputCtx.Gameplay));
            Assert.That(G.FieldInputAllowed, Is.True);
        }
    
        // ============================================================ 공용
        IEnumerator Boot(string presetId, Action<GameState> extra = null)
        {
            if (Game.I != null) UnityEngine.Object.DestroyImmediate(Game.I.gameObject);
            ReviewMode.OnReturnToTitle();
            GameInput.ClearContexts(); GameInput.Virtual.ReleaseAll(); GameInput.Virtual.Skip = false;
            yield return Title();
            var e = WorldLayout.I.Events.First(x => x.id == presetId);
            var opts = ReviewMode.VenelleOptions(e);
            var d = ReviewMode.BuildPreset(SaveData.NewGame(), e, opts.Count > 0 ? opts[0] : "keep", out _);
            G.State = new GameState(d, G.Db);
            extra?.Invoke(G.State);
            G.GoToMap(e.map, string.IsNullOrEmpty(e.spawn) ? "start" : e.spawn);
            if (!string.IsNullOrEmpty(e.run)) G.StartCoroutine(ReviewMode.RunAfter(G, e.map, e.run));
            yield return Until(() => G.CurrentMapId == e.map && !G.Loading, 40, "프리셋 " + presetId);
        }

        const string ShotDir = "Temp/EWShots/Shots6";   // 7차: 문서 폴더에 다시 만들지 않는다 (사용자가 Shots6 을 지웠다)
        static IEnumerator Shot(string name)
        {
            Directory.CreateDirectory(ShotDir);
            ScreenCapture.CaptureScreenshot(Path.Combine(ShotDir, name + ".png"));
            yield return null; yield return null;
        }

        static bool OnScreen(Bounds b, CameraRig rig) => rig != null && b.max.x > rig.Position.x - rig.HalfW && b.min.x < rig.Position.x + rig.HalfW && b.max.y > rig.Position.y - rig.HalfH && b.min.y < rig.Position.y + rig.HalfH;

        // ============================================================ 1 재회 장면 (M49)
        /// <summary>1: 실루엣이 나오고 첫 대화가 시작될 때 루와 베넬이 오른쪽을 보고, 카메라 중심이 두 사람 중간에 오며(경계 안), 실루엣이 계속 보이고, 끝나면 원래 구도로.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R6_1_Reunion_FacingAndCamera()
        {
            StoryEvents.LastMeet = default;   // 7차 8번: 앞 테스트(루트 스윕의 처치 루트)에서 남은 측정을 지운다
            yield return Boot("ch3_meet_008");
            Assert.That(G.CurrentMapId, Is.EqualTo("M49"), "재회 장면 맵");
            yield return Until(() => StoryEvents.LastMeet.measured && Cutscene.CurrentId == "g_meet_done", 60, "첫 대화창");
            var m = StoryEvents.LastMeet;
            yield return Shot("r6_1_reunion_dialogue_start");
            yield return Until(() => !Cutscene.Running, 120, "재회 장면 끝");
            m = StoryEvents.LastMeet;
            var rig = CameraRig.Main;
            Report("1 재회 (M49): 루 방향 " + m.luFace + ", 베넬 방향 " + m.venFace + ", 카메라 x " + m.camX.ToString("0.00") + ", 두 사람 중간 x " + m.midX.ToString("0.00") + ", 차이 " + Mathf.Abs(m.camX - m.midX).ToString("0.00") + " (경계 때문에 덜 당긴 양 " + m.clampLoss.ToString("0.00") + "), 대화 프레임 " + m.dialogueFrames + ", 실루엣이 화면 밖인 프레임 " + m.silhouetteOffFrames);
            string diag = " [진단: venelleState=" + G.State.D.venelleState + " venelle.state=" + G.State.D.venelle.state + " companion=" + (G.Companion != null) + "]";
            Assert.That(m.luFace, Is.EqualTo(1), "루가 오른쪽" + diag); Assert.That(m.venFace, Is.EqualTo(1), "베넬이 오른쪽" + diag);
            Assert.That(Mathf.Abs(m.camX - m.midX), Is.LessThanOrEqualTo(Mathf.Abs(m.clampLoss) + 0.15f), "카메라 중심 = 두 사람 중간 (경계로 잘린 만큼 빼고)");
            Assert.That(m.silhouetteOffFrames, Is.EqualTo(0), "실루엣이 대화 내내 화면 안");
            Assert.That(rig.SceneFocusX.HasValue, Is.False, "끝나면 장면 구도 해제");
            yield return Frames(30);
            yield return Shot("r6_1_reunion_after");
            // 건너뛰기
            StoryEvents.LastMeet = default;
            yield return Boot("ch3_meet_008");
            yield return Until(() => StoryEvents.LastMeet.measured && Cutscene.CurrentId == "g_meet_done", 60, "첫 대화창 (건너뛰기)");
            GameInput.Virtual.Skip = true; yield return null; yield return null; GameInput.Virtual.Skip = false;
            yield return Until(() => !Cutscene.Running && !G.InEvent, 60, "건너뛴 뒤");
            rig = CameraRig.Main;
            Report("1 재회 건너뛰기: 장면 구도 " + rig.SceneFocusX + ", 연출 카메라 " + rig.Scripted + ", 초점 " + rig.FocusOverride);
            Assert.That(rig.SceneFocusX.HasValue || rig.Scripted || rig.FocusOverride.HasValue, Is.False, "건너뛰어도 원래 구도");
        }

        /// <summary>
        /// 7차 8번: 6차 R6_1 이 세 루트 스윕 직후에만 베넬 없이 실패하던 원인. 재회 측정(StoryEvents.LastMeet, 정적)이 앞 플레이(마지막 루트 = 처치 루트, 베넬 없음)에서 남아,
        /// 새 재회 장면이 시작하기도 전에 "측정됨" 으로 기다림이 끝났다. 처치 루트처럼 베넬 방향 0 인 측정을 남겨 둔 뒤 재회 프리셋을 돌려, 새 측정(루, 베넬 모두 오른쪽)을 읽는지 본다.
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R6_1z_Reunion_StaleMeasurementCleared()
        {
            StoryEvents.LastMeet = new StoryEvents.MeetShot { measured = true, luFace = 1, venFace = 0 };
            yield return Boot("ch3_meet_008");
            bool clearedAtBoot = !StoryEvents.LastMeet.measured || Cutscene.CurrentId == "g_meet_done";
            yield return Until(() => StoryEvents.LastMeet.measured && Cutscene.CurrentId == "g_meet_done", 60, "첫 대화창");
            var m = StoryEvents.LastMeet;
            Report("8 재회 측정 누수: 남긴 측정(베넬 0) -> 부팅 뒤 지워짐 " + clearedAtBoot + ", 새 측정 루 " + m.luFace + " 베넬 " + m.venFace);
            Assert.That(clearedAtBoot, Is.True, "Game.Awake 가 앞 측정을 지운다");
            Assert.That(m.venFace, Is.EqualTo(1), "새 측정");
            yield return Until(() => !Cutscene.Running, 120, "재회 장면 끝");
        }

        // ============================================================ 2 텐트 퇴장 걷기
        /// <summary>2: "가자" 대사 뒤부터 다음 맵(M17)으로 넘어갈 때까지 걸린 시간. 걷기 배율(sceneWalkSpeedMultiplier)을 1 로 둔 경우와 설정값으로 둔 경우를 같은 코드로 잰다.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator R6_2_TentExit_WalkFaster()
        {
            float[] secs = new float[2]; float[] luAnim = new float[2];
            float cfgMul = ActionTuning.I.ui.sceneWalkSpeedMultiplier;
            for (int run = 0; run < 2; run++)
            {
                ActionTuning.I.ui.sceneWalkSpeedMultiplier = run == 0 ? 1f : cfgMul;
                yield return Boot("ch4_tent");
                StoryEvents.TentGoAt = -1f;
                yield return Until(() => StoryEvents.TentGoAt > 0, 120, "가자 대사");
                float t0 = Time.time; float maxAnim = 0;
                while (!(G.CurrentMapId == "M17" && !G.Loading))
                {
                    if (G.Player != null && G.Player.View != null && G.Player.View.animator != null) maxAnim = Mathf.Max(maxAnim, G.Player.View.animator.speed);
                    if (Time.time - t0 > 30) Assert.Fail("M17 로 넘어가지 않음");
                    yield return null;
                }
                secs[run] = Time.time - t0; luAnim[run] = maxAnim;
                if (run == 1) yield return Shot("r6_2_tent_exit_m17");
            }
            ActionTuning.I.ui.sceneWalkSpeedMultiplier = cfgMul;
            float cut = 1f - secs[1] / secs[0];
            Report("2 텐트 퇴장: '가자' 뒤 M17 까지 배율 1.00 = " + secs[0].ToString("0.00") + "초, 배율 " + cfgMul.ToString("0.00") + " = " + secs[1].ToString("0.00") + "초, 단축 " + (cut * 100).ToString("0") + "%, 루 걷기 그림 재생 속도 " + luAnim[0].ToString("0.00") + " -> " + luAnim[1].ToString("0.00") + ", 시간 배율 " + Time.timeScale);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(cut, Is.GreaterThanOrEqualTo(0.2f), "20% 이상 단축");
            Assert.That(luAnim[1], Is.EqualTo(cfgMul).Within(0.05f), "걷기 그림도 같은 비율로 빨라진다");
        }

        // ============================================================ 3 분쇄기 전기 공급과 3회 발사
        /// <summary>3: 전기 공급과 발사 동안 루의 손 앵커가 문 접점에 닿아 있고 (허용 오차 안), 카메라 x 가 포식자를 따라 왼쪽에서 오른쪽으로 오며, 끝나면 원래 구도.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator R6_3_Grinder_HandContact_ChargeCamera()
        {
            StoryEvents.StrainLog.Clear();
            yield return Boot("ch5_grinder_op");
            yield return Until(() => DoorTouch.Active, 90, "전기 공급 시작 (손 접촉)");
            yield return Shot("r6_3_power_contact");
            yield return Until(() => StoryEvents.ChargeCam.Count > 0, 90, "포식자 돌진");
            int nShot = 0; float next = Time.time;
            while (!G.State.Has("k_grind_done") || Cutscene.Running && Cutscene.CurrentId == "k_grinder")
            {
                if (StoryEvents.ChargeCam.Count > 0 && Time.time >= next && nShot < 8 && DoorTouch.Active) { yield return Shot("r6_3_charge_" + nShot); nShot++; next = Time.time + 0.6f; }
                if (G.State.Has("k_grind_done")) break;
                yield return null;
            }
            var cam = StoryEvents.ChargeCam;
            float camFirst = cam.First().y, camLast = cam.Last().y, monFirst = cam.First().z, monLast = cam.Last().z;
            int back = 0; for (int i = 10; i < cam.Count; i++) if (cam[i].y < cam[i - 10].y - 0.3f) back++;
            Report("3 손 접촉: 접촉 프레임 " + DoorTouch.Frames + ", 손 앵커와 접점 최대 거리 " + DoorTouch.MaxGap.ToString("0.000") + " (허용 " + DoorTouch.Tolerance + ")");
            Report("3 카메라: x " + camFirst.ToString("0.0") + " -> " + camLast.ToString("0.0") + ", 포식자 x " + monFirst.ToString("0.0") + " -> " + monLast.ToString("0.0") + ", 기록 " + cam.Count + "프레임, 0.3 넘게 되돌아간 구간 " + back + ", 스크린샷 " + nShot + "장");
            Report("3 루 무리 (회차, 몸 스파크 수, 떨림 세기): " + string.Join(" ", StoryEvents.StrainLog.Select(v => v.x + "/" + v.y + "/" + v.z.ToString("0.000"))));
            Assert.That(DoorTouch.Frames, Is.GreaterThan(30));
            Assert.That(DoorTouch.MaxGap, Is.LessThanOrEqualTo(DoorTouch.Tolerance));
            Assert.That(camLast - camFirst, Is.GreaterThan(3f), "카메라가 왼쪽에서 오른쪽으로");
            Assert.That(monFirst, Is.LessThan(camFirst + CameraRig.Main.HalfW), "시작할 때 포식자가 화면 안");
            var sl = StoryEvents.StrainLog;
            if (sl.Count >= 3) Assert.That(sl[2].z, Is.GreaterThan(sl[0].z), "3회차가 1회차보다 세다");
            yield return Until(() => !G.InEvent && !Cutscene.Running, 120, "작전 끝");
            var rig = CameraRig.Main;
            Assert.That(rig.SceneFocusX.HasValue, Is.False, "원래 구도로 복귀");
            Assert.That(DoorTouch.Active, Is.False, "손을 뗐다");
        }

        // ============================================================ 4 라크리모사 등장 전 숨김
        /// <summary>4: 맵을 불러온 첫 프레임부터 등장 연출(lacenter) 직전까지 라크리모사와 경비봇이 화면에 보이지 않는다.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R6_4_Lacrimosa_HiddenUntilEntrance()
        {
            StoryEvents.LacEnterAt = -1f;
            yield return Title();
            var e = WorldLayout.I.Events.First(x => x.id == "ch9_lacrimosa");
            var opts = ReviewMode.VenelleOptions(e);
            G.State = new GameState(ReviewMode.BuildPreset(SaveData.NewGame(), e, opts.Count > 0 ? opts[0] : "keep", out _), G.Db);
            G.GoToMap(e.map, "start");
            int frames = 0, visible = 0, botVisible = 0; bool shotDone = false; string firstSeen = null;
            while (StoryEvents.LacEnterAt < 0)
            {
                if (G.CurrentMapId == "M37" && !G.Loading || G.CurrentMapId == "M37")
                {
                    var lac = UnityEngine.Object.FindObjectsByType<ActorSpawn>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(a => a.actorId == "lacrimosa");
                    if (lac != null)
                    {
                        frames++;
                        foreach (var sr in lac.GetComponentsInChildren<SpriteRenderer>(true))
                            if (sr.enabled && sr.gameObject.activeInHierarchy && sr.color.a > 0.01f && OnScreen(sr.bounds, CameraRig.Main)) { visible++; if (firstSeen == null) firstSeen = "frame " + frames + " " + sr.name; break; }
                        foreach (var t in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                            if (t.transform.root.name.StartsWith("CrowdBot") || t.name.StartsWith("CrowdBot")) if (t.enabled && OnScreen(t.bounds, CameraRig.Main)) { botVisible++; break; }
                        if (!shotDone && frames == 20) { shotDone = true; yield return Shot("r6_4_before_entrance"); }
                    }
                }
                yield return null;
                if (frames > 4000) Assert.Fail("등장 연출이 시작되지 않음");
            }
            yield return Frames(40);
            yield return Shot("r6_4_entrance");
            Report("4 라크리모사: 맵 로드부터 등장 연출 시작까지 " + frames + "프레임 검사, 라크리모사가 보인 프레임 " + visible + (firstSeen != null ? " (" + firstSeen + ")" : "") + ", 경비봇이 보인 프레임 " + botVisible);
            Assert.That(visible, Is.EqualTo(0)); Assert.That(botVisible, Is.EqualTo(0)); Assert.That(frames, Is.GreaterThan(10));
        }

        // ============================================================ 5 분홍 빔 판정
        /// <summary>5: 서 있으면 맞고, 숙이면 아래로, 제때 뛰면 위로 지나가고, 너무 이르거나 늦게 뛰면 맞는다. 대시 결과도 기록. 그림 상자와 판정 상자가 같다.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator R6_5_LacrimosaBeam_Dodge()
        {
            yield return Boot("ch9_lacrimosa", s => s.Set("t_lac_met"));
            LacrimosaNotesBoss boss = null;
            yield return Until(() => (boss = UnityEngine.Object.FindAnyObjectByType<LacrimosaNotesBoss>()) != null && boss.Active, 60, "라크리모사 전투");
            boss.HoldLoop = true;
            yield return new WaitForSeconds(5f);   // 진행 중인 공격이 끝나게
            EnemyShot.ClearAll(); boss.ClearTele();
            var p = G.Player;
            float floorY = boss.floorY;
            p.Teleport(new Vector2(boss.arenaMin + 2f, floorY));
            yield return new WaitForSeconds(1.5f);
            var sk = BossAI.BossAIConfigLoader.I.Boss("lacrimosa").Skill("laser");
            float warn = Mathf.Max(0.6f, sk.windup);
            var results = new System.Collections.Generic.List<string>();
            float crouchH = 0, peak = 0, air = 0;
            string[] cases = { "stand", "crouch", "jump", "jump_early", "jump_late", "dash" };
            var expect = new System.Collections.Generic.Dictionary<string, bool> { { "stand", true }, { "crouch", false }, { "jump", false }, { "jump_early", true }, { "jump_late", true } };
            var got = new System.Collections.Generic.Dictionary<string, bool>();
            foreach (var c in cases)
            {
                G.State.D.lu.hp = G.State.MaxHp("lu");
                yield return new WaitForSeconds(1.4f);   // 피격 무적이 끝나게
                int before = PatternBoss.BeamHits;
                float tStart = Time.time, beamAt = tStart + warn;
                float jumpAt = c == "jump" ? beamAt - 0.2f : c == "jump_early" ? beamAt - 0.75f : c == "jump_late" ? beamAt + 0.1f : -1f;
                boss.StartCoroutine(boss.TestLaser());
                bool jumped = false, dashed = false; float y0 = p.transform.position.y, airT = 0, top = 0;
                while (Time.time < beamAt + sk.active + 0.15f)
                {
                    GameInput.Virtual.Held[(int)Act.Down] = c == "crouch";
                    if (jumpAt > 0 && !jumped && Time.time >= jumpAt) { jumped = true; GameInput.Virtual.Held[(int)Act.Jump] = true; }
                    if (jumped && p.Grounded && Time.time > jumpAt + 0.2f) GameInput.Virtual.Held[(int)Act.Jump] = false;
                    if (c == "dash" && !dashed && Time.time >= beamAt - 0.03f) { dashed = true; GameInput.Virtual.Tap(Act.Dodge); }
                    if (c == "crouch" && p.Crouching) crouchH = p.CurrentHeight;
                    if (jumped && !p.Grounded) { airT += Time.deltaTime; top = Mathf.Max(top, p.transform.position.y - y0); }
                    yield return null;
                }
                GameInput.Virtual.ReleaseAll();
                while (!p.Grounded) { if (jumped) { airT += Time.deltaTime; top = Mathf.Max(top, p.transform.position.y - y0); } yield return null; }
                if (c == "jump") { peak = top; air = airT; }
                bool hit = PatternBoss.BeamHits > before;
                got[c] = hit;
                results.Add(c + "=" + (hit ? "맞음" : "피함"));
                if (c == "stand") yield return Shot("r6_5_beam_stand");
            }
            var hr = PatternBoss.LastBeamHit; var vr = PatternBoss.LastBeamVisual;
            Report("5 분홍 빔: " + string.Join(", ", results) + " | 띠 아래 " + (hr.yMin - floorY).ToString("0.00") + ", 위 " + (hr.yMax - floorY).ToString("0.00") + " (바닥 기준), 예고선 " + PatternBoss.LastBeamWarn.ToString("0.00") + "초, 빔 " + PatternBoss.LastBeamActive.ToString("0.00") + "초, 숙임 몸 높이 " + crouchH.ToString("0.00") + ", 서 있음 " + PlayerController.Height + ", 점프 최고 높이 " + peak.ToString("0.00") + ", 체공 " + air.ToString("0.00") + "초, 그림 상자와 판정 상자 차이 " + Mathf.Max(Mathf.Abs(hr.yMin - vr.yMin), Mathf.Abs(hr.yMax - vr.yMax)).ToString("0.000"));
            foreach (var kv in expect) Assert.That(got[kv.Key], Is.EqualTo(kv.Value), kv.Key);
            Assert.That(PatternBoss.LastBeamWarn, Is.GreaterThanOrEqualTo(0.6f));
            Assert.That(Mathf.Abs(hr.yMin - vr.yMin) + Mathf.Abs(hr.yMax - vr.yMax), Is.LessThan(0.01f), "그림 = 판정");
        }

        // ============================================================ 6 최종전 UI 변경 장면 프리셋
        /// <summary>6: 새 프리셋 (2단계 종료 직후 UI 간섭 연출) 에서 시작하면 그 연출(w_ui)이 재생되고 3단계(UI 간섭) 전투가 시작되어 끝까지 간다.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator R6_6_Preset_Phase2EndUiChange()
        {
            Cutscene.RecordFlags = true; Cutscene.Records.Clear();
            yield return Boot("ch10_final_uichange");
            yield return Until(() => Cutscene.Records.Any(r => r.id == "w_ui") || Cutscene.CurrentId == "w_ui", 90, "UI 간섭 연출 w_ui");
            yield return Shot("r6_6_w_ui");
            AureliusNotesBoss aur = null;
            yield return Until(() => (aur = UnityEngine.Object.FindAnyObjectByType<AureliusNotesBoss>()) != null && aur.Phase == 3 && aur.Active && !Cutscene.Running, 90, "3단계 시작");
            Assert.That(UiInterference.On, Is.True, "UI 간섭");
            yield return Shot("r6_6_phase3");
            aur.DebugKill();
            yield return Until(() => G.State.Has("w_end_done"), 120, "최종전 끝");
            Report("6 새 프리셋 ch10_final_uichange: w_ui 재생, 3단계 시작 (UI 간섭 " + true + "), 최종전 끝까지 진행");
        }

        /// <summary>6: 연출 시작점 프리셋(cut_*)마다 그 프리셋에서 시작하면 표시한 연출(covers)이 실제로 재생되는지 (검수 도구 경로).</summary>
        [UnityTest, Timeout(3600000)]
        public IEnumerator R6_6_CutscenePresets_PlayTheirCutscene()
        {
            var list = WorldLayout.I.Events.Where(e => e.flagsAfter != null && e.flagsAfter.Length > 0 && e.covers != null && e.covers.Length > 0).ToList();
            var bad = new System.Collections.Generic.List<string>(); int ok = 0;
            foreach (var e in list)
            {
                Cutscene.RecordFlags = true; Cutscene.Records.Clear(); MenuList.ScriptedChoices.Clear();
                yield return BootReview(e);
                string want = e.covers[0]; bool seen = false;
                for (float t = 0; t < 60f && !seen; t += Time.unscaledDeltaTime)
                {
                    if (Cutscene.CurrentId == want || Cutscene.Records.Any(r => r.id == want)) seen = true;
                    if (Game.ChoiceOpen && MenuList.ScriptedChoices.Count == 0) MenuList.ScriptedChoices.Enqueue(0);
                    yield return null;
                }
                if (seen) ok++; else bad.Add(e.id + " (" + e.map + ", 사건 " + e.run + "): 재생된 연출 " + string.Join(",", Cutscene.Records.Select(r => r.id)));
            }
            Report("6 연출 시작점 프리셋 " + list.Count + "개 중 " + ok + "개에서 그 연출이 재생됨" + (bad.Count > 0 ? ", 안 됨: " + string.Join(" | ", bad) : ""));
            Assert.That(bad, Is.Empty, string.Join("\n", bad));
        }

        // ============================================================ 7 크레딧
        /// <summary>7: 예전 속도(예전 글, 20초)를 재고 새 속도가 그 2배인지, 속도가 일정한지, 마지막 줄 기울임(밑줄 문자 없음), 최종전 끝 -> 타이틀.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator R6_7_Credits_TwiceAsFast_ToTitle()
        {
            yield return Title();
            var oldLines = File.ReadAllLines("Docs/Redesign/credits_old.txt").Where(l => !l.StartsWith("#")).ToArray();
            var oc = EndingScreens.BuildCredits(G.transform, null, string.Join("\n", oldLines));
            yield return null;
            float canvasH = ((RectTransform)oc.transform).rect.height, oldTextH = oc.transform.Find("T").GetComponent<UnityEngine.UI.Text>().preferredHeight;
            float oldSpeed = (canvasH + oldTextH) / ActionTuning.I.ui.creditsScrollSeconds / canvasH;
            UnityEngine.Object.Destroy(oc.gameObject);
            yield return Boot("ch10_final_after3");
            yield return Until(() => EndingScreens.CreditsRunning && GameObject.Find("Credits") != null, 120, "크레딧 시작");   // 앞 테스트가 크레딧 도중 끝나면 CreditsRunning 이 남아 있을 수 있다
            var canvas = GameObject.Find("Credits");
            var text = (RectTransform)canvas.transform.Find("T");
            var tx = text.GetComponent<UnityEngine.UI.Text>();
            float ch = ((RectTransform)canvas.transform).rect.height, th = tx.preferredHeight;
            var samples = new System.Collections.Generic.List<(float k, float y)>();
            int shots = 0;
            while (EndingScreens.CreditsRunning)
            {
                float k = EndingScreens.CreditsProgress;
                if (text != null) samples.Add((k, text.anchoredPosition.y));
                if (canvas != null) { ch = ((RectTransform)canvas.transform).rect.height; th = tx.preferredHeight; }   // 캔버스 배율이 적용된 높이 (첫 프레임에는 화면 픽셀)
                if (shots < 5 && k >= shots * 0.25f - 0.001f) { yield return Shot("r6_7_credits_" + (shots * 25)); shots++; continue; }
                yield return null;
            }
            if (shots < 5) { yield return Shot("r6_7_credits_100"); shots++; }
            float total = EndingScreens.LastCreditsSeconds;
            // 속도: 글이 (화면 높이 + 글 높이) 를 total 초에 지나간다 (진행률은 재생 시간에 비례). 일정함: 진행률과 위치가 직선
            float newSpeed = (ch + th) / Mathf.Max(0.01f, total) / ch;
            var a = samples.First(x => x.k > 0.1f); var b = samples.Last(x => x.k < 0.9f);
            float maxDev = 0;
            foreach (var x in samples.Where(x => x.k > a.k && x.k < b.k)) maxDev = Mathf.Max(maxDev, Mathf.Abs(x.y - (a.y + (b.y - a.y) * (x.k - a.k) / (b.k - a.k))));
            Report("7 크레딧: 예전 속도 " + oldSpeed.ToString("0.0000") + " 화면 높이/초 (예전 글 높이 " + oldTextH.ToString("0") + ", 화면 " + canvasH.ToString("0") + ", 20초), 설정 creditsScrollSpeed " + ActionTuning.I.ui.creditsScrollSpeed.ToString("0.0000") + ", 잰 속도 " + newSpeed.ToString("0.0000") + " (" + (newSpeed / oldSpeed).ToString("0.00") + "배), 직선에서 최대 벗어남 " + maxDev.ToString("0.0") + "px, 총 재생 " + total.ToString("0.00") + "초 (새 글 높이 " + th.ToString("0") + "), 시간 배율 " + Time.timeScale + ", 스크린샷 " + shots);
            Assert.That(newSpeed / oldSpeed, Is.InRange(1.94f, 2.06f), "2배");
            Assert.That(maxDev, Is.LessThan(2f), "일정한 속도");
            Assert.That(tx.text.Contains("<i>"), Is.True, "마지막 줄 기울임");
            Assert.That(tx.text.Contains("_"), Is.False, "밑줄 문자 없음");
            Assert.That(tx.font.dynamic, Is.True, "합성 기울임이 되는 동적 글꼴");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return Until(() => SceneManager.GetActiveScene().name == G.Config.titleScene && G.State == null, 200, "엔딩 뒤 타이틀");
        }

        // ============================================================ 8 보스 AI
        static readonly (string preset, string boss, Action<GameState> extra)[] BossFights =
        {
            ("ch7_meilin", "meilin", null), ("ch9_lacrimosa", "lacrimosa", s => s.Set("t_lac_met")), ("ch10_analyzer", "security", null),
            ("ch10_final", "aurelius1", null), ("ch10_final_ui", "aurelius2", null), ("ch10_final_p3", "aurelius3", null),
        };

        static PatternBoss ActiveBoss() => UnityEngine.Object.FindObjectsByType<PatternBoss>(FindObjectsSortMode.None).FirstOrDefault(b => b.Active);

        /// <summary>8: 각 보스전을 AI 로 25초 진행 (루 무적) -> 공정성 위반 0, 스킬 선택 예외 0 -> 쓰러뜨린 뒤 전투 종료 연출로 이어진다. 두 모드 (Scripted, Learned).</summary>
        [UnityTest, Timeout(1800000)]
        public IEnumerator R6_8_BossAI_AllFights_FairAndComplete()
        {
            var lines = new System.Collections.Generic.List<string>();
            foreach (var mode in new[] { "Scripted", "Learned" })
                foreach (var f in BossFights)
                {
                    BossAI.BrainFactory.ModeOverride = mode;
                    BossAI.FairnessGuard.ResetCounters(); PatternBoss.SkillLog.Clear(); PatternBoss.SkillsUsed = 0;
                    yield return Boot(f.preset, f.extra);
                    PatternBoss boss = null;
                    yield return Until(() => (boss = ActiveBoss()) != null && !Cutscene.Running, 120, f.preset + " 전투 시작");
                    if (f.boss == "aurelius1" && boss is AureliusNotesBoss a1) Assert.That(a1.Phase, Is.EqualTo(1));
                    for (float t = 0; t < 25f && boss != null && boss.Active; t += Time.deltaTime) { G.Player.GrantInvuln(2f); G.State.D.lu.hp = G.State.MaxHp("lu"); yield return null; }
                    string brain = boss != null ? boss.BrainName + " (" + boss.BrainNote + ")" : "-";
                    int used = PatternBoss.SkillsUsed;
                    var names = PatternBoss.SkillLog.Select(l => l.Split(' ')[1]).GroupBy(x => x).Select(gp => gp.Key + "x" + gp.Count());
                    if (boss != null && boss.Active) boss.DebugKill();
                    yield return Until(() => !G.InEvent || Cutscene.Running, 60, f.preset + " 전투 뒤 연출");
                    lines.Add(mode + " " + f.boss + ": 두뇌 " + brain + ", 스킬 " + used + "회 [" + string.Join(" ", names) + "], 위반 " + BossAI.FairnessGuard.Violations + ", 예외 " + BossAI.FairnessGuard.Exceptions);
                    Assert.That(BossAI.FairnessGuard.Violations, Is.EqualTo(0), mode + " " + f.boss + " 공정성 " + string.Join(";", BossAI.FairnessGuard.ViolationLog.Take(5)));
                    Assert.That(BossAI.FairnessGuard.Exceptions, Is.EqualTo(0), mode + " " + f.boss + " 예외");
                    Assert.That(used, Is.GreaterThanOrEqualTo(3), mode + " " + f.boss + " 스킬을 썼다");
                    if (mode == "Learned") Assert.That(boss.BrainName, Is.EqualTo("Learned"), f.boss + " 학습 정책을 읽었다");
                }
            BossAI.BrainFactory.ModeOverride = null;
            foreach (var l in lines) Report("8 " + l);
        }

        /// <summary>8: 플레이어가 지는 경우 (메이린, 루 체력 1): 쓰러지면 체크포인트에서 다시 시작되고 전투가 다시 돌아간다.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator R6_8_BossAI_PlayerLoses_Retries()
        {
            BossAI.BrainFactory.ModeOverride = "Learned"; BossAI.FairnessGuard.ResetCounters();
            yield return Boot("ch7_meilin");
            PatternBoss boss = null;
            yield return Until(() => (boss = ActiveBoss()) != null && !Cutscene.Running, 120, "메이린 전투");
            int retries = G.State.D.retries;
            G.State.D.lu.hp = 1;
            yield return Until(() => G.State.D.retries > retries, 90, "루가 쓰러져 다시 시작");
            yield return Until(() => (boss = ActiveBoss()) != null && !Cutscene.Running, 120, "다시 시작한 전투");
            Report("8 패배: 메이린에게 쓰러짐 -> 다시 시작 (재시도 " + G.State.D.retries + "), 전투 다시 진행, 위반 " + BossAI.FairnessGuard.Violations + ", 예외 " + BossAI.FairnessGuard.Exceptions);
            Assert.That(BossAI.FairnessGuard.Violations, Is.EqualTo(0)); Assert.That(BossAI.FairnessGuard.Exceptions, Is.EqualTo(0));
            BossAI.BrainFactory.ModeOverride = null;
        }
    }
}
