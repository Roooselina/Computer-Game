using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-25 스토리 재구성 (Notes N~U): 임시 수용소 (지나감 / 도와줌) -> 대기소 1분 생존 -> 실험동 질주 -> 2F-C03 메이린 ->
    /// 봉인과 관찰실 (베넬과 메이린의 마지막) -> 상층 회랑 라비엘 (도망 / 전투) -> 라비엘 연구실과 회상 2편 -> 건물 폐쇄 ->
    /// 비상구 -> 승강기 통로 -> 5층 복도 라크리모사 -> 아우렐리우스 강림.
    /// 보스(메이린, 라비엘 괴물 토끼, 라크리모사)는 지금은 기존 보스 코드를 그대로 쓴다. Notes 패턴으로 바꾸는 것은 단계 3.
    /// 확정 결정: 7장에서 베넬과 메이린은 어느 루트든 같이 죽는다. 메이린 퇴각, 생존 분기는 없다.
    /// </summary>
    public static partial class StoryEvents
    {
        static readonly Dictionary<string, System.Func<Game, IEnumerator>> rebuildB = new Dictionary<string, System.Func<Game, IEnumerator>>
        {
            { "n_caged", HoldingCaged }, { "n_holding_exit", HoldingExit },
            { "n2_door", WaitDoor },
            { "p_climb", g => MeilinChoiceRoute(g.State) ? NoOp() : SayOnce(g, "n_p_climb") }, { "p_enter", g => MeilinChoiceRoute(g.State) ? NoOp() : SayOnce(g, "n_p_enter") },
            { "p_console", ObservationConsole }, { "p_monitor", ObservationMonitor }, { "p_door", SealedDoor },
            { "q_stop", CorridorStop }, { "c8_meet", RavielMeet }, { "rv_raviel_after", ReviewRavielAfter }, { "q_retch_1", g => Retch(g, 1) }, { "q_retch_2", g => Retch(g, 2) },
            { "r_monitor", g => g.Say("n_r_monitor") }, { "r_files", RavielFiles }, { "r_desk", RavielDesk },
            { "r_berry_1", g => Berry(g, 1) }, { "r_berry_2", g => Berry(g, 2) }, { "r_flyer", Flyer },
            { "s_exit", EmergencyExit }, { "s_ride", RideRaviel },
            { "o2_spray", SpraySilicone },
        };

        static IEnumerator OnEnterRebuildB(Game g, string mapId)
        {
            var s = g.State;
            switch (mapId)
            {
                case "M27":
                    ChapterStart(g, "ch7", "ch7_start");
                    s.Set("n_entered");
                    if (s.Once("n_hint_said")) g.MonologueId("n_n_hint", 4f);
                    // 2026-11-26 플레이 메모 B11: 위에서 레이저를 쏘며 날아다니는 감시봇 셋 (엄폐물 13.2, 40.4 뒤에 숨어 지나간다)
                    if (g.Player != null)
                    {
                        float fy = g.Player.transform.position.y;
                        LaserDrone.Spawn(8f, 18f, fy, 0f);
                        LaserDrone.Spawn(36f, 46f, fy, 1.7f);
                        LaserDrone.Spawn(48f, 59f, fy, 3.1f);
                    }
                    break;
                case "M53":
                    s.D.chapterId = "ch7";
                    if (!s.Has("n2_alarm")) { yield return Cutscene.Play(g, "n2_spray", SurviveBody(g), gg => { gg.State.Set("n2_alarm"); gg.State.Set(Facility.AlarmFlag); }); g.Checkpoint("n2_survive"); }   // 6차 0번: 건너뛰어도 경보
                    if (!s.Has("n2_done") && !s.Has("n2_survived")) StartSurvive(g);
                    else if (!s.Has("n2_done")) g.RunEvent(SurviveEnd(g));
                    break;
                case "M52":
                    s.D.chapterId = "ch7";
                    yield return Play(g, "o_run_said", Body(g, "n_o_run"));
                    if (!s.Has("o_run_done")) { StartChase(g, 3.65f, g.Map.bounds.xMax - 3f, new Color(0.25f, 0.28f, 0.35f, 0.25f), 1.28f, "LabWingGuards");   /* 2026-11-30 사운드 설정 문서: 속도 3.4 -> 3.65, 발사 간격 1.6 -> 1.28 */ if (ChaseWall.Current != null) ChaseWall.Current.MakeCrowd(new[] { "droid02", "droid03", "droid01" }, 18); }   // 2026-11-26 플레이 메모 M52: 경비봇 무리
                    break;
                case "M28":
                    s.D.chapterId = "ch7";
                    if (s.Has("o2_meilin_done")) { ShowActor("meilin", false); break; }
                    if (!s.Has("o2_meilin_met"))
                    {
                        ShowActor("meilin", false);   // 2026-11-27 4차 6-2: 등장 연출 전에는 보이지 않는다
                        if (VA(g)) yield return Cutscene.Play(g, "o2_meet", MeilinIntro(g), FinMeilinIntro);
                        else yield return MeilinIntroSolo(g);   // 2026-11-27 4차 6-2: 베넬이 없으면 던지기 대신 대시로 피한다
                    }
                    else { ShowActor("venelle_m28", false); yield return null; }
                    g.SaveNow("o2_meilin_before", false);
                    s.Set("has_spray", s.Count("silicone_spray") > 0);
                    StartMeilin(g);
                    break;
                case "M61":
                    s.D.chapterId = "ch7";
                    if (MeilinChoiceRoute(s)) break;   // 2026-11-27 4차 6-3: 메이린 선택 루트에는 문 두드리기 장면이 없다
                    if (s.Has("o2_sealed") && !s.Has("o2_outside_done")) yield return Play(g, "o2_outside_done", OutsideBody(g));
                    break;
                case "M31":
                    s.D.chapterId = "ch7";
                    break;
                case "M32":
                    if (s.Has("r_truth_done"))
                    {
                        ChapterStart(g, "ch9", "ch9_start");
                        ShowActor("raviel", false); ShowActor("ravielBeast", false);
                        if (!s.Has("s_lockdown"))
                        {
                            yield return Cutscene.Play(g, "s_lockdown", LockdownBody(g), gg => { gg.State.Set("s_lockdown"); gg.State.Set(Facility.AlarmFlag); gg.State.SetVar("s_left", LockdownTimer.Seconds); });
                            g.Checkpoint("s_lockdown");
                        }
                        // 2026-11-26 플레이 메모 M56: 회랑 중간 문까지의 타임어택은 뺐다
                        break;
                    }
                    ChapterStart(g, "ch8", "ch8_start");
                    if (s.Has("c8_duel_done")) { ShowActor("raviel", false); ShowActor("ravielBeast", false); }
                    else if (s.Has("c8_route_chosen")) { ShowActor("raviel", false); ShowActor("ravielBeast", true); yield return null; StartBeast(g); }   // 재시도
                    else { ShowActor("raviel", true); ShowActor("ravielBeast", false); }
                    break;
                case "M33":
                    yield return RavielLabEnter(g);
                    break;
                case "M64":
                    ChapterStart(g, "ch8", "ch8_start");
                    if (MeilinChoiceRoute(s))
                    {
                        // 2026-11-27 4차 6-3: 관찰실 다음 맵에서 루의 혼잣말 (기록 재생이 없으므로 "으윽" 멈춤과 구역질은 없다)
                        yield return Play(g, "q_meilin_said", Body(g, s.Has("meilinSpared") ? "n_q_meilin_spared" : "n_q_meilin_killed"));
                        if (!s.Has("q_stop_done")) s.Set("q_stop_done");
                        break;
                    }
                    if (s.Has("q_stop_done") && g.Map != null) g.Map.limp = true;
                    break;
                case "M54":
                    // 2026-11-26 플레이 메모 M54: 회상 속 라비엘도 다른 아이들 크기로 (루는 MapController.heroScale)
                    foreach (var id in new[] { "raviel_child" }) { var rc = A(id); if (rc != null && rc.view != null) rc.view.transform.localScale = new Vector3(0.75f, 0.75f, 1); }
                    if (!s.Has("r_flash1_done")) yield return Play(g, "r_fb1_talk", Flash1Body(g), gg => { ShowActor("kid1", false); ShowActor("kid2", false); });
                    g.MonologueId("n_r_fb1_hint", 3f);
                    break;
                case "M55":
                    if (!s.Has("r_flash2_done")) yield return Cutscene.Play(g, "r_flash2", Flash2Body(g), gg => gg.State.Set("r_flash2_done"));
                    yield return g.LoadMap("M33", "table");
                    break;
                case "M56":
                    s.D.chapterId = "ch9";
                    if (s.Has("s_lockdown") && !s.Has("s_exit_denied")) SpawnMachines(g);
                    break;
                case "M65":
                    s.D.chapterId = "ch9";
                    if (g.Companion != null) g.Companion.gameObject.SetActive(false);
                    yield return ShaftClimb(g);
                    break;
                case "M57":
                    s.D.chapterId = "ch9";
                    yield return Play(g, "s_lift_said", LiftShaftBody(g), gg => { ShowActor("raviel_lift", false); ShowActor("ravielBeast_lift", true); if (gg.Companion != null) gg.Companion.gameObject.SetActive(false); });   // 6차 0번
                    ShowActor("ravielBeast_lift", true);
                    break;
                case "M37":
                    s.D.chapterId = "ch9";
                    if (s.Has("t_lac_done")) { ShowActor("lacrimosa", false); break; }
                    if (g.Companion != null) g.Companion.gameObject.SetActive(false);   // 라비엘은 후방에서 경비봇을 막는다
                    if (!s.Has("t_lac_met")) yield return Cutscene.Play(g, "t_lac_meet", LacMeet(g), gg => { gg.State.Set("t_lac_met"); ShowActor("raviel_t", false); ActorSpawn.Reveal("lacrimosa"); });
                    ActorSpawn.Reveal("lacrimosa");
                    g.SaveNow("t_lac_before", false);
                    StartLacrimosa(g);
                    break;
            }
        }

        // ============================================================ N 임시 수용소 (M27)
        static IEnumerator HoldingCaged(Game g)
        {
            var s = g.State;
            if (s.Has("n_choice_done")) yield break;
            yield return Cutscene.Play(g, "n_caged", CagedBody(g), gg => ShowActor("caged_voice", true));   // 6차 0번: 본문에서만 켜던 목소리 (건너뛰어도 같은 끝 상태)
            yield return g.AskEx("n_n_caged2", null, true);
            bool help = g.LastChoice == 1;
            s.SetVar("caged", help ? 2 : 1);
            s.Set("n_choice_done");
            yield return Cutscene.Play(g, "n_caged_after", Body(g, VS(g, help ? "n_n_help" : "n_n_pass")), null);
            g.Checkpoint("n_choice");
        }

        static IEnumerator CagedBody(Game g)
        {
            yield return Lock(g);
            ShowActor("caged_voice", true);
            yield return g.Say("n_n_caged");
            // 무시하고 지나가려 하자 다급하게
            yield return Cutscene.LuMove(g, LuPos(g).x + 1.2f, 2.4f, "Walk", 1.2f);
            g.Player.SetFacing(-1);
        }

        static IEnumerator HoldingExit(Game g)
        {
            var s = g.State;
            if (!s.Has("n_choice_done")) { yield return g.Say("n_wait"); yield break; }
            yield return g.LoadMap(s.GetVar("caged") == 2 ? "M53" : "M52", "start");
        }

        // ============================================================ N2 대기소 (M53): 1분 생존은 단계 3
        static IEnumerator SurviveBody(Game g)
        {
            yield return Lock(g);
            yield return g.Say(VS(g, "n_n2_spray"));
            Sfx.Play("sfx_discharge_big", 0.8f); Cutscene.Shake(0.15f, 0.4f);
            g.State.Set(Facility.AlarmFlag);
            Sfx.Play("sfx_alarm", 0.9f);
            yield return g.Say("n_n2_alarm");
        }

        /// <summary>1분 버티기 (경비원이 몰려온다). 끝나면 통제 컴퓨터로 철창을 연다.</summary>
        static void StartSurvive(Game g)
        {
            float floor = g.Player != null ? g.Player.transform.position.y : 0;
            var w = SurviveWaves.Begin(new Vector2(43f, floor), new Vector2(38f, floor));
            g.StartCoroutine(WaitSurvive(g, w));
        }

        static IEnumerator WaitSurvive(Game g, SurviveWaves w)
        {
            while (w != null && !w.Done) yield return null;
            if (w == null) yield break;   // 쓰러져 다시 시작했다
            g.State.Set("n2_survived");
            g.RunEvent(SurviveEnd(g));
        }

        static IEnumerator SurviveEnd(Game g)
        {
            yield return Cutscene.Play(g, "n2_open", OpenBody(g), gg => gg.State.Set("n2_done"));
            g.Checkpoint("n2_done");
        }

        static IEnumerator OpenBody(Game g)
        {
            yield return Lock(g);
            Sfx.Play("sfx_pc_beep", 0.8f); Sfx.Play("sfx_door_slide", 0.9f);
            yield return g.Say(VS(g, "n_n2_open"));
            yield return g.Say("n_n2_broadcast");
        }

        static IEnumerator WaitDoor(Game g)
        {
            var s = g.State;
            if (!s.Has("n2_done")) yield break;
            yield return Play(g, "n2_door_done", Body(g, "n_n2_door"));
            s.Set(Facility.AlarmFlag, false);
            yield return g.LoadMap("M52", "start");
        }

        // ============================================================ O2 2F-C03 메이린 (M28)
        static IEnumerator MeilinIntro(Game g)
        {
            var p = g.Player;
            yield return Lock(g);
            yield return g.Say(VS(g, "n_o2_in"));
            // 베넬이 루를 반대편 벽으로 던진다 -> 바늘이 꽂힘
            // 2026-11-26 플레이 메모 B12: 던지기와 메이린 낙하는 지문 박자(meilindrop)에서. 루는 발로 착지해 서 있다 (예전에는 바닥에 뻗었다)
            ShowActor("venelle_m28", !VA(g));
            ShowActor("meilin", true);
            if (p != null) { p.Frozen = false; p.AnimOverride = "Idle"; }
            yield return g.Say("n_o2_meilin");
        }

        static void FinMeilinIntro(Game g)
        {
            g.State.Set("o2_meilin_met");
            g.State.Set("m28_glass_cracked");   // 2026-11-30: 바늘이 유리를 깨는 장면을 건너뛰어도 유리 크랙은 남는다
            ShowActor("venelle_m28", !VA(g));
            ShowActor("meilin", true);
            A("meilin")?.view?.Face(1);
            if (g.Companion != null && g.Companion.HoldPose == "Idle")
            {
                g.Companion.HoldPose = null;
                g.Companion.ResyncFollow();
            }
        }

        static void StartMeilin(Game g)
        {
            var a = A("meilin");
            if (a == null) return;
            var b = a.GetComponent<MeilinNotesBoss>(); if (b == null) b = a.gameObject.AddComponent<MeilinNotesBoss>();
            b.bossName = "메이린"; b.bodyHeight = 1.6f;
            b.floorY = M("floor", Vector2.zero).y;
            b.arenaMin = M("arena0", new Vector2(3, 0)).x; b.arenaMax = M("arena1", new Vector2(40, 0)).x;
            b.maxHp = 40;
            b.OnDefeated = () => g.RunEvent(MeilinDown(g));
            b.Activate();
            if (SoundDirector.Active)
                SoundDirector.I?.PlayChannel("bgm", "bgm_meilin_battle", true, fadeIn: 0.3f);
        }

        /// <summary>실리콘 스프레이 (008 의 선물): 루 앞 바닥에 뿌리면 메이린이 롤러로 지나갈 때 미끄러진다.</summary>
        static IEnumerator SpraySilicone(Game g)
        {
            var s = g.State;
            var b = Object.FindAnyObjectByType<MeilinNotesBoss>();
            if (b == null || !b.Active || !s.UseItem("silicone_spray")) yield break;
            float x = LuPos(g).x + g.Player.Facing * 2f;
            b.SetSlick(x - 2f, x + 2f);
            s.Set("has_spray", s.Count("silicone_spray") > 0);
            s.Set("o2_spray_used");
            var t = b.FloorTele(x - 2f, x + 2f, b.floorY, new Color(0.6f, 0.9f, 1f, 0.5f), null, 0.06f);
            Sfx.Play("sfx_acid", 0.6f, 1.5f);
            g.UI.Toast("실리콘 스프레이를 뿌렸다", 1.5f);
        }

        /// <summary>메이린을 쓰러뜨린 뒤: 버튼 -> 경보 -> 기관총과 1분 타이머 -> 베넬이 루를 문 밖으로 던지고 문을 고장낸다.</summary>
        static IEnumerator MeilinDown(Game g)
        {
            if (!VA(g)) { yield return MeilinDownSolo(g); yield break; }   // 2026-11-27 4차 6-3
            yield return Cutscene.Play(g, "o2_down", MeilinDownBody(g), FinMeilinDown);
            yield return g.LoadMap("M61", "outside");   // 2026-11-26: 문 밖 계단 맵 (관찰실과 나눔)
        }

        static IEnumerator MeilinDownBody(Game g)
        {
            yield return Lock(g);
            var b = Object.FindAnyObjectByType<MeilinNotesBoss>(); if (b != null) b.Stop();
            ShowActor("venelle_m28", true);
            if (g.Companion != null && VA(g)) g.Companion.gameObject.SetActive(false);
            Sfx.Play("sfx_alarm", 1f);
            g.State.Set(Facility.AlarmFlag);
            Cutscene.Parallel(g, g.UI.Flash(new Color(1f, 0.15f, 0.1f), 0.25f * FlashK, 0.5f));
            yield return g.Say("n_o2_down");
            Sfx.Play("sfx_door_bang", 1f); Cutscene.Shake(0.15f, 0.3f);
            yield return g.UI.Fade(1f, 0.4f);
        }

        static void FinMeilinDown(Game g)
        {
            var s = g.State;
            s.Set("o2_meilin_done"); s.Set("o2_sealed");
            s.Set(Facility.AlarmFlag); ShowActor("venelle_m28", true);   // 6차 0번: 본문에서만 켜던 경보와 베넬 (건너뛰어도 같은 끝 상태)
            var b = Object.FindAnyObjectByType<MeilinNotesBoss>(); if (b != null) { b.Stop(); Object.Destroy(b); }
            // 베넬은 문 안에 남는다. 어느 루트든 여기서 메이린과 같이 죽는다 (관찰실 모니터로 확인 가능).
            s.D.venelleState = "dead"; s.D.venelle.state = "dead"; s.D.venelleDeathScene = "c7_observation";
            s.Set("venelle_dead"); s.Set("meilin_dead");
            if (g.Companion != null) { Object.Destroy(g.Companion.gameObject); g.Companion = null; }
            s.Reward("o2_meilin", ActionTuning.I.expSection * 2);
            g.SaveNow("o2_after", false);
        }

        // ============================================================ 2026-11-27 4차 6-2, 6-3: 베넬 없는 루트의 메이린
        /// <summary>대시 회피 제한 시간 (초). 기본 1.2.</summary>
        public static float MeilinDodgeWindow = 1.2f;
        /// <summary>테스트용: 회피 실패 횟수, 회피 안내가 떠 있는가, 덮치기 시작 전에 메이린이 화면 안에 보인 적이 있는가.</summary>
        public static int MeilinDodgeFails; public static bool MeilinDodgeActive; public static bool MeilinSeenBeforeSwoop;
        /// <summary>메이린 선택(죽인다 / 데려간다) 루트인가.</summary>
        public static bool MeilinChoiceRoute(GameState s) => s != null && (s.Has("meilinSpared") || s.Has("meilinKilled"));
        static IEnumerator NoOp() { yield break; }

        static IEnumerator MeilinIntroSolo(Game g)
        {
            MeilinDodgeFails = 0; MeilinSeenBeforeSwoop = false;
            yield return Cutscene.Play(g, "o2_meet", MeilinIntroSoloLines(g), gg => { ShowActor("venelle_m28", false); });
            // 대시 회피는 컷신 밖 (건너뛰기로 지나가지 않는다)
            yield return MeilinSwoopDodge(g);
            yield return Cutscene.Play(g, "o2_meet_land", MeilinLandSolo(g), FinMeilinIntroSolo);
        }

        static IEnumerator MeilinIntroSoloLines(Game g)
        {
            yield return Lock(g);
            ShowActor("venelle_m28", false);
            ShowActor("meilin", false);
            yield return g.Say("n_o2_in_solo");
        }

        static bool MeilinVisibleOnScreen(Actor m)
        {
            var rig = CameraRig.Main; if (m == null || rig == null || m.view == null || m.view.sr == null || !m.view.sr.enabled) return false;
            var bb = m.view.sr.bounds;
            return bb.min.y < rig.Position.y + rig.HalfH && bb.max.x > rig.Position.x - rig.HalfW && bb.min.x < rig.Position.x + rig.HalfW;
        }

        /// <summary>
        /// 메이린이 화면 위 바깥에서 루가 서 있는 자리로 덮쳐 내려온다. 화면에 대시 키 안내가 뜨고 MeilinDodgeWindow 안에 대시하면 피한다.
        /// 놓치면 체력이 조금 줄고 (1 아래로는 내려가지 않는다) 메이린이 다시 위로 뛰어올랐다가 같은 자리에서 다시 덮친다 (몇 번이든).
        /// </summary>
        static IEnumerator MeilinSwoopDodge(Game g)
        {
            var p = g.Player;
            var rig = CameraRig.Main;
            // 화면 위 바깥으로 먼저 옮긴 뒤 보이게 한다 (제자리에서 한 프레임 보이지 않게)
            // 숨겨진 인물은 Actor.Find 로 찾지 못하므로 배치 오브젝트(ActorSpawn)를 옮긴다
            if (p != null)
                foreach (var sp in Object.FindObjectsByType<ActorSpawn>(FindObjectsInactive.Include))
                    if (sp.actorId == "meilin") sp.transform.position = new Vector3(p.transform.position.x, (rig != null ? rig.Position.y + rig.HalfH : p.transform.position.y + 6f) + 2.2f, 0);
            ShowActor("meilin", true);
            Actor m;
            yield return null;
            m = A("meilin");
            if (p == null || m == null) yield break;
            StageBeat.BreakMeilinGlass(g);
            p.ScriptControl = true; p.ScriptMoveX = 0;
            int attempt = 0;
            while (true)
            {
                attempt++;
                Vector3 spot = p.transform.position;
                float top = (rig != null ? rig.Position.y + rig.HalfH : spot.y + 6f) + 2.2f;
                m.transform.position = new Vector3(spot.x, top, 0);
                if (m.view != null) { m.view.Face(p.Facing >= 0 ? 1 : -1); m.view.Play(m.view.HasState("Dash") ? "Dash" : m.view.HasState("Jump") ? "Jump" : "Idle"); }
                // 떨어질 자리 경고 + 대시 안내
                var warn = Cutscene.Glow((Vector2)spot + Vector2.up * 0.1f, 1.4f, new Color(1f, 0.25f, 0.2f, 0.45f), 8);
                var canvas = UIKit.MakeCanvas("DodgePrompt", 9, g.transform);
                var rt = UIKit.Rect("P", canvas.transform, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(-85, -17), new Vector2(85, 17));
                UIKit.Panel(rt, "Bg", new Color(0.05f, 0.05f, 0.08f, 0.85f), true);
                UIKit.Label(rt, "T", "대시로 피한다!  " + GameInput.Label(Act.Dodge), 11, TextAnchor.UpperCenter, new Color(1f, 0.9f, 0.6f));
                var barRt = UIKit.Rect("Bar", rt, new Vector2(0.05f, 0.12f), new Vector2(0.95f, 0.32f), Vector2.zero, Vector2.zero);
                var bar = UIKit.Panel(barRt, "Fill", new Color(1f, 0.45f, 0.3f), false);
                Sfx.Play("sfx_fall_whoosh", 0.8f, 1.3f);
                bool dodged = false; MeilinDodgeActive = true;
                bool autoDodge = GameInput.AutoAdvance && attempt >= 2;   // 자동 테스트: 두 번째부터는 저절로 피한다 (무한 반복 방지)
                var dash = new DashTapReader();
                for (float t = 0; t < MeilinDodgeWindow; t += Time.deltaTime)
                {
                    float k = t / MeilinDodgeWindow;
                    m.transform.position = new Vector3(spot.x, Mathf.Lerp(top, spot.y + 1.1f, k * k * k), 0);   // 처음엔 천천히, 끝에 아주 빠르게
                    if (barRt != null) barRt.anchorMax = new Vector2(Mathf.Lerp(0.95f, 0.05f, k), 0.32f);
                    if (dash.Pressed() || (autoDodge && t > 0.3f)) { dodged = true; break; }
                    yield return null;
                }
                MeilinDodgeActive = false;
                Object.Destroy(canvas.gameObject); if (warn != null) Object.Destroy(warn.gameObject);
                if (dodged)
                {
                    // 루가 넓은 쪽으로 대시해 빠져나가고, 메이린은 루가 있던 자리에 내리꽂힌다
                    var b = g.Map.bounds;
                    int away = (b.xMax - spot.x) > (spot.x - b.xMin) ? 1 : -1;
                    Vector3 to = new Vector3(Mathf.Clamp(spot.x + away * 2.6f, b.xMin + 1f, b.xMax - 1f), spot.y, 0);
                    p.Frozen = true; p.AnimOverride = p.View.HasState("Dash") ? "Dash" : p.View.HasState("Dodge") ? "Dodge" : "Walk"; p.SetFacing(away);
                    Sfx.Play("sfx_dash", 0.9f);
                    for (float t = 0; t < 0.16f; t += Time.deltaTime) { p.transform.position = Vector3.Lerp(spot, to, t / 0.16f); m.transform.position = Vector3.Lerp(m.transform.position, spot, 0.5f); yield return null; }
                    p.Teleport(to); p.Frozen = false;
                    m.transform.position = spot;
                    break;
                }
                // 놓침: 메이린에게 깔린다 -> 체력 감소 (1 아래로는 내려가지 않는다) -> 메이린이 다시 뛰어오른다
                MeilinDodgeFails++;
                m.transform.position = spot;
                Cutscene.Shake(0.25f, 0.4f); Sfx.Play("sfx_hurt", 0.9f); Sfx.Play("sfx_land", 1f, 0.8f);
                var lu = g.State.D.lu; lu.hp = Mathf.Max(1, lu.hp - 6); g.UI.hud.Refresh(g.State);
                p.View.Flash(new Color(1f, 0.5f, 0.5f), 0.2f);
                p.AnimOverride = p.View.HasState("Hurt") ? "Hurt" : "Idle";
                yield return Cutscene.Wait(0.45f);
                for (float t = 0; t < 0.35f; t += Time.deltaTime) { m.transform.position = Vector3.Lerp(spot, new Vector3(spot.x, top, 0), t / 0.35f); yield return null; }
                p.AnimOverride = null;
                g.UI.Toast("다시 덮쳐 온다. 안내가 뜨면 대시로 피한다", 1.6f);
                yield return Cutscene.Wait(0.5f);
            }
            p.ScriptControl = false;
        }

        /// <summary>대시 입력 (같은 방향 두 번 빠르게 누르기). 가상 입력 Act.Dodge 도 받는다.</summary>
        class DashTapReader
        {
            bool prevL = true, prevR = true, prevD = true; float lastL = -9, lastR = -9;
            public bool Pressed()
            {
                bool l = GameInput.RawIsHeld(Act.Left), r = GameInput.RawIsHeld(Act.Right), d = GameInput.RawIsHeld(Act.Dodge);
                float now = Time.unscaledTime, win = ActionTuning.I.player.doubleTapWindow + 0.05f;
                bool hit = d && !prevD;
                if (l && !prevL) { if (now - lastL <= win) hit = true; lastL = now; }
                if (r && !prevR) { if (now - lastR <= win) hit = true; lastR = now; }
                prevL = l; prevR = r; prevD = d;
                return hit;
            }
        }

        /// <summary>착지: 낮게 앉은 자세 -> 일어서는 자세 (무술에 능한 느낌) -> 루가 깜짝 놀라 팔짝 뛴다 -> 메이린의 말 -> 전투.</summary>
        static IEnumerator MeilinLandSolo(Game g)
        {
            yield return Lock(g);
            var p = g.Player; var m = A("meilin");
            if (m != null)
            {
                Cutscene.Shake(0.2f, 0.35f); Sfx.Play("sfx_land", 1f, 0.8f);
                Fx.Spawn("Smoke", (Vector2)m.transform.position + Vector2.up * 0.4f, false, 31, 1.1f);
                if (m.view != null) m.view.Face(p != null && p.transform.position.x > m.transform.position.x ? 1 : -1);
                var vt = m.view != null ? m.view.transform : null; Vector3 s0 = vt != null ? vt.localScale : Vector3.one;
                if (m.view != null) m.view.Play(m.view.HasState("Sit") ? "Sit" : m.view.HasState("Crouch") ? "Crouch" : m.view.HasState("Windup") ? "Windup" : "Idle");
                for (float k = 0; k < 0.5f && vt != null; k += Time.deltaTime) { float c = 1f - 0.3f * (1f - k / 0.5f); vt.localScale = new Vector3(s0.x * (2f - c), s0.y * c, 1); yield return null; }
                if (vt != null) vt.localScale = s0;
                yield return Cutscene.Wait(0.25f);
                if (m.view != null) m.view.Play("Idle");
                Sfx.Play("sfx_whip", 0.5f, 1.4f);
            }
            if (p != null)
            {
                if (m != null) p.SetFacing(m.transform.position.x > p.transform.position.x ? 1 : -1);
                yield return LuStartleHop(g);
            }
            yield return g.Say("n_o2_meilin_solo");
        }

        /// <summary>루가 깜짝 놀라 제자리에서 팔짝 뛴다.</summary>
        static IEnumerator LuStartleHop(Game g)
        {
            var p = g.Player; if (p == null) yield break;
            Vector3 b0 = p.transform.position;
            p.Frozen = true; p.AnimOverride = p.View.HasState("Surprised") ? "Surprised" : p.View.HasState("Jump") ? "Jump" : "Idle";
            Sfx.Play("sfx_whip", 0.5f, 1.6f);
            for (float t = 0; t < 0.32f; t += Time.deltaTime) { p.transform.position = b0 + Vector3.up * Mathf.Sin(t / 0.32f * Mathf.PI) * 0.55f; yield return null; }
            p.transform.position = b0; p.Frozen = false; p.AnimOverride = "Idle";
            yield return Cutscene.Wait(0.2f);
        }

        static void FinMeilinIntroSolo(Game g)
        {
            g.State.Set("o2_meilin_met");
            ShowActor("venelle_m28", false);
            ShowActor("meilin", true);
            A("meilin")?.view?.Face(1);
            var p = g.Player; if (p != null) { p.Frozen = false; p.ScriptControl = false; p.AnimOverride = null; }
            MeilinDodgeActive = false;
        }

        /// <summary>
        /// 1차 전투 뒤 (베넬 없음): 메이린이 쓰러진 채 헉헉거린다 -> 루 "어떡하지...?" -> 죽인다 / 데려간다.
        /// 선택은 세이브 플래그 meilinKilled / meilinSpared. 선택 뒤 메이린 전투는 이어지지 않는다.
        /// </summary>
        static IEnumerator MeilinDownSolo(Game g)
        {
            var s = g.State;
            var b = Object.FindAnyObjectByType<MeilinNotesBoss>(); if (b != null) b.Stop();
            yield return Cutscene.Play(g, "o2_pant", MeilinPantBody(g), null);
            bool decided = false;
            g.StartCoroutine(Pant(g, () => !decided));
            // 선택은 컷신 밖 (건너뛰기로 지나가지 않는다)
            yield return g.AskEx("n_o2_choice_solo", null, true);
            bool spare = g.LastChoice == 1;
            decided = true;
            s.Set(spare ? "meilinSpared" : "meilinKilled");
            FinMeilinSolo(g, spare);
            if (spare)
            {
                yield return Cutscene.Play(g, "o2_carry_a", CarryWalk(g, 4.5f), null);
                yield return g.LoadMap("M61", "from_obs");
                yield return Cutscene.Play(g, "o2_carry_b", CarryWalk(g, 1.0f), null);
                yield return g.LoadMap("M31", "start");
                yield return Cutscene.Play(g, "o2_carry_c", SpareWakeBody(g), FinSpareWake);
            }
            else
            {
                yield return Cutscene.Play(g, "o2_kill", KillBody(g), gg => ShowActor("meilin", false));
                yield return g.LoadMap("M61", "outside");
                g.UI.SetFade(0f);
            }
        }

        static IEnumerator MeilinPantBody(Game g)
        {
            yield return Lock(g);
            var m = A("meilin"); var p = g.Player;
            if (m != null && m.view != null) { m.view.Play(m.view.HasState("Down") ? "Down" : m.view.HasState("Hurt") ? "Hurt" : "Idle"); }
            if (p != null && m != null) p.SetFacing(m.transform.position.x > p.transform.position.x ? 1 : -1);
            Sfx.Play("sfx_gen_gasp", 0.8f);
            yield return Cutscene.Wait(1.2f);
        }

        /// <summary>쓰러진 메이린이 헉헉거린다 (몸이 들썩이는 숨, 가끔 숨소리).</summary>
        static IEnumerator Pant(Game g, System.Func<bool> on)
        {
            var m = A("meilin");
            var vt = m != null && m.view != null ? m.view.transform : null; Vector3 s0 = vt != null ? vt.localScale : Vector3.one;
            float t = 0, nextGasp = 0.9f;
            while (vt != null && on())
            {
                t += Time.deltaTime;
                vt.localScale = new Vector3(s0.x, s0.y * (1f + 0.05f * Mathf.Sin(t * 7f)), 1);
                if (t > nextGasp) { Sfx.Play("sfx_gen_gasp", 0.45f, Random.Range(0.9f, 1.1f)); nextGasp = t + Random.Range(1.1f, 1.7f); }
                yield return null;
            }
            if (vt != null) vt.localScale = s0;
        }

        static void FinMeilinSolo(Game g, bool spare)
        {
            var s = g.State;
            s.Set("o2_meilin_done"); s.Set("o2_outside_done");   // 문 두드리기 장면은 없다
            var b = Object.FindAnyObjectByType<MeilinNotesBoss>(); if (b != null) { b.Stop(); Object.Destroy(b); }
            // 베넬 상태는 기존 결정 그대로 둔다 (7장에서 모든 루트 사망). 메이린은 죽인 경우만 사망 (충돌 내용은 보고서 참고)
            s.D.venelleState = "dead"; s.D.venelle.state = "dead"; s.D.venelleDeathScene = "c7_observation";
            s.Set("venelle_dead");
            if (!spare) s.Set("meilin_dead");
            s.Reward("o2_meilin", ActionTuning.I.expSection * 2);
            g.SaveNow("o2_after", false);
        }

        /// <summary>죽인다: 직접 묘사 없이 루가 다가가고 화면이 어두워졌다가 돌아온다. 메이린은 더 나오지 않는다.</summary>
        static IEnumerator KillBody(Game g)
        {
            yield return Lock(g);
            var m = A("meilin"); var p = g.Player;
            if (m != null && p != null)
            {
                float side = p.transform.position.x < m.transform.position.x ? -0.9f : 0.9f;
                yield return Cutscene.LuMove(g, m.transform.position.x + side, 1.2f, "Walk");
                p.SetFacing(m.transform.position.x > p.transform.position.x ? 1 : -1);
            }
            yield return Cutscene.Wait(0.6f);
            yield return g.UI.Fade(1f, 0.9f);
            ShowActor("meilin", false);
            yield return Cutscene.Wait(1.6f);
            yield return g.UI.Fade(0f, 0.9f);
            yield return Cutscene.Wait(0.4f);
            yield return g.UI.Fade(1f, 0.4f);
        }

        /// <summary>부축해서 천천히 걷는다: 메이린이 루 옆에 붙어 절뚝이며 따라온다. 끝에 화면이 어두워진다.</summary>
        static IEnumerator CarryWalk(Game g, float dist)
        {
            yield return Lock(g);
            var p = g.Player;
            g.UI.SetFade(1f);
            var m = CarryMeilin(g);
            yield return null;
            if (p == null) yield break;
            m = m ?? A("meilin_carry");
            float to = Mathf.Min(p.transform.position.x + dist, g.Map.bounds.xMax - 1.2f);
            yield return WalkSupportingMeilin(g, m, to, 12f, 0.5f, true);
        }

        /// <summary>부축받는 메이린 (M28 은 원래 인물, 다른 맵은 임시 인물 meilin_carry).</summary>
        static Actor CarryMeilin(Game g)
        {
            var m = A("meilin");
            if (m == null || !m.isActiveAndEnabled)
            {
                var old = A("meilin_carry"); if (old != null) return old;
                var go = new GameObject("Actor_meilin_carry");
                go.transform.position = (Vector3)LuPos(g) + Vector3.left * 0.55f;
                var sp = go.AddComponent<ActorSpawn>(); sp.actorId = "meilin_carry"; sp.artId = "meilin"; sp.facing = 1; sp.idleState = "Idle";
                Cutscene.Temp(go);
                return null;   // 다음 프레임에 생긴다 (WalkSupportingMeilin 가 찾는다)
            }
            return m;
        }

        static IEnumerator WalkSupportingMeilin(Game g, Actor meilin, float targetX, float timeout, float fadeIn, bool fadeAtEnd)
        {
            var lu = g.Player;
            var luView = lu.View;
            var meilinView = meilin != null ? meilin.view : null;
            var pixel = g.Config.pixel;
            SpriteRenderer sleeve = null, hand = null;
            GameObject arm = null;
            if (pixel != null && luView != null && meilinView != null)
            {
                arm = Cutscene.Temp(new GameObject("LuSupportingMeilin"));
                arm.transform.SetParent(lu.transform, false);
                sleeve = SupportArmPart(arm.transform, "Sleeve", pixel, luView.sr, new Color32(49, 54, 74, 255));
                hand = SupportArmPart(arm.transform, "Hand", pixel, luView.sr, new Color32(205, 173, 151, 255));
            }

            var meilinLean = meilinView != null ? meilinView.transform.localRotation : Quaternion.identity;
            var luLean = luView != null ? luView.transform.localRotation : Quaternion.identity;
            bool wasHidden = meilinView != null && meilinView.sr.forceRenderingOff;
            int direction = targetX < lu.transform.position.x ? -1 : 1;
            lu.SetFacing(direction);

            void Pose()
            {
                if (meilinView == null || luView == null) return;
                meilin.transform.position = lu.transform.position + Vector3.left * (0.40f * direction);
                meilinView.transform.localRotation = Quaternion.Euler(0f, 0f, -14f * direction);
                luView.transform.localRotation = Quaternion.Euler(0f, 0f, 4f * direction);
                if (sleeve == null) return;

                var luBounds = luView.sr.bounds;
                var meilinBounds = meilinView.sr.bounds;
                var shoulder = new Vector2(luBounds.center.x - 0.08f * direction, luBounds.min.y + luBounds.size.y * 0.61f);
                var grip = new Vector2(meilinBounds.center.x - 0.08f * direction, meilinBounds.min.y + meilinBounds.size.y * 0.66f);
                Vector2 reach = grip - shoulder;
                sleeve.transform.position = Vector2.Lerp(shoulder, grip, 0.45f);
                sleeve.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(reach.y, reach.x) * Mathf.Rad2Deg);
                sleeve.transform.localScale = new Vector3(reach.magnitude * 0.94f / pixel.bounds.size.x, 0.095f / pixel.bounds.size.y, 1f);
                hand.transform.position = grip;
                hand.transform.localScale = new Vector3(0.10f / pixel.bounds.size.x, 0.085f / pixel.bounds.size.y, 1f);
            }

            IEnumerator move = null;
            try
            {
                if (meilinView != null)
                {
                    meilinView.sr.forceRenderingOff = false;
                    meilinView.Face(direction);
                    meilinView.Play(meilinView.HasState("Walk") ? "Walk" : "Idle");
                    meilinView.SetSpeed(0f);
                }
                Pose();
                yield return g.UI.Fade(0f, fadeIn);
                // Run both poses on the cutscene stack so a skip also restores the renderers.
                move = Cutscene.LuMove(g, targetX, 1.1f, "Walk", timeout);
                while (lu != null && move.MoveNext())
                {
                    Pose();
                    if (meilinView != null) meilinView.SetSpeed(Mathf.Abs(lu.Velocity.x) > 0.05f ? 0.8f : 0f);
                    yield return move.Current;
                }
                if (meilinView != null) meilinView.SetSpeed(0f);
                if (fadeAtEnd) yield return g.UI.Fade(1f, 0.6f);
            }
            finally
            {
                (move as System.IDisposable)?.Dispose();
                if (arm != null) arm.SetActive(false);
                if (luView != null) luView.transform.localRotation = luLean;
                if (meilinView != null)
                {
                    meilinView.transform.localRotation = meilinLean;
                    meilinView.sr.forceRenderingOff = wasHidden;
                    meilinView.Play("Idle");
                }
            }
        }

        static SpriteRenderer SupportArmPart(Transform parent, string name, Sprite pixel, SpriteRenderer lu, Color color)
        {
            var part = new GameObject(name).AddComponent<SpriteRenderer>();
            part.transform.SetParent(parent, false);
            part.sprite = pixel;
            part.color = color;
            part.sortingLayerID = lu.sortingLayerID;
            part.sortingOrder = lu.sortingOrder + 1;
            return part;
        }

        /// <summary>
        /// 데려간다: 모니터링실(M31)에 메이린을 내려놓는다 -> 정신을 차리고 화내며 방방 뛴다 -> 루의 대답 -> 화난 눈으로 루를 쳐다본다 ->
        /// "......" 두 번 (메이린, 루) -> "그런다고 안 고마워 해!" 하고 오른쪽 끝으로 달려 사라진다 (퇴장 도우미).
        /// </summary>
        static IEnumerator SpareWakeBody(Game g)
        {
            yield return Lock(g);
            var p = g.Player;
            g.UI.SetFade(1f);
            CarryMeilin(g);
            yield return null;
            var m = A("meilin_carry");
            if (m != null) { m.transform.position = (Vector3)LuPos(g) + Vector3.left * 0.55f; if (m.view != null) m.view.Play(m.view.HasState("Down") ? "Down" : "Idle"); }
            if (p == null) yield break;
            yield return WalkSupportingMeilin(g, m, LuPos(g).x + 2.6f, 8f, 0.6f, false);
            // 내려놓는다
            if (m != null && m.view != null) m.view.Play(m.view.HasState("Down") ? "Down" : m.view.HasState("Sit") ? "Sit" : "Idle");
            yield return Cutscene.LuMove(g, LuPos(g).x + 1.2f, 1.6f, "Walk");
            p.SetFacing(-1);
            yield return Cutscene.Wait(0.8f);
            // 정신을 차린다 -> 화내며 방방 뛴다 (대사와 함께)
            if (m != null && m.view != null) m.view.Play("Idle");
            Sfx.Play("sfx_gen_gasp", 0.7f, 1.2f);
            yield return Cutscene.Wait(0.4f);
            bool angry = true;
            if (m != null) g.StartCoroutine(AngryHops(m, () => angry));
            yield return g.Say("n_o2_spare_wake");
            angry = false;
            yield return null;
            yield return g.Say("n_o2_spare_reply");
            // 화난 눈으로 루를 쳐다본다: 루 쪽으로 몸을 돌리고 잠깐 멈춤
            if (m != null && m.view != null) { m.view.Face(p.transform.position.x > m.transform.position.x ? 1 : -1); m.view.Play("Idle"); }
            yield return Cutscene.Wait(1.0f);
            yield return g.Say("n_o2_spare_stare");
            yield return g.Say("n_o2_spare_bye");
            if (m != null) yield return Cutscene.WalkOffScreen(g, m, 1, 6.5f, m.view != null && m.view.HasState("Run") ? "Run" : null);
        }

        static IEnumerator AngryHops(Actor m, System.Func<bool> on)
        {
            while (m != null && on())
            {
                Vector3 b0 = m.transform.position;
                for (float t = 0; t < 0.28f && m != null; t += Time.deltaTime) { m.transform.position = b0 + Vector3.up * Mathf.Sin(t / 0.28f * Mathf.PI) * 0.4f; yield return null; }
                if (m != null) m.transform.position = b0;
                for (float t = 0; t < 0.12f; t += Time.deltaTime) yield return null;
            }
        }

        static void FinSpareWake(Game g)
        {
            var m = A("meilin_carry"); if (m != null) Cutscene.Hide(m);
            g.UI.SetFade(0f);
            var p = g.Player; if (p != null) { p.ScriptControl = false; p.AnimOverride = null; }
        }

        /// <summary>
        /// 2026-11-27 플레이 메모 3차 11: 문 밖. 루가 바닥에 쓰러져 있다가 "베넬...!" 하며 일어나 문을 마구 두드린다 (Knock, 임시 효과음 쾅쾅)
        /// -> "베넬, 괜찮아?" 두드리며 -> 베넬과의 대화.
        /// </summary>
        static IEnumerator OutsideBody(Game g)
        {
            yield return Lock(g);
            var p = g.Player;
            p.SetFacing(-1);
            p.AnimOverride = p.View.HasState("Down") ? "Down" : "Lie";
            p.View.PlayHeld(p.AnimOverride);
            g.UI.SetFade(1f);
            yield return g.UI.Fade(0f, 0.6f);
            yield return Cutscene.Wait(0.7f);
            yield return g.Say("n_o2_wake");
            p.AnimOverride = p.View.HasState("GetUp") ? "GetUp" : "Idle";
            yield return Cutscene.Wait(0.45f);
            var door = M("door_knock", new Vector2(g.Map.bounds.xMin + 1.9f, LuPos(g).y));
            yield return Cutscene.LuMove(g, door.x, 4f, "Walk");
            p.SetFacing(-1);
            yield return KnockDoor(g);
            yield return g.Say("n_o2_knock");
            yield return Cutscene.Wait(0.5f);
            yield return g.Say("n_o2_outside");
        }

        static IEnumerator KnockDoor(Game g)
        {
            var p = g.Player;
            if (p == null) yield break;
            string pose = p.View.HasState("Knock") ? "Knock" : "Point";
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    p.AnimOverride = pose;
                    p.View.Play(pose, true);
                    yield return Cutscene.Wait(0.2f);
                    if (!SoundDirector.FireIf("code:lu_knock")) Sfx.Play("sfx_gen_knock", 0.45f);
                    yield return Cutscene.Wait(0.12f);
                    p.AnimOverride = "Idle";
                    yield return Cutscene.Wait(0.33f);
                }
            }
            finally { SoundDirector.I?.StopChannel("lu_knock", 0f); if (p != null) p.AnimOverride = "Idle"; }
        }

        // ============================================================ P 관찰실 (M31)
        static IEnumerator ObservationConsole(Game g)
        {
            var s = g.State;
            if (s.Has("p_alarm_off")) { yield return g.Say("n_p_off"); yield break; }
            Sfx.Play("sfx_pc_beep", 0.8f);
            s.Set(Facility.AlarmFlag, false);
            if (AudioManager.I != null) AudioManager.I.PlayAmbience("amb_lab_dark", 1f);
            yield return g.Say("n_p_off");
            s.Set("p_alarm_off");
            g.Checkpoint("p_alarm_off");
        }

        static IEnumerator ObservationMonitor(Game g)
        {
            var s = g.State;
            // 2026-11-27 4차 6-3: 메이린 선택 루트 (베넬 없음): 백업된 데이터가 없다. 재생 장면은 없다
            if (MeilinChoiceRoute(s)) { Sfx.Play("sfx_pc_beep", 0.7f, 0.8f); yield return g.Say("n_p_nobackup"); yield break; }
            // 2026-11-26 플레이 메모 M31: 컴퓨터에 방금 백업한 파일이 있어.. 누나가 있는 저 방일까..? 재생할까? [예 / 아니요]
            yield return g.AskEx("n_p_play", null, true);
            if (g.LastChoice != 0) yield break;
            GameObject frame = null;
            // 2026-11-27 플레이 메모 3차 12: 재생 -> 대화창 -> 진행 -> 종료. 어떤 이유로든 멈추면 MonitorTimeout 초 뒤 마무리하고 넘어간다
            yield return Cutscene.Play(g, "p_monitor", MonitorBody(g, f => frame = f), gg => { gg.State.Set("p_monitor_seen"); if (frame != null) Object.Destroy(frame); }, true, MonitorTimeout);
        }

        /// <summary>관찰실 녹화 재생의 안전장치 시간 (초). 대사를 천천히 읽어도 넘지 않을 만큼 길게.</summary>
        public const float MonitorTimeout = 180f;

        /// <summary>관찰실 모니터: 아까 메이린과 베넬의 대화를 녹화로 본다 -> 총소리와 함께 화면에 피가 튄다.</summary>
        static IEnumerator MonitorBody(Game g, System.Action<GameObject> keep)
        {
            yield return Lock(g);
            // 2026-11-26 플레이 메모 B13: 관찰실 배경이 아니라 개조실을 찍은 녹화 화면처럼, 피는 모니터 틀 안에만
            var frame = Vfx.ReplayFeed(g, "CCTV  2F-C03  인체 개조실  기록 재생", out var view);
            keep(frame);
            yield return g.Say("n_p_monitor");
            Sfx.Play("sfx_alarm", 0.5f, 0.6f);
            yield return Vfx.ReplayBlood(g, view);
        }

        static IEnumerator SealedDoor(Game g) { yield return g.Say("n_p_door"); }

        // ============================================================ Q 상층 회랑, 라비엘 (M32)
        static IEnumerator CorridorStop(Game g)
        {
            var s = g.State;
            if (s.Has("r_truth_done")) yield break;
            yield return Play(g, "q_stop_done", StopBody(g));
        }

        static IEnumerator StopBody(Game g)
        {
            yield return Lock(g);
            yield return Cutscene.Wait(0.4f);
            g.Player.AnimOverride = g.Player.View.HasState("Disgust") ? "Disgust" : "Sad";
            yield return g.Say("n_q_stop");
            g.Player.AnimOverride = null;
            if (g.Map != null) g.Map.limp = true;   // 2026-11-26 플레이 메모 M32: 베넬이 죽은 걸 확인한 뒤 절뚝이며 걷는다
        }

        /// <summary>2026-11-26 플레이 메모 B14: 복도를 걷다 중간중간 멈춰 구역질 ("으윽..." 대화창).</summary>
        static IEnumerator Retch(Game g, int n)
        {
            var s = g.State;
            if (MeilinChoiceRoute(s)) yield break;   // 2026-11-27 4차 6-3: 기록 재생이 없는 루트에는 구역질이 없다
            if (!s.Has("q_stop_done") || !s.Once("q_retch_" + n)) yield break;
            yield return Play(g, "q_retch_said_" + n, RetchBody(g));
        }

        static IEnumerator RetchBody(Game g)
        {
            yield return Lock(g);
            var p = g.Player;
            p.AnimOverride = p.View.HasState("Disgust") ? "Disgust" : "Sad";
            Cutscene.Shake(0.03f, 0.3f);
            // 2026-11-27 플레이 메모 3차 13: "으윽" 대화창이 두 번 나왔다. 대화창은 처음 멈출 때 (n_q_stop) 한 번만, 여기서는 몸짓과 소리만
            Sfx.Play("sfx_gen_gasp", 0.6f, 0.8f);
            yield return Cutscene.Wait(1.2f);
            p.AnimOverride = null;
            if (g.Map != null) g.Map.limp = true;
        }

        static IEnumerator RavielMeet(Game g)
        {
            var s = g.State;
            if (s.Has("c8_duel_done") || s.Has("r_truth_done")) yield break;
            if (!s.Has("c8_met")) yield return Cutscene.Play(g, "c8_meet", ReunionBody(g), gg => { gg.State.Set("c8_met"); ShowActor("raviel", false); ShowActor("ravielBeast", true); });
            if (!s.Has("c8_route_chosen"))
            {
                yield return g.AskEx("n_q_ask", null, true);
                s.D.friendRoute = g.LastChoice == 0 ? "flee" : "fight";
                s.Set("c8_route_chosen");
            }
            ShowActor("raviel", false); ShowActor("ravielBeast", true);
            g.SaveNow("c8_duel_before", false);
            StartBeast(g);
        }

        static IEnumerator ReunionBody(Game g)
        {
            var p = g.Player;
            yield return Lock(g);
            var r = A("raviel");
            yield return Cutscene.LuMove(g, M("meet", LuPos(g)).x, 3f);
            if (r != null) r.view.Face(-1);
            // 몸을 웅크리고 괴로워하다 괴물토끼로 변한다
            yield return g.Say("n_q_meet");
            Sfx.Play("sfx_charge_up", 0.9f, 0.6f);
            if (r != null) r.view.Flash(new Color(1f, 0.6f, 0.7f), 0.6f);
            Cutscene.Shake(0.08f, 0.5f);
            yield return g.UI.FlashWhite(0.3f);
            ShowActor("raviel", false); ShowActor("ravielBeast", true);
            Sfx.Play("sfx_debris", 0.8f);
        }

        static void StartBeast(Game g)
        {
            var a = A("ravielBeast");
            if (a == null) return;
            var b = a.GetComponent<RavielBeast>(); if (b == null) b = a.gameObject.AddComponent<RavielBeast>();
            bool flee = g.State.D.friendRoute == "flee";
            b.chaseMode = flee;
            b.floorY = M("floor", Vector2.zero).y;
            b.arenaMin = flee ? M("chase0", new Vector2(2, 0)).x : M("arena0", new Vector2(4, 0)).x;
            b.arenaMax = flee ? M("chase1", new Vector2(80, 0)).x : M("arena1", new Vector2(40, 0)).x;
            b.goalX = M("goal", new Vector2(78, 0)).x;
            b.maxHp = 34;
            var doors = new List<Transform>(); foreach (var m in Marker.Prefix("bdoor")) doors.Add(m.transform);
            b.breakDoors = doors.ToArray();
            var sh = new List<Collider2D>(); var sa = new List<SpriteRenderer>();
            for (int i = 0; i < 3; i++) { var m = Marker.Find("cshutter" + i); if (m != null) { sh.Add(m.GetComponent<Collider2D>()); sa.Add(m.SR); } }
            b.chaseShutters = sh.ToArray(); b.chaseShutterArt = sa.ToArray();
            if (flee)
            {
                a.transform.position = new Vector3(Mathf.Max(b.arenaMin, g.Player.transform.position.x - 5f), b.floorY, 0);
                g.MonologueId("n_q_flee_hint", 3f);
            }
            else if (g.State.Once("c8_fight_hint")) g.MonologueId("n_q_fight_hint", 2.5f);
            b.OnDefeated = () => g.RunEvent(DuelSeq(g));
            b.Activate();
        }

        /// <summary>검수 (C1): 라비엘을 만나 도망 / 전투를 고른 뒤 바로 붙잡힘 (전투 직후 대사부터).</summary>
        static IEnumerator ReviewRavielAfter(Game g)
        {
            if (!g.State.Has("q_stop_done")) g.State.Set("q_stop_done");
            if (!g.State.Has("c8_route_chosen")) { MenuList.ScriptedChoices.Enqueue(0); }
            yield return RavielMeet(g);
            yield return null;
            var b = Object.FindAnyObjectByType<RavielBeast>();
            if (b != null && b.Active) b.DebugWin();
        }

        static IEnumerator DuelSeq(Game g)
        {
            yield return Cutscene.Play(g, "c8_end", DuelEnd(g), FinDuel);
            yield return g.LoadMap("M33", "start");
        }

        static IEnumerator DuelEnd(Game g)
        {
            yield return Lock(g);
            var beast = A("ravielBeast");
            yield return g.Say("n_q_end");
            yield return g.UI.FlashWhite(0.25f);
            Vector3 at = beast != null ? beast.transform.position : (Vector3)LuPos(g);
            ShowActor("ravielBeast", false);
            ShowActor("raviel", true);
            var r = A("raviel");
            if (r != null) { r.transform.position = at; r.view.Play("Idle"); }
            yield return g.UI.Fade(1f, 0.5f);
        }

        static void FinDuel(Game g)
        {
            var s = g.State;
            s.Set("c8_duel_done");
            var b = Object.FindAnyObjectByType<RavielBeast>(); if (b != null) b.Stop();
            ShowActor("ravielBeast", false); ShowActor("raviel", false);
            s.Reward("c8_duel", ActionTuning.I.expSection * 2);
            g.SaveNow("c8_duel_after", false);
        }

        // ============================================================ R 라비엘 연구실과 회상 (M33, M54, M55)
        static IEnumerator RavielLabEnter(Game g)
        {
            var s = g.State;
            s.D.chapterId = "ch8";
            if (!s.Has("r_room_done"))
            {
                yield return Cutscene.Play(g, "r_room", Body(g, "n_r_room"), gg => gg.State.Set("r_room_done"));
                yield return g.LoadMap("M54", "start");
                yield break;
            }
            if (s.Has("r_flash1_done") && !s.Has("r_back1_done"))
            {
                yield return Cutscene.Play(g, "r_back1", BackBody(g, "n_r_back1"), gg => gg.State.Set("r_back1_done"));
                yield return g.LoadMap("M55", "start");
                yield break;
            }
            if (s.Has("r_flash2_done") && !s.Has("r_truth_done"))
                yield return Cutscene.Play(g, "r_truth", BackBody(g, "n_r_truth"), FinTruth);
            if (s.Has("r_truth_done") && g.Companion == null && s.RavielIsAlly)
                g.Companion = Companion.Spawn(g, "raviel", LuPos(g) + Vector2.left, 1);
        }

        static IEnumerator BackBody(Game g, string id)
        {
            yield return Lock(g);
            g.UI.SetFade(1f);
            yield return g.UI.Fade(0f, 0.6f);
            yield return g.Say(id);
        }

        static void FinTruth(Game g)
        {
            var s = g.State;
            s.Set("r_truth_done");
            s.D.ravielState = "ally";
            ShowActor("raviel_lab", false);
            if (g.Companion == null && g.Player != null) g.Companion = Companion.Spawn(g, "raviel", (Vector2)g.Player.transform.position + Vector2.left, 1);
            g.SaveNow("r_truth", false);
        }

        static IEnumerator RavielFiles(Game g)
        {
            var s = g.State;
            yield return g.AskEx("n_r_files", null, true);
            if (g.LastChoice != 0) { yield return g.Say("n_r_files_no"); yield break; }
            s.Set("docs_read");
            foreach (var id in new[] { "D_FILE_VENELLE", "D_FILE_MEILIN", "D_FILE_LU" })
            {
                var doc = g.Dialogue.Doc(id);
                if (doc == null) continue;
                GameState.AddUnique(s.D.docs, id);
                yield return DocPickup.DocView(g, doc);
            }
        }

        static IEnumerator RavielDesk(Game g)
        {
            var s = g.State;
            if (!s.Once("got_chocobar")) yield break;
            yield return g.Say("n_r_desk");
            s.AddItem("chocobar", 3);
        }

        static IEnumerator Flash1Body(Game g)
        {
            yield return Lock(g);
            ShowActor("kid1", true); ShowActor("kid2", true);
            g.UI.SetFade(1f);
            yield return g.UI.Fade(0f, 0.8f);
            yield return g.Say("n_r_fb1");
            // 2026-11-27 4차 4번: 화면 왼쪽 밖까지 걸어서 퇴장 (예전에는 0.8초 뒤 화면 안에서 사라졌다)
            int running = 0;
            foreach (var id in new[] { "kid1", "kid2" })
            {
                var kid = A(id);
                if (kid == null) continue;
                running++;
                Cutscene.Parallel(g, FlashbackRunLeft(g, kid, () => running--));
            }
            while (running > 0) yield return null;
            ShowActor("kid1", false); ShowActor("kid2", false);
            yield return g.Say("n_r_fb1_bye");
        }

        static IEnumerator FlashbackRunLeft(Game g, Actor kid, System.Action done)
        {
            try { yield return Cutscene.WalkOffScreen(g, kid, -1, 4f, "Run"); }
            finally { done(); }
        }

        static IEnumerator Berry(Game g, int n)
        {
            var s = g.State;
            if (!s.Once("r_berry_" + n)) yield break;
            // 2026-11-26 플레이 메모 M54: 나무를 건드리는 듯한 모션 -> 나뭇잎이 흔들리고 열매가 떨어진다
            var p = g.Player; p.ScriptControl = true;
            if (p.View.HasState("Knock")) p.AnimOverride = "Knock";
            if (!SoundDirector.FireIf("code:tree_interact")) Sfx.Play("sfx_glass_knock", 0.5f, 0.6f);   // 2026-11-30 사운드 설정: 나무와 상호작용 (나뭇잎)
            var tree = Marker.Find("tree" + n);
            Transform leaves = null;
            if (tree != null) foreach (var t in Object.FindObjectsByType<Transform>()) if (t.name == "Leaves" && Mathf.Abs(t.position.x - tree.transform.position.x) < 0.6f) leaves = t;
            Vector3 l0 = leaves != null ? leaves.position : Vector3.zero;
            for (float t = 0; t < 0.5f; t += Time.deltaTime) { if (leaves != null) leaves.position = l0 + Vector3.right * Mathf.Sin(t * 40f) * 0.08f; yield return null; }
            if (leaves != null) leaves.position = l0;
            p.AnimOverride = null; p.ScriptControl = false;
            Sfx.Play("sfx_pickup", 0.7f);
            yield return g.Say("n_r_berry");
            if (s.Has("r_berry_1") && s.Has("r_berry_2")) yield return g.Say("n_r_berry_done");
        }

        static IEnumerator Flyer(Game g)
        {
            var s = g.State;
            if (!(s.Has("r_berry_1") && s.Has("r_berry_2"))) { yield return g.Say("n_r_fb1_hint"); yield break; }
            yield return Cutscene.Play(g, "r_flyer", FlyerBody(g), gg => gg.State.Set("r_flash1_done"));
            yield return g.LoadMap("M33", "table");
        }

        static IEnumerator FlyerBody(Game g)
        {
            yield return Lock(g);
            yield return g.Say("n_r_flyer");
            // 샛길로 빠진다 -> 검은색으로 페이드아웃
            yield return Cutscene.LuMove(g, LuPos(g).x + 3f, 3f);
            yield return g.UI.Fade(1f, 0.8f);
        }

        /// <summary>회상 2: 라비엘의 집 (조작 가능 장면은 '되면' 항목, 지금은 조작 없는 연출).</summary>
        static IEnumerator Flash2Body(Game g)
        {
            var p = g.Player;
            yield return Lock(g);
            p.View.SetVisible(false);
            var r = A("raviel_young");
            g.UI.SetFade(1f);
            yield return g.UI.Fade(0f, 0.8f);
            yield return g.Say("n_r_fb2");
            yield return g.UI.Fade(1f, 0.6f);
            if (r != null) r.transform.position = M("outside", r.transform.position);
            yield return g.UI.Fade(0f, 0.6f);
            yield return g.Say("n_r_fb2_morning");
            // 문을 보고 앉지 않고, 문 바깥(길 쪽)을 바라보며 앉는다
            if (r != null) { r.view.Play(r.view.HasState("Sit") ? "Sit" : "Idle"); r.view.Face(1); }
            var seasons = Cutscene.Parallel(g, SeasonTint(g));
            yield return g.Say("n_r_fb2_seasons");
            Vfx.ClearTint();
            yield return g.UI.Fade(1f, 0.6f);
            if (r != null) { r.transform.position = M("flyer", r.transform.position); r.view.Play("Idle"); }
            yield return g.UI.Fade(0f, 0.6f);
            yield return g.Say("n_r_fb2_adult");
            if (r != null) yield return Cutscene.Walk(r, r.transform.position.x + 4f, 2f);
            yield return g.UI.Fade(1f, 0.8f);
        }

        // ============================================================ S 건물 폐쇄 (M32 역방향, M56, M57)
        /// <summary>회상 2: 오후, 저녁, 밤, 단풍, 눈이 2배속으로 지나간다 (화면 색으로 표현, 배경 그림은 필요한 그림 목록).</summary>
        static IEnumerator SeasonTint(Game g)
        {
            // 2026-11-26 플레이 메모 B15: 집 안은 빼고 바깥 배경에만 색을 입힌다 (집 벽 오른쪽 끝부터, 인물보다 뒤)
            var b = g.Map != null ? g.Map.bounds : new Rect(0, 0, 40, 12);
            var wall = GameObject.Find("HouseWall");
            float x0 = wall != null ? wall.GetComponent<SpriteRenderer>().bounds.max.x + 0.4f : 14f;
            var go = new GameObject("OutsideTint");
            var osr = go.AddComponent<SpriteRenderer>(); osr.sprite = g.Config.pixel; osr.sortingOrder = -1; osr.color = new Color(0, 0, 0, 0);
            float ps = osr.sprite != null ? osr.sprite.bounds.size.x : 0.125f;
            go.transform.position = new Vector3((x0 + b.xMax + 4f) / 2f, b.center.y, 0);
            go.transform.localScale = new Vector3((b.xMax + 4f - x0) / ps, (b.height + 8f) / ps, 1);
            Cutscene.Temp(go);
            void Set(Color c) { if (osr != null) osr.color = c; }
            // 2026-11-26 플레이 메모 M55: 단색으로 끊기지 않게 색 사이를 그라데이션으로 자연스럽게 넘긴다 (오후 -> 저녁 -> 밤 -> 단풍 -> 눈)
            var cols = new[] { new Color(1f, 0.7f, 0.3f, 0.18f), new Color(0.3f, 0.2f, 0.5f, 0.3f), new Color(0.02f, 0.02f, 0.08f, 0.45f), new Color(0.9f, 0.45f, 0.15f, 0.22f), new Color(0.95f, 0.95f, 1f, 0.3f) };
            Color cur = new Color(0, 0, 0, 0);
            for (int loop = 0; loop < 3; loop++)
                foreach (var c in cols)
                {
                    Color from = cur;
                    for (float t = 0; t < 0.45f; t += Time.deltaTime) { cur = Color.Lerp(from, c, Mathf.SmoothStep(0, 1, t / 0.45f)); Set(new Color(cur.r, cur.g, cur.b, Mathf.Min(0.75f, cur.a * 2.2f))); yield return null; }
                    cur = c;
                }
            for (float t = 0; t < 0.4f; t += Time.deltaTime) { Set(Color.Lerp(new Color(cur.r, cur.g, cur.b, Mathf.Min(0.75f, cur.a * 2.2f)), new Color(cur.r, cur.g, cur.b, 0), t / 0.4f)); yield return null; }
            if (go != null) Object.Destroy(go);
        }

        static IEnumerator LockdownBody(Game g)
        {
            yield return Lock(g);
            Sfx.Play("sfx_alarm", 1f);
            Cutscene.Parallel(g, g.UI.Flash(new Color(1f, 0.15f, 0.1f), 0.25f * FlashK, 0.6f));
            // 2026-11-26 플레이 메모 M56: 무언가 우르릉 소리가 나더니 쾅! 하고 화면이 크게 흔들리고 루가 놀라 뛰어오른다
            Sfx.Play("sfx_debris", 0.6f, 0.5f); Cutscene.Shake(0.06f, 1.2f);
            yield return Cutscene.Wait(1.0f);
            Sfx.Play("sfx_door_bang", 1f, 0.6f); Sfx.Play("sfx_debris", 1f, 0.5f);
            Cutscene.Shake(0.6f, 0.8f);
            yield return StageBeat.Run(g, new DLine { s = "narr", beat = true, act = "hop:lu|anim:lu:Fear", beatTime = 0.5f });
            yield return g.Say("n_s_alarm");
            g.MonologueId("n_s_hint", 4f);
        }

        static IEnumerator EmergencyExit(Game g)
        {
            var s = g.State;
            if (!s.Has("s_lockdown")) yield break;
            if (s.Has("s_exit_denied")) { Sfx.Play("sfx_pc_beep", 0.8f, 0.6f); yield break; }
            yield return Cutscene.Play(g, "s_exit", Body(g, "n_s_exit"), gg => gg.State.Set("s_exit_denied"));
            LockdownTimer.Stop(g);
            g.Checkpoint("s_exit_denied");
        }

        /// <summary>비상구 복도의 이미 전투 상태인 기계들 (Notes S). 루를 바로 쫓는다.</summary>
        static void SpawnMachines(Game g)
        {
            if (g.Player == null) return;
            float floor = g.Player.transform.position.y;
            int i = 0;
            // 이미 경보 상태: 침입자를 보면 쓰러질 때까지 쫓아오며 계속 쏜다 (미니 전투)
            foreach (var x in new[] { 15f, 23f, 31f, 38f })
            {
                var go = new GameObject("CombatMachine" + i);
                go.transform.position = new Vector3(x, floor + 2.6f, 0);
                var gd = go.AddComponent<Guard>();
                gd.enemyId = "capture_drone"; gd.flying = true; gd.guardId = "m56_machine" + i;
                gd.patrolMin = x - 3f; gd.patrolMax = x + 3f; gd.startFacing = -1; gd.endWait = 0.6f; gd.Reinforcement = true;
                go.AddComponent<RelentlessAlert>();
                i++;
            }
        }

        static IEnumerator LiftShaftBody(Game g)
        {
            yield return Lock(g);
            if (g.Companion != null) g.Companion.gameObject.SetActive(false);
            ShowActor("raviel_lift", true);
            yield return g.Say("n_s_lift");
            ShowActor("raviel_lift", false); ShowActor("ravielBeast_lift", true);
        }

        static IEnumerator RideRaviel(Game g)
        {
            var s = g.State;
            if (s.Has("s_ride_done")) yield break;
            yield return Cutscene.Play(g, "s_ride", RideBody(g), gg => { gg.State.Set("s_ride_done"); if (gg.Player != null) gg.Player.Frozen = true; });
            yield return g.LoadMap("M65", "start");   // 2026-11-26 플레이 메모 B16: 승강기 통로 안 (쇠창살을 붙잡고 오른다)
        }

        /// <summary>B16: 승강기 통로 안. 라비엘이 쇠창살을 붙잡고 위로 뛰어오르는 동안 대화창이 나온다. 다 오르면 5층 복도.</summary>
        static IEnumerator ShaftClimb(Game g)
        {
            var s = g.State;
            if (!s.Has("s_ride_done") || s.Has("s_climb_done")) yield break;
            // 2026-11-27 플레이 메모 3차 14: 끝난 뒤에도 맵이 바뀔 때까지 붙잡은 채 (예전에는 마지막 페이드 동안 손을 놓아 바닥으로 떨어졌다)
            yield return Cutscene.Play(g, "s_climb", ShaftClimbBody(g), gg => { gg.State.Set("s_climb_done"); if (gg.Player != null) gg.Player.Frozen = true; });
            yield return g.LoadMap("M37", "start");
            if (g.Player != null) g.Player.Frozen = false;
        }

        /// <summary>라비엘 등에 붙은 루의 위치 (라비엘 기준).</summary>
        public static Vector3 RideOffset => new Vector3(0.1f, 1.6f, 0) *
            (GameConfig.Load()?.GetArt("ravielBeast")?.visualScale ?? 1.6f);
        /// <summary>테스트용: 오르는 동안 루가 라비엘에서 가장 멀어진 거리.</summary>
        public static float RideMaxGap;

        /// <summary>매 프레임 루를 라비엘 등에 붙인다 (연출이 끝날 때까지). 자식으로 붙이지 않고 위치를 따라가게 한다 (맵이 바뀌어도 루가 지워지지 않게).</summary>
        static IEnumerator RideFollow(Game g, Transform rv)
        {
            var p = g.Player;
            while (p != null && rv != null && Cutscene.Running)
            {
                p.Frozen = true;
                p.transform.position = rv.position + RideOffset;
                yield return null;
                if (p != null && rv != null) RideMaxGap = Mathf.Max(RideMaxGap, Vector3.Distance(p.transform.position, rv.position + RideOffset));
            }
        }

        static IEnumerator ShaftClimbBody(Game g)
        {
            yield return Lock(g);
            var rv = A("ravielBeast_shaft");
            var p = g.Player;
            g.UI.SetFade(1f);
            RideMaxGap = 0;
            if (rv != null && p != null)
            {
                if (rv.view != null) rv.view.Play(rv.view.HasState("Hold") ? "Hold" : "Idle");
                p.Frozen = true;
                p.transform.position = rv.transform.position + RideOffset;
                Cutscene.Parallel(g, RideFollow(g, rv.transform));
            }
            yield return g.UI.Fade(0f, 0.5f);
            // 오르는 동안 대사 (병렬): 쇠창살을 붙잡고 한 번씩 뛰어오른다
            bool talking = true;
            g.StartCoroutine(SayThen(g, "n_s_ride", () => talking = false));
            float top = g.Map != null ? g.Map.bounds.yMax - 4f : 20f;
            while (rv != null && (talking || rv.transform.position.y < top - 0.1f))
            {
                if (rv.transform.position.y >= top - 0.1f) { yield return null; continue; }   // 다 올랐다: 대사가 끝날 때까지 매달려 기다린다
                // 한 번 뛰어오르기: 잠깐 웅크렸다 -> 위로 1.6 -> 창살을 잡고 멈춤
                Vector3 a = rv.transform.position, bTo = a + Vector3.up * Mathf.Min(1.6f, top - a.y);
                yield return Cutscene.Wait(0.18f);
                Sfx.Play("sfx_metal_creak", 0.5f, 1.2f);
                for (float t = 0; t < 0.3f && rv != null; t += Time.deltaTime)
                {
                    rv.transform.position = Vector3.Lerp(a, bTo, Mathf.SmoothStep(0, 1, t / 0.3f));
                    if (p != null) p.transform.position = rv.transform.position + RideOffset;   // 같은 프레임에 붙인다 (한 프레임 늦지 않게)
                    yield return null;
                }
                Cutscene.Shake(0.04f, 0.12f);
                SoundDirector.Fire("code:shaft_land");   // 2026-11-30 사운드 설정: 뛰어올라 창살을 잡을 때마다
                yield return Cutscene.Wait(0.35f);
            }
            yield return g.UI.Fade(1f, 0.5f);   // 루는 맵이 바뀔 때까지 라비엘에 붙어 있다 (Frozen 유지)
        }

        static IEnumerator SayThen(Game g, string id, System.Action done)
        {
            yield return g.Say(id);
            done();
        }

        static IEnumerator RideBody(Game g)
        {
            yield return Lock(g);
            Cutscene.Shake(0.05f, 2.5f);
            Sfx.Play("sfx_debris", 0.9f); Cutscene.Shake(0.1f, 0.4f);
            // 2026-11-26 플레이 메모 M57: 라비엘이 승강기 통로 안으로 뛰어들어 벽에 매달린 채 올라간다 (루를 태우고)
            // 2026-11-26 플레이 메모 B16: 승강장에서 변신한 라비엘 등에 올라타 통로 안으로 점프 (오르는 장면은 다음 맵 M65)
            var rv = A("ravielBeast_lift");
            var shaftAt = M("shaft", rv != null ? (Vector2)rv.transform.position + Vector2.right * 3f : LuPos(g));
            g.Player.Frozen = true;
            if (rv != null)
            {
                g.Player.transform.position = rv.transform.position + RideOffset;
                if (rv.view != null) { rv.view.Face(1); rv.view.Play(rv.view.HasState("Leap") ? "Leap" : "Idle"); }
                Vector3 r0 = rv.transform.position, r1 = new Vector3(shaftAt.x, shaftAt.y + 1.2f, 0);
                Sfx.Play("sfx_fall_whoosh", 0.9f);
                for (float t = 0; t < 0.7f && rv != null; t += Time.deltaTime)
                {
                    float u = t / 0.7f;
                    rv.transform.position = Vector3.Lerp(r0, r1, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 2.4f;
                    g.Player.transform.position = rv.transform.position + RideOffset;
                    yield return null;
                }
                Sfx.Play("sfx_debris", 0.8f); Cutscene.Shake(0.1f, 0.3f);
                Cutscene.Parallel(g, RideFollow(g, rv.transform));
            }
            yield return g.UI.Fade(1f, 0.4f);
        }

        // ============================================================ T~U 5층 복도, 라크리모사, 강림 (M37)
        static IEnumerator LacMeet(Game g)
        {
            yield return Lock(g);
            // 손톱으로 승강기 문을 부수며 2~3번 흔들림 -> 복도로 튀어나옴
            for (int i = 0; i < 3; i++) { Sfx.Play("sfx_metal_creak", 0.9f, 0.8f + i * 0.1f); Cutscene.Shake(0.1f, 0.25f); yield return Cutscene.Wait(0.35f); }
            Sfx.Play("sfx_debris", 1f);
            g.UI.SetFade(0f);
            ShowActor("raviel_t", true);
            // 2026-11-26 플레이 메모 B17: 라크리모사와 경비봇 무리는 화면 밖 오른쪽에서 기다린다. "기다리고 있었습니다" 앞의 지문 박자(lacenter)에서
            // 다들 오른쪽을 보고 루가 깜짝 놀라 팔짝 뛰고, 라크리모사가 무리를 달고 걸어 들어와 멈춘 뒤에 대화창이 나온다
            var lac = A("lacrimosa");
            // 2026-11-27 플레이 메모 3차 15: 맵 끝이 아니라 지금 카메라 화면의 오른쪽 끝 바로 바깥에서 시작한다
            if (lac != null) { LacStopX = lac.transform.position.x; lac.transform.position = new Vector3(Cutscene.OffscreenRightX(g), lac.transform.position.y, 0); }
            yield return g.Say("n_t_arrive");
            Sfx.Play("sfx_debris", 1f, 0.6f); Cutscene.Shake(0.3f, 0.6f);
            yield return g.Say("n_t_fight");
            ShowActor("raviel_t", false);
        }

        static System.Collections.Generic.List<GameObject> LacCrowd;
        static float LacStopX;

        /// <summary>6차 4번 테스트용: 등장 연출(lacenter)이 시작된 시각 (그 전에는 라크리모사와 경비봇이 보이면 안 된다).</summary>
        public static float LacEnterAt = -1f;

        /// <summary>B17 지문 박자 lacenter: 라크리모사가 경비봇 무리를 달고 오른쪽에서 걸어 들어와 멈춘다.</summary>
        internal static IEnumerator LacEnter(Game g, float time)
        {
            var lac = A("lacrimosa");
            if (lac == null) yield break;
            LacEnterAt = Time.time;
            // 2026-11-28 6차 4번: 화면 오른쪽 밖에서 이때 처음 그림을 켠다 (예전에는 맵에 켜진 채 놓여 있다가 승강기 문 흔들림 1초 동안 보인 뒤 화면 밖으로 옮겨졌다)
            ActorSpawn.Reveal("lacrimosa");
            float stopX = LacStopX > 0 ? LacStopX : lac.transform.position.x - 8f;
            float y = lac.transform.position.y;
            float edge = Cutscene.OffscreenRightX(g);
            LacCrowd = Vfx.Crowd(g, new[] { "droid01", "droid02", "droid03" }, 18, edge, stopX + 1.5f, Mathf.Min(edge - 0.5f, g.Map.bounds.xMax - 0.6f), y, Mathf.Max(1.2f, time * 0.9f));
            yield return Cutscene.Walk(lac, stopX, Mathf.Max(3f, (lac.transform.position.x - stopX) / Mathf.Max(0.8f, time * 0.9f)));
        }

        /// <summary>B17 지문 박자 pin: "나가자" 하자 경비봇들이 재빨리 달려오고 날아와 라비엘을 바닥에 짓누른다.</summary>
        internal static IEnumerator PinRaviel(Game g, float time)
        {
            var rav = A("raviel_t");
            if (rav == null) yield break;
            if (rav.view != null) rav.view.Play(rav.view.HasState("Down") ? "Down" : "Hurt");
            Sfx.Play("sfx_robot_hit", 0.9f, 0.7f); Cutscene.Shake(0.15f, 0.4f);
            SoundDirector.Fire("act:pinraviel");   // 2026-11-30 사운드 설정: 라비엘이 바닥으로 쓰러질 때
            var bots = new System.Collections.Generic.List<GameObject>();
            if (LacCrowd != null) foreach (var o in LacCrowd) if (o != null && bots.Count < 7) bots.Add(o);
            float dur = Mathf.Max(0.5f, time * 0.6f);
            for (int i = 0; i < bots.Count; i++)
            {
                var t = bots[i].transform;
                bool fly = i % 2 == 1;
                Vector3 from = t.position, to = rav.transform.position + new Vector3(-0.6f + (i % 4) * 0.4f, 0.2f + (i / 4) * 0.45f, 0);
                g.StartCoroutine(BotRush(t, from, to, dur * Random.Range(0.7f, 1f), fly));
            }
            yield return new WaitForSeconds(dur);
            Sfx.Play("sfx_debris", 1f, 0.6f); Cutscene.Shake(0.2f, 0.3f);
        }

        static IEnumerator BotRush(Transform t, Vector3 from, Vector3 to, float time, bool fly)
        {
            for (float k = 0; k < time && t != null; k += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0, 1, k / time);
                t.position = Vector3.Lerp(from, to, u) + Vector3.up * (fly ? Mathf.Sin(u * Mathf.PI) * 2f : Mathf.Abs(Mathf.Sin(k * 18f)) * 0.08f);
                yield return null;
            }
            if (t != null) t.position = to;
        }

        static void StartLacrimosa(Game g)
        {
            var a = A("lacrimosa");
            if (a == null) return;
            var b = a.GetComponent<LacrimosaNotesBoss>(); if (b == null) b = a.gameObject.AddComponent<LacrimosaNotesBoss>();
            b.bossName = "라크리모사"; b.bodyHeight = 1.7f;
            // 2026-11-26 플레이 메모 B17: 보스전에서는 경비봇이 하나도 없다 (예전에는 연출 무리가 전투 내내 남아 있었다)
            if (LacCrowd != null) { foreach (var o in LacCrowd) if (o != null) Object.Destroy(o); LacCrowd = null; }
            foreach (var t in Object.FindObjectsByType<Transform>()) if (t != null && t.name.StartsWith("CrowdBot")) Object.Destroy(t.gameObject);
            b.floorY = M("floor", Vector2.zero).y;
            // 복도에 설치된 스피커 셋 (부수면 공격이 약해진다)
            var spk = g.Config.GetSet("U_Speaker");
            Sprite ss = spk != null && spk.frames != null && spk.frames.Length > 1 ? spk.frames[1] : null;
            b.speakers.Clear();
            foreach (var x in new[] { 7.5f, 12f, 20.5f })   // 2026-11-27 플레이 메모 3차 15: 맵 가로 50 -> 25
            {
                var t = SpeakerTarget.Spawn(new Vector2(x, b.floorY), ss);
                b.speakers.Add(t);
            }
            foreach (var id in new[] { "spkL", "spkR" }) { var m = Marker.Find(id); if (m != null && m.SR != null) m.SR.enabled = false; }
            b.arenaMin = M("arena0", new Vector2(3, 0)).x; b.arenaMax = M("arena1", new Vector2(22, 0)).x;
            // 2026-11-26 플레이 메모 B17: 라비엘에게 벽까지 던져진 뒤라 전투 범위 밖일 수 있다 -> 전투는 원래 멈춰 섰던 자리에서
            float sx = LacStopX > 0 ? LacStopX : a.transform.position.x;
            a.transform.position = new Vector3(Mathf.Clamp(sx, b.arenaMin + 1f, b.arenaMax - 1f), a.transform.position.y, 0);
            if (a.view != null) a.view.Play("Idle");
            b.maxHp = 40;
            b.OnDefeated = () =>
            {
                if (g.State.D.lacrimosaResult == "none") g.State.D.lacrimosaResult = "subdued";
                g.RunEvent(Capture(g));
            };
            b.Activate(); // The boss-start cue covers skips and checkpoint recovery.
        }



        /// <summary>U: 라크리모사의 부름 -> 아우렐리우스 강림, 붉은 객체 감지로 루 구속 -> 검은 손 -> 루 소멸 -> 화이트아웃 -> 바이너리 분석기.</summary>
        static IEnumerator Capture(Game g)
        {
            var audio = SoundDirector.I;
            if (audio?.ChannelSound("bgm") == "bgm_lacrimosa_ost")
                audio.StopChannel("bgm", 0.65f);
            audio?.StopChannel("suspicion", 0.45f);
            yield return Cutscene.Play(g, "u_capture", CaptureBody(g), gg =>
            {
                var s = gg.State;
                s.Set("t_lac_done"); s.Set("u_capture_done");
                ShowActor("raviel_t", true);   // 6차 0번: 본문에서만 켜던 라비엘 (건너뛰어도 같은 끝 상태)
                var b = Object.FindAnyObjectByType<LacrimosaNotesBoss>(); if (b != null) b.Stop();
                if (gg.Companion != null) { Object.Destroy(gg.Companion.gameObject); gg.Companion = null; }
                gg.SaveNow("u_capture", false);
            });
            yield return g.LoadMap("M40", "start");
        }

        static IEnumerator CaptureBody(Game g)
        {
            yield return Lock(g);
            var b = Object.FindAnyObjectByType<LacrimosaNotesBoss>(); if (b != null) b.Stop();
            // 쓰러진 자세를 제대로 (전투가 끝나도 서 있지 않게)
            var lacA = A("lacrimosa"); if (lacA != null && lacA.view != null) lacA.view.Play(lacA.view.HasState("Down") ? "Down" : "Stagger");
            ShowActor("raviel_t", true);
            yield return g.Say("n_u_after");
            // 하늘에서 진동: 강림이 끝날 때까지 화면을 계속 크게 흔든다
            Cutscene.Shake(0.5f, 9f);
            Sfx.Play("sfx_transfer", 1f);
            g.Player.View.Flash(new Color(1f, 0.2f, 0.2f), 0.8f);
            // 객체 감지: 붉은 상자가 루를 구속한다 -> 검은 손
            Cutscene.Parallel(g, Vfx.DetectBox(g, g.Player.transform, 1.0f, 1.5f, 4f, new Color(1f, 0.15f, 0.15f)));
            yield return Vfx.BlackHands(g, new Vector2(LuPos(g).x + 1f, M("floor", LuPos(g)).y));
            yield return g.Say("n_u_detect");
            Sfx.Play("sfx_discharge_big", 1f);
            yield return g.UI.Flash(Color.white, 1f * FlashK, 0.8f);
            yield return g.UI.Fade(1f, 0.3f);
            if (LacCrowd != null) { foreach (var o in LacCrowd) if (o != null) Object.Destroy(o); LacCrowd = null; }
        }
    }

    /// <summary>경보 상태의 경비 기계: 루를 한 번 보면 쓰러질 때까지 계속 쫓아오며 쏜다 (M56 미니 전투).</summary>
    public class RelentlessAlert : MonoBehaviour
    {
        Guard gd; float t;
        void Awake() { gd = GetComponent<Guard>(); }
        void Update()
        {
            var g = Game.I;
            if (gd == null || g == null || g.Player == null || !gd.Alive || Hazard.Dt <= 0) return;
            t -= Hazard.Dt;
            if (t > 0) return;
            t = 1f;
            if (Mathf.Abs(g.Player.transform.position.x - transform.position.x) < 14f) gd.Alert(g.Player.transform.position, true);
        }
    }
}
