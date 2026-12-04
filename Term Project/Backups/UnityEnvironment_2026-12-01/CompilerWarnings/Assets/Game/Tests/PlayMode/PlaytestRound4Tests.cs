using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EW.Tests
{
    /// <summary>
    /// 2026-11-27 네 번째 플레이 메모. 자동 테스트이며 사람 플레이가 아니다.
    /// 1번(속도와 대화창)은 자동 진행을 끈 일반 플레이 상태에서 가상 키 입력으로 확인한다.
    /// </summary>
    public class PlaytestRound4Tests
    {
        string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "ew_r4_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.OverrideDirectory = dir;
            GameInput.AutoAdvance = true; GameInput.AutoReadDelay = 0;
            GameInput.Virtual.ReleaseAll(); GameInput.Virtual.Skip = false;
            GameInput.ClearContexts();
            MenuList.ScriptedChoices.Clear();
            TimeCtl.ClearAll();
            Hazard.ForcePause = false;
        }

        [TearDown]
        public void TearDown()
        {
            if (Game.I != null) UnityEngine.Object.DestroyImmediate(Game.I.gameObject);
            if (PixelScreen.I != null) UnityEngine.Object.DestroyImmediate(PixelScreen.I.gameObject);
            if (AudioManager.I != null) UnityEngine.Object.DestroyImmediate(AudioManager.I.gameObject);
            GameInput.ResetTestHooks();
            GameInput.ClearContexts();
            Hazard.ForcePause = false;
            Game.SkipMapEnterEvents = false;
            SaveSystem.OverrideDirectory = null;
            try { Directory.Delete(dir, true); } catch { }
        }

        static Game G => Game.I;
        static IEnumerator Until(Func<bool> c, float t, string what) => Stage3Tests.Until(c, t, what);
        IEnumerator Idle(string what, float t = 90) { yield return Until(() => !G.Loading && !G.InEvent && !Cutscene.Running, t, what + " 끝"); }
        IEnumerator At(string map, string what) { yield return Until(() => G.CurrentMapId == map && !G.Loading, 40, what + " (" + map + ")"); }

        IEnumerator Title()
        {
            SceneManager.LoadScene("Title");
            yield return Until(() => Game.I != null, 10, "Game 생성");
            yield return null;
        }

        IEnumerator Boot(string presetId, string venelle = "ally", Action<GameState> extra = null)
        {
            yield return Title();
            var e = WorldLayout.I.Events.First(x => x.id == presetId);
            var d = ReviewMode.BuildPreset(SaveData.NewGame(), e, venelle, out _);
            G.State = new GameState(d, G.Db);
            extra?.Invoke(G.State);
            G.GoToMap(e.map, string.IsNullOrEmpty(e.spawn) ? "start" : e.spawn);
            if (!string.IsNullOrEmpty(e.run)) G.StartCoroutine(ReviewMode.RunAfter(G, e.map, e.run));   // 검수 도구와 같이 프리셋의 시작 사건까지
            yield return At(e.map, presetId);
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        static IEnumerator Seconds(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }

        /// <summary>검사용 대사 5줄 (한 줄 = 한 페이지, 화자 교대 없음). 실제 데이터에는 넣지 않고 메모리에만 등록한다.</summary>
        static DEntry PlainEntry()
        {
            var e = new DEntry { id = "test_r4_lines", lines = new[] {
                new DLine { s = "lu", t = "첫 번째 줄을 천천히 읽는다." },
                new DLine { s = "lu", t = "두 번째 줄이 나온다." },
                new DLine { s = "lu", t = "세 번째 줄은 조금 더 길게 쓴다." },
                new DLine { s = "lu", t = "네 번째 줄에서 키를 누르고 있다." },
                new DLine { s = "lu", t = "다섯 번째 줄은 출력 중에 완성한다." } } };
            G.Dialogue.entries[e.id] = e;
            return e;
        }

        // ============================================================ 1 속도와 대화창
        /// <summary>1: 게임 시작과 타이틀 진입 뒤 시간 배율은 1, 자동 진행은 꺼져 있다. 일반 빌드에서는 자동 진행 자체가 막힌다.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator R4_1_TimeScaleOneAndNoAutoAdvanceAtStart()
        {
            GameInput.ResetTestHooks();
            Time.timeScale = 0.3f;   // 이전 실행이 남긴 값처럼
            yield return Title();
            Assert.That(Time.timeScale, Is.EqualTo(1f), "Game 생성 시 시간 배율 1");
            Assert.That(GameInput.AutoAdvance, Is.False, "자동 진행 꺼짐");
            Assert.That(GameInput.AutoReadDelay, Is.EqualTo(0f));
            TimeCtl.Set("leftover", 0.2f);
            G.ReturnToTitle();
            yield return Frames(5);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "타이틀 복귀 시 시간 배율 1");
            // 개발 다리가 켜 둔 값이 남아도 다음 Play 시작 시 지워진다
            GameInput.AutoAdvance = true; GameInput.AutoReadDelay = 0.7f; MenuList.ScriptedChoices.Enqueue(0);
            GameInput.ResetTestHooks();
            Assert.That(GameInput.AutoAdvance, Is.False);
            Assert.That(GameInput.AutoReadDelay, Is.EqualTo(0f));
            Assert.That(MenuList.ScriptedChoices.Count, Is.EqualTo(0));
            Assert.That(GameInput.TestHooksAllowed, Is.EqualTo(Application.isEditor), "자동 진행은 에디터(또는 빌드 자체 점검)에서만 허용");
        }

        /// <summary>1: 입력이 없으면 5초가 지나도 줄이 넘어가지 않고, 키 1회에 정확히 1줄만 넘어가며, 누르고 있어도 반복하지 않는다. 글자 속도는 설정값과 맞다.</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator R4_1_DialogueAdvancesOnlyOnKeyPress()
        {
            // 타이틀 메뉴가 같은 조사 키를 받지 않도록 맵에 들어가 도착 연출을 끝낸 뒤 자동 진행을 끈다
            yield return Boot("ch4_deliver");
            yield return Idle("부품 전달");
            GameInput.ResetTestHooks();
            yield return Frames(3);
            var e = PlainEntry();
            Assert.That(e, Is.Not.Null, "검사용 대사 항목");
            Debug.Log("[EW] 검사 대사 " + e.id + " 줄 " + e.lines.Length);
            bool done = false;
            G.StartCoroutine(Run());
            IEnumerator Run() { yield return G.Say(e.id); done = true; }
            yield return Until(() => G.UI.dialogue.Open && G.UI.dialogue.CurrentText.Length > 0, 10, "대화창");

            // 글자 출력 속도: 첫 줄이 다 찍히는 데 걸린 시간
            float start = DialogueBox.LastPageStart;
            string full = e.lines[0].t;
            yield return Until(() => G.UI.dialogue.CurrentText == full, 20, "첫 줄 출력");
            float typed = Time.unscaledTime - start;
            float measured = full.Length / typed;
            float expected = DialogueBox.CharsPerSecond;
            Debug.Log("[EW] 글자 속도 측정 " + measured.ToString("0.0") + " 자/초, 설정 " + expected.ToString("0.0") + " 자/초 (textCharsPerSecond " + ActionTuning.I.ui.textCharsPerSecond + " x 설정 글자 속도 " + GameSettings.TextSpeed + "), " + full.Length + "자 " + typed.ToString("0.00") + "초");
            Assert.That(measured, Is.InRange(expected * 0.8f, expected * 1.2f), "글자 출력이 설정 속도와 맞다");

            // 입력 없이 5초: 넘어가지 않는다
            yield return Seconds(5f);
            Assert.That(G.UI.dialogue.CurrentText, Is.EqualTo(full), "입력 없이 5초가 지나도 첫 줄 그대로");
            Assert.That(done, Is.False);

            // 키 1회 = 정확히 1줄
            float pageBefore = DialogueBox.LastPageStart;
            GameInput.Virtual.Tap(Act.Interact);
            yield return Until(() => DialogueBox.LastPageStart != pageBefore, 5, "다음 줄");
            yield return Seconds(1.5f);
            Assert.That(G.UI.dialogue.CurrentText, Is.EqualTo(e.lines[1].t), "키 1회에 1줄만 넘어간다");

            // 줄 시작 직후(0.2초 안) 입력은 무시된다
            pageBefore = DialogueBox.LastPageStart;
            GameInput.Virtual.Tap(Act.Interact);
            yield return Until(() => DialogueBox.LastPageStart != pageBefore, 5, "셋째 줄");
            yield return null;
            GameInput.Virtual.Tap(Act.Interact);   // 줄 시작 바로 다음 프레임
            yield return Frames(3);
            Assert.That(G.UI.dialogue.CurrentText.Length, Is.LessThan(e.lines[2].t.Length), "줄 시작 직후 입력은 출력을 완성하지 않는다");
            yield return Until(() => G.UI.dialogue.CurrentText == e.lines[2].t, 10, "셋째 줄 출력");

            // 키를 누르고 있어도 반복하지 않는다: 2초 동안 누르고 있으면 1줄만
            float holdStart = DialogueBox.LastPageStart;
            int changes = 0; float last = holdStart;
            GameInput.Virtual.Hold(Act.Interact, true);
            for (float t = 0; t < 2.5f; t += Time.unscaledDeltaTime)
            {
                if (DialogueBox.LastPageStart != last) { changes++; last = DialogueBox.LastPageStart; }
                yield return null;
            }
            GameInput.Virtual.Hold(Act.Interact, false);
            Debug.Log("[EW] 2.5초 누르고 있는 동안 넘어간 줄 " + changes);
            Assert.That(changes, Is.LessThanOrEqualTo(1), "누르고 있어도 반복하지 않는다");
            Assert.That(e.lines[3].t.StartsWith(G.UI.dialogue.CurrentText), Is.True, "넷째 줄에 머문다");

            // 출력 중 키: 그 줄을 한 번에 다 보여주고, 한 번 더 누르면 다음 줄
            if (e.lines.Length > 4)
            {
                yield return Until(() => G.UI.dialogue.CurrentText == e.lines[3].t, 10, "넷째 줄 출력");
                pageBefore = DialogueBox.LastPageStart;
                GameInput.Virtual.Tap(Act.Interact);
                yield return Until(() => DialogueBox.LastPageStart != pageBefore, 5, "다섯째 줄");
                yield return Seconds(0.3f);
                Assert.That(G.UI.dialogue.CurrentText.Length, Is.LessThan(e.lines[4].t.Length), "아직 출력 중");
                GameInput.Virtual.Tap(Act.Interact);
                yield return Frames(3);
                Assert.That(G.UI.dialogue.CurrentText, Is.EqualTo(e.lines[4].t), "출력 중 키 1회: 그 줄을 한 번에 다 보여준다");
            }
        }

        // ============================================================ 2 루의 발광
        /// <summary>
        /// 2: 모든 맵을 돌며 루의 발광(빛 그림 또는 어둠 위로 올라온 그림)을 기록한다. 어두운 장면(darkScene)이 아닌 맵에서 켜져 있으면 실패.
        /// 표는 Temp/EWBridge/glow_table.txt. 상태는 엔딩 직전 프리셋 (대부분의 사건이 끝난 상태) + 지하 처리소 불 켜짐.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator R4_2_LuGlow_OnlyOnDarkSceneMaps_AllMaps()
        {
            yield return Boot("ch8_lab", "ally", st => st.Set("f_light_on"));
            yield return Idle("라비엘 연구실 도착", 60);
            Game.SkipMapEnterEvents = true;   // 맵마다 그 맵 자체의 어둠만 본다 (도입 사건이 다른 맵으로 옮기지 않게). 이야기로 켠 빛은 R4_2_StoryLight 에서
            var rows = new System.Collections.Generic.List<string>();
            var bad = new System.Collections.Generic.List<string>();
            var ids = WorldLayout.I.Maps.Select(x => x.id).OrderBy(x => x == "M46" ? 1 : 0).ToList();
            foreach (var id in ids)
            {
                if (G.State == null) { rows.Add(id + "\t건너뜀 (앞 맵의 엔딩으로 타이틀)"); continue; }
                yield return EnterMap(id);
                if (G.CurrentMapId != id || G.Player == null) { rows.Add(id + "\t이동 실패 (" + G.CurrentMapId + ")"); continue; }
                for (float t = 0; t < 1.2f; t += Time.unscaledDeltaTime) yield return null;
                if (G.Player == null) { rows.Add(id + "\t루 없음"); continue; }
                var glow = G.Player.GetComponent<LuDarkGlow>();
                bool dark = G.Map != null && G.Map.darkScene;
                bool on = glow != null && glow.GlowVisible;
                rows.Add(G.CurrentMapId + "\t" + (dark ? "어두운 장면" : "밝은 맵") + "\t" + (on ? "켜짐" : "꺼짐") + (on ? (dark ? "\t이유: darkScene 맵 (어둠 막 또는 이야기로 켠 빛)" : "\t오류") : ""));
                if (on && !dark) bad.Add(G.CurrentMapId);
            }
            Game.SkipMapEnterEvents = false;
            File.WriteAllText(Path.Combine(Application.dataPath, "../Temp/EWBridge/glow_table.txt"), string.Join("\n", rows));
            Debug.Log("[EW] 맵별 루 발광\n" + string.Join("\n", rows));
            Assert.That(bad, Is.Empty, "밝은 맵에서 루가 빛난다: " + string.Join(", ", bad));
        }

        /// <summary>2: 지하 처리소에서 이야기로 켠 빛(keepGlow)이 밝은 맵으로 넘어가면 꺼진다 (도입 사건을 실제로 돌린다).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator R4_2_StoryLight_DoesNotFollowIntoBrightMaps()
        {
            yield return Boot("ch3_chase", "ally", st => { st.Set("f_light_on"); st.Set("f2_started"); st.Set("f2_chase_done"); st.Set("g_meet_done"); st.Set("g2_net_done"); st.Set("h2_done"); st.Set("i_tent_done"); });
            var rows = new System.Collections.Generic.List<string>();
            foreach (var id in new[] { "M20", "M21", "M22", "M49", "M17", "M18", "M20", "M50" })
            {
                yield return EnterMap(id);
                for (float t = 0; t < 1.0f; t += Time.unscaledDeltaTime) yield return null;
                var glow = G.Player != null ? G.Player.GetComponent<LuDarkGlow>() : null;
                bool on = glow != null && glow.GlowVisible, dark = G.Map != null && G.Map.darkScene;
                rows.Add(G.CurrentMapId + (dark ? " 어두운 장면 " : " 밝은 맵 ") + (on ? "켜짐" : "꺼짐"));
                Assert.That(on, Is.EqualTo(dark), G.CurrentMapId + ": 어두운 장면에서만 켜진다");
            }
            Debug.Log("[EW] 이야기 빛 이동 순서\n" + string.Join("\n", rows));
        }

        /// <summary>맵 순회용: 진행 중인 연출을 건너뛰고 그 맵으로 간다 (도착 연출도 건너뛴다).</summary>
        IEnumerator EnterMap(string id)
        {
            GameInput.Virtual.Skip = true;
            for (int i = 0; i < 30 && (Cutscene.Running || G.Loading); i++) yield return null;
            G.GoToMap(id, "start");
            float t0 = Time.realtimeSinceStartup;
            while ((G.Loading || G.CurrentMapId != id || G.Player == null) && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            for (int i = 0; i < 90 && (Cutscene.Running || G.InEvent); i++) yield return null;
            GameInput.Virtual.Skip = false;
        }

        // ============================================================ 3 웅크린 채 이동 후 일어서기
        /// <summary>3: 낮은 천장 아래에서는 일어서지 않고 웅크린 채 유지, 천장이 끝나면 일어서고, 그 뒤 양쪽으로 움직일 수 있다. 일어선 몸은 지형과 겹치지 않는다.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator R4_3_CrouchUnderLowCeiling_StaysCrouchedThenStands()
        {
            yield return Boot("ch4_deliver");
            yield return Idle("부품 전달");
            GameInput.AutoAdvance = false;
            var p = G.Player;
            float x0 = p.transform.position.x, floor = p.transform.position.y;
            // 루 앞 1~4 칸에 낮은 천장 (바닥에서 1.1 위: 일어선 키 1.3 보다 낮고 웅크린 키 0.95 보다 높다)
            var ceil = new GameObject("TestLowCeiling");
            ceil.transform.position = new Vector3(x0 + 2.5f, floor + 1.1f + 0.25f, 0);
            var bc = ceil.AddComponent<BoxCollider2D>(); bc.size = new Vector2(3f, 0.5f);
            yield return null;
            GameInput.Virtual.Hold(Act.Down, true);
            yield return Frames(5);
            Assert.That(p.Crouching, Is.True, "웅크린다");
            GameInput.Virtual.Hold(Act.Right, true);
            yield return Until(() => p.transform.position.x > x0 + 2.4f, 10, "천장 아래로");
            GameInput.Virtual.Hold(Act.Down, false);   // 천장 아래에서 일어서기 입력
            bool stoodUnder = false, overlapStanding = false;
            float t = 0;
            while (p.transform.position.x < x0 + 4.6f && t < 10f)
            {
                t += Time.deltaTime;
                if (!p.Crouching && p.transform.position.x > x0 + 1.1f && p.transform.position.x < x0 + 3.9f) stoodUnder = true;
                if (!p.Crouching && p.BodyOverlapsSolid()) overlapStanding = true;
                yield return null;
            }
            yield return Frames(10);
            GameInput.Virtual.Hold(Act.Right, false);
            Assert.That(stoodUnder, Is.False, "천장 아래에서는 일어서지 않는다");
            Assert.That(overlapStanding, Is.False, "일어선 몸이 지형과 겹치지 않는다");
            Assert.That(p.Crouching, Is.False, "천장이 끝나면 일어선다");
            float xr = p.transform.position.x;
            GameInput.Virtual.Hold(Act.Right, true); yield return Seconds(0.4f); GameInput.Virtual.Hold(Act.Right, false);
            Assert.That(p.transform.position.x, Is.GreaterThan(xr + 0.3f), "오른쪽으로 움직인다");
            float xl = p.transform.position.x;
            GameInput.Virtual.Hold(Act.Left, true); yield return Seconds(0.4f); GameInput.Virtual.Hold(Act.Left, false);
            Assert.That(p.transform.position.x, Is.LessThan(xl - 0.3f), "왼쪽으로 움직인다");
            UnityEngine.Object.Destroy(ceil);
        }

        /// <summary>3 안전장치: 어떤 이유로든 일어선 몸이 지형에 겹친 채 이동 입력에도 0.5초 못 움직이면 가장 가까운 빈 자리로 빼낸다.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator R4_3_StuckInTerrain_PushedOutWithinHalfSecond()
        {
            yield return Boot("ch4_deliver");
            yield return Idle("부품 전달");
            GameInput.AutoAdvance = false;
            var p = G.Player;
            float x0 = p.transform.position.x, floor = p.transform.position.y;
            var trap = new GameObject("TestTrap");
            trap.transform.position = new Vector3(x0 + 0.1f, floor + 1.0f, 0);
            var bc = trap.AddComponent<BoxCollider2D>(); bc.size = new Vector2(2.4f, 0.4f);   // 서 있는 루의 머리에 겹친다
            yield return null;
            Assert.That(p.BodyOverlapsSolid(), Is.True, "겹친 상태로 시작");
            int before = PlayerController.UnstickCount;
            GameInput.Virtual.Hold(Act.Right, true);
            float t = 0;
            while (PlayerController.UnstickCount == before && t < 3f) { t += Time.deltaTime; yield return null; }
            GameInput.Virtual.Hold(Act.Right, false);
            Debug.Log("[EW] 끼임 빼내기까지 " + t.ToString("0.00") + "초");
            Assert.That(PlayerController.UnstickCount, Is.GreaterThan(before), "빼냈다");
            Assert.That(t, Is.LessThan(1.2f), "0.5초 남짓 안에");
            Assert.That(p.BodyOverlapsSolid(), Is.False, "빼낸 뒤에는 겹치지 않는다");
            UnityEngine.Object.Destroy(trap);
        }

        /// <summary>3: 실험실(C01) 웅크려 왕복만 따로 (인트로 맵 중 끼임이 나온 곳).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator R4_3_C01_CrouchRoundTrip()
        {
            yield return Boot("ch8_lab", "ally");
            yield return Idle("라비엘 연구실 도착", 60);
            Game.SkipMapEnterEvents = true;
            yield return EnterMap("C01");
            var p = G.Player;
            int u0 = PlayerController.UnstickCount, overlaps = 0;
            foreach (var dir in new[] { Act.Right, Act.Left })
            {
                GameInput.Virtual.Hold(dir, true);
                float el = 0, ph = 0; bool down = true; GameInput.Virtual.Hold(Act.Down, true);
                while (el < 40f && (dir == Act.Right ? p.transform.position.x < G.Map.bounds.xMax - 1.5f : p.transform.position.x > G.Map.bounds.xMin + 1.5f))
                {
                    el += Time.deltaTime; ph += Time.deltaTime;
                    if (down && ph > 0.6f) { down = false; ph = 0; GameInput.Virtual.Hold(Act.Down, false); }
                    else if (!down && ph > 0.25f) { down = true; ph = 0; GameInput.Virtual.Hold(Act.Down, true); }
                    if (!p.Crouching && p.BodyOverlapsSolid()) { overlaps++; Debug.Log("[EW] C01 겹침 " + p.transform.position + " 연출그림=" + p.AnimOverride); }
                    yield return null;
                }
                GameInput.Virtual.ReleaseAll();
            }
            Game.SkipMapEnterEvents = false;
            Assert.That(overlaps, Is.EqualTo(0), "일어선 몸이 지형과 겹친 프레임");
            Assert.That(PlayerController.UnstickCount - u0, Is.EqualTo(0), "빼내기가 필요 없었다");
        }

        /// <summary>
        /// 3: 인트로 맵(P01, P02, C01, C02)은 왼쪽 끝에서 오른쪽 끝까지, 다른 맵은 시작 위치에서 8초 동안 웅크린 채 걷다가 0.6초마다 일어선다.
        /// 일어선 몸이 지형과 겹치거나 겹친 채 움직이지 못하는 순간이 있으면 실패. 결과는 Temp/EWBridge/crouch_table.txt.
        /// </summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator R4_3_CrouchWalkAndStand_IntroAndAllMaps()
        {
            yield return Boot("ch8_lab", "ally", st => st.Set("f_light_on"));
            yield return Idle("라비엘 연구실 도착", 60);
            Game.SkipMapEnterEvents = true;   // 지형 검사: 맵 도입 사건을 건너뛴다
            var intro = new System.Collections.Generic.HashSet<string> { "P01", "P02", "C01", "C02" };
            var rows = new System.Collections.Generic.List<string>();
            var bad = new System.Collections.Generic.List<string>();
            foreach (var m in WorldLayout.I.Maps)
            {
                string id = m.id;
                yield return EnterMap(id);
                if (G.CurrentMapId != id || G.Player == null || G.Map == null || G.Map.zeroG) { rows.Add(id + "\t건너뜀 (무중력 또는 이동 실패)"); continue; }
                if (G.InEvent || Cutscene.Running) { rows.Add(id + "\t사건 중이라 건너뜀"); continue; }
                var p = G.Player;
                bool full = intro.Contains(id);
                int unstick0 = PlayerController.UnstickCount, stands = 0, overlaps = 0;
                float startX = p.transform.position.x, maxStuck = 0, stuck = 0, lastX = startX;
                GameInput.Virtual.Hold(Act.Right, true);
                float limit = full ? 40f : 8f, elapsed = 0, phase = 0;
                bool down = true; GameInput.Virtual.Hold(Act.Down, true);
                while (elapsed < limit && G.CurrentMapId == id && p != null && (!full || p.transform.position.x < G.Map.bounds.xMax - 1.5f))
                {
                    elapsed += Time.deltaTime; phase += Time.deltaTime;
                    if (down && phase > 0.6f) { down = false; phase = 0; GameInput.Virtual.Hold(Act.Down, false); stands++; }
                    else if (!down && phase > 0.25f) { down = true; phase = 0; GameInput.Virtual.Hold(Act.Down, true); }
                    if (!p.Crouching && p.BodyOverlapsSolid()) overlaps++;
                    float x = p.transform.position.x;
                    if (Mathf.Abs(x - lastX) < 0.0005f && p.BodyOverlapsSolid()) { stuck += Time.deltaTime; maxStuck = Mathf.Max(maxStuck, stuck); } else stuck = 0;
                    lastX = x;
                    if (G.InEvent || Cutscene.Running) break;
                    yield return null;
                }
                GameInput.Virtual.ReleaseAll();
                if (full && p != null && G.CurrentMapId == id)
                {
                    // 인트로 맵: 끝까지 간 뒤 왼쪽 끝까지 웅크린 채 되돌아온다
                    GameInput.Virtual.Hold(Act.Left, true); GameInput.Virtual.Hold(Act.Down, true); down = true; phase = 0; elapsed = 0;
                    while (elapsed < limit && G.CurrentMapId == id && p != null && p.transform.position.x > G.Map.bounds.xMin + 1.5f)
                    {
                        elapsed += Time.deltaTime; phase += Time.deltaTime;
                        if (down && phase > 0.6f) { down = false; phase = 0; GameInput.Virtual.Hold(Act.Down, false); stands++; }
                        else if (!down && phase > 0.25f) { down = true; phase = 0; GameInput.Virtual.Hold(Act.Down, true); }
                        if (!p.Crouching && p.BodyOverlapsSolid()) overlaps++;
                        float x = p.transform.position.x;
                        if (Mathf.Abs(x - lastX) < 0.0005f && p.BodyOverlapsSolid()) { stuck += Time.deltaTime; maxStuck = Mathf.Max(maxStuck, stuck); } else stuck = 0;
                        lastX = x;
                        if (G.InEvent || Cutscene.Running) break;
                        yield return null;
                    }
                    GameInput.Virtual.ReleaseAll();
                }
                float moved = p != null ? p.transform.position.x - startX : 0;
                int unsticks = PlayerController.UnstickCount - unstick0;
                rows.Add(id + "\t" + (full ? "전 구간 왕복" : "8초") + "\t이동 " + moved.ToString("0.0") + "\t일어서기 " + stands + "\t겹친 채 선 프레임 " + overlaps + "\t겹친 채 멈춤 최대 " + maxStuck.ToString("0.00") + "초\t빼내기 " + unsticks);
                if (overlaps > 0 || maxStuck > 0.6f || unsticks > 0) bad.Add(id);
                yield return Frames(3);
            }
            Game.SkipMapEnterEvents = false;
            File.WriteAllText(Path.Combine(Application.dataPath, "../Temp/EWBridge/crouch_table.txt"), string.Join("\n", rows));
            Debug.Log("[EW] 웅크려 걷기 후 일어서기\n" + string.Join("\n", rows));
            Assert.That(bad, Is.Empty, "일어서다 지형에 끼는 맵: " + string.Join(", ", bad));
        }

        // ============================================================ 4 걸어서 퇴장 (WalkOffScreen)
        /// <summary>퇴장 기록 하나를 검사한다: 강제 종료 없이 8초 안에 끝났고, 멈춘 뒤 걷기 그림이 아니며, 그림 오브젝트가 꺼졌다.</summary>
        static void AssertExited(string id)
        {
            var e = Cutscene.WalkOffLog.LastOrDefault(x => x.id == id);
            Assert.That(e.id, Is.EqualTo(id), id + " 퇴장 기록");
            Debug.Log("[EW] 퇴장 " + id + " " + e.secs.ToString("0.00") + "초 강제=" + e.forced + " 멈춘 그림=" + e.animAfter);
            Assert.That(e.forced, Is.False, id + " 최대 시간 전에 화면 밖으로 나갔다");
            Assert.That(e.secs, Is.LessThan(Cutscene.WalkOffMaxSeconds), id + " 지정 시간 안에 끝났다");
            Assert.That(e.animAfter, Is.Not.EqualTo("Walk").And.Not.EqualTo("Limp").And.Not.EqualTo("Run"), id + " 걷기 그림이 멈췄다");
            var a = Actor.Find(id);
            if (a != null) Debug.Log("[EW] 퇴장 뒤 " + id + " active=" + a.view.gameObject.activeSelf + " sr=" + a.view.sr.enabled + " show=" + G.State.Has("show_" + id) + " hide=" + G.State.Has("hide_" + id) + " exited=" + (a.GetComponent<ActorSpawn>() != null && a.GetComponent<ActorSpawn>().exited) + " map=" + G.CurrentMapId + " pos=" + a.transform.position + " actors=" + UnityEngine.Object.FindObjectsByType<Actor>(FindObjectsSortMode.None).Count(x => x.actorId == id));
            // 퇴장 직후에는 그림 오브젝트가 꺼진다. 연출 뒤 맵을 다시 불러오면 새 인물은 숨김 플래그로 그림이 꺼진 채 나온다
            if (a != null) Assert.That(a.view == null || !a.view.gameObject.activeSelf || !a.view.sr.enabled, Is.True, id + " 그림 오브젝트 비활성화 또는 숨김");
        }

        /// <summary>4: F (부품 전달 뒤, 그물 장면), 관제실을 떠나는 F 와 생존자 넷, 회상 속 꼬마 둘이 화면 밖으로 걸어 나가 비활성화된다.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator R4_4_WalkOffScreen_AllExitScenes()
        {
            Cutscene.WalkOffLog.Clear();
            yield return Boot("ch4_deliver");
            yield return Idle("부품 전달", 120);
            AssertExited("f_shelter");

            Cutscene.WalkOffLog.Clear();
            yield return Boot("ch3_net");
            yield return Idle("그물 장면", 120);
            AssertExited("f_shelter");

            Cutscene.WalkOffLog.Clear();
            yield return Boot("ch5_control");
            yield return Idle("관제실 도착", 120);
            G.RunEvent(StoryEvents.Run(G, "l_card"));
            yield return Until(() => G.State.Has("l_out_done"), 60, "관제실 퇴장");
            yield return Idle("비상구 열쇠", 60);
            foreach (var id in new[] { "f_control", "sv_control", "sv_control_b", "sv_control_c", "sv_control_d" })
                if (Cutscene.WalkOffLog.Any(x => x.id == id)) AssertExited(id);
            Assert.That(Cutscene.WalkOffLog.Any(x => x.id == "f_control"), Is.True, "F 가 관제실 밖으로 걸어 나갔다");
            Assert.That(Cutscene.WalkOffLog.Count(x => x.id.StartsWith("sv_control")), Is.GreaterThanOrEqualTo(1), "생존자들이 따라 나갔다");

            Cutscene.WalkOffLog.Clear();
            yield return Boot("ch8_flash1");
            yield return Until(() => G.State.Has("r_flash1_done") || Cutscene.WalkOffLog.Count >= 2, 120, "회상 1 꼬마 퇴장");
            yield return Idle("회상 1", 120);
            AssertExited("kid1"); AssertExited("kid2");
        }

        // ============================================================ 6 베넬 없는 루트
        /// <summary>6-1: 베넬이 없으면 용액 단계가 모두 빠진다. 준비는 끊긴 전선만, 작전은 전기 충전 뒤 포식자가 분쇄기로 달려든다 (파이프 떨어뜨리기 없음).</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator R4_6_1_Solo_GrinderWithoutSolution()
        {
            yield return Boot("ch5_prep", "flee");
            yield return Idle("분쇄기 홀 (준비)", 60);
            Assert.That(G.State.VenelleIsAlly, Is.False, "베넬 없음");
            foreach (var f in new[] { "k_spray_1", "k_spray_2", "k_spray_3", "k_spray_done", "k_pipes_found", "k_solution_skipped" })
                Assert.That(G.State.Has(f), Is.True, "건너뛴 단계 표시 " + f);
            var sprayPrompts = UnityEngine.Object.FindObjectsByType<Inspect>(FindObjectsSortMode.None).Where(i => i.id != null && i.id.StartsWith("m50_spray") && i.CanInteract(G)).ToList();
            Assert.That(sprayPrompts, Is.Empty, "용액 뿌리기 조사 지점이 보이지 않는다");
            Minigames.HoldCount = 0; Minigames.SlowTimingCount = 0;
            G.RunEvent(StoryEvents.Run(G, "k_wire"));
            yield return Idle("끊긴 전선", 30);
            Assert.That(G.State.Has("k_wire_found"), Is.True);
            // 작전
            yield return Boot("ch5_grinder", "flee");
            yield return Idle("홀", 60);
            MenuList.ScriptedChoices.Enqueue(0);
            G.RunEvent(StoryEvents.Run(G, "m49_008"));
            yield return At("M50", "작전 시작 (파이프 안)");
            yield return Idle("분쇄기 홀 도착", 60);
            Minigames.HoldCount = 0; Minigames.SlowTimingCount = 0;
            bool fallingPipe = false; bool powerBeforeGate = false;
            G.RunEvent(StoryEvents.Run(G, "k_wire_op"));
            float t0 = Time.realtimeSinceStartup;
            while (!G.State.Has("k_grind_done") && Time.realtimeSinceStartup - t0 < 120f)
            {
                if (GameObject.Find("FallingPipe") != null) fallingPipe = true;
                if (Cutscene.CurrentId == "k_gate" && G.State.Has("k_power_done")) powerBeforeGate = true;
                yield return null;
            }
            Assert.That(G.State.Has("k_grind_done"), Is.True, "작전 끝 (진행 막힘 없음)");
            Assert.That(Minigames.SlowTimingCount, Is.EqualTo(0), "파이프 떨어뜨리기 슬로 타이밍 없음");
            Assert.That(fallingPipe, Is.False, "떨어지는 파이프 없음");
            Assert.That(powerBeforeGate, Is.True, "전기 충전 완료 뒤에 차단 문");
        }

        /// <summary>
        /// 6-2: 베넬 없음. 메이린은 화면 밖 위에서 덮쳐 내려오고 (덮치기 전에는 화면 안에 보이지 않는다), 대시 안내가 뜬다.
        /// 놓치면 체력이 줄고 같은 자리에서 다시 덮친다. 대시하면 피하고, 메이린이 착지해 앉았다 일어서고, 루가 팔짝 뛴 뒤 전투가 시작된다. 베넬은 나오지 않는다.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator R4_6_2_Solo_MeilinSwoop_DashDodge()
        {
            yield return Boot("ch7_meilin_solo", "flee");
            int hp0 = G.State.D.lu.hp;
            bool seenEarly = false;
            float t0 = Time.realtimeSinceStartup;
            while (!StoryEvents.MeilinDodgeActive && Time.realtimeSinceStartup - t0 < 60f)
            {
                var m = Actor.Find("meilin");
                if (m != null && m.view != null && m.view.sr != null && m.view.sr.enabled && CameraRig.Main != null && m.view.sr.bounds.min.y < CameraRig.Main.Position.y + CameraRig.Main.HalfH) { if (!seenEarly) Debug.Log("[EW] 메이린 미리 보임 " + m.transform.position + " cut=" + Cutscene.CurrentId + " map=" + G.CurrentMapId + " show=" + G.State.Has("show_meilin") + " t=" + (Time.realtimeSinceStartup - t0)); seenEarly = true; }
                yield return null;
            }
            Assert.That(StoryEvents.MeilinDodgeActive, Is.True, "대시 안내");
            Assert.That(seenEarly, Is.False, "덮치기 전에 메이린이 화면 안에 갑자기 보이지 않는다");
            Assert.That(GameObject.Find("DodgePrompt"), Is.Not.Null, "화면에 대시 키 안내");
            // 1회차: 누르지 않는다 -> 실패
            yield return Until(() => !StoryEvents.MeilinDodgeActive, 5, "1회차 끝");
            Assert.That(StoryEvents.MeilinDodgeFails, Is.EqualTo(1), "놓쳤다");
            Assert.That(G.State.D.lu.hp, Is.LessThan(hp0).And.GreaterThanOrEqualTo(1), "체력이 줄었지만 쓰러지지 않는다");
            // 2회차: 바로 대시
            yield return Until(() => StoryEvents.MeilinDodgeActive, 10, "다시 덮친다");
            yield return null;
            GameInput.Virtual.Tap(Act.Dodge);
            yield return Until(() => !StoryEvents.MeilinDodgeActive, 5, "2회차 끝");
            Assert.That(StoryEvents.MeilinDodgeFails, Is.EqualTo(1), "대시로 피했다");
            var boss = UnityEngine.Object.FindAnyObjectByType<MeilinNotesBoss>();
            yield return Until(() => (boss = UnityEngine.Object.FindAnyObjectByType<MeilinNotesBoss>()) != null && boss.Active, 60, "전투 시작");
            var v = Actor.Find("venelle_m28");
            Assert.That(v == null || v.view == null || !v.view.sr.enabled, Is.True, "베넬은 나오지 않는다");
            Assert.That(G.Companion, Is.Null, "동료 없음");
        }

        /// <summary>대사 순서를 기록한다 (대화창에 다 찍힌 줄).</summary>
        IEnumerator RecordLines(System.Collections.Generic.List<string> lines, Func<bool> until, float timeout)
        {
            float t0 = Time.realtimeSinceStartup; string last = null;
            while (!until() && Time.realtimeSinceStartup - t0 < timeout)
            {
                if (G.UI.dialogue.Open && G.UI.dialogue.CurrentText != last && G.UI.dialogue.CurrentText.Length > 0) { last = G.UI.dialogue.CurrentText; lines.Add(last); }
                yield return null;
            }
        }

        static void AssertOrder(System.Collections.Generic.List<string> lines, params string[] expect)
        {
            int at = -1;
            foreach (var e in expect)
            {
                int i = lines.FindIndex(at + 1, x => x.Contains(e));
                Assert.That(i, Is.GreaterThan(at), "대사 순서: \"" + e + "\" (기록: " + string.Join(" / ", lines) + ")");
                at = i;
            }
        }

        /// <summary>6-3 데려간다: 부축해서 모니터링실(M31)까지 -> 화내며 대사 -> 오른쪽으로 달려 사라짐 -> 백업 없음 -> 다음 맵 혼잣말 -> 라비엘을 만나는 맵(M32).</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator R4_6_3_Solo_Spare_ToRavielMap()
        {
            Cutscene.WalkOffLog.Clear();
            yield return Boot("ch7_meilin_spare", "flee");
            var lines = new System.Collections.Generic.List<string>();
            bool sawPant = false;
            float t0 = Time.realtimeSinceStartup; string last = null;
            while (!(G.CurrentMapId == "M31" && !G.InEvent && !Cutscene.Running && !G.Loading) && Time.realtimeSinceStartup - t0 < 150f)
            {
                if (G.UI.dialogue.Open && G.UI.dialogue.CurrentText != last && G.UI.dialogue.CurrentText.Length > 0) { last = G.UI.dialogue.CurrentText; lines.Add(last); }
                if (Cutscene.CurrentId == "o2_pant") sawPant = true;
                yield return null;
            }
            Debug.Log("[EW] 데려간다 대사\n" + string.Join("\n", lines));
            Assert.That(G.CurrentMapId, Is.EqualTo("M31"), "모니터링실까지 부축해서 이동");
            Assert.That(sawPant, Is.True, "쓰러져 헉헉거림");
            AssertOrder(lines, "어떡하지", "너가 뭔데 날 살려!", "으...!", "진짜 최악이야!", "그, 그렇지만", "......", "......", "그런다고 안 고마워 해!");
            Assert.That(G.State.Has("meilinSpared") && !G.State.Has("meilinKilled") && !G.State.Has("meilin_dead"), Is.True, "세이브 플래그 meilinSpared");
            Assert.That(Cutscene.WalkOffLog.Any(x => x.id == "meilin_carry" && !x.forced), Is.True, "메이린이 오른쪽 끝으로 달려 사라졌다");
            var mc = Actor.Find("meilin_carry");
            Assert.That(mc == null || mc.view == null || !mc.view.gameObject.activeSelf, Is.True, "메이린이 맵에서 사라졌다");
            yield return MonitorAndOnward(lines, "괜찮은거 맞나");
        }

        /// <summary>6-3 죽인다: 다가감 -> 화면 어두워졌다 돌아옴 -> 메이린 없음 -> 백업 없음 -> 다음 맵 "윽.... 정말 하고 싶지 않았어..." -> 라비엘을 만나는 맵(M32).</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator R4_6_3_Solo_Kill_ToRavielMap()
        {
            yield return Boot("ch7_meilin_kill", "flee");
            var lines = new System.Collections.Generic.List<string>();
            bool fadedOut = false;
            float t0 = Time.realtimeSinceStartup; string last = null;
            while (G.CurrentMapId == "M28" && Time.realtimeSinceStartup - t0 < 120f)
            {
                if (G.UI.dialogue.Open && G.UI.dialogue.CurrentText != last && G.UI.dialogue.CurrentText.Length > 0) { last = G.UI.dialogue.CurrentText; lines.Add(last); }
                if (Cutscene.CurrentId == "o2_kill" && G.UI.FadeAlpha > 0.95f) fadedOut = true;
                yield return null;
            }
            Assert.That(fadedOut, Is.True, "화면이 어두워진다 (직접 묘사 없음)");
            AssertOrder(lines, "어떡하지");
            Assert.That(G.State.Has("meilinKilled") && G.State.Has("meilin_dead") && !G.State.Has("meilinSpared"), Is.True, "세이브 플래그 meilinKilled");
            yield return At("M61", "계단");
            yield return Idle("계단", 30);
            G.GoToMap("M31", "start");
            yield return At("M31", "모니터링실");
            yield return Idle("모니터링실", 30);
            yield return MonitorAndOnward(lines, "정말 하고 싶지 않았어");   // 문장 단위 줄바꿈으로 "윽...." 뒤에 줄이 바뀐다
        }

        /// <summary>모니터: 백업 없음 (재생 없음) -> 경보 끄기 -> M64 혼잣말 -> M32 도착.</summary>
        IEnumerator MonitorAndOnward(System.Collections.Generic.List<string> lines, string monologue)
        {
            bool feed = false; bool noBackup = false;
            G.RunEvent(StoryEvents.Run(G, "p_monitor"));
            float t0 = Time.realtimeSinceStartup;
            while ((G.InEvent || Time.realtimeSinceStartup - t0 < 0.5f) && Time.realtimeSinceStartup - t0 < 30f)
            {
                if (GameObject.Find("ReplayFeed") != null) feed = true;
                if (G.UI.dialogue.Open && G.UI.dialogue.CurrentText.Contains("백업된 데이터가 없습니다")) noBackup = true;
                yield return null;
            }
            Assert.That(noBackup, Is.True, "모니터: 백업된 데이터가 없습니다");
            Assert.That(feed, Is.False, "기록 재생 장면이 없다");
            G.RunEvent(StoryEvents.Run(G, "p_console"));
            yield return Idle("경보 끄기", 30);
            G.Player.Teleport(new Vector2(G.Map.bounds.xMax - 0.4f, G.Player.transform.position.y));
            yield return At("M64", "다음 맵");
            bool said = false; string last = null; t0 = Time.realtimeSinceStartup;
            while ((!said || G.InEvent || Cutscene.Running) && Time.realtimeSinceStartup - t0 < 40f)
            {
                if (G.UI.dialogue.Open && G.UI.dialogue.CurrentText != last) { last = G.UI.dialogue.CurrentText; if (last.Replace((char)10, (char)32).Contains(monologue)) said = true; }
                yield return null;
            }
            Assert.That(said, Is.True, "다음 맵에서 루의 혼잣말: " + monologue);
            Assert.That(G.State.Has("q_retch_1"), Is.False, "구역질 장면 없음");
            G.Player.Teleport(new Vector2(G.Map.bounds.xMax - 0.4f, G.Player.transform.position.y));
            yield return At("M32", "라비엘을 만나는 맵");
        }

        // ============================================================ 7 크레딧
        /// <summary>
        /// 7: 최종전 마지막 단계 직후 (폭발) 에서 시작 -> 크레딧이 아래에서 위로 일정한 속도로 올라가 화면 밖으로 나간다 (설정 시간)
        /// -> 콘크리트 아래 엔딩 -> 타이틀로 돌아온다.
        /// </summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator R4_7_FinalBattleEnd_CreditsScroll_ReturnsToTitle()
        {
            yield return Boot("ch10_final_after3");
            yield return Until(() => EndingScreens.CreditsRunning, 120, "크레딧 시작");
            var canvas = GameObject.Find("Credits");
            Assert.That(canvas, Is.Not.Null);
            var text = (RectTransform)canvas.transform.Find("T");
            float canvasH = ((RectTransform)canvas.transform).rect.height;
            float expectSecs = EndingScreens.CreditsDuration(canvas.GetComponent<Canvas>());   // 2026-11-28 6차 7번: 시간 대신 속도로 정한다
            var samples = new System.Collections.Generic.List<(float k, float y)>();
            float t0 = Time.realtimeSinceStartup;
            while (EndingScreens.CreditsRunning)
            {
                if (text != null) samples.Add((EndingScreens.CreditsProgress, text.anchoredPosition.y));
                if (canvas != null) { canvasH = ((RectTransform)canvas.transform).rect.height; expectSecs = EndingScreens.CreditsDuration(canvas.GetComponent<Canvas>()); }   // 캔버스 배율이 적용된 높이 (첫 프레임에는 화면 픽셀이라 다시 잰다)
                yield return null;
            }
            float secs = Time.realtimeSinceStartup - t0;
            Debug.Log("[EW] 크레딧 " + secs.ToString("0.0") + "초 (설정 " + ActionTuning.I.ui.creditsScrollSeconds + ", 기록 " + EndingScreens.LastCreditsSeconds.ToString("0.0") + "), 캔버스 높이 " + canvasH);
            // 6차 7번과 충돌: 4차의 최소 20초 규칙 대신 creditsScrollSpeed (예전 속도의 2배) 로 정한 시간
            Assert.That(EndingScreens.LastCreditsSeconds, Is.InRange(expectSecs - 0.5f, expectSecs + 0.5f), "속도로 정한 시간만큼 스크롤");
            // 일정한 속도: 진행률과 위치가 직선 관계
            var a = samples.First(s => s.k > 0.2f); var b = samples.First(s => s.k > 0.8f);
            foreach (var s in samples.Where(s => s.k > 0.25f && s.k < 0.75f))
            {
                float expect = a.y + (b.y - a.y) * (s.k - a.k) / (b.k - a.k);
                Assert.That(Mathf.Abs(s.y - expect), Is.LessThan(2f), "일정한 속도");
            }
            Assert.That(samples.First().y, Is.LessThanOrEqualTo(1f), "처음에는 화면 아래에서 시작");
            Assert.That(samples.Last().y, Is.GreaterThan(canvasH), "끝에는 글 전체가 화면 위로 나간다");
            yield return Until(() => SceneManager.GetActiveScene().name == G.Config.titleScene && G.State == null, 200, "엔딩 뒤 타이틀");
        }

        /// <summary>1: 앞 테스트가 시간 배율을 바꿔 두고 끝나도 TearDown 뒤에는 1 이다 (이름 순서로 R4_1x_A 다음 R4_1x_B).</summary>
        [UnityTest, Timeout(30000)]
        public IEnumerator R4_1x_A_LeavesTimeScaleDirty()
        {
            yield return Title();
            TimeCtl.Set("test_slow", 0.25f);
            GameInput.AutoAdvance = true;
            Assert.That(Time.timeScale, Is.EqualTo(0.25f));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator R4_1x_B_TimeScaleRestoredAfterTest()
        {
            Assert.That(Time.timeScale, Is.EqualTo(1f), "앞 테스트의 시간 배율이 TearDown 에서 1 로 돌아왔다");
            Assert.That(TimeCtl.Count, Is.EqualTo(0));
            yield return null;
        }
    }
}
