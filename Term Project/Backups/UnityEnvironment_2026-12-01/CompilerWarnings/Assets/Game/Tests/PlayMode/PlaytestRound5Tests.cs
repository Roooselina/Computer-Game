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
    /// 2026-11-27 다섯 번째 플레이 메모. 자동 테스트이며 사람 플레이가 아니다.
    /// 연출은 자동 진행(대화 자동 넘김)으로 끝까지 재생하고, 매 프레임 상태를 기록해 검사한다.
    /// </summary>
    public class PlaytestRound5Tests
    {
        string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "ew_r5_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.OverrideDirectory = dir;
            GameInput.AutoAdvance = true; GameInput.AutoReadDelay = 0;
            GameInput.Virtual.ReleaseAll(); GameInput.Virtual.Skip = false;
            GameInput.ClearContexts();
            MenuList.ScriptedChoices.Clear();
            TimeCtl.ClearAll();
            Hazard.ForcePause = false;
            Cutscene.WalkOffLog.Clear();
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
            if (!string.IsNullOrEmpty(e.run)) G.StartCoroutine(ReviewMode.RunAfter(G, e.map, e.run));
            yield return At(e.map, presetId);
        }

        /// <summary>한 테스트 안에서 다시 시작할 때: 앞 맵의 연출이 이어 돌지 않게 Game 을 지운다 (TearDown 과 같이).</summary>
        IEnumerator Reboot(string presetId, string venelle = "ally", Action<GameState> extra = null)
        {
            if (Game.I != null) UnityEngine.Object.DestroyImmediate(Game.I.gameObject);
            GameInput.ClearContexts();
            yield return null;
            yield return Boot(presetId, venelle, extra);
        }

        /// <summary>측정값 기록 (Temp/EWBridge/r5_report.txt 에 한 줄씩 덧붙인다. 보고서에 옮겨 적는 값).</summary>
        internal static void Report(string line)
        {
            Debug.Log("[EW] " + line);
            try { Directory.CreateDirectory("Temp/EWBridge"); File.AppendAllText("Temp/EWBridge/r5_report.txt", DateTime.Now.ToString("HH:mm:ss") + " " + line + Environment.NewLine); } catch { }
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        // ============================================================ 1 그물 맵(M17) 베넬 퇴장, 왼쪽 파이프 출구
        /// <summary>1: 008 이 나가달라고 한 뒤 베넬이 왼쪽 파이프로 걸어 들어가 사라지고 (비활성화), 문 오브젝트 없이 파이프 입구가 있고, 틈 통로(M60)로 넘어간다.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R5_1_VenelleEntersLeftPipe_NoDoor_GoesToGap()
        {
            yield return Boot("ch4_night");
            Assert.That(G.CurrentMapId, Is.EqualTo("M17"), "그물 맵 = 생존자 거처 M17");
            var pe = PipeEntrance.Find();
            Assert.That(pe, Is.Not.Null, "왼쪽 파이프 입구 오브젝트");
            Assert.That(UnityEngine.Object.FindObjectsByType<DoorExit>(FindObjectsSortMode.None).Length, Is.EqualTo(0), "M17 에 문 오브젝트가 없다");
            Assert.That(GameObject.Find("Door_M17.pipe"), Is.Null, "옛 왼쪽 문 없음");
            Assert.That(pe.routes.Select(r => r.map).ToArray(), Is.EqualTo(new[] { "M60", "M49" }), "파이프 경로: 밤에는 틈 통로, 평소에는 쓰레기 홀");
            var comp = G.Companion;
            Assert.That(comp, Is.Not.Null, "베넬 동행");
            float minX = float.MaxValue; bool gone = false; float goneAt = -1, t = 0;
            while (G.CurrentMapId == "M17" && t < 150f)
            {
                if (comp != null && comp.View != null && comp.View.gameObject.activeSelf) minX = Mathf.Min(minX, comp.transform.position.x);
                if (!gone && Cutscene.WalkOffLog.Any(x => x.id == "venelle")) { gone = true; goneAt = t; Assert.That(comp.View.gameObject.activeSelf, Is.False, "베넬 그림 오브젝트 비활성화"); }
                t += Time.deltaTime; yield return null;
            }
            Assert.That(gone, Is.True, "베넬 퇴장 기록 (WalkIntoPipe)");
            var e = Cutscene.WalkOffLog.First(x => x.id == "venelle");
            Report("5-1 베넬 파이프 퇴장 " + e.secs.ToString("0.00") + "초 강제=" + e.forced + " 가장 왼쪽 x=" + minX.ToString("0.00") + " 파이프 입구 x=" + pe.mouthX.ToString("0.00") + " 퇴장 시각 " + goneAt.ToString("0.0"));
            Assert.That(e.forced, Is.False, "최대 시간 전에 파이프에 들어갔다");
            Assert.That(minX, Is.LessThan(pe.mouthX + 0.2f), "파이프 입구까지 걸어갔다");
            yield return At("M60", "틈 통로로 진행");
            Assert.That(G.State.Has("i_out_done"), Is.True);
        }

        /// <summary>1: 쫓겨난 밤에 M17 에 다시 들어오면 자동으로 넘어가지 않고, 파이프 입구(조사)나 왼쪽 끝으로 걸어가면 M60 으로 넘어간다. 평소에는 M49.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator R5_1_LeftPipeAndLeftEdgeRoute()
        {
            yield return Boot("ch4_night", "ally", s => s.Set("i_out_done"));
            yield return Idle("M17 도착");
            yield return Frames(20);
            Assert.That(G.CurrentMapId, Is.EqualTo("M17"), "들어오자마자 넘어가지 않는다");
            var pe = PipeEntrance.Find();
            G.RunEvent(pe.Interact(G));
            yield return At("M60", "파이프 입구로 들어감");

            yield return Reboot("ch4_night", "ally", s => s.Set("i_out_done"));
            yield return Idle("M17 도착");
            yield return Frames(10);
            G.Player.transform.position = new Vector3(0.5f, G.Player.transform.position.y, 0);
            yield return At("M60", "왼쪽 끝으로 걸어감");

            yield return Reboot("ch4_night", "ally", s => { s.Set("i_out_done"); s.Set("j_night_done"); });
            yield return Idle("M17 도착");
            Assert.That(PipeEntrance.Find().Resolve(G.State).map, Is.EqualTo("M49"), "밤 뒤에는 쓰레기 홀로");
        }
            // ============================================================ 2 분쇄기 작전 (M50)
        /// <summary>미션 상태 한 장: 목표 문구, 남은 용액 자리, 용액 자리별 상호작용 가능 여부, 미션 단계.</summary>
        string Snap()
        {
            var parts = new System.Collections.Generic.List<string>();
            parts.Add("단계=" + GrinderMission.Get(G.State));
            parts.Add("목표=" + G.UI.hud.Goal);
            parts.Add("남은=" + string.Join(",", GrinderMission.SprayLeft(G.State)));
            for (int i = 1; i <= 3; i++)
            {
                var go = GameObject.Find("Inspect_m50_spray" + i);
                var it = go != null ? go.GetComponent<Inspect>() : null;
                parts.Add("뿌리기" + i + "=" + (it != null && it.enabled && it.CanInteract(G)));
            }
            return string.Join(" | ", parts);
        }

        IEnumerator Die(string what)
        {
            G.OnPlayerDown();
            yield return Until(() => G.Loading, 10, what + " 쓰러짐");
            yield return Until(() => !G.Loading && G.CurrentMapId == "M50" && !G.InEvent && !Cutscene.Running, 60, what + " 되살아남");
            yield return Frames(5);
        }

        IEnumerator DieAndCompare(string stage)
        {
            string before = Snap();
            yield return Die(stage);
            string after = Snap();
            Report("2-1 " + stage + " 전: " + before);
            Report("2-1 " + stage + " 후: " + after);
            Assert.That(after, Is.EqualTo(before), stage + ": 포식자에게 죽고 되살아나도 미션 상태가 같다");
            Assert.That(G.UI.hud.Goal, Does.Not.Contain("펌프"), stage + ": 목표가 펌프 찾기로 바뀌지 않는다");
        }

        /// <summary>2-1: 시작 전, 일부 뿌린 후, 모두 뿌린 후, 분쇄기 도착, 타임어택 중 각각 포식자에게 죽고 되살아나도 목표 문구, 남은 용액 자리, 용액 상호작용이 같다.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator R5_2_1_GrinderMissionStateSurvivesDeath()
        {
            yield return Boot("ch5_prep");
            yield return Idle("분쇄기 홀 준비");
            Assert.That(G.UI.hud.Goal, Does.Contain("용액").And.Contain("남은 곳 3"), "목표는 미션 상태에서 (남은 용액 자리 수)");
            yield return DieAndCompare("시작 전");

            G.RunEvent(StoryEvents.Run(G, "k_spray_1"));
            yield return Until(() => G.State.Has("k_spray_1") && !G.InEvent, 30, "용액 1");
            Assert.That(G.UI.hud.Goal, Does.Contain("남은 곳 2"));
            yield return DieAndCompare("일부 뿌린 후");
            Assert.That(GameObject.Find("AcidPuddle_1"), Is.Not.Null, "뿌린 웅덩이가 되살아난 뒤에도 남아 있다");
            Assert.That(GameObject.Find("AcidPuddle_2"), Is.Null);
            // 되살아난 뒤에도 남은 자리에 뿌릴 수 있다
            G.RunEvent(StoryEvents.Run(G, "k_spray_2"));
            yield return Until(() => G.State.Has("k_spray_2") && !G.InEvent, 30, "되살아난 뒤 용액 2");
            G.RunEvent(StoryEvents.Run(G, "k_spray_3"));
            yield return Until(() => G.State.Has("k_spray_done") && !G.InEvent, 30, "용액 3");
            Assert.That(G.UI.hud.Goal, Does.Contain("전선"), "다 뿌리면 다음 준비 (끊어진 전선)");
            yield return DieAndCompare("모두 뿌린 후");

            // 분쇄기 도착 (작전 날, 포식자를 끌고 배선관 앞까지)
            yield return Reboot("ch5_grinder");
            yield return Idle("홀", 60);
            MenuList.ScriptedChoices.Enqueue(0);
            G.RunEvent(StoryEvents.Run(G, "m49_008"));
            yield return At("M50", "작전 날");
            yield return Idle("작전 날 분쇄기 홀", 60);
            G.Player.Teleport(new Vector2(56.6f, G.Player.transform.position.y));
            yield return Frames(10);
            Assert.That(GrinderMission.Get(G.State), Is.EqualTo(GrinderMission.Stage.Ready));
            yield return DieAndCompare("분쇄기 도착");

            // 타임어택 중
            G.Player.Teleport(new Vector2(57.4f, G.Player.transform.position.y));
            G.RunEvent(StoryEvents.Run(G, "k_wire_op"));
            yield return Until(() => TimeAttack.Running && G.State.Has("k_lure_done") && PredatorPuppet.Current != null, 90, "타임어택 중 (포식자 돌진)");
            string during = "단계=" + GrinderMission.Get(G.State) + " 목표=" + G.UI.hud.Goal;
            yield return Die("타임어택 중");
            string after = "단계=" + GrinderMission.Get(G.State) + " 목표=" + G.UI.hud.Goal;
            Report("2-1 타임어택 중 전: " + during);
            Report("2-1 타임어택 중 후: " + after + " | " + Snap());
            Assert.That(after, Is.EqualTo(during), "타임어택 중 죽어도 작전 단계와 목표가 같다");
            Assert.That(G.State.Has("k_lure_done") && !G.State.Has("k_grind_done"), Is.True, "유인은 끝난 상태, 작전은 다시");
            Assert.That(Snap(), Does.Contain("뿌리기1=False"), "작전 단계에서는 용액 뿌리기 자리가 없다");
            // 다시 하면 유인 연출 없이 끝까지 간다
            G.RunEvent(StoryEvents.Run(G, "k_wire_op"));
            yield return Until(() => G.State.Has("k_grind_done"), 120, "다시 한 작전");
        }

        /// <summary>
        /// 2-2 ~ 2-6: 유인 뒤 베넬이 2초 안에 달려와 "시작하자!" 때 루와 베넬 둘 다 왼쪽을 본다. 용액 발사 3번은 입력 한 번마다 베넬 발사와 루 방전이 함께 나가고
        /// 포식자가 감전되어 밀려났다 다시 다가온다 (점점 느리게). 쓰러짐부터 이어지는 대화까지 매 프레임 시체가 활성화되어 있고 바닥 아래로 내려가지 않으며,
        /// 다 누우면 분쇄기와 약 1칸 간격으로 가로로 눕는다.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator R5_2_2_RunShockCollapseCorpse()
        {
            yield return Boot("ch5_grinder");
            yield return Idle("홀", 60);
            MenuList.ScriptedChoices.Enqueue(0);
            G.RunEvent(StoryEvents.Run(G, "m49_008"));
            yield return At("M50", "작전 날");
            yield return Idle("작전 날 분쇄기 홀", 60);
            float floor = G.Player.transform.position.y;
            G.Player.Teleport(new Vector2(57.4f, floor));
            yield return Frames(5);
            G.Companion.transform.position = new Vector3(47f, floor, 0);   // 베넬이 한참 뒤에 있어도
            G.Companion.ResyncFollow();
            StoryEvents.OpStartLineAt = -1;
            G.RunEvent(StoryEvents.Run(G, "k_wire_op"));
            yield return Until(() => StoryEvents.OpStartLineAt > 0, 90, "시작하자!");
            float toStart = StoryEvents.OpStartLineAt - StoryEvents.OpLureStart;
            Report("2-2 유인 연출 시작 -> \"시작하자!\" " + toStart.ToString("0.00") + "초 (자동 대화 넘김), 베넬 달려 도착 " + StoryEvents.OpVenelleRunSeconds.ToString("0.00") + "초, 방향 루 " + StoryEvents.OpStartFacingLu + " 베넬 " + StoryEvents.OpStartFacingVen);
            Assert.That(StoryEvents.OpVenelleRunSeconds, Is.GreaterThanOrEqualTo(0).And.LessThanOrEqualTo(2f), "베넬 도착 2초 이내");
            Assert.That(StoryEvents.OpStartFacingLu, Is.EqualTo(-1), "시작 때 루는 왼쪽");
            Assert.That(StoryEvents.OpStartFacingVen, Is.EqualTo(-1), "시작 때 베넬은 왼쪽");
            // 전기 공급 중 방향
            yield return Until(() => Cutscene.CurrentId != "k_grind_line", 30, "전기 공급");
            Assert.That(G.Player.Facing, Is.EqualTo(-1), "전기 공급 중 루 왼쪽");
            Assert.That(G.Companion.View.Facing, Is.EqualTo(-1), "전기 공급 중 베넬 왼쪽");

            // 포식자: 돌진 ~ 쓰러짐 ~ 대화 ~ 전선으로 오르기 안내까지 매 프레임
            yield return Until(() => PredatorPuppet.Current != null, 60, "포식자 등장");
            var mon = PredatorPuppet.Current;
            float monFloor = mon.floorY;
            int frames = 0, inactive = 0, below = 0; float worst = 99f; bool sawIdleMotion = false; float lastX = mon.transform.position.x; int approachFrames = 0;
            float lastScaleY = -1; var luTrace = new System.Collections.Generic.List<string>();
            while (!(G.State.Has("k_wire_up_done") && !G.InEvent && !Cutscene.Running))
            {
                if (mon == null) { inactive++; break; }
                frames++;
                if (!mon.gameObject.activeInHierarchy) inactive++;
                float low = mon.LowestY; worst = Mathf.Min(worst, low - monFloor);
                if (low < monFloor - 0.01f) below++;
                if (!mon.collapsed && mon.transform.position.x > lastX + 0.0001f) approachFrames++;
                var torso = mon.transform.Find("Vis/Torso");
                if (torso != null && !mon.collapsed && !mon.approaching && lastScaleY > 0 && Mathf.Abs(torso.localScale.y - lastScaleY) > 0.0001f) sawIdleMotion = true;
                if (torso != null) lastScaleY = torso.localScale.y;
                lastX = mon.transform.position.x;
                if (mon.collapsed && frames % 20 == 0) luTrace.Add((G.Player.transform.position.y - monFloor).ToString("0.00") + "@" + (Cutscene.CurrentId ?? "-") + (G.Player.Frozen ? "F" : "") + (G.Player.Grounded ? "G" : "") + "/top" + (mon.transform.Find("CorpseTop") != null ? (mon.transform.Find("CorpseTop").GetComponent<BoxCollider2D>().bounds.max.y - monFloor).ToString("0.00") + "x" + mon.transform.Find("CorpseTop").GetComponent<BoxCollider2D>().bounds.min.x.ToString("0.0") + "-" + mon.transform.Find("CorpseTop").GetComponent<BoxCollider2D>().bounds.max.x.ToString("0.0") : "none") + "/lux" + G.Player.transform.position.x.ToString("0.0"));
                if (G.State.Has("k_grind_done") && Cutscene.Running && G.UI.dialogue.Open && GameObject.Find("PredatorCorpse") == null) inactive++;
                if (G.CurrentMapId != "M50") break;
                yield return null;
            }
            Report("2-5 루 높이 흐름 " + string.Join(" ", luTrace));
            var log = StoryEvents.ShockLog;
            foreach (var e in log) Report("2-3 발사/방전 " + e.k + ": 루 방전=" + e.lu + " 베넬 발사=" + e.ven + " 감전 횟수=" + e.shocks + " 밀려남=" + e.knock + " 그때 접근 속도=" + e.speed);
            Assert.That(log.Count, Is.EqualTo(3), "용액 발사 3번");
            Assert.That(log.All(e => e.lu && e.ven), Is.True, "입력 한 번에 베넬 발사와 루 방전이 함께");
            Assert.That(log.Select(e => e.shocks).ToArray(), Is.EqualTo(new[] { 1, 2, 3 }), "맞을 때마다 감전 반응");
            Assert.That(log[0].speed > log[1].speed && log[1].speed > log[2].speed, Is.True, "접근 속도가 점점 느려진다");
            Assert.That(log[0].knock < log[2].knock, Is.True, "강도가 점점 세다 (밀려나는 거리)");
            Assert.That(approachFrames, Is.GreaterThan(30), "다가오는 움직임");
            Assert.That(sawIdleMotion, Is.True, "대기 중에도 숨쉬기 움직임");
            Assert.That(mon, Is.Not.Null, "시체가 지워지지 않는다");
            var vb = mon.VisualBounds;
            var b = G.Map.bounds;
            var gl = Marker.Find("grinder_left");
            Assert.That(gl, Is.Not.Null, "분쇄기 왼쪽 표시");
            float grinderLeft = gl.transform.position.x;
            Report("2-5/2-6 시체 검사 프레임 " + frames + ", 비활성 " + inactive + ", 바닥 아래 프레임 " + below + ", 최저점-바닥 최소 " + worst.ToString("0.000")
                + ", 누운 몸 x " + vb.min.x.ToString("0.00") + "~" + vb.max.x.ToString("0.00") + " 높이 " + vb.size.y.ToString("0.00") + ", 분쇄기 왼쪽 " + grinderLeft.ToString("0.00") + " 간격 " + (grinderLeft - vb.max.x).ToString("0.00")
                + ", 루 위치 y-바닥 " + (G.Player.transform.position.y - monFloor).ToString("0.00") + " (전선 타기 전, 쓰러진 몸 위)");
            Assert.That(inactive, Is.EqualTo(0), "쓰러짐 ~ 대화 동안 매 프레임 시체 활성화");
            Assert.That(below, Is.EqualTo(0), "매 프레임 최저점 >= 바닥 윗면");
            Assert.That(vb.size.x, Is.GreaterThan(vb.size.y * 1.8f), "가로로 눕는다");
            Assert.That(grinderLeft - vb.max.x, Is.InRange(0.7f, 1.3f), "분쇄기와 약 1칸 간격");
            Assert.That(G.Player.transform.position.y - monFloor, Is.InRange(1.4f, 1.9f), "루는 쓰러진 몸 위에 서 있다 (밟고 올라가는 다음 연출과 높이가 맞다)");
            Assert.That(G.State.Has("k_grind_done"), Is.True);
        }

        // ============================================================ 3 베넬 모션
        /// <summary>도입 사건 없이 그 맵에 들어간다 (포식자, 연출이 끼어들지 않게).</summary>
        IEnumerator Calm(string presetId, string map, string spawn = "start", bool companion = true)
        {
            yield return Boot(presetId);
            yield return Idle(presetId, 60);
            Game.SkipMapEnterEvents = true;
            G.GoToMap(map, spawn);
            yield return Until(() => G.CurrentMapId == map && !G.Loading && G.Player != null && (!companion || G.Companion != null), 30, map + " 도착");
            yield return Frames(30);
        }

        /// <summary>3 (a), (c): 베넬이 공중(루의 점프 경로 위)에 있을 때 루가 엄폐물에 숨어도, 베넬은 먼저 바닥에 떨어진 뒤 웅크린다 (웅크린 그림인 동안 항상 발이 땅에).
        /// 숨기를 풀면 다시 루를 따라간다.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R5_3_HideInAir_LandsThenHides_ThenFollows()
        {
            yield return Calm("ch5_prep", "M50");
            var p = G.Player; var c = G.Companion;
            var cover = UnityEngine.Object.FindObjectsByType<HideSpot>(FindObjectsSortMode.None).OrderBy(h => h.transform.position.x).First(h => h.transform.position.x > 15f);
            float floor = p.transform.position.y;
            p.Teleport(new Vector2(cover.transform.position.x, floor));
            yield return Frames(5);
            c.transform.position = new Vector3(cover.transform.position.x - 1.2f, floor + 2.6f, 0);   // 루의 점프 경로 위 (공중)
            GameInput.Virtual.Hold(Act.Down, true);
            int hideFrames = 0, crouchInAir = 0, airFrames = 0; float landAt = -1, t = 0;
            while (t < 2.5f)
            {
                if (c.HidingWithLu)
                {
                    hideFrames++;
                    bool crouchPose = c.View.Current == "SitQuiet" || c.View.Current == "Sit";
                    if (!c.OnGround) airFrames++;
                    if (crouchPose && !c.OnGround) crouchInAir++;
                    if (landAt < 0 && c.OnGround) landAt = t;
                }
                t += Time.deltaTime; yield return null;
            }
            Report("3a 공중에서 숨기 시작: 숨은 프레임 " + hideFrames + ", 공중 프레임 " + airFrames + ", 공중에서 웅크린 그림 프레임 " + crouchInAir + ", 착지까지 " + landAt.ToString("0.00") + "초, 마지막 그림 " + c.View.Current);
            Assert.That(p.HiddenInCover, Is.True, "루가 숨었다");
            Assert.That(hideFrames, Is.GreaterThan(30), "베넬도 함께 숨기");
            Assert.That(crouchInAir, Is.EqualTo(0), "공중에서 웅크린 자세가 되지 않는다");
            Assert.That(c.OnGround, Is.True, "숨은 동안 발이 땅에");
            Assert.That(landAt, Is.InRange(0f, 1.0f), "공중이면 먼저 떨어져 착지");
            Assert.That(c.View.Current, Is.EqualTo("SitQuiet").Or.EqualTo("Sit").Or.EqualTo("Idle"), "착지 뒤 숨기 자세");
            // (c) 숨기 해제 -> 따라가기
            GameInput.Virtual.Hold(Act.Down, false);
            yield return Frames(10);
            Assert.That(c.HidingWithLu, Is.False, "숨기 해제");
            float x0 = c.transform.position.x;
            GameInput.Virtual.Hold(Act.Right, true);
            for (float k = 0; k < 2.5f; k += Time.deltaTime) yield return null;
            GameInput.Virtual.Hold(Act.Right, false);
            for (float k = 0; k < 1.5f; k += Time.deltaTime) yield return null;
            float moved = c.transform.position.x - x0;
            Report("3c 숨기 해제 뒤 따라가기: 베넬 이동 " + moved.ToString("0.00") + ", 루와 거리 " + Mathf.Abs(p.transform.position.x - c.transform.position.x).ToString("0.00") + ", 접지 " + c.OnGround + ", 색 알파 " + c.View.sr.color.a.ToString("0.00"));
            Assert.That(moved, Is.GreaterThan(2f), "숨기를 풀면 다시 따라간다");
            Assert.That(c.OnGround, Is.True);
            Assert.That(c.View.sr.color.a, Is.EqualTo(1f).Within(0.01f), "숨기 반투명이 풀린다");
        }

        /// <summary>3 (b): 루가 베넬 위를 지나가 겹친 채 3초 서 있어도 베넬의 방향 전환은 0~1회, 한쪽으로 비켜서 떨지 않는다.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R5_3_OverlapWithLu_NoJitter()
        {
            yield return Calm("ch4_deliver", "M17");
            var p = G.Player; var c = G.Companion;
            float floor = p.transform.position.y;
            // 루가 오른쪽으로 걷다가 왼쪽으로 돌아와 베넬 자리에 겹쳐 선다
            GameInput.Virtual.Hold(Act.Right, true);
            for (float k = 0; k < 1.2f; k += Time.deltaTime) yield return null;
            GameInput.Virtual.Hold(Act.Right, false);
            for (float k = 0; k < 1.2f; k += Time.deltaTime) yield return null;
            float target = c.transform.position.x;
            GameInput.Virtual.Hold(Act.Left, true);
            for (float k = 0; k < 3f && p.transform.position.x > target + 0.05f; k += Time.deltaTime) yield return null;
            GameInput.Virtual.Hold(Act.Left, false);
            p.Teleport(new Vector2(c.transform.position.x, floor));   // 정확히 겹친다
            c.FacingFlips = 0;
            float minGap = 99f, maxGap = 0f; int poseChanges = 0; string lastPose = c.View.Current;
            var xs = new System.Collections.Generic.List<float>();
            for (float k = 0; k < 3f; k += Time.deltaTime)
            {
                float gap = Mathf.Abs(c.transform.position.x - p.transform.position.x);
                if (k > 1.5f) { minGap = Mathf.Min(minGap, gap); maxGap = Mathf.Max(maxGap, gap); xs.Add(c.transform.position.x); }
                if (c.View.Current != lastPose) { poseChanges++; lastPose = c.View.Current; }
                yield return null;
            }
            // 떨림 = x 이동 방향이 뒤집힌 횟수 (비켜서는 한 방향 이동은 떨림이 아니다)
            int reversals = 0; int lastSign = 0;
            for (int i = 1; i < xs.Count; i++) { float d = xs[i] - xs[i - 1]; int sg = d > 0.001f ? 1 : d < -0.001f ? -1 : 0; if (sg != 0) { if (lastSign != 0 && sg != lastSign) reversals++; lastSign = sg; } }
            float jitter = reversals;
            Report("3b 루와 겹쳐 3초: 방향 전환 " + c.FacingFlips + "회, 그림 바뀜 " + poseChanges + "회, 마지막 1.5초 루와 간격 " + minGap.ToString("0.00") + "~" + maxGap.ToString("0.00") + ", 마지막 1.5초 x 이동 방향 뒤집힘 " + reversals + "회, 마지막 위치 이동폭 " + (xs.Count > 1 ? xs.Max() - xs.Min() : 0).ToString("0.000"));
            Assert.That(c.FacingFlips, Is.InRange(0, 1), "방향 전환 0~1회");
            Assert.That(minGap, Is.GreaterThan(0.4f), "한쪽으로 비켜서 있다");
            Assert.That(reversals, Is.EqualTo(0), "비켜설 때 좌우로 떨지 않는다");
            Assert.That(poseChanges, Is.LessThanOrEqualTo(4), "그림이 계속 바뀌지 않는다");
        }

        // ============================================================ 4 바이너리 분석기 회로 탈출
        IEnumerator CircuitPhase()
        {
            yield return Boot("ch10_security_after");
            yield return Until(() => CircuitEscape.I != null && !Cutscene.Running && !G.InEvent, 90, "보안 프로그램 뒤 회로 탈출 시작");
            yield return Frames(5);
        }

        IEnumerator PressAt(CircuitNode n)
        {
            G.Player.Teleport((Vector2)n.transform.position + Vector2.down * 0.9f);
            yield return Frames(8);
            GameInput.Virtual.Tap(Act.Interact);
            yield return Frames(3);
        }

        /// <summary>4: 정답(5F TOP) 회로에 다가가면 강조되고, 상호작용 키로 누르면 루의 대사 뒤 전기가 퍼지며 최종 홀로 탈출한다. 예전 출구 네모칸은 없다.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R5_4_Circuit_Correct_Escapes()
        {
            yield return CircuitPhase();
            var ce = CircuitEscape.I;
            Assert.That(GameObject.Find("Inspect_m40_exit"), Is.Null, "예전 출구 네모칸 (조사) 없음");
            Assert.That(GameObject.Find("NetworkGate"), Is.Null, "예전 네트워크 게이트 없음");
            Assert.That(ce.Nodes.Count, Is.GreaterThanOrEqualTo(15), "회로 노드가 많다");
            Assert.That(ce.Nodes.Count(n => n.correct), Is.EqualTo(1));
            Assert.That(ce.CorrectNode.label, Is.EqualTo("5F TOP"));
            Assert.That(ce.Nodes.Select(n => n.label), Does.Contain("1F").And.Contain("B1").And.Contain("4F"));
            var far = ce.Nodes.First(n => !n.correct && Vector2.Distance(n.transform.position, ce.CorrectNode.transform.position) > 5f);
            G.Player.Teleport((Vector2)far.transform.position + Vector2.down * 0.9f);
            yield return Frames(8);
            Assert.That(ce.CorrectNode.Highlighted, Is.False, "멀리 있으면 강조 없음");
            bool sawLine = false;
            G.Player.Teleport((Vector2)ce.CorrectNode.transform.position + Vector2.down * 0.9f);
            yield return Frames(8);
            Assert.That(ce.CorrectNode.Highlighted, Is.True, "다가가면 강조");
            float left0 = ce.Left;
            GameInput.Virtual.Tap(Act.Interact);
            float t = 0;
            while (G.CurrentMapId == "M40" && t < 60f)
            {
                if (G.UI.dialogue.Open && G.UI.dialogue.CurrentText.Contains("5층 꼭대기 방 회로")) sawLine = true;
                t += Time.deltaTime; yield return null;
            }
            Report("4 정답: 누른 시점 남은 시간 " + left0.ToString("0.0") + "초, 노드 " + ce.Nodes.Count + "개, 대사 봄=" + sawLine + ", 오답 " + ce.WrongPresses + ", 시도 " + ce.Attempts);
            Assert.That(sawLine, Is.True, "\"이건... 5층 꼭대기 방 회로...! 가자!\"");
            yield return At("M44", "최종 홀로 탈출");
            Assert.That(G.State.Has("v_exit_done"), Is.True);
        }

        /// <summary>4: 오답 회로를 누르면 짧은 감전과 약 1초 입력 잠금 (그동안 다시 눌러도 안 먹는다), 잠금이 풀리면 다시 누를 수 있고 진행이 계속된다.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R5_4_Circuit_Wrong_LocksThenRetry()
        {
            yield return CircuitPhase();
            var ce = CircuitEscape.I;
            var wrong = ce.Nodes.First(n => n.label == "4F TOP");
            yield return PressAt(wrong);
            Assert.That(ce.WrongPresses, Is.EqualTo(1), "오답 한 번");
            Assert.That(ce.Locked && G.Player.Frozen, Is.True, "감전: 입력 잠금");
            float lockStart = Time.time;
            GameInput.Virtual.Tap(Act.Interact);
            yield return Frames(5);
            Assert.That(ce.WrongPresses, Is.EqualTo(1), "잠금 중 다시 눌러도 먹지 않는다");
            yield return Until(() => !ce.Locked && !G.Player.Frozen && !G.InEvent, 5, "잠금 풀림");
            float lockLen = Time.time - lockStart;
            Assert.That(ce.Solved, Is.False, "진행 계속 (아직 탈출 전)");
            Assert.That(ce.Left, Is.GreaterThan(0), "제한 시간도 계속");
            var other = ce.Nodes.First(n => n.label == "3F");
            yield return PressAt(other);
            Assert.That(ce.WrongPresses, Is.EqualTo(2), "잠금이 풀리면 다시 누를 수 있다");
            yield return Until(() => !ce.Locked && !G.InEvent, 5, "두 번째 잠금 풀림");
            Report("4 오답: 잠금 약 " + lockLen.ToString("0.00") + "초 (설정 " + CircuitEscapeSettings.WrongLockSeconds + "), 오답 " + ce.WrongPresses + ", 남은 시간 " + ce.Left.ToString("0.0"));
            Assert.That(lockLen, Is.InRange(0.8f, 1.4f), "약 1초");
            yield return PressAt(ce.CorrectNode);
            yield return At("M44", "결국 정답으로 탈출");
        }

        /// <summary>4: 제한 시간 안에 정답을 못 누르면 자폭 연출 뒤 이 단계 처음 자리에서 다시 시작한다 (몇 번이든, 진행 불가 없음).</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R5_4_Circuit_Timeout_RetryAtPoint()
        {
            float keep = CircuitEscapeSettings.Seconds;
            CircuitEscapeSettings.Seconds = 2.5f;
            try
            {
                yield return CircuitPhase();
                var ce = CircuitEscape.I;
                var retry = ce.RetryPos;
                G.Player.Teleport(retry + new Vector2(4f, 2f));   // 다른 곳으로 가 있다
                yield return Until(() => ce.Explosions >= 1 && !G.IsBlockedBy("circuit_boom"), 15, "첫 자폭");
                yield return Frames(5);
                float d1 = Vector2.Distance(G.Player.transform.position, retry);
                Assert.That(ce.Attempts, Is.EqualTo(2), "다시 시작");
                Assert.That(d1, Is.LessThan(0.3f), "재시도 지점에서 시작");
                Assert.That(ce.Left, Is.GreaterThan(1.5f), "제한 시간 새로");
                Assert.That(ce.CorrectNode.CanInteract(G), Is.True, "다시 누를 수 있다");
                yield return Until(() => ce.Explosions >= 2 && !G.IsBlockedBy("circuit_boom"), 15, "두 번째 자폭");
                Assert.That(ce.Attempts, Is.EqualTo(3), "몇 번이든 다시");
                Report("4 시간 초과: 자폭 " + ce.Explosions + "번, 시도 " + ce.Attempts + ", 재시도 지점 거리 " + d1.ToString("0.00"));
                yield return PressAt(ce.CorrectNode);
                yield return At("M44", "정답으로 탈출");
            }
            finally { CircuitEscapeSettings.Seconds = keep; }
        }

        // ============================================================ 5 아우렐리우스 방 도착
        /// <summary>5: 서버 컴퓨터에서 스파크와 함께 튕겨 나와 공중으로 날아가 바닥에 쓰러진 뒤 "악..!" 대사. 대사가 시작되는 프레임에 루는 바닥에 닿아 있고, 그 전에는 공중에 있었다.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R5_5_ThrownFromServer_ThenLine()
        {
            yield return Boot("ch10_final");
            var mk = Marker.Find("floor"); var sv = Marker.Find("server");
            Assert.That(sv, Is.Not.Null, "서버 컴퓨터 표시");
            Assert.That(GameObject.Find("ServerRack"), Is.Not.Null, "벽면 서버 컴퓨터");
            float floor = mk != null ? mk.transform.position.y : 0;
            float maxAir = 0; bool lineSeen = false; float atLineY = -1; bool atLineGround = false; float firstX = float.NaN; int airFrames = 0;
            float t = 0;
            while (!lineSeen && t < 40f)
            {
                var p = G.Player;
                if (p != null)
                {
                    float up = p.transform.position.y - floor;
                    if (float.IsNaN(firstX) && up > 0.5f) firstX = p.transform.position.x;   // 공중에 처음 나타난 자리
                    if (!lineSeen && G.UI.dialogue.Open && G.UI.dialogue.CurrentText.Length > 0)
                    {
                        lineSeen = true; atLineY = up; atLineGround = Mathf.Abs(up) < 0.05f && p.Grounded;
                        Report("5 첫 대사 \"" + G.UI.dialogue.CurrentText + "\" 시작 프레임: 바닥 위 " + up.ToString("0.000") + ", 접지 " + p.Grounded + ", 그 전 공중 최고 " + maxAir.ToString("0.00") + " (공중 프레임 " + airFrames + "), 시작 x " + firstX.ToString("0.0") + " 서버 x " + sv.transform.position.x.ToString("0.0") + " 착지 x " + p.transform.position.x.ToString("0.0"));
                        Assert.That(G.UI.dialogue.CurrentText, Does.Contain("악"), "첫 대사는 \"악..!\"");
                        break;
                    }
                    if (up > 0.5f) airFrames++;
                    maxAir = Mathf.Max(maxAir, up);
                }
                t += Time.deltaTime; yield return null;
            }
            Assert.That(lineSeen, Is.True);
            Assert.That(atLineGround, Is.True, "\"악..!\" 시작 때 바닥에 닿아 있다");
            Assert.That(maxAir, Is.GreaterThan(1.0f), "그 전에는 공중에 있었다");
            Assert.That(airFrames, Is.GreaterThan(5), "공중에서 날아가는 프레임들");
            Assert.That(Mathf.Abs(firstX - sv.transform.position.x), Is.LessThan(2f), "서버 컴퓨터 앞에서 시작");
        }

        // ============================================================ 6 마지막 맵 (M46 콘크리트 아래)
        /// <summary>
        /// 6: 마지막 맵은 M46. 라비엘은 가로로 누워 루 옆(루가 몸 가운데)에 있고, 걸을 수 있는 높이 = 누운 라비엘 두께 + 약 0.5, 핏자국이 많고,
        /// 위쪽은 파이프, 늘어진 전선, 스파크로 차 있다. 루의 발광은 최대 35% 로 흐릿하게 깜빡인다 (켜짐 0.4~1.0초, 꺼짐 0.8~2.0초).
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator R5_6_LastMap_RavielLyingLowCeilingDimGlow()
        {
            var order = WorldLayout.I.Maps.Select(m => m.id).ToList();
            Assert.That(order.Last(), Is.EqualTo("M46"), "배치 데이터의 마지막 맵");
            Assert.That(WorldLayout.I.Get("M46").name, Is.EqualTo("콘크리트 아래"));
            yield return Calm("ch10_final", "M46", "start", false);
            var floorMk = Marker.Find("floor"); var ceilMk = Marker.Find("ceiling");
            Assert.That(floorMk != null && ceilMk != null, Is.True);
            float floor = floorMk.transform.position.y, ceil = ceilMk.transform.position.y;
            var slab = GameObject.Find("CeilingSlab");
            Assert.That(slab, Is.Not.Null);
            float slabBottom = slab.GetComponent<BoxCollider2D>().bounds.min.y;
            var rs = UnityEngine.Object.FindObjectsByType<ActorSpawn>(FindObjectsSortMode.None).First(a => a.actorId == "raviel_end");
            var rav = Actor.Find("raviel_end");
            Assert.That(rav, Is.Not.Null, "라비엘");
            var rsr = rav.view.sr;
            float thick = rs.LyingThickness;
            float walk = slabBottom - floor;
            var lu = G.Player;
            Report("6 마지막 맵 M46 (배치 데이터 마지막, 스토리 x_end 엔딩 맵). 걸을 수 있는 높이 " + walk.ToString("0.000") + " (천장 판 아랫면 - 바닥), 맵 경계 높이 " + G.Map.bounds.height
                + ", 누운 라비엘 보이는 두께 " + thick.ToString("0.000") + " (그림 캔버스 회전 경계 높이 " + rsr.bounds.size.y.ToString("0.000") + ", 길이 " + rsr.bounds.size.x.ToString("0.000") + "), 여유 " + (walk - thick).ToString("0.000")
                + ", 라비엘 회전 " + rav.view.transform.eulerAngles.z.ToString("0") + "도, 루 x " + lu.transform.position.x.ToString("0.00") + " 라비엘 캔버스 x " + rsr.bounds.min.x.ToString("0.00") + "~" + rsr.bounds.max.x.ToString("0.00"));
            Assert.That(Mathf.Abs(walk - (thick + 0.5f)), Is.LessThan(0.02f), "높이 = 누운 두께 + 0.5");
            Assert.That(rsr.bounds.size.x, Is.GreaterThan(rsr.bounds.size.y), "가로로 누움");
            Assert.That(lu.transform.position.x, Is.InRange(rsr.bounds.min.x + 0.3f, rsr.bounds.max.x - 0.3f), "루가 라비엘 몸 옆 (몸 가운데)");
            Assert.That(rsr.bounds.min.y, Is.GreaterThanOrEqualTo(floor - 0.6f), "라비엘이 바닥에");
            int blood = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Count(s => s.name.StartsWith("Blood"));
            int wires = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Count(s => s.name == "HangWire");
            int pipes = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Count(s => s.name == "DecoPipe_H");
            int sparks = UnityEngine.Object.FindObjectsByType<SparkEmitter>(FindObjectsSortMode.None).Count(s => s.name == "SparksTop");
            Report("6 핏자국 " + blood + ", 늘어진 전선 " + wires + ", 가로 파이프 몸통 " + pipes + ", 위쪽 스파크 지점 " + sparks);
            Assert.That(blood, Is.GreaterThanOrEqualTo(30)); Assert.That(wires, Is.GreaterThanOrEqualTo(15)); Assert.That(pipes, Is.GreaterThanOrEqualTo(8)); Assert.That(sparks, Is.GreaterThanOrEqualTo(6));
            // 발광
            var glow = lu.GetComponent<LuDarkGlow>();
            float maxLevel = 0; int samples = 0, onSamples = 0;
            for (float t = 0; t < 10f; t += Time.deltaTime)
            {
                if (glow.Lit) { maxLevel = Mathf.Max(maxLevel, glow.DimLevel); samples++; if (glow.DimLevel > 0.01f) onSamples++; }
                yield return null;
            }
            var log = glow.DimLog;
            var ons = log.Where(x => x.on).Select(x => x.secs).ToList(); var offs = log.Where(x => !x.on).Select(x => x.secs).ToList();
            Report("6 루 발광: 최대 밝기 " + maxLevel.ToString("0.00") + " (설정 " + LuGlowSettings.MaxBrightness + "), 켜짐 " + ons.Count + "번 " + (ons.Count > 0 ? ons.Min().ToString("0.00") + "~" + ons.Max().ToString("0.00") : "-") + "초, 꺼짐 " + offs.Count + "번 " + (offs.Count > 0 ? offs.Min().ToString("0.00") + "~" + offs.Max().ToString("0.00") : "-") + "초, 짧은 깜빡임 " + glow.DimFlickers + "번, 켜진 비율 " + (samples > 0 ? onSamples * 100 / samples : 0) + "%");
            Assert.That(maxLevel, Is.LessThanOrEqualTo(LuGlowSettings.MaxBrightness + 0.001f), "밝지 않다");
            Assert.That(maxLevel, Is.GreaterThan(0.1f), "그래도 켜지기는 한다");
            Assert.That(ons.Count >= 2 && offs.Count >= 2, Is.True, "켜졌다 꺼졌다 반복");
            Assert.That(ons.All(x => x >= 0.38f && x <= 1.05f), Is.True, "켜짐 0.4~1.0초");
            Assert.That(offs.All(x => x >= 0.78f && x <= 2.05f), Is.True, "꺼짐 0.8~2.0초");
        }

}
}
