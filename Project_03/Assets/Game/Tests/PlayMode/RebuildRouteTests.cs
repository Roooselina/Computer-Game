using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EW.Tests
{
    /// <summary>
    /// 2026-11-25 스토리 재구성 단계 2: 회색 박스 상태로 실험실부터 엔딩(타이틀 복귀)까지 사건과 맵이 끊기지 않고 이어지는지.
    /// 베넬 분기 셋(초콜릿 / 도망 / 처치)을 각각 끝까지 진행한다. 대사는 자동으로 넘기고 컷신은 건너뛴다(Enter 와 같음).
    /// 걷기, 점프, 전투 조작은 하지 않는다: 사건은 직접 부르고, 보스는 쓰러뜨린 것으로 처리한다 (보스가 이길 수 있는지는 사람이 확인).
    /// 자동 테스트이며 사람이 하는 플레이 확인, 연출 타이밍 판단을 대신하지 않는다.
    /// </summary>
    public class RebuildRouteTests
    {
        string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "ew_route_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.OverrideDirectory = dir;
            GameInput.AutoAdvance = true; GameInput.AutoReadDelay = 0;
            GameInput.Virtual.ReleaseAll(); GameInput.Virtual.Skip = true;
            GameInput.ClearContexts();
            MenuList.ScriptedChoices.Clear();
            TimeCtl.ClearAll();
            Hazard.ForcePause = true;
        }

        [TearDown]
        public void TearDown()
        {
            GameInput.AutoAdvance = false; GameInput.AutoReadDelay = 0;
            GameInput.Virtual.ReleaseAll(); GameInput.Virtual.Skip = false;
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

        Game G => Game.I;
        static string Status()
        {
            var g = Game.I; if (g == null || g.State == null) return "no game";
            return "map=" + g.CurrentMapId + " ctx=" + GameInput.Context + " cut=" + Cutscene.CurrentId + " ev=" + g.InEvent + " load=" + g.Loading + " choice=" + Game.ChoiceOpen;
        }

        /// <summary>2026-11-28 6차 0번 스킵 스윕: 연출을 끝까지(또는 중간에) 보는 경우 시간 제한을 늘린다.</summary>
        internal static float TimeoutScale = 1f;

        static IEnumerator Until(Func<bool> cond, float timeout, string what)
        {
            float t = 0; timeout *= TimeoutScale;
            while (!cond())
            {
                t += Time.unscaledDeltaTime;
                if (t > timeout) Assert.Fail("시간 초과: " + what + " | " + Status());
                yield return null;
            }
        }

        IEnumerator Idle(string what, float timeout = 40f) { yield return Until(() => G != null && !G.InEvent && !G.Loading && !Cutscene.Running && !Game.ChoiceOpen, timeout, what); yield return null; yield return null; }
        IEnumerator At(string map, string what) { yield return Until(() => G.CurrentMapId == map && !G.Loading, 40, what + " (" + map + ")"); yield return Idle(what); }
        IEnumerator Ev(string id) { G.RunEvent(StoryEvents.Run(G, id)); yield return null; yield return Idle("사건 " + id); }
        IEnumerator Go(string map, string spawn = "start") { G.GoToMap(map, spawn); yield return At(map, "이동"); }
        void Pick(params int[] c) { foreach (var x in c) MenuList.ScriptedChoices.Enqueue(x); }
        static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>();

        /// <summary>타이틀의 새 게임: P01 → P02 → P03 → (안내서, 접속 기록) → C01.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator NewGame_FromTitle_ReachesLabThroughPrologue()
        {
            SceneManager.LoadScene("Title");
            yield return Until(() => Game.I != null, 10, "Game 생성");
            yield return null;
            G.NewGame();
            yield return Until(() => G.CurrentMapId == "P03" && !G.Loading, 120, "P03 도착");
            yield return Idle("P03");
            Assert.That(G.State.D.visitedMaps, Does.Contain("P01")); Assert.That(G.State.D.visitedMaps, Does.Contain("P02"));
            G.RunEvent(StoryEvents.Run(G, "pc_guide"));
            yield return Until(() => GuideBook.Open, 5, "안내서 열림");
            for (int i = 0; i < 20 && GuideBook.Open; i++) { yield return new WaitForSecondsRealtime(0.3f); GameInput.Virtual.Tap(Act.Interact); }
            yield return Until(() => !GuideBook.Open && !G.InEvent, 10, "안내서 닫기");
            G.RunEvent(StoryEvents.Run(G, "pc_log"));
            yield return At("C01", "실험실");
            Assert.That(G.State.Has("op_tank_done"), Is.True);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator MapScenePlay_StaysInSelectedMap()
        {
            if (G != null) UnityEngine.Object.DestroyImmediate(G.gameObject);
            SceneManager.LoadScene("C01_TankLab");
            yield return null;
            Game.Ensure();
            yield return Until(() => G != null && G.State != null && G.Player != null, 30, "C01 preview");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("C01_TankLab"));
            Assert.That(G.State.D.visitedMaps, Is.EqualTo(new[] { "C01" }));
            Assert.That(G.InEvent, Is.False);
            Assert.That(UnityEngine.Object.FindObjectsByType<PlayerController>().Length, Is.EqualTo(1));
        }

        [UnityTest, Timeout(900000)] public IEnumerator Route_Chocolate_AllyToEnding() { yield return Route("ally"); }
        [UnityTest, Timeout(900000)] public IEnumerator Route_Flee_SoloToEnding() { yield return Route("flee"); }
        [UnityTest, Timeout(900000)] public IEnumerator Route_Kill_SoloToEnding() { yield return Route("kill"); }

        internal IEnumerator Route(string venelle)
        {
            SceneManager.LoadScene("Title");
            yield return Until(() => Game.I != null, 10, "Game 생성");
            yield return null;
            var d = SaveData.NewGame();
            foreach (var f in new[] { "op_village_done", "op_house_done", "op_desktop_land", "op_desktop_done", "pc_guide_read" }) d.flags.Add(f);
            G.State = new GameState(d, G.Db);
            // ---- 1장: 실험실 -> 격리 복도 (베넬) -> 처치 / 살림 -> 상자 장면
            G.GoToMap("C01", "tank");
            yield return At("C01", "실험실");
            Assert.That(G.State.Has("op_tank_done"), Is.True);
            Assert.That(G.State.Count("chocolate"), Is.EqualTo(2), "주머니의 초콜릿 2개");
            yield return Ev("c01_door");
            yield return At("M58", "격리 실험동 복도 (복원)");
            Assert.That(Facility.AlarmOn, Is.True, "실험실을 나오면 경보등이 돈다 (플레이 메모 B1)");
            Assert.That(Find<TutorialTip>(), Is.Not.Null, "튜토리얼 안내 (B1)");
            G.Player.Teleport(new Vector2(57.4f, G.Player.transform.position.y));   // 복도 끝 출구 칸(57..58)으로 들어간다
            yield return At("M63", "실험동 배선실 (튜토리얼 2)");
            Assert.That(Find<PowerLine>(), Is.Not.Null, "전선 타기 안내용 전선");
            G.Player.Teleport(new Vector2(31.4f, 10.05f));   // 높은 층계 위 출구 칸 (방 아래 여백 4칸이 있어 층계 윗면은 y 10)
            yield return At("C02", "격리 복도");
            var boss = Find<VenelleBoss>();
            Assert.That(boss, Is.Not.Null);
            boss.DebugDamage(999);
            G.Player.Teleport(new Vector2(boss.transform.position.x - 1.2f, boss.transform.position.y));
            if (venelle == "kill") Pick(0); else Pick(1, venelle == "ally" ? 1 : 0);
            G.RunEvent(StoryEvents.VenelleDownedChoice(G, boss));
            yield return Until(() => G.State.Has("c1_done") && !G.Loading, 60, "베넬 결말");
            yield return Idle("베넬 결말");
            if (venelle == "ally") { Assert.That(G.CurrentMapId, Is.EqualTo("M15")); Assert.That(G.State.VenelleIsAlly, Is.True); yield return Go("M48"); }
            else if (venelle == "kill") { Assert.That(G.State.D.venelleState, Is.EqualTo("downed")); yield return Go("M15"); yield return Go("M48"); }
            else { yield return At("M48", "도망"); Assert.That(G.State.D.venelleState, Is.EqualTo("apart")); }
            // ---- 2장: 승강장 복도 -> 승강기 추락 -> 입구 해킹
            Assert.That(G.State.Has("e_alarm"), Is.True);
            yield return Ev("e_lift");
            yield return At("M16", "승강기");
            Assert.That(G.State.Has("e2_crash_done"), Is.True);
            yield return Ev("e2_gate");
            // ---- 3장: 지하 처리소 -> 추격 -> 008 -> 쇠그물과 F
            yield return At("M20", "지하 처리소 1");
            Assert.That(G.State.Has("f_light_on"), Is.True);
            yield return Go("M21"); yield return Go("M22");
            Assert.That(G.State.Has("f2_started"), Is.True);
            yield return Ev("f2_end");
            yield return At("M49", "거대 쓰레기 홀");
            Assert.That(G.State.Has("g_meet_done"), Is.True);
            yield return Go("M17");
            Assert.That(G.State.Has("g2_net_done"), Is.True);
            // ---- 4장: 펌프 부품 -> F 에게 전달 -> 텐트 회의 -> 밤
            yield return Go("M49", "from_pipe");
            yield return Ev("h_brief");
            yield return Go("M50");
            foreach (var part in new[] { "h_part_pump", "h_part_pipe", "h_part_filter" }) yield return Ev(part);
            Assert.That(G.State.Has("h_parts_done"), Is.True);
            yield return Go("M49", "from_grinder");
            yield return Ev("m49_008");
            yield return At("M17", "부품 전달");
            Assert.That(G.State.Has("h2_done"), Is.True);
            // 2026-11-26: M19 삭제. 거처(M17) 오른쪽 문 -> 텐트(M18) -> 쫓겨난 뒤 콘크리트 파이프 아래(M60) 밤 장면
            if (venelle == "ally") Pick(0);   // 린든도 싫니? 좋아.
            yield return Go("M18");
            yield return At("M60", "콘크리트 파이프 아래, 밤");
            Assert.That(G.State.Has("i_tent_done") && G.State.Has("j_night_done"), Is.True);
            if (venelle == "ally") Assert.That(G.State.GetVar("linden_answer"), Is.EqualTo(1));
            // ---- 5장: 분쇄기 준비 -> F 의 거래 -> 분쇄기 -> 관제실 (008 선택) -> 카드키
            yield return Go("M17", "from_house"); yield return Go("M49", "from_pipe"); yield return Go("M50");
            foreach (var e in new[] { "k_spray_1", "k_spray_2", "k_spray_3", "k_wire", "k_pipes" }) yield return Ev(e);
            yield return Go("M49", "from_grinder");
            yield return Ev("m49_008");
            Assert.That(G.State.Has("k_report_done"), Is.True);
            Pick(0);   // 준비 됐어? 예
            G.RunEvent(StoryEvents.Run(G, "m49_008"));
            // 2026-11-26 플레이 메모 B8: 작전 날 분쇄기 홀에 들어가면 포식자를 끌고 배선관까지 가서 상호작용해야 시작한다
            yield return Until(() => G.State.Has("k_ready") && G.CurrentMapId == "M50" && !G.InEvent && !G.Loading, 60, "작전 날 분쇄기 홀");
            Assert.That(G.State.Has("k_grind_started"), Is.False, "들어오자마자 시작하지 않는다");
            yield return Ev("k_wire_op");
            yield return Until(() => G.State.Has("k_grind_done") && G.CurrentMapId == "M50" && !G.InEvent && !G.Loading, 60, "분쇄기 작전");
            Assert.That(GameObject.Find("CorpseStep0"), Is.Null, "늘어진 포식자 계단은 만들지 않는다 (B8)");
            Assert.That(GameObject.Find("GrinderTop"), Is.Not.Null, "전선으로 오른 분쇄기 위 발판");
            yield return Ev("k_glass");   // 2026-11-26: 늘어진 포식자를 밟고 관제실 유리창
            yield return At("M51", "관제실");
            Assert.That(G.State.Has("k_grind_done") && G.State.Count("battery_once") == 1, Is.True);
            Pick(1);   // 초콜릿 건네기
            yield return Ev("l_008");
            Assert.That(G.State.Count("silicone_spray"), Is.EqualTo(1));
            yield return Ev("l_card");
            Assert.That(G.State.Has("has_exit_card") && G.State.Has("venelle_knows_lu"), Is.True);
            // ---- 6장: 비상 계단 -> 숙소 복도 -> (동행) 베넬의 방
            yield return Go("M23"); yield return Go("M24");
            if (venelle == "ally")
            {
                Assert.That(G.State.Has("m_stop_done"), Is.True);
                yield return Ev("m_hack");
                yield return At("M25", "베넬의 방");
                foreach (var e in new[] { "m_clothes", "m_cabinet", "m_letter", "m_photo", "m_bars" }) yield return Ev(e);
                yield return Go("M24", "from_room");
            }
            Assert.That(G.State.Has("m_ready"), Is.True);
            // ---- 7장: 수용소 (도와줌 / 지나감) -> 대기소 -> 실험동 -> 메이린 -> 관찰실
            yield return Go("M27");
            bool help = venelle != "flee";
            Pick(help ? 1 : 0);
            yield return Ev("n_caged");
            yield return Ev("n_holding_exit");
            if (help) { yield return At("M53", "대기소"); Hazard.ForcePause = false; G.Player.GrantInvuln(30f); yield return Until(() => G.State.Has("n2_done") && !G.InEvent, 30, "1분 생존 (테스트에서는 4초)"); Hazard.ForcePause = true; yield return Ev("n2_door"); }
            yield return At("M52", "실험동 복도");
            yield return Go("M28");
            var mei = Find<MeilinNotesBoss>();
            Assert.That(mei, Is.Not.Null, "메이린 보스 시작");
            Assert.That(mei.Active, Is.True, "메이린 전투 중");
            bool solo = venelle != "ally";
            if (solo) Pick(0);   // 2026-11-27 4차 6-3: 베넬 없는 루트는 1차 전투 뒤 죽인다 / 데려간다 (여기서는 죽인다, 데려간다는 PlaytestRound4Tests)
            mei.DebugKill();
            yield return At("M61", "관찰실 계단 (문 밖)");
            yield return Go("M31");
            Assert.That(G.State.D.venelleState, Is.EqualTo("dead"), "어느 루트든 7장에서 베넬이 죽는다 (메이린은 4차 6-3 선택 루트에서 살 수 있다)");
            Assert.That(G.Companion, Is.Null);
            yield return Ev("p_console"); if (!solo) Pick(0); yield return Ev("p_monitor");
            // ---- 8장: 라비엘 (도망) -> 연구실 -> 회상 2편 -> 진실
            yield return Go("M64");   // 2026-11-26 플레이 메모 B14: 라비엘 회랑 앞 복도 (구역질)
            yield return Ev("q_stop");
            yield return Ev("q_retch_1");
            if (solo) Assert.That(G.State.Has("q_meilin_said") && !G.State.Has("q_retch_1"), Is.True, "선택 루트: 혼잣말, 구역질 없음 (4차 6-3)");
            else Assert.That(G.State.Has("q_retch_1"), Is.True, "복도 중간 구역질 (B14)");
            yield return Go("M32");
            Pick(0);
            yield return Ev("c8_meet");
            var beast = Find<RavielBeast>();
            Assert.That(beast, Is.Not.Null, "라비엘 괴물 토끼");
            beast.OnDefeated.Invoke();
            yield return At("M54", "회상 1");
            yield return Go("M62");   // 2026-11-26: 열매와 전단지는 다음 맵
            foreach (var e in new[] { "r_berry_1", "r_berry_2", "r_flyer" }) yield return Ev(e);
            yield return Until(() => G.State.Has("r_truth_done") && G.CurrentMapId == "M33" && !G.Loading, 60, "회상 2 와 진실");
            yield return Idle("진실");
            Assert.That(G.State.RavielIsAlly, Is.True);
            Pick(0);
            yield return Ev("r_files");
            Assert.That(G.State.D.docs, Does.Contain("D_FILE_LU"));
            yield return Ev("r_desk");
            Assert.That(G.State.Count("chocobar"), Is.EqualTo(3));
            // ---- 9장: 폐쇄 -> 비상구 -> 승강기 통로 -> 라크리모사 -> 강림
            yield return Go("M32", "from_room");
            Assert.That(G.State.Has("s_lockdown"), Is.True);
            yield return Go("M56");
            yield return Ev("s_exit");
            yield return Go("M57");
            yield return Ev("s_ride");
            yield return Until(() => G.CurrentMapId == "M65" || G.CurrentMapId == "M37", 30, "승강기 통로 안 (B16)");
            yield return At("M37", "5층 복도");
            Assert.That(G.State.Has("s_climb_done"), Is.True, "승강기 통로 안에서 쇠창살 오르기 (B16)");
            var lac = Find<LacrimosaNotesBoss>();
            Assert.That(lac, Is.Not.Null, "라크리모사 보스 시작");
            Assert.That(lac.LiveSpeakers, Is.EqualTo(3), "스피커 셋");
            lac.DebugKill();
            // ---- 10장: 바이너리 분석기 (한계 방출 1, 2) -> 최종전 (한계 방출 3) -> 크레딧
            yield return At("M40", "바이너리 분석기");
            Assert.That(G.State.D.limitReleases, Is.EqualTo(1));
            var sec = Find<SecurityProgram>();
            Assert.That(sec, Is.Not.Null, "보안 프로그램 전투 시작");
            sec.DebugKill();
            yield return Until(() => G.State.Has("v_security_done") && !G.InEvent, 30, "보안 프로그램 뒤");
            yield return Ev("v_exit");
            yield return At("M44", "최종 홀");
            Assert.That(G.State.D.limitReleases, Is.EqualTo(2));
            var aur = Find<AureliusNotesBoss>();
            Assert.That(aur, Is.Not.Null, "아우렐리우스 보스 시작");
            aur.DebugKill();
            yield return Until(() => aur.Phase == 2 && aur.Active, 30, "2차 전투 (세 아이들) 시작");
            Assert.That(G.State.D.limitReleases, Is.EqualTo(3));
            Assert.That(UiInterference.On, Is.False, "2차 전투는 간섭 없음");
            aur.DebugKill();
            yield return Until(() => aur.Phase == 3 && aur.Active, 30, "3차 전투 (UI 간섭) 시작");
            Assert.That(UiInterference.On && PlayerController.InvertX, Is.True, "이동키 반전, 화면 좁힘");
            aur.DebugKill();
            yield return Until(() => !UiInterference.On, 10, "간섭 되돌림");
            Assert.That(PlayerController.InvertX, Is.False);
            // ---- 11장: 콘크리트 아래 -> 튕긴 효과 -> 타이틀
            yield return Until(() => G.State != null && G.State.Has("x_done"), 120, "엔딩");
            Assert.That(G.State.Has("aurelius_dead") && G.State.Has("ending_seen"), Is.True);
            yield return Until(() => SceneManager.GetActiveScene().name == "Title", 30, "타이틀 복귀");
        }
    }
}
