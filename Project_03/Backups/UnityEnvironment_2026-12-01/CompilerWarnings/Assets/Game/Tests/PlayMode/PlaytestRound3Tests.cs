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
    /// 2026-11-27 세 번째 플레이 메모의 막힘과 버그를 자동으로 확인한다. 자동 테스트이며 사람 플레이가 아니다.
    /// 연출을 건너뛰지 않고 (Skip 끔) 대사만 자동으로 넘기며 실제 연출을 끝까지 돌린다.
    /// </summary>
    public class PlaytestRound3Tests
    {
        string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "ew_r3_" + Guid.NewGuid().ToString("N"));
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
            GameInput.AutoAdvance = false; GameInput.Virtual.ReleaseAll(); GameInput.Virtual.Skip = false;
            MenuList.ScriptedChoices.Clear();
            Hazard.ForcePause = false;
            if (Game.I != null) UnityEngine.Object.DestroyImmediate(Game.I.gameObject);
            if (PixelScreen.I != null) UnityEngine.Object.DestroyImmediate(PixelScreen.I.gameObject);
            if (AudioManager.I != null) UnityEngine.Object.DestroyImmediate(AudioManager.I.gameObject);
            GameInput.ClearContexts();
            TimeCtl.ClearAll();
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

        /// <summary>검수 프리셋 상태로 맵에 들어간다 (도착 연출은 실제로 돈다).</summary>
        IEnumerator Boot(string presetId, string venelle = "ally", Action<GameState> extra = null)
        {
            yield return Title();
            var e = WorldLayout.I.Events.First(x => x.id == presetId);
            var d = ReviewMode.BuildPreset(SaveData.NewGame(), e, venelle, out _);
            G.State = new GameState(d, G.Db);
            extra?.Invoke(G.State);
            G.GoToMap(e.map, string.IsNullOrEmpty(e.spawn) ? "start" : e.spawn);
            yield return At(e.map, presetId);
        }

        static Actor Find(string id) => Actor.Find(id);

        // ============================================================ 12 관찰실 녹화 재생 (진행 막힘)
        /// <summary>12: 녹화를 재생하면 녹화 화면 위로 대화창이 보이고, 대사가 끝까지 진행된 뒤 연출이 끝난다 (건너뛰기, 시간 초과 없이).</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R3_12_MonitorReplay_DialogueVisibleAndFinishes()
        {
            yield return Boot("ch7_observation");
            yield return Idle("관찰실 계단 도착");
            G.GoToMap("M31", "start");
            yield return At("M31", "관찰실");
            yield return Idle("관찰실 도착");
            MenuList.ScriptedChoices.Enqueue(0);   // 재생할까? 예
            G.RunEvent(StoryEvents.Run(G, "p_monitor"));
            bool sawFeed = false, sawDialogueAbove = false; int lines = 0; string last = null;
            float t0 = Time.realtimeSinceStartup;
            while (!G.State.Has("p_monitor_seen") && Time.realtimeSinceStartup - t0 < 120f)
            {
                var feed = GameObject.Find("ReplayFeed");
                if (feed != null)
                {
                    sawFeed = true;
                    if (G.UI.dialogue.Open)
                    {
                        int dOrder = G.UI.dialogue.Rect.GetComponentInParent<Canvas>().rootCanvas.sortingOrder;
                        int fOrder = feed.GetComponent<Canvas>().sortingOrder;
                        if (dOrder > fOrder) sawDialogueAbove = true;
                        if (G.UI.dialogue.CurrentText != last) { last = G.UI.dialogue.CurrentText; lines++; }
                    }
                }
                yield return null;
            }
            Assert.That(G.State.Has("p_monitor_seen"), Is.True, "녹화 재생이 끝까지 진행된다");
            Assert.That(sawFeed, Is.True, "녹화 화면이 나왔다");
            Assert.That(sawDialogueAbove, Is.True, "대화창이 녹화 화면 위에 그려진다");
            Assert.That(lines, Is.GreaterThanOrEqualTo(5), "녹화 대사가 여러 줄 진행됐다");
            Assert.That(Cutscene.LastSkipped, Is.False, "건너뛰지 않고 끝났다");
            Assert.That(Cutscene.LastTimedOut, Is.False, "안전장치 시간 초과 없이 끝났다");
            yield return null;
            Assert.That(GameObject.Find("ReplayFeed"), Is.Null, "끝나면 녹화 화면이 닫힌다");
            Assert.That(Vfx.ReplayFeedOrder, Is.LessThan(10));
        }

        /// <summary>12 안전장치: 본문이 끝나지 않아도 정한 시간이 지나면 마무리(finalize)하고 다음으로 넘어간다.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator R3_12_CutsceneTimeout_FinalizesAndMovesOn()
        {
            yield return Title();
            bool fin = false;
            IEnumerator Stuck() { while (true) yield return null; }
            float t0 = Time.realtimeSinceStartup;
            G.StartCoroutine(Cutscene.Play(G, "stuck_test", Stuck(), gg => fin = true, true, 1.5f));
            yield return Until(() => fin, 10, "시간 초과 마무리");
            Assert.That(Time.realtimeSinceStartup - t0, Is.InRange(1.4f, 5f), "정한 시간 뒤에 마무리");
        }

        // ============================================================ 1 컴퓨터 화면 안
        /// <summary>1: 컴퓨터 화면 안 맵(P03, M40)은 방이 모니터 한 화면 크기이고, 루가 어디로 가도 카메라가 가운데에 고정된다.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator R3_1_ComputerScreenMaps_CameraFixedAndRoomFitsScreen()
        {
            yield return Title();
            G.State = new GameState(SaveData.NewGame(), G.Db);
            G.State.Set("op_desktop_land"); G.State.Set("v_fall_done"); G.State.Set("v_security_done");
            foreach (var id in CameraFramingSettings.FixedScreenMaps)
            {
                G.GoToMap(id, "start");
                yield return At(id, "컴퓨터 화면 맵");
                yield return Idle(id);
                yield return null;
                var b = G.Map.bounds;
                var rig = CameraRig.Main;
                Assert.That(b.width, Is.EqualTo(rig.HalfW * 2f).Within(0.01f), id + " 가로가 화면 하나");
                Assert.That(b.height, Is.GreaterThanOrEqualTo(rig.HalfH * 2f - 0.01f), id + " 세로가 화면을 채운다 (방 밖이 보이지 않음)");
                foreach (var corner in new[] { new Vector2(b.xMin + 1f, b.yMin + 1.2f), new Vector2(b.xMax - 1f, b.yMax - 2f), new Vector2(b.xMin + 1f, b.yMax - 2f) })
                {
                    G.Player.Teleport(corner);
                    for (int i = 0; i < 20; i++) yield return null;
                    Assert.That(Vector2.Distance(rig.Position, b.center), Is.LessThan(0.01f), id + " 카메라 고정 (루 위치 " + corner + ")");
                }
            }
        }

        // ============================================================ 2 베넬 첫 만남
        /// <summary>2: 헉헉대는 구간 전에 루가 실제로 앞으로 걸어간다 (시작 위치와 멈춘 위치의 차이).</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator R3_2_VenelleIntro_LuActuallyWalksForward()
        {
            StoryEvents.IntroWalkEnd = float.NaN;
            yield return Boot("ch1_venelle");
            yield return Until(() => !float.IsNaN(StoryEvents.IntroWalkEnd), 60, "걸어가다 멈춰 숨 고르기");
            float moved = StoryEvents.IntroWalkEnd - StoryEvents.IntroWalkStart;
            Debug.Log("[EW] 베넬 첫 만남 걷기: " + StoryEvents.IntroWalkStart + " -> " + StoryEvents.IntroWalkEnd);
            Assert.That(moved, Is.GreaterThan(4.0f), "루가 벽에 끼지 않고 4 넘게 걸었다");
        }

        // ============================================================ 3 승강기 탑승
        /// <summary>3: 베넬은 탑승 위치까지 끌려온 뒤 다시 내려 왼쪽으로 가지 않고 그 자리에 있다 (추락 전까지).</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator R3_3_LiftBoard_VenelleStaysOnLift()
        {
            yield return Boot("ch2_rush");
            yield return Idle("승강장 복도");
            G.State.Set("e_rush_done");
            G.GoToMap("M59", "start");
            yield return At("M59", "승강장");
            Assert.That(G.Companion, Is.Not.Null, "베넬 동행");
            yield return Until(() => G.Companion.Pulling, 30, "베넬이 탑승 위치로");
            yield return Until(() => !G.Companion.Pulling, 10, "탑승 위치 도착");
            float arrived = G.Companion.transform.position.x, minX = arrived;
            while (G.CurrentMapId == "M59" && G.UI.FadeAlpha < 0.5f && G.Companion != null && G.Companion.enabled)
            {
                minX = Mathf.Min(minX, G.Companion.transform.position.x);
                yield return null;
            }
            Debug.Log("[EW] 승강기 베넬: 도착 " + arrived + " 최소 " + minX);
            Assert.That(arrived - minX, Is.LessThan(0.2f), "탑승한 뒤 왼쪽으로 내려가지 않는다");
        }

        // ============================================================ 4 지하 처리소 입구
        /// <summary>4: 처음에는 아주 어둡고 루도 빛나지 않는다. 불을 켜겠다는 대사 뒤 위이잉 소리와 깜빡임 끝에 켜진다.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator R3_4_M20_DarkUntilLuTurnsLightOn()
        {
            AudioManager.History.Clear();
            yield return Boot("ch3_dark");
            yield return Until(() => G.UI.dialogue.Open, 30, "첫 대사");
            var dark = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).First(s => s.name.StartsWith("Darkness"));
            var glow = G.Player.GetComponent<LuDarkGlow>();
            Assert.That(dark.color.a, Is.GreaterThanOrEqualTo(0.9f), "대사 전에는 아주 어둡다");
            Assert.That(glow.Lit, Is.False, "불을 켜기 전에는 루도 빛나지 않는다");
            bool flickerSeen = false, offAfterOn = false, wasOn = false;
            while (Cutscene.Running || G.InEvent)
            {
                if (glow.flickering) { flickerSeen = true; if (glow.Lit) wasOn = true; else if (wasOn) offAfterOn = true; }
                yield return null;
            }
            Assert.That(flickerSeen && offAfterOn, Is.True, "깜빡이며 켜진다 (켜졌다 다시 꺼짐)");
            Assert.That(AudioManager.History, Does.Contain("sfx_gen_whirr"), "위이잉 임시 효과음");
            Assert.That(G.State.Has("f_light_on"), Is.True);
            yield return null; yield return null;
            Assert.That(dark.color.a, Is.LessThan(0.7f), "켜진 뒤에는 방 정의 어둠 (0.55)");
            Assert.That(glow.Lit, Is.True, "켜진 뒤 루가 빛난다 (어둠 규칙 A3)");
            Assert.That(AudioManager.I.Get("sfx_gen_whirr"), Is.Not.Null, "코드로 만든 소리");
        }
    
        static bool Visible(string id) { var a = Actor.Find(id); return a != null && a.gameObject.activeInHierarchy && a.view != null && a.view.sr != null && a.view.sr.enabled && a.view.sr.color.a > 0.5f; }

        // ============================================================ 5 그물 맵 (M17)
        /// <summary>5: 아이들이 화면 안, 베넬은 앉아 있고, 배경 생존자는 연출 중에만 숨고 끝나면 돌아온다. F 는 멈춘 채 말한 뒤 3~4초 걸어온다.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R3_5_NetScene_FramingPosesAndNpcRestore()
        {
            yield return Boot("ch3_net");
            Assert.That(G.CurrentMapId, Is.EqualTo("M17"), "그물 장면은 그물 맵(M17)에서");
            yield return Until(() => G.UI.dialogue.Open, 30, "그물 대사");
            var rig = CameraRig.Main;
            float left = rig.Position.x - rig.HalfW;
            Assert.That(G.Player.transform.position.x - 0.4f, Is.GreaterThan(left + 1.0f), "루가 화면 왼쪽 끝에 잘리지 않는다");
            Assert.That(G.Companion.transform.position.x - 0.4f, Is.GreaterThan(left + 1.0f), "베넬이 화면 왼쪽 끝에 잘리지 않는다");
            Assert.That(G.Companion.HoldPose, Is.EqualTo("SitQuiet"), "베넬도 앉아 있다");
            Assert.That(Visible("rag1") || Visible("rag2"), Is.False, "연출 중에는 배경 생존자를 숨긴다");
            Assert.That(Visible("sv_stick1") && Visible("sv_stick2"), Is.True, "막대 든 생존자 둘");
            Assert.That(Actor.Find("sv_stick1").transform.Find("Body") != null || Actor.Find("sv_stick1").GetComponentsInChildren<Transform>().Any(t => t.name == "HeldStick"), Is.True, "막대 소품");
            var sv1 = Actor.Find("sv1");
            Assert.That(sv1.transform.position.x - G.Player.transform.position.x, Is.GreaterThan(3f), "루 앞 생존자와 거리");
            // F: 걷는 시간
            var f = Actor.Find("f_shelter");
            yield return Until(() => Actor.Find("f_shelter") != null && Visible("f_shelter"), 60, "F 등장");
            f = Actor.Find("f_shelter");
            float lastX = f.transform.position.x, tStart = -1, tEnd = -1;
            bool talkedBeforeWalk = false;
            while (Cutscene.Running && tEnd < 0)
            {
                yield return null;
                if (f == null) break;
                float x = f.transform.position.x;
                if (x < lastX - 0.001f) { if (tStart < 0) { tStart = Time.time; talkedBeforeWalk = G.State != null; } }
                else if (tStart > 0 && Mathf.Abs(x - lastX) < 0.0001f && Time.time - tStart > 0.5f) tEnd = Time.time;
                lastX = x;
            }
            Debug.Log("[EW] F 걷기 " + (tEnd - tStart));
            Assert.That(tEnd - tStart, Is.InRange(2.8f, 4.4f), "F 가 3~4초 걸어온다");
            Assert.That(f.transform.position.x - G.Player.transform.position.x, Is.InRange(1.5f, 3f), "루 앞까지");
            yield return Idle("그물 장면");
            Assert.That(G.State.Has("g2_net_done"), Is.True);
            Assert.That(Visible("rag1") && Visible("rag2"), Is.True, "연출이 끝나면 배경 생존자를 되돌린다");
            Assert.That(Visible("sv_stick1") || Visible("sv_stick2"), Is.False, "연출 중에만 있던 생존자는 숨긴다");
            Assert.That(G.Companion.HoldPose, Is.Null.Or.Empty, "베넬 자세 고정을 푼다");
        }

        // ============================================================ 6 텐트 (M18)
        /// <summary>6: 생존자들은 왼쪽(루와 베넬)을 보고, 막대는 정체 폭로 -> 웅성거림 -> 물러섬 뒤에만 나온다.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R3_6_Tent_FacingAndSticksOnlyAfterMurmur()
        {
            yield return Boot("ch4_tent");
            yield return Until(() => G.UI.dialogue.Open, 30, "회의 대사");
            foreach (var id in new[] { "tent_a", "tent_b", "tent_c", "tent_e" })
            {
                var a = Actor.Find(id);
                Assert.That(a.view.Facing, Is.EqualTo(-1), id + " 왼쪽");
                Assert.That(a.view.sr.flipX, Is.True, id + " 그림이 오른쪽을 보므로 뒤집어 왼쪽을 본다");
                Assert.That(a.view.Current, Is.Not.EqualTo("Guard").And.Not.EqualTo("Windup"), id + " 처음에는 막대를 들지 않는다");
            }
            bool murmurSeen = false, murmurDone = false, stickBeforeMurmurEnd = false, stickSeen = false;
            while (G.CurrentMapId == "M18" && (Cutscene.Running || G.InEvent))
            {
                bool whisper = GameObject.Find("Whispers") != null;
                if (whisper) murmurSeen = true; else if (murmurSeen) murmurDone = true;
                bool stick = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => t.name == "HeldStick");
                if (stick) { stickSeen = true; if (!murmurDone) stickBeforeMurmurEnd = true; }
                yield return null;
            }
            Assert.That(murmurSeen, Is.True, "웅성거림");
            Assert.That(stickSeen, Is.True, "막대를 든다");
            Assert.That(stickBeforeMurmurEnd, Is.False, "막대는 웅성거림과 물러섬이 끝난 뒤에만");
        }

        /// <summary>6.4: 거처(M17)에서 텐트(M18)로는 문이 아니라 오른쪽 끝으로 걸어가면 넘어간다.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator R3_6_ShelterToTent_ByWalkingRightEdge()
        {
            yield return Boot("ch4_deliver");
            yield return Idle("부품 전달");
            Assert.That(UnityEngine.Object.FindObjectsByType<DoorExit>(FindObjectsSortMode.None).Any(d => d.id == "M17.house"), Is.False, "텐트 문 오브젝트가 없다");
            var b = G.Map.bounds;
            G.Player.Teleport(new Vector2(b.xMax - 0.5f, G.Player.transform.position.y));
            yield return At("M18", "오른쪽 끝 -> 텐트");
        }

        // ============================================================ 7 파이프 틈 (M17 -> M60)
        /// <summary>7: "가자" 뒤 베넬이 틈으로 먼저 사라지고 루가 따라 들어간다. 틈 통로는 문이 없고 낮으며, 빛을 켜기 전에는 어둡다. 불이 켜지면 베넬은 앉아 있다.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator R3_7_GapPassage_VenelleFirstDarkThenLightSitting()
        {
            yield return Boot("ch4_night");
            MenuList.ScriptedChoices.Enqueue(0);   // 린든도 싫니? 좋아 (타이틀 메뉴가 가져가지 않게 도착한 뒤에 넣는다)
            Assert.That(G.CurrentMapId, Is.EqualTo("M17"), "텐트 밖 (거처)");
            bool venelleHid = false;
            while (G.CurrentMapId == "M17")
            {
                if (G.Companion != null && (!G.Companion.View.sr.enabled || !G.Companion.View.gameObject.activeSelf) && G.Player.View.sr.enabled) venelleHid = true;   // 5차 1번: 퇴장 도우미는 그림 오브젝트를 끈다
                yield return null;
            }
            Assert.That(venelleHid, Is.True, "베넬이 먼저 틈으로 사라진다");
            yield return At("M60", "틈 통로");
            Assert.That(UnityEngine.Object.FindObjectsByType<DoorExit>(FindObjectsSortMode.None).Length, Is.EqualTo(0), "문이 없다");
            yield return Until(() => G.UI.dialogue.Open && G.UI.dialogue.CurrentText.Length > 0, 30, "틈 대사");
            var dark = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).First(s => s.name.StartsWith("Darkness"));
            var glow = G.Player.GetComponent<LuDarkGlow>();
            Assert.That(dark.color.a >= 0.9f && !glow.Lit, Is.True, "빛을 켜기 전에는 어둡고 루도 빛나지 않는다");
            Assert.That(G.UI.dialogue.CurrentText, Does.Contain("헉"));
            yield return Until(() => glow.Lit && !glow.flickering, 30, "빛 켜기");
            Assert.That(G.Companion.HoldPose, Is.EqualTo("SitQuiet"), "불이 켜지면 베넬은 앉아 있다");
            bool stoodUp = false;
            while (!G.State.Has("j_night_done") && !Visible("kid008_night"))
            {
                if (G.UI.dialogue.Open && G.UI.dialogue.CurrentSpeaker.Contains("베넬") && G.Companion != null && G.Companion.View.Current != "SitQuiet" && G.Companion.View.Current != "Sit") stoodUp = true;
                yield return null;
            }
            Assert.That(stoodUp, Is.False, "앉아서 대화하는 동안 서서 움직이지 않는다");
            Assert.That(G.Map.bounds.height, Is.LessThan(10f), "틈 통로는 낮다");
        }

        // ============================================================ 8 F 의 거래 (M49)
        /// <summary>8: F 목소리에 루가 놀라 008 앞을 막아서고, F 는 파이프에서 걸어와 멈춘 뒤 그들을 보며 말한다 (걷는 동안 대화창 없음).</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R3_8_Report_LuShields008AndFWalksBeforeDialogue()
        {
            yield return Boot("ch5_report");
            yield return Idle("거대 쓰레기 홀");
            G.RunEvent(StoryEvents.Run(G, "m49_008"));
            yield return Until(() => Visible("f_hall"), 60, "F 등장");
            var f = Actor.Find("f_hall");
            float lastX = f.transform.position.x; bool dialogueWhileWalking = false, walked = false;
            float still = 0;
            while (still < 0.25f)
            {
                yield return null;
                float x = f.transform.position.x;
                if (Mathf.Abs(x - lastX) > 0.0005f) { walked = true; still = 0; if (G.UI.dialogue.Open) dialogueWhileWalking = true; }
                else if (walked) still += Time.deltaTime;
                lastX = x;
            }
            yield return Until(() => G.UI.dialogue.Open, 10, "F 대사");
            var k8 = Actor.Find("kid008_hall");
            float lu = G.Player.transform.position.x;
            Assert.That(walked, Is.True, "F 가 파이프에서 걸어 나온다");
            Assert.That(dialogueWhileWalking, Is.False, "대화창은 걷기가 끝난 뒤");
            Assert.That(f.transform.position.x < lu && lu < k8.transform.position.x, Is.True, "루가 F 와 008 사이 (008 을 뒤로 숨김)");
            Assert.That(G.Player.Facing, Is.EqualTo(-1), "루는 F 쪽을 본다");
            Assert.That(f.view.Facing, Is.EqualTo(1), "F 는 아이들을 본다");
            yield return Idle("거래");
            Assert.That(G.State.Has("k_report_done"), Is.True);
        }

        // ============================================================ 9 관제실로 가는 전선 (M50)
        /// <summary>9: 작전 뒤 분쇄기 위로는 위쪽에 걸린 전선을 F 키 전선 타기로 오른다 (저절로 오가는 전기 신호 없음).</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator R3_9_GrinderTop_ByRidingWire()
        {
            yield return Boot("ch5_control");
            G.GoToMap("M50", "start");
            yield return At("M50", "분쇄기 홀");
            yield return Idle("분쇄기 홀");
            Assert.That(UnityEngine.Object.FindObjectsByType<Inspect>(FindObjectsSortMode.None).Any(i => i.id == "m50_wire_up"), Is.False, "옛 자동 전선 조사 없음");
            var line = UnityEngine.Object.FindObjectsByType<PowerLine>(FindObjectsSortMode.None).FirstOrDefault(l => l.id == "line_M50_up_A");
            Assert.That(line, Is.Not.Null, "늘어진 전선");
            Assert.That(line.Connected(G), Is.True, "작전 뒤 연결");
            float y0 = G.Player.transform.position.y;
            G.Player.Teleport(line.transform.position);
            MenuList.ScriptedChoices.Enqueue(0);
            G.RunEvent(line.Interact(G));
            yield return Idle("전선 타기", 30);
            Assert.That(G.Player.transform.position.y - y0, Is.GreaterThan(7f), "분쇄기 위로 올랐다");
            Assert.That(GameObject.Find("GrinderTop"), Is.Not.Null, "분쇄기 위 발판");
        }

        // ============================================================ 10 임시 수용소 (M27)
        /// <summary>10: 감시봇 셋을 엄폐물에 숨어 기다렸다가 지나가면 레이저에 걸리지 않고 출구까지 갈 수 있다 (미리 계산한 안전한 때에만 달린다).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator R3_10_HoldingBlock_PathPastAllDronesExists()
        {
            yield return Boot("ch7_holding", "ally", st => { st.Set("n_choice_done"); st.SetVar("caged", 1); });   // 철창 선택은 이 시험과 무관 (감시봇 경로만)
            yield return Idle("임시 수용소");
            var p = G.Player;
            var covers = UnityEngine.Object.FindObjectsByType<HideSpot>(FindObjectsSortMode.None).Select(h => h.transform.position.x).OrderBy(x => x).ToList();
            Assert.That(covers.Any(x => x > 48f && x < 59f), Is.True, "가장 오른쪽 감시봇 구간에 숨을 곳");
            var drones = UnityEngine.Object.FindObjectsByType<LaserDrone>(FindObjectsSortMode.None).ToList();
            Assert.That(drones.Count, Is.EqualTo(3));
            float speed = ActionTuning.I.player.walk, foot = p.transform.position.y;
            var stops = covers.Where(x => x > p.transform.position.x + 1f).ToList(); stops.Add(61.5f);
            foreach (var target in stops)
            {
                // 안전한 때를 기다린다 (숨어서)
                float waited = 0;
                while (true)
                {
                    float x0 = p.transform.position.x, dist = target - x0, T = dist / (speed * 0.9f) + 0.4f;
                    bool safe = true;
                    foreach (var d in drones)
                    {
                        var s = d.Snapshot();
                        for (float t = 0; t < T && safe; t += 0.02f) { s.Step(0.02f); float lx = Mathf.Min(target, x0 + speed * 0.9f * Mathf.Max(0, t - 0.1f)); if (lx > x0 + 0.4f && lx < target - 0.4f && s.Hits(lx, foot, PlayerController.Height)) safe = false; }
                    }
                    if (safe) break;
                    GameInput.Virtual.Hold(Act.Down, true);
                    yield return null;
                    waited += Time.deltaTime;
                    Assert.That(waited, Is.LessThan(60f), "숨어서 기다리면 지나갈 때가 온다 (" + target + ")");
                    Assert.That(drones.Any(d => d.Tripped), Is.False, "숨은 동안 걸리지 않는다");
                }
                GameInput.Virtual.Hold(Act.Down, false);
                p.ScriptControl = true; p.ScriptSpeed = speed * 0.9f;
                while (p.transform.position.x < target - 0.05f) { p.ScriptMoveX = 1; yield return null; Assert.That(drones.Any(d => d.Tripped), Is.False, "달리는 동안 레이저에 걸리지 않는다 (" + target + ")"); }
                p.ScriptMoveX = 0; p.ScriptControl = false; p.ScriptSpeed = 0;
                if (target < 61f) { GameInput.Virtual.Hold(Act.Down, true); for (int i = 0; i < 10; i++) yield return null; Assert.That(p.HiddenInCover, Is.True, "엄폐물 뒤에 숨었다 (" + target + ")"); }
            }
            GameInput.Virtual.ReleaseAll();
            Assert.That(p.transform.position.x, Is.GreaterThan(61f), "출구 앞까지");
        }

        // ============================================================ 11 메이린 전투 뒤 (M28 -> M61)
        /// <summary>11: 베넬이 뛰어가 루를 들어 올려 오른쪽으로 던지고, 벽에 부딪힌 루는 사라진다. 문 밖에서 쓰러져 있다 일어나 문을 두드린다.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R3_11_Thrown_ThenKnocksOnDoor()
        {
            AudioManager.History.Clear();
            yield return Boot("ch7_meilin_after");
            G.StartCoroutine(ReviewMode.RunAfter(G, "M28", "rv_win"));
            bool lifted = false, vanished = false; float x0 = float.NaN, maxX = float.NegativeInfinity;
            while (G.CurrentMapId == "M28")
            {
                var p = G.Player;
                if (p != null && Cutscene.CurrentId == "o2_down")
                {
                    if (float.IsNaN(x0)) x0 = p.transform.position.x;
                    if (p.AnimOverride == "Lifted") lifted = true;
                    if (!p.View.sr.enabled) { vanished = true; maxX = Mathf.Max(maxX, p.transform.position.x); }
                }
                yield return null;
            }
            Assert.That(lifted, Is.True, "멱살을 잡혀 들린다");
            Assert.That(vanished && maxX > x0, Is.True, "오른쪽으로 던져져 사라진다");
            yield return At("M61", "문 밖");
            bool down = false, knock = false, line = false;
            while (Cutscene.Running || G.InEvent || G.Loading)
            {
                var p = G.Player;
                if (p.AnimOverride == "Down" || p.AnimOverride == "Lie") down = true;
                if (p.AnimOverride == "Knock") knock = true;
                if (G.UI.dialogue.Open && G.UI.dialogue.CurrentText.Contains("괜찮아")) line = true;
                yield return null;
            }
            Assert.That(down && knock && line, Is.True, "쓰러짐 -> 일어나 문 두드림 -> 베넬, 괜찮아?");
            // 2026-11-30: 사운드 설정(SoundBank)이 있으면 두드리는 소리는 code:lu_knock 신호(루 문 두드리는 소리)로 난다. 둘 중 하나는 나야 한다
            Assert.That(AudioManager.History.Contains("sfx_gen_knock") || SoundDirector.FiredTriggers.Contains("code:lu_knock"), Is.True, "문 두드리는 소리");
            Assert.That(G.State.Has("o2_outside_done"), Is.True);
        }

        // ============================================================ 13 관찰실을 나온 직후 (M64)
        /// <summary>13: 맵 가로가 4/5 (36 -> 29) 이고, 지나가는 동안 "으윽" 대화창은 한 번만 나온다.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R3_13_CorridorAfterObservation_ShorterAndRetchOnce()
        {
            yield return Boot("ch7_observation");
            yield return Idle("계단");
            G.State.Set("p_alarm_off");
            G.GoToMap("M64", "start");
            yield return At("M64", "상층 회랑 입구");
            yield return Idle("도착");
            Assert.That(G.Map.bounds.width, Is.EqualTo(29f).Within(0.01f), "가로 29 (36 의 4/5)");
            int ugh = 0; string last = null;
            var p = G.Player;
            float end = G.Map.bounds.xMax - 3f;
            while (p.transform.position.x < end && G.CurrentMapId == "M64")
            {
                if (!G.InEvent && !Cutscene.Running) { p.ScriptControl = true; p.ScriptMoveX = 1; p.ScriptSpeed = 4f; }
                if (G.UI.dialogue.Open && G.UI.dialogue.CurrentText != last) { last = G.UI.dialogue.CurrentText; if (last.Contains("으윽")) ugh++; }
                yield return null;
            }
            p.ScriptMoveX = 0; p.ScriptControl = false;
            Assert.That(G.State.Has("q_stop_done") && G.State.Has("q_retch_1"), Is.True, "멈춰 구역질 (한 번은 몸짓만)");
            Assert.That(ugh, Is.LessThanOrEqualTo(1), "\"으윽\" 대화창은 한 번");
        }

        // ============================================================ 14 승강기 통로 (M65)
        /// <summary>14: 오르는 동안부터 맵이 바뀔 때까지 루가 라비엘 등에 붙어 있고 떨어지지 않는다 (낙하 판정도 걸리지 않는다).</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator R3_14_ShaftClimb_LuStaysOnRaviel()
        {
            yield return Boot("ch9_lift");
            yield return Idle("상층 승강장");
            int rec = PlayerController.OutOfBoundsRecoveries;
            G.State.Set("s_ride_done");
            G.GoToMap("M65", "start");
            yield return At("M65", "승강기 통로 안");
            var rv = Actor.Find("ravielBeast_shaft");
            float worst = 0; int frames = 0; float lastY = float.NaN; bool dropped = false;
            while (G.CurrentMapId == "M65")
            {
                if (Cutscene.CurrentId == "s_climb") frames++;
                if (!Cutscene.Running && frames > 0 && G.Player != null) { if (!float.IsNaN(lastY) && G.Player.transform.position.y < lastY - 0.01f) dropped = true; lastY = G.Player.transform.position.y; }
                if (frames > 2 && Cutscene.CurrentId == "s_climb" && rv != null && G.Player != null) worst = Mathf.Max(worst, Vector3.Distance(G.Player.transform.position, rv.transform.position + StoryEvents.RideOffset));
                yield return null;
            }
            Debug.Log("[EW] 라비엘에서 가장 먼 거리 " + worst);
            Assert.That(frames, Is.GreaterThan(10), "오르기 연출이 돌았다");
            Assert.That(worst, Is.LessThan(0.05f), "끝까지 라비엘 등에 붙어 있다");
            Assert.That(dropped, Is.False, "연출이 끝난 뒤 맵이 바뀔 때까지 떨어지지 않는다");
            Assert.That(PlayerController.OutOfBoundsRecoveries, Is.EqualTo(rec), "떨어짐 복구가 일어나지 않는다");
            yield return At("M37", "5층 복도");
        }

        // ============================================================ 15 라크리모사 (M37)
        /// <summary>15: 맵 가로 1/2 (25), 라크리모사는 카메라 화면 오른쪽 끝 바로 바깥에서 걸어 들어와 화면 안에 멈춘다.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator R3_15_Lacrimosa_EntersFromCameraEdge()
        {
            yield return Boot("ch9_lacrimosa");
            Assert.That(G.Map.bounds.width, Is.EqualTo(25f).Within(0.01f), "가로 25 (50 의 1/2)");
            var lac = Actor.Find("lacrimosa");
            var rig = CameraRig.Main;
            float startX = float.NaN, edgeAtStart = 0, last = lac.transform.position.x;
            while (Cutscene.CurrentId == "t_lac_meet" || G.Loading || !Cutscene.Running && float.IsNaN(startX) && !G.State.Has("t_lac_met"))
            {
                float x = lac.transform.position.x;
                if (float.IsNaN(startX) && x < last - 0.0005f) { startX = last; edgeAtStart = rig.Position.x + rig.HalfW; }
                last = x;
                yield return null;
            }
            Debug.Log("[EW] 라크리모사 시작 " + startX + " 화면 오른쪽 " + edgeAtStart + " 멈춤 " + LacStop());
            Assert.That(float.IsNaN(startX), Is.False, "걸어 들어온다");
            Assert.That(startX - edgeAtStart, Is.InRange(0.1f, 1.6f), "화면 오른쪽 끝 바로 바깥에서 시작");
            yield return Until(() => UnityEngine.Object.FindAnyObjectByType<LacrimosaNotesBoss>() != null && UnityEngine.Object.FindAnyObjectByType<LacrimosaNotesBoss>().Active, 30, "보스전");
            var b = UnityEngine.Object.FindAnyObjectByType<LacrimosaNotesBoss>();
            Assert.That(b.arenaMax, Is.LessThanOrEqualTo(G.Map.bounds.xMax), "전투 범위가 줄인 맵 안");
            Assert.That(lac.transform.position.x, Is.InRange(b.arenaMin, b.arenaMax), "라크리모사가 전투 범위 안");
            Assert.That(UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => t.name.StartsWith("CrowdBot")), Is.EqualTo(0), "보스전에는 경비봇 없음 (B17 유지)");
        }
        static float LacStop() { var a = Actor.Find("lacrimosa"); return a != null ? a.transform.position.x : 0; }
    }
}
