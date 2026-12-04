using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-25 스토리 재구성 (Notes D~M): 상자 장면 -> 승강장 타임러시 -> 승강기 추락 -> 지하 처리소 -> 시체 포식자 추격 ->
    /// 008 -> 쇠그물과 F -> 펌프 부품 잠입 -> 텐트 회의 -> 밤 -> 분쇄기 작전 -> 관제실 -> 비상 계단 -> 베넬의 방.
    /// 베넬 동행(초콜릿)이면 _v 대사, 도망/처치 루트면 _solo 대사 (결정 3-2: 폐기소는 루 혼자, 베넬 대사가 정보를 주던 줄만 바꿈).
    /// 메카닉(타임러시, 추격, 잠입 감지, 미니게임)은 Runtime/Rebuild/ 의 컴포넌트가 맡는다 (2026-11-25 단계 3).
    /// </summary>
    public static partial class StoryEvents
    {
        static readonly Dictionary<string, System.Func<Game, IEnumerator>> rebuildA = new Dictionary<string, System.Func<Game, IEnumerator>>
        {
            { "e_lift", PlatformLift },
            { "e2_gate", LiftGate },
            { "f_capsule", g => g.Say("n_f_capsule") }, { "f_bodies", g => g.Say("n_f_bodies") },
            { "f2_end", ChaseEnd },
            { "f2_pipe_1", DropPipe }, { "f2_pipe_2", DropPipe }, { "f2_pipe_3", DropPipe },
            { "o_wall_1", DropFirewall }, { "o_wall_2", DropFirewall }, { "o_wall_3", DropFirewall },
            { "h_brief", PartsBrief }, { "k_glass", GrinderGlass }, { "k_wire_op", GrinderWireOp }, { "k_wire_up", GrinderWireUp },
            { "h_part_pump", g => PartPickup(g, "pump") }, { "h_part_pipe", g => PartPickup(g, "pipe") }, { "h_part_filter", g => PartPickup(g, "filter") },
            { "m49_008", Talk008Hall },
            { "i_shop", g => g.Say("n_i_shop") },
            { "k_spray_1", g => SprayPoint(g, 1) }, { "k_spray_2", g => SprayPoint(g, 2) }, { "k_spray_3", g => SprayPoint(g, 3) },
            { "k_wire", GrinderWire }, { "k_pipes", GrinderPipes },
            { "l_008", Talk008Control }, { "l_card", ExitCard },
            { "m_hack", RoomHack },
            { "m_clothes", RoomClothes }, { "m_cabinet", RoomCabinet }, { "m_letter", RoomLetter }, { "m_photo", g => g.Say("n_m_photo") },
            { "m_bars", g => g.Say("n_m_bars") }, { "m_look", g => g.Say("n_m_look") },
        };

        // ============================================================ 공용 도우미
        /// <summary>베넬이 동료로 함께 다니는가 (초콜릿 루트, 7장 관찰실 전까지).</summary>
        static bool VA(Game g) => g.State.VenelleIsAlly;
        static bool VAlly(Game g) => VA(g);
        /// <summary>동행판(_v) / 혼자판(_solo) 대사 id.</summary>
        static string VS(Game g, string baseId) => baseId + (VA(g) ? "_v" : "_solo");


        /// <summary>인물 보이기/숨기기: 방 정의의 규칙(requireFlag show_id / hideFlag hide_id)을 따르는 플래그로 (저장, 불러오기 뒤에도 유지).</summary>
        internal static void ShowActor(string id, bool on)
        {
            var s = Game.I != null ? Game.I.State : null;
            if (s != null) { s.Set("show_" + id, on); s.Set("hide_" + id, !on); }
            foreach (var a in Object.FindObjectsByType<ActorSpawn>(FindObjectsInactive.Include))
                if (a.actorId == id) { a.gameObject.SetActive(true); if (on) a.exited = false; a.ForceRefresh(); }
        }

        /// <summary>장 시작 저장 (한 번만).</summary>
        static void ChapterStart(Game g, string ch, string checkpoint)
        {
            if (g.State.D.chapterId != ch) g.State.D.chapterId = ch;
            if (g.State.Once("ev_" + ch + "_start")) g.SaveNow(checkpoint, false);
        }

        public static bool Dead(Game g, string who)
        {
            var s = g.State;
            switch (who)
            {
                case "venelle": return s.D.venelleState == "dead";
                case "meilin": return s.Has("meilin_dead");
                case "lacrimosa": return false;
                case "aurelius": return s.Has("aurelius_dead");
                case "raviel": return s.D.ravielState == "dead";
            }
            return false;
        }

        static IEnumerator Play(Game g, string flag, IEnumerator body, System.Action<Game> fin = null)
        {
            if (g.State.Has(flag)) yield break;
            yield return Cutscene.Play(g, flag, body, gg => { gg.State.Set(flag); fin?.Invoke(gg); });
        }

        static IEnumerator Lock(Game g) { if (g.Player != null) { g.Player.ScriptControl = true; g.Player.AnimOverride = "Idle"; } yield break; }

        static IEnumerator OnEnterRebuildA(Game g, string mapId)
        {
            var s = g.State;
            switch (mapId)
            {
                case "M15":
                    s.D.chapterId = "ch1";
                    ShowActor("venelle_box", s.Has("d_to_box") && !s.Has("d_box_done"));
                    if (s.Has("d_to_box") && !s.Has("d_box_done")) yield return BoxScene(g);
                    break;
                case "M48":
                    ChapterStart(g, "ch2", "ch2_start");
                    yield return Play(g, "e_alarm", RushAlarm(g), gg => gg.State.Set(Facility.AlarmFlag));   // 6차 0번: 건너뛰어도 경보 상태
                    if (!s.Has("e_rush_done")) StartRush(g);
                    break;
                case "M59":
                    s.D.chapterId = "ch2";
                    if (!s.Has("e2_crash_done")) { yield return Play(g, "e2_board_done", LiftBoard(g)); yield return g.LoadMap("M16", "crash"); }
                    break;
                case "M16":
                    s.D.chapterId = "ch2";
                    if (g.Companion != null) g.Companion.HoldPose = null;   // 승강기 탑승 때 고정한 자세를 푼다
                    yield return Play(g, "e2_crash_done", LiftFall(g), FinishLiftFall);
                    break;
                case "M20":
                    ChapterStart(g, "ch3", "ch3_start");
                    // 2026-11-27 플레이 메모 3차 4: 처음 들어오면 아주 어둡고 루도 빛나지 않는다. "내가 불을 켤게" 뒤에 위이잉 소리와 함께 깜빡이며 켜진다
                    if (!s.Has("f_light_on")) DarkUntilLight(g, true);
                    yield return Play(g, "f_light_on", LightBody(g), gg => DarkUntilLight(gg, false));
                    Vfx.LuLight(g);
                    break;
                case "M21":
                    if (s.Has("f_light_on")) Vfx.LuLight(g);
                    break;
                case "M22":
                    s.D.chapterId = "ch3";
                    Vfx.LuLight(g);
                    yield return Play(g, "f2_started", Body(g, VS(g, "n_f2")));
                    if (!s.Has("f2_chase_done")) { g.MonologueId("n_f2_hint", 3f); StartChase(g, 4.15f, g.Map.bounds.xMax - 4.5f, new Color(0.35f, 0.08f, 0.08f, 0.9f), 0, "CorpsePredatorChase"); if (ChaseWall.Current != null) { ChaseWall.Current.noDashLine = "n_f2_nodash"; ChaseWall.Current.stepCue = "code:predator_chase_step"; ChaseWall.Current.stepEvery = SoundDirector.Bank != null ? SoundDirector.Bank.predatorStepEvery : 1f; } }
                    break;
                case "M49":
                    yield return Play(g, "g_meet_done", MeetBody(g, VS(g, "n_g_meet")), gg => ShowActor("kid008_meet", false));
                    // 008 은 홀에서 기다린다: 4장 부품 찾기 / 5장 준비와 거래
                    ShowActor("kid008_hall", (s.Has("g2_net_done") && !s.Has("h_return_done")) || (s.Has("j_night_done") && !s.Has("k_ready")));
                    break;
                case "M17":
                    s.D.chapterId = s.Has("h_parts_done") ? "ch4" : "ch3";
                    bool netNow = s.Has("g_meet_done") && !s.Has("g2_net_done");   // 이번 방문에 그물 장면 (F 가 걸어 나간다)
                    if (netNow) yield return Play(g, "g2_net_done", NetScene(g), FinNet);
                    if (s.Has("h_return_done") && !s.Has("h2_done")) yield return Play(g, "h2_done", DeliverBody(g), gg => { ShowActor("f_shelter", false); ShowActor("kid008_shelter", false); });
                    if (!netNow) ShowActor("f_shelter", !s.Has("h2_done") && s.Has("g2_net_done"));   // 2026-11-27 4차 4번: 방금 걸어 나간 F 를 같은 방문에 다시 세우지 않는다
                    // 2026-11-27 플레이 메모 3차 7: 텐트에서 쫓겨난 뒤 (텐트 밖): 008 과 대화 -> 베넬이 파이프 옆 틈으로 -> 루가 따라 들어간다
                    // 2026-11-27 5차 1번: 끝나면 왼쪽 파이프 입구의 경로로 넘어간다 (쫓겨난 밤이면 틈 통로 M60). 그 뒤 다시 들어오면 파이프로 걸어 들어가거나 왼쪽 끝으로 가야 넘어간다.
                    if (s.Has("i_tent_done") && !s.Has("i_out_done"))
                    {
                        yield return Cutscene.Play(g, "i_out", OutBody(g), gg => gg.State.Set("i_out_done"));
                        var pr = PipeEntrance.Find() != null ? PipeEntrance.Find().Resolve(s) : null;
                        yield return g.LoadMap(pr != null ? pr.map : "M60", pr != null ? pr.spawn : "start");
                    }
                    break;
                case "M18":
                    s.D.chapterId = "ch4";
                    if (s.Has("h2_done") && !s.Has("i_tent_done"))
                    {
                        yield return Play(g, "i_tent_done", TentBody(g, VS(g, "n_i_tent")));
                        try { yield return g.LoadMap("M17", "from_house"); }   // 2026-11-27 플레이 메모 3차 7: 텐트 밖 (거처) 에서 008 과 대화
                        finally { FinishTentWalk(); }   // 6차 2번: 다음 맵에 들어가면 걷기 배율을 끈다
                    }
                    // 쫓겨난 뒤 밤 장면을 아직 안 봤으면 (옛 저장 등) 텐트 밖으로
                    else if (s.Has("i_tent_done") && !s.Has("j_night_done")) yield return g.LoadMap("M17", "from_house");
                    break;
                case "M60":   // 2026-11-27 플레이 메모 3차 7: 파이프 틈 통로 (밤 장면 자리)
                    if (s.Has("i_tent_done") && !s.Has("j_night_done")) yield return NightScene(g);
                    if (g.Companion != null) { g.Companion.View.SetVisible(true); if (g.Companion.View.sr != null) g.Companion.View.sr.color = Color.white; }
                    break;
                case "M50":
                    yield return GrinderHallEnter(g);
                    break;
                case "M51":
                    ChapterStart(g, "ch5", "ch5_control");
                    yield return Play(g, "l_in_done", Body(g, VS(g, "n_l_in")), gg =>
                    {
                        if (gg.State.Once("got_battery_once")) gg.State.AddItem("battery_once");
                    });
                    ShowActor("f_control", !s.Has("l_out_done")); ShowActor("kid008_control", !s.Has("l_out_done"));
                    break;
                case "M23":
                    ChapterStart(g, "ch6", "ch6_start");
                    break;
                case "M24":
                    yield return DormEnter(g);
                    break;
                case "M25":
                    yield return Play(g, "m_room_seen", Body(g, "n_m_room"));
                    break;
            }
        }

        // ============================================================ F 지하 처리소 입구: 불 켜기 (M20), 파이프 틈 통로 (M60)
        /// <summary>어둠 막을 처음 들어온 진한 값으로 (on) / 방 정의 값으로 되돌린다 (off). 루의 빛도 그동안 막는다.</summary>
        public const float PitchDark = 0.93f;
        static readonly System.Collections.Generic.Dictionary<SpriteRenderer, float> darkBase = new System.Collections.Generic.Dictionary<SpriteRenderer, float>();

        internal static void DarkUntilLight(Game g, bool on)
        {
            var dg = g.Player != null ? g.Player.GetComponent<LuDarkGlow>() : null;
            foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
            {
                if (sr == null || !sr.name.StartsWith("Darkness")) continue;
                if (!darkBase.ContainsKey(sr)) darkBase[sr] = sr.color.a;
                var c = sr.color; c.a = on ? PitchDark : darkBase[sr]; sr.color = c;
            }
            if (!on) darkBase.Clear();
            if (dg != null) { dg.flickering = false; dg.Suppress(on); if (!on) dg.keepGlow = true; }
        }

        static void DarkAlpha(float a)
        {
            foreach (var kv in darkBase) if (kv.Key != null) { var c = kv.Key.color; c.a = a < 0 ? kv.Value : a; kv.Key.color = c; }
        }

        /// <summary>"엄청 깜깜해. 내가 불을 켤게" -> 위이잉 (임시 효과음) -> 꺼짐, 깜빡, 잠깐 꺼짐, 깜빡, 켜짐 -> 머리장식 빛.</summary>
        static IEnumerator LightBody(Game g)
        {
            yield return Lock(g);
            yield return g.Say(VS(g, "n_f_enter"));
            SoundDirector.Fire("code:light_flicker_m20");   // 2026-11-30 사운드 설정: 불 키려고 깜빡이기 시작 (전등 불 키기)
            yield return LightFlicker(g);
            yield return g.Say("n_f_light");
        }

        /// <summary>깜빡이며 켜지는 루의 빛 (켜짐 시간, 꺼짐 시간 순서). 켜지는 동안 어둠 막도 방 정의 값까지 옅어진다.</summary>
        public static readonly float[] FlickerSteps = { 0.08f, 0.22f, 0.12f, 0.45f, 0.1f, 0.16f };
        internal static IEnumerator LightFlicker(Game g)
        {
            var p = g.Player; if (p == null) yield break;
            var dg = p.GetComponent<LuDarkGlow>();
            if (p.View.HasState("Charge")) p.AnimOverride = "Charge";
            Sfx.Play("sfx_gen_whirr", 0.9f);
            yield return Cutscene.Wait(0.5f);
            if (dg != null) dg.flickering = true;
            for (int i = 0; i < FlickerSteps.Length; i++)
            {
                bool lit = i % 2 == 0;
                if (dg != null) dg.ForceLit(lit);
                DarkAlpha(lit ? -1f : PitchDark);
                Sfx.Play("sfx_gen_flicker", 0.6f, lit ? 1.1f : 0.8f);
                yield return Cutscene.Wait(FlickerSteps[i]);
            }
            DarkAlpha(-1f);
            if (dg != null) { dg.flickering = false; dg.keepGlow = true; dg.Suppress(false); dg.ForceLit(true); }
            Sfx.Play("sfx_gen_flicker", 0.7f, 1.3f);
            if (p.AnimOverride == "Charge") p.AnimOverride = null;
        }

        /// <summary>대사 한 묶음만 있는 짧은 장면.</summary>
        static IEnumerator Body(Game g, string id)
        {
            yield return Lock(g);
            yield return g.Say(id);
        }

        /// <summary>2026-11-26 플레이 메모 M18: 텐트로 걸어가 드럼통 불 주위에 모인 F 와 생존자들을 보여 주고, 쫓겨나는 과정은 박자 모션으로, 끝에 밖으로 걸어 나간다.</summary>
        static IEnumerator TentBody(Game g, string id)
        {
            yield return Lock(g);
            var fire = M("tent_fire", LuPos(g) + new Vector2(10f, 0));
            // 2026-11-26 플레이 메모 B6: 구석의 생존자2 는 검은 실루엣으로 웅크려 있다가 일어선다 (지문 박자 accuse)
            var sv2 = A("sv2"); if (sv2 != null && sv2.view != null && sv2.view.sr != null) sv2.view.sr.color = Color.black;
            Cutscene.CamSnap(new Vector2(fire.x - 2f, LuPos(g).y + 3f));
            yield return Cutscene.LuMove(g, fire.x - 4.5f, 3.2f, "Walk");
            g.Player.SetFacing(1);
            yield return g.Say(id);
            TentGoAt = Time.time;
            // 2026-11-28 6차 2번: "가자, 린든!" 뒤 베넬이 먼저 나가고 루가 따라 나간다. 이 구간만 걷기 속도 배율 (sceneWalkSpeedMultiplier, 기본 1.35)
            // 을 이동 값과 걷기 그림 재생 속도에 함께 곱한다 (timeScale 은 그대로). 배율은 맵이 바뀔 때까지 (FinishTentWalk) 유지.
            SceneWalk.Begin(); tentWalkOn = true;
            g.Player.SetFacing(-1);
            var comp = VA(g) ? g.Companion : null;
            if (comp != null) Cutscene.Parallel(g, Cutscene.Walk(comp.Actor, LuPos(g).x - 6.5f, 4f, "Walk", "Idle"));
            yield return Cutscene.LuMove(g, LuPos(g).x - 5f, 4f, "Walk");
        }

        /// <summary>6차 2번 측정 (테스트용): "가자" 대사가 끝난 시각.</summary>
        public static float TentGoAt = -1f;
        static bool tentWalkOn;
        /// <summary>텐트 퇴장 걷기 배율을 끈다 (다음 맵에 들어간 뒤, 건너뛰었을 때).</summary>
        internal static void FinishTentWalk() { if (tentWalkOn) { tentWalkOn = false; SceneWalk.End(); } }

        // ============================================================ D 상자 장면 (M15)
        static IEnumerator BoxScene(Game g)
        {
            var s = g.State;
            bool done = false;
            yield return Cutscene.Play(g, "d_box", BoxBody(g), gg => { });
            if (s.Has("d_box_done")) done = true;
            if (done) yield break;
            // 선택 (컷신 밖: 건너뛰기로 지나가지 않게)
            bool hasChoc = s.Count("chocolate") > 0;
            yield return g.AskEx("n_d_ask", new[] { true, hasChoc }, true);
            if (g.LastChoice == 1 && hasChoc)
            {
                s.UseItem("chocolate");
                yield return Cutscene.Play(g, "d_choc", Body(g, "n_d_choc"), gg =>
                {
                    var st = gg.State;
                    st.D.venelleState = "ally"; st.D.venelle.state = "stable"; st.D.venelle.hp = st.MaxHp("venelle");
                    st.Set("venelle_choco"); st.Set("c3_joined"); st.Set("d_box_done"); st.Set("c1_done"); st.Set("venelle_box_gone");
                    ShowActor("venelle_box", false);
                    var at = gg.Player != null ? (Vector2)gg.Player.transform.position + Vector2.left : Vector2.zero;
                    if (gg.Companion == null) gg.Companion = Companion.Spawn(gg, "venelle", at, 1);
                });
                g.MonologueId("n_d_joined", 3f);
                g.Checkpoint("c1_joined");
                yield break;
            }
            yield return Cutscene.Play(g, "d_flee", Body(g, "n_d_flee"), gg =>
            {
                var st = gg.State;
                st.D.venelleState = "apart"; st.D.venelle.state = "stable";
                st.Set("venelle_fled"); st.Set("d_box_done"); st.Set("c1_done");
            });
            yield return g.LoadMap("M48", "start");
        }

        static IEnumerator BoxBody(Game g)
        {
            var p = g.Player;
            p.ScriptControl = true;
            var v = A("venelle_box");
            if (v != null) p.Teleport(new Vector2(v.transform.position.x + 1.3f, p.transform.position.y));
            // 2026-11-26 플레이 메모 M15: 베넬은 서 있지 않고 앉은 채로 대화한다
            if (v != null && v.view != null) v.view.Play(v.view.HasState("SitQuiet") ? "SitQuiet" : "Sit");
            p.SetFacing(-1);
            g.UI.SetFade(1f);
            yield return g.UI.Fade(0f, 0.6f);
            yield return g.Say("n_d_box");
            // 발 동동 -> 손을 쭉 뻗자 베넬이 눈을 부릅 뜸
            p.AnimOverride = p.View.HasState("Fidget") ? "Fidget" : "Idle";
            yield return Cutscene.Wait(0.6f);
            p.AnimOverride = p.View.HasState("Reach") ? "Reach" : "Point";
            yield return Cutscene.Wait(0.4f);
            if (v != null) v.view.Play(v.view.HasState("WakeUp") ? "WakeUp" : "Idle", true);
            Sfx.Play("sfx_heartbeat", 0.5f);
            p.AnimOverride = "Fear";
            yield return g.Say("n_d_wake");
            p.AnimOverride = "BackAway";
            yield return Cutscene.LuMove(g, p.transform.position.x + 0.6f, 1.6f, "BackAway", 0.6f);
            p.AnimOverride = "Fear";
        }

        // ============================================================ E 승강장 복도 (M48)
        static IEnumerator RushAlarm(Game g)
        {
            yield return Lock(g);
            // 2026-11-26 플레이 메모 M48: 둘이 4~5걸음 걸어가다 경보가 울리고, 루가 깜짝 놀라 튀어 오른다
            yield return Cutscene.LuMove(g, LuPos(g).x + 4.5f, 3.6f, "Walk");
            yield return Cutscene.Wait(0.2f);
            Sfx.Play("sfx_alarm", 0.9f);
            Cutscene.Shake(0.12f, 0.4f);
            g.StartCoroutine(StageBeat.Run(g, new DLine { s = "narr", beat = true, act = "hop:lu|anim:lu:Fear", beatTime = 0.5f }));
            yield return Cutscene.Wait(0.55f);
            g.State.Set(Facility.AlarmFlag);
            Cutscene.Parallel(g, g.UI.Flash(new Color(1f, 0.15f, 0.1f), 0.2f * FlashK, 0.5f));
            yield return g.Say("n_e_alarm");
            yield return g.Say(VS(g, "n_e_alarm"));
            g.MonologueId("n_e_rush_hint", 3f);
        }

        /// <summary>복도 끝 열린 승강기에 몸을 던진다 -> M16 승강기 안.</summary>
        static IEnumerator PlatformLift(Game g)
        {
            if (g.State.Has("e_rush_done")) yield break;
            g.State.Set("e_rush_done");
            g.State.Set(Facility.AlarmFlag, false);
            Sfx.Play("sfx_door_slide", 0.9f);
            yield return g.LoadMap("M59", "start");   // 2026-11-26: 승강기가 있는 승강장 맵에서 탑승과 추락
        }

        // ============================================================ E2 승강기 탑승과 추락 (M59)
        static IEnumerator LiftBoard(Game g)
        {
            yield return Lock(g);
            var p = g.Player;
            var deck = Marker.Find("lift_deck");
            Vector2 lin = M("lift_in", LuPos(g) + new Vector2(18f, 0));
            Cutscene.CamSnap(new Vector2((LuPos(g).x + lin.x) / 2f, LuPos(g).y + 3f));
            yield return g.Say("n_e_board");                       // 루: 저기야! 뛰어!
            Cutscene.Parallel(g, Cutscene.LuMove(g, lin.x, 7.5f, "Walk"));
            // 2026-11-27 플레이 메모 3차 3: 베넬은 탑승 위치에 먼저 닿으면 그 자리에 그대로 서 있는다 (뒤에서 달려오는 루를 마중하러 다시 내려가지 않는다)
            if (g.Companion != null) Cutscene.Parallel(g, g.Companion.PullTo(M("lift_in2", lin + Vector2.right), 2.2f, "Idle"));
            for (float t = 0; t < 2.6f && Mathf.Abs(p.transform.position.x - lin.x) > 0.15f; t += Time.deltaTime) yield return null;
            p.SetFacing(-1);
            Sfx.Play("sfx_door_slide", 0.9f);
            yield return Cutscene.Wait(0.3f);
            // 대화를 하려는 찰나 흔들림 (대사 데이터의 지문 박자가 쿵 소리와 흔들림을 낸다)
            yield return g.Say(VS(g, "n_e2_lift"));
            // 엄청난 흔들림과 함께 승강기 칸이 아래로 떨어진다
            Cutscene.Parallel(g, g.UI.Flash(new Color(1f, 0.15f, 0.1f), 0.3f * FlashK, 0.6f));
            Sfx.Play("sfx_fall_whoosh", 1f, 0.7f);
            Cutscene.Shake(0.35f, 1.6f);
            p.Frozen = true;
            if (g.Companion != null) g.Companion.enabled = false;
            var movers = new System.Collections.Generic.List<Transform> { p.transform };
            if (deck != null) movers.Add(deck.transform);
            if (g.Companion != null) movers.Add(g.Companion.transform);
            var start = new System.Collections.Generic.List<Vector3>(); foreach (var m in movers) start.Add(m.position);
            for (float t = 0; t < 1.3f; t += Time.deltaTime)
            {
                float k = t / 1.3f; k = k * k;   // 점점 빨라진다
                for (int i = 0; i < movers.Count; i++) if (movers[i] != null) movers[i].position = start[i] + Vector3.down * (14f * k);
                yield return null;
            }
            yield return g.UI.Fade(1f, 0.4f);
            if (!SoundDirector.FireIf("code:lift_impact")) { Sfx.Play("sfx_debris", 1f, 0.6f); Sfx.Play("sfx_land", 1f, 0.6f); }   // 2026-11-30 사운드 설정
            Cutscene.Shake(0.4f, 0.5f);
            yield return Cutscene.Wait(0.6f);
        }

        // ============================================================ E2 승강기 추락 (M16)
        static IEnumerator LiftFall(Game g)
        {
            yield return Lock(g);
            g.UI.SetFade(1f);
            var sp = g.Map != null ? g.Map.GetSpawn("crash") : null;
            if (sp != null) g.Player.Teleport(sp.transform.position);
            // 2026-11-30: 화면이 열리기 전에 이미 누워 있다 (예전에는 서 있다가 화면이 열린 뒤 누웠다). 베넬이 먼저 일어나고 그 뒤 루.
            var player = g.Player;
            player.Frozen = true;
            player.AnimOverride = player.View.HasState("Down") ? "Down" : "Hurt";
            player.View.Play(player.AnimOverride, true);
            var ven = VA(g) ? g.Companion : null;
            if (ven != null)
            {
                ven.transform.position = (Vector2)player.transform.position + Vector2.right * 1.2f;
                ven.HoldPose = ven.View.HasState("Down") ? "Down" : "SitQuiet";
                ven.View.Face(-1);
                ven.View.Play(ven.HoldPose, true);
            }
            yield return null;
            yield return g.UI.Fade(0f, 0.6f);
            yield return Cutscene.Wait(0.7f);
            if (ven != null)
            {
                bool hasGetUp = ven.View.HasState("GetUp");
                ven.HoldPose = hasGetUp ? "GetUp" : "SitQuiet";
                ven.View.Play(ven.HoldPose, true);
                if (hasGetUp) yield return ven.View.WaitForAnimation("GetUp");
                else yield return Cutscene.Wait(0.45f);
                ven.HoldPose = "Idle";
                ven.View.Play("Idle");
            }
            yield return Cutscene.Wait(0.5f);
            player.AnimOverride = player.View.HasState("GetUp") ? "GetUp" : "Idle";
            player.View.Play(player.AnimOverride, true);
            yield return player.View.WaitForAnimation("GetUp");
            player.AnimOverride = "Idle";
            yield return g.Say("n_e2_crash");
        }

        static void FinishLiftFall(Game g)
        {
            if (g.Player == null) return;
            var spawn = g.Map?.GetSpawn("crash");
            if (spawn != null) g.Player.Teleport(spawn.transform.position);
            g.Player.Frozen = false;
            g.Player.AnimOverride = null;
            if (g.Companion != null) g.Companion.HoldPose = null;
        }

        /// <summary>음산한 입구 해킹 -> 지하 처리소.</summary>
        static IEnumerator LiftGate(Game g)
        {
            var s = g.State;
            if (!s.Has("e2_crash_done")) yield break;
            if (!s.Has("e2_gate_open"))
            {
                yield return Cutscene.Play(g, "e2_gate", GateBody(g), gg => gg.State.Set("e2_gate_open"));
            }
            yield return g.LoadMap("M20", "start");
        }

        static IEnumerator GateBody(Game g)
        {
            yield return Lock(g);
            g.Player.AnimOverride = g.Player.View.HasState("ReachPC") ? "ReachPC" : "Point";
            if (!SoundDirector.FireIf("code:gate_hack")) Sfx.Play("sfx_connect", 0.8f);   // 2026-11-30 사운드 설정: 음산한 입구 문 해킹
            Fx.Spawn("Spark", g.Player.Chest + new Vector2(g.Player.Facing * 0.6f, 0.2f), false, 31, 0.6f);
            yield return g.Say("n_e2_gate");
            Sfx.Play("sfx_door_slide", 0.9f);
        }

        // ============================================================ F2 추격 끝 (M22 -> M49)
        static IEnumerator ChaseEnd(Game g)
        {
            var s = g.State;
            if (!s.Has("f2_started") || s.Has("f2_chase_done")) yield break;
            yield return Cutscene.Play(g, "f2_end", EndBody(g), gg => gg.State.Set("f2_chase_done"));
            yield return g.LoadMap("M49", "start");
        }

        /// <summary>
        /// 2026-11-26 플레이 메모 B3: 추격 끝 연출이 소리와 글만 나오고 실제로는 아무것도 움직이지 않았다 (큰 파이프는 장식 그림 그대로).
        /// 루가 뒤돌아보면 끝의 큰 파이프가 실제로 떨어져 쫓아오던 포식자를 덮치고, 추격 판정을 끝낸 뒤 루(와 베넬)가 오른쪽으로 뛰어간다.
        /// </summary>
        static IEnumerator EndBody(Game g)
        {
            yield return Lock(g);
            var c = ChaseWall.Current;
            var p = g.Player;
            Transform pipe = null;
            foreach (var t in Object.FindObjectsByType<Transform>()) if (t.name == "BigPipe") { pipe = t; break; }
            float chaserX = c != null ? Mathf.Clamp(c.X, LuPos(g).x - 6f, LuPos(g).x - 2.5f) : LuPos(g).x - 4f;   // 화면 안에서 덮친다
            if (c != null) c.enabled = false;   // 연출 중에는 더 다가오지 않는다
            p.SetFacing(-1); p.AnimOverride = "Fear";
            if (c != null) yield return c.PredatorExitJump(chaserX);
            Sfx.Play("sfx_metal_creak", 1f, 0.6f);
            yield return Cutscene.Wait(0.35f);
            if (pipe != null)
            {
                Vector3 from = pipe.position, to = new Vector3(chaserX, (c != null ? c.floorY : LuPos(g).y) + 0.5f, 0);
                for (float t = 0; t < 0.55f && pipe != null; t += Time.deltaTime)
                {
                    float k = t / 0.55f;
                    pipe.position = Vector3.Lerp(from, to, k * k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.8f;
                    pipe.rotation = Quaternion.Euler(0, 0, 70f * k);
                    yield return null;
                }
            }
            Sfx.Play("sfx_debris", 1f, 0.6f); Cutscene.Shake(0.3f, 0.7f);
            Fx.Spawn("Smoke", new Vector2(chaserX, LuPos(g).y + 0.8f), false, 31, 1.4f);
            if (c != null) Object.Destroy(c.gameObject);
            yield return g.Say("n_f2_end");
            p.SetFacing(1); p.AnimOverride = null;
            yield return Cutscene.LuMove(g, g.Map.bounds.xMax - 1.2f, 6.2f, "Walk", 2f);
            yield return g.UI.Fade(1f, 0.35f);
        }

        // ============================================================ G 008 (M49)
        /// <summary>
        /// 2026-11-26 플레이 메모 (M22 의 008 만남): 왼쪽에서 뛰어온 루(와 베넬)가 맵 가운데에 서서 대화 -> ??? 가 말한 뒤 오른쪽에서 검은 실루엣이 걸어오고
        /// 빛을 받아 실루엣이 걷힌다 -> 008 이 "따라오세요" 하며 먼저 파이프까지 안내 -> 루 머리 위 "그러면 저 친구를 따라가보자" -> 008 이 파이프로 사라진다.
        /// </summary>
        /// 2026-11-26 플레이 메모 B3 (다시): 카메라를 고정하지 않고 루를 따라가 배경이 함께 움직인다 (예전에는 고정 카메라라 배경이 멈춰 있었다).
        /// 실루엣은 루 오른쪽 화면 끝에서 걸어 들어온다 (예전에는 맵 오른쪽 끝에서 4칸만 걸어 화면 밖에 있었다). 어둠은 추격 맵과 같다 (방 정의의 어둠 막).
        /// <summary>재회 장면 측정 (테스트용): 첫 대화창이 열린 순간의 루/베넬 방향, 카메라 중심 x, 두 사람 중간 x, 경계 때문에 덜 당긴 양, 실루엣이 화면 안인지.</summary>
        public struct MeetShot { public int luFace, venFace; public float camX, midX, clampLoss; public bool silhouetteOnScreen, measured; public int silhouetteOffFrames, dialogueFrames; }
        public static MeetShot LastMeet;

        static IEnumerator MeetBody(Game g, string id)
        {
            yield return Lock(g);
            var rig = CameraRig.Main; if (rig != null) rig.Release();
            var b = g.Map.bounds;
            float mid = b.center.x;
            g.UI.SetFade(0f);
            LastMeet = default;
            // 1. 루와 베넬이 왼쪽에서 뛰어와 맵 가운데에 선다
            yield return Cutscene.LuMove(g, mid + 1.5f, 6.5f, "Walk", 9f, jumpVelocity: 14.8f);   // 평평한 바닥 (가운데 쓰레기 더미 바로 오른쪽): 베넬이 더미 위에 겹쳐 서지 않게
            g.Player.SetFacing(1);
            // 2026-11-28 6차 1번: 실루엣이 나오고 첫 대화가 시작될 때 루와 베넬 모두 008 이 오는 오른쪽을 본다
            var comp = g.Companion;
            if (comp != null) { comp.HoldPose = "Idle"; comp.SetFace(1); }
            yield return StoryEvents.Pant(g, 0.6f);
            g.Player.AnimOverride = null;
            ShowActor("kid008_meet", true);
            yield return null;
            var k = A("kid008_meet");
            // 2026-11-28 6차 1번: 이 장면만 카메라를 오른쪽으로 당겨 두 사람(루, 베넬)의 중간을 화면 가운데에 둔다 (장면 단위 오버라이드, 끝나거나 건너뛰면 Release 로 복귀)
            float pairMid = comp != null ? (LuPos(g).x + comp.transform.position.x) / 2f : LuPos(g).x;
            if (rig != null) { rig.SceneFocusX = pairMid; rig.SceneFocusRate = 3f; }
            if (k != null)
            {
                // 화면 오른쪽 (루 + 8) 에서 검은 실루엣으로 시작: 지문 박자(reveal)에서 4칸 걸어와 루의 빛 안에서 드러난다.
                // 6차 1번: 당긴 카메라의 오른쪽 끝 안쪽 (0.9) 에서 시작해 걸어오는 내내 화면에 보인다
                float camRight = rig != null ? rig.Clamp(new Vector2(pairMid, rig.Position.y)).x + rig.HalfW : b.xMax;
                k.transform.position = new Vector3(Mathf.Min(b.xMax - 1.5f, LuPos(g).x + 8f, camRight - 0.9f), k.transform.position.y, 0);
                k.view.Face(-1);
                if (k.view.sr != null) { k.view.sr.color = Color.black; k.view.sr.sortingOrder = LuDarkGlow.LitOrder; }   // 어둠 막 위: 어두운 배경에 검은 윤곽이 보인다
            }
            Cutscene.Parallel(g, WatchMeet(g, k, pairMid));
            // 2. "???" 대화창 -> 3. 실루엣이 걸어와 드러남 -> 008 의 대사 -> "따라오세요."
            yield return g.Say(id);
            if (rig != null) rig.SceneFocusX = null;   // 안내 걷기는 다시 루를 따라간다
            if (k != null && k.view.sr != null) k.view.sr.color = Color.white;
            // 4. 008 이 파이프까지 안내한다. 루 머리 위에 "그러면 저 친구를 따라가보자", 008 이 파이프로 사라지면 루가 움직일 수 있다

            g.MonologueId("n_g_follow", 3f);
            if (k != null)
            {
                float px = M("pipe", k.transform.position + Vector3.right * 4).x;
                yield return Cutscene.Walk(k, px, 3f);
                if (k.view.sr != null)
                    for (float t = 0; t < 0.5f; t += Time.deltaTime) { var c = k.view.sr.color; c.a = 1f - t / 0.5f; k.view.sr.color = c; yield return null; }
            }
            ShowActor("kid008_meet", false);
        }

        /// <summary>대화 동안 측정: 첫 대화창이 열린 프레임의 방향과 카메라, 대화 내내 실루엣이 화면 안인지.</summary>
        static IEnumerator WatchMeet(Game g, Actor k, float pairMid)
        {
            var rig = CameraRig.Main;
            while (!g.UI.dialogue.Open) yield return null;
            // 방향은 첫 대화창이 열린 그 프레임에, 카메라는 부드럽게 당기기가 끝난 뒤 (최대 3초) 잰다
            var m = new MeetShot { measured = true, luFace = g.Player != null ? g.Player.Facing : 0, venFace = g.Companion != null && g.Companion.View != null ? g.Companion.View.Facing : 0, midX = pairMid };
            for (float w = 0; w < 3f && rig != null && Mathf.Abs(rig.Position.x - rig.Clamp(new Vector2(pairMid, rig.Position.y)).x) > 0.05f; w += Time.deltaTime) yield return null;
            m.camX = rig != null ? rig.Position.x : 0; m.clampLoss = rig != null ? rig.SceneFocusClampLoss : 0;
            while (g.UI.dialogue.Open || StageBeat.Active > 0)
            {
                m.dialogueFrames++;
                if (k != null && rig != null && k.view != null && k.view.sr != null)
                {
                    var bb = k.view.sr.bounds;
                    if (bb.max.x < rig.Position.x - rig.HalfW || bb.min.x > rig.Position.x + rig.HalfW) m.silhouetteOffFrames++;
                }
                LastMeet = m;
                yield return null;
            }
            m.silhouetteOnScreen = m.silhouetteOffFrames == 0;
            LastMeet = m;
        }

        // ============================================================ G2 쇠그물과 F (M17)
        /// <summary>그물 장면 F 가 멈춘 채 "멈추게" 한 뒤 루 앞까지 걸어오는 시간 (초). 플레이 메모 3차 5 의 기본값 3.5.</summary>
        public static float NetFWalkSeconds = 3.5f;
        /// <summary>연출 중에만 숨기고 끝나면 되돌리는 배경 생존자 / 연출 중에만 보이고 끝나면 숨기는 막대 든 생존자.</summary>
        static readonly string[] NetHideDuring = { "rag1", "rag2" }, NetOnlyDuring = { "sv_stick1", "sv_stick2" };

        /// <summary>
        /// 2026-11-27 플레이 메모 3차 5 (그물 맵 M17): 아이들(루, 베넬)이 왼쪽 기둥에 잘리지 않게 안쪽에 두고, 둘 다 움직이지 않는 자세 (루 누움, 베넬 앉음).
        /// 루 앞 생존자는 조금 떨어지고, 그 뒤에 막대 든 생존자 둘. 배경 생존자는 연출 중에만 숨긴다.
        /// F: 멈춘 채 "멈추게" -> 3~4초 걸어 루 앞 -> "할아범!" 생존자들이 오른쪽으로 물러남 -> 생존자를 보며 "조용히" -> 왼쪽(루)을 보며 "자네들..." -> 루가 앉는다
        /// -> 대화 -> F 는 오른쪽으로 걸어가다 사라진다 -> 008 과 이야기 (이 맵에서).
        /// </summary>
        static IEnumerator NetScene(Game g)
        {
            yield return Lock(g);
            var p = g.Player;
            foreach (var id in NetHideDuring) ShowActor(id, false);
            foreach (var id in NetOnlyDuring) ShowActor(id, true);
            ShowActor("sv1", true); ShowActor("f_shelter", false); ShowActor("kid008_shelter", true);
            yield return null;
            p.Teleport(M("net_lu", LuPos(g) + Vector2.right * 3f)); p.SetFacing(1);
            if (g.Companion != null)
            {
                g.Companion.transform.position = M("net_venelle", LuPos(g) + Vector2.left * 1.2f);
                g.Companion.View.Face(1);
                g.Companion.HoldPose = "SitQuiet";
            }
            var k8 = A("kid008_shelter");
            if (k8 != null) { k8.transform.position = M("net_008", LuPos(g) + Vector2.left * 2.5f); k8.view.Face(1); k8.view.Play(k8.view.HasState("Down") ? "Down" : "Hurt"); }
            var sv1 = A("sv1");
            if (sv1 != null) { sv1.transform.position = M("net_sv1", LuPos(g) + Vector2.right * 3.8f); sv1.view.Face(-1); }
            foreach (var id in NetOnlyDuring) { var a = A(id); if (a != null) { a.view.Face(-1); a.view.Play(a.view.HasState("Guard") ? "Guard" : "Idle"); StageBeat.HoldStick(g, a, false); } }
            var rig = CameraRig.Main; if (rig != null) rig.Snap();
            Sfx.Play("sfx_metal_creak", 1f); Cutscene.Shake(0.08f, 0.3f);
            p.AnimOverride = p.View.HasState("Down") ? "Down" : "Fear";
            p.View.PlayHeld(p.AnimOverride);
            yield return g.Say(VS(g, "n_g2_net"));
            p.AnimOverride = p.View.HasState("Down") ? "Down" : "Fear"; p.View.PlayHeld(p.AnimOverride);
            // F: 먼저 멈춘 채 "멈추게"
            ShowActor("f_shelter", true);
            // 2026-11-30 연출 검사: 자리를 먼저 옮긴 뒤 보이게 (예전에는 한 프레임 동안 거처 안 원래 자리에 보였다)
            var f = A("f_shelter");
            if (f != null) { f.transform.position = new Vector3(M("net_f_start", LuPos(g) + Vector2.right * 11f).x, f.transform.position.y, 0); f.view.Face(-1); f.view.Play("Idle"); if (f.view.sr != null) f.view.sr.sortingOrder += 2; }
            yield return null;
            yield return g.Say("n_g2_stop");
            // 3~4초 걸어서 루 앞까지
            if (f != null)
            {
                float to = LuPos(g).x + 2.2f;
                yield return Cutscene.Walk(f, to, Mathf.Abs(f.transform.position.x - to) / Mathf.Max(0.5f, NetFWalkSeconds), f.view.HasState("Limp") ? "Limp" : "Walk");
                f.view.Face(-1); f.view.Play("Idle");
            }
            // "할아범!" 생존자들이 오른쪽으로 조금씩 물러나 F 와 루 사이를 비운다
            yield return g.Say("n_g2_hal");
            foreach (var id in new[] { "sv1", "sv_stick1", "sv_stick2" }) { var a = A(id); if (a != null) Cutscene.Parallel(g, Cutscene.Walk(a, a.transform.position.x + 1.3f, 1.6f)); }
            yield return Cutscene.Wait(0.9f);
            foreach (var id in new[] { "sv1", "sv_stick1", "sv_stick2" }) { var a = A(id); if (a != null) a.view.Face(-1); }
            // 생존자들을 보며 꾸짖는다
            if (f != null) f.view.Face(1);
            yield return g.Say("n_g2_quiet");
            // 다시 왼쪽(루)을 보며
            if (f != null) f.view.Face(-1);
            yield return g.Say(VS(g, "n_g2_ask"));
            // 루가 누운 자세에서 앉는다
            p.AnimOverride = p.View.HasState("Sit") ? "Sit" : "Idle";
            yield return g.Say(VS(g, "n_g2_f"));
            // F 는 오른쪽으로 걸어가다 사라진다
            if (f != null) yield return Cutscene.WalkOffScreen(g, f, 1, 2.4f, f.view.HasState("Limp") ? "Limp" : null);
            ShowActor("f_shelter", false);
            yield return g.Say(VS(g, "n_g2_after"));
        }

        /// <summary>그물 장면 마무리 (끝까지 봐도, 건너뛰어도): 연출 중에만 있던 인물은 숨기고, 숨겼던 배경 인물은 되돌린다.</summary>
        static void FinNet(Game g)
        {
            ShowActor("sv1", false); ShowActor("kid008_shelter", false);
            // 2026-11-27 4차 4번: F 는 오른쪽으로 걸어 나갔다. 예전에는 여기서 다시 보이게 해 나간 자리(맵 끝)에 서 있었다. 다음에 M17 에 들어오면 제자리에 다시 나온다
            ShowActor("f_shelter", false);
            foreach (var id in NetOnlyDuring) ShowActor(id, false);
            foreach (var id in NetHideDuring) ShowActor(id, true);
            if (g.Companion != null) g.Companion.HoldPose = null;
            Vfx.SideFocus(g, false);
        }

        /// <summary>
        /// 2026-11-27 플레이 메모 3차 5: 부품을 찾고 008 이 "어서 돌아가요!" 한 뒤, 파이프로 다시 걸어 들어온다 (루, 베넬, 008).
        /// F 는 루와 베넬 쪽을 보고 이야기하고, 자기 말이 끝나면 오른쪽으로 걸어가다 사라진다 (지문 박자 leave).
        /// </summary>
        static IEnumerator DeliverBody(Game g)
        {
            yield return Lock(g);
            ShowActor("f_shelter", true); ShowActor("kid008_shelter", true);
            yield return null;
            var k8 = A("kid008_shelter");
            if (k8 != null) { k8.transform.position = new Vector3(LuPos(g).x - 0.6f, k8.transform.position.y, 0); k8.view.Face(1); }
            if (k8 != null) Cutscene.Parallel(g, Cutscene.Walk(k8, LuPos(g).x + 0.9f, 2.2f));
            yield return Cutscene.LuMove(g, LuPos(g).x + 2.8f, 2.6f, "Walk");
            var f = A("f_shelter");
            if (f != null) { f.transform.position = new Vector3(LuPos(g).x + 2.4f, f.transform.position.y, 0); f.view.Face(-1); f.view.Play("Idle"); }
            g.Player.SetFacing(1);
            yield return Cutscene.Wait(0.3f);
            yield return g.Say(VS(g, "n_h2"));
        }

        /// <summary>2026-11-27 플레이 메모 3차 7: 텐트 밖. 008 과 대화 -> 베넬이 "가자" 하고 파이프 옆 틈으로 먼저 들어가 사라진다 -> 루 "누나..!" 하고 따라 들어간다.</summary>
        static IEnumerator OutBody(Game g)
        {
            yield return Lock(g);
            var k = A("kid008_out");
            if (k != null) { k.view.Face(1); }
            yield return Cutscene.LuMove(g, k != null ? k.transform.position.x + 2.2f : LuPos(g).x - 3f, 2.6f, "Walk");
            g.Player.SetFacing(-1);
            yield return g.Say(VS(g, "n_i_out"));
            // 2026-11-27 5차 1번: 베넬은 "의지가 없나봐~" 바로 뒤의 지문 박자(pipe:venelle:pipe_left)로 왼쪽 파이프까지 걸어가 안으로 들어가며 사라진다.
            // 박자가 못 돌았으면 (인물을 못 찾는 등) 여기서 같은 도우미로 보낸다.
            Vector2 gap = M("pipe_left", M("gap", LuPos(g) + Vector2.left * 5f));
            if (VA(g) && g.Companion != null)
            {
                var c = g.Companion;
                if (c.View != null && c.View.gameObject.activeSelf) yield return Cutscene.WalkIntoPipe(g, c.Actor, gap.x, 2.8f);
                g.Player.SetFacing(gap.x > LuPos(g).x ? 1 : -1);
                yield return g.Say("n_i_gap_v");
            }
            if (k != null) k.view.Face(gap.x > k.transform.position.x ? 1 : -1);
            // 루도 파이프 입구까지 걸어가 안으로 들어간다 (입구를 지나면 파이프 몸통에 가려지고 흐려진다)
            yield return Cutscene.LuMove(g, gap.x + 0.3f, 2.8f, "Walk");
            float inX = gap.x - Cutscene.PipeEnterDepth;
            var lsr = g.Player.View.sr;
            for (float t = 0; t < 0.45f; t += Time.deltaTime)
            {
                var lp = g.Player.transform.position; lp.x = Mathf.Lerp(gap.x + 0.3f, inX, t / 0.45f); g.Player.transform.position = lp;
                if (lsr != null) { var col = lsr.color; col.a = 1f - t / 0.45f; lsr.color = col; }
                yield return null;
            }
            yield return g.UI.Fade(1f, 0.3f);
            if (lsr != null) lsr.color = Color.white;
        }

        /// <summary>
        /// 2026-11-27 플레이 메모 3차 7 (파이프 틈 통로 M60): 빛을 켜기 전까지 어둡다. 루가 걷다 "헉" "윽.. 머리 부딪히겠어" -> "누나..!" 하며 빛을 켠다 (깜빡이며)
        /// -> 불이 켜지면 베넬은 이미 앉아 있다 (팔다리를 움직이지 않는다) -> 그 자세로 대화.
        /// </summary>
        static IEnumerator GapBody(Game g, bool ally)
        {
            yield return Lock(g);
            var p = g.Player;
            if (ally && g.Companion != null)
            {
                var c = g.Companion;
                c.gameObject.SetActive(true); c.View.SetVisible(true); if (c.View.sr != null) c.View.sr.color = Color.white;
                c.transform.position = M("sit_venelle", LuPos(g) + Vector2.right * 10f);
                c.View.Face(-1); c.HoldPose = "SitQuiet";
            }
            g.UI.SetFade(1f);
            yield return g.UI.Fade(0f, 0.4f);
            yield return Cutscene.LuMove(g, M("lu_bump", LuPos(g) + Vector2.right * 5f).x, 2.2f, "Walk");
            StageBeatHop(g);
            yield return g.Say(ally ? "n_i_dark_v" : "n_i_dark_solo");
            SoundDirector.Fire("code:light_flicker_dark");   // 2026-11-30 사운드 설정: 불 켜려고 시동 (전기소리 1)
            yield return LightFlicker(g);
            yield return Cutscene.LuMove(g, M("sit_lu", LuPos(g) + Vector2.right * 4f).x, 2.2f, "Walk");
            p.SetFacing(1);
            p.AnimOverride = p.View.HasState("Sit") ? "Sit" : "Crouch";
        }

        static void StageBeatHop(Game g)
        {
            Sfx.Play("sfx_gen_gasp", 0.8f);
            g.StartCoroutine(StageBeat.Run(g, new DLine { s = "narr", beat = true, act = "hop:lu|anim:lu:Fear", beatTime = 0.4f }));
        }

        // ============================================================ H 펌프 부품 (M49 브리핑, M50 잠입)
        static IEnumerator PartsBrief(Game g)
        {
            var s = g.State;
            if (!s.Has("g2_net_done") || s.Has("h_parts_done")) yield break;
            if (s.Once("h_briefed")) yield return g.Say("n_h_brief");
        }

        static IEnumerator PartPickup(Game g, string part)
        {
            var s = g.State;
            if (!s.Once("part_" + part)) yield break;
            Sfx.Play("sfx_pickup", 0.8f);
            yield return g.Say(part == "pump" ? "n_h_pump" : part == "pipe" ? "n_h_pipe" : "n_h_filter");
            if (s.Has("part_pump") && s.Has("part_pipe") && s.Has("part_filter"))
            {
                s.Set("h_parts_done");
                g.MonologueId("n_k_back", 3f);
                g.Checkpoint("h_parts_done");
            }
        }

        /// <summary>홀의 008 과 대화: 4장 부품 전달 / 5장 보고, F 의 거래, 준비 됐어? (예 -> 분쇄기 작전).</summary>
        static IEnumerator Talk008Hall(Game g)
        {
            var s = g.State;
            if (s.Has("g2_net_done") && !s.Has("h_return_done"))
            {
                if (!s.Has("h_parts_done")) { if (!s.Has("h_briefed")) yield return PartsBrief(g); else yield return g.Say("n_h_need"); yield break; }
                yield return g.Say("n_h_done");
                s.Set("h_return_done");
                yield return g.LoadMap("M17", "from_pipe");
                yield break;
            }
            if (s.Has("j_night_done") && !s.Has("k_ready"))
            {
                if (SkipSolution(g)) MarkSolutionSkipped(s);
                bool prepped = s.Has("k_spray_done") && s.Has("k_wire_found") && s.Has("k_pipes_found");
                if (!prepped) { yield return g.Say(NeedLine(g)); yield break; }
                if (!s.Has("k_report_done"))
                {
                    yield return Cutscene.Play(g, "k_report", ReportBody(g), gg => { gg.State.Set("k_report_done"); ShowActor("f_hall", false); if (gg.Companion != null) gg.Companion.HoldPose = null; });
                    yield break;
                }
                yield return g.AskEx("n_k_ready", null, true);
                if (g.LastChoice != 0) yield break;
                s.Set("k_ready");
                ShowActor("kid008_hall", false);
                yield return g.LoadMap("M50", "pipe_hide");
            }
        }

        /// <summary>
        /// 2026-11-27 플레이 메모 3차 8: 루가 008 과 이야기하는 중에 F 목소리 -> 루가 깜짝 놀라 팔짝 뛰고 008 을 자기 뒤로 숨긴다 (루가 앞에 서서 가림)
        /// -> F 가 파이프에서 나와 루와 베넬 쪽으로 걸어오고, 도착하면 그들을 보며 이야기한다. 대화창은 걷기가 다 끝난 뒤에 나온다.
        /// </summary>
        public static float ReportFWalkSeconds = 3f;
        static IEnumerator ReportBody(Game g)
        {
            yield return Lock(g);
            var p = g.Player;
            var k8 = A("kid008_hall");
            if (k8 != null) { p.Teleport(new Vector2(k8.transform.position.x - 1.3f, LuPos(g).y)); k8.view.Face(-1); }
            p.SetFacing(1);
            if (g.Companion != null) { g.Companion.transform.position = LuPos(g) + Vector2.left * 1.3f; g.Companion.View.Face(1); g.Companion.HoldPose = "Idle"; }
            yield return g.Say(SkipSolution(g) ? "n_k_report_solo" : "n_k_report");
            yield return g.Say("n_k_report_f");
            // 깜짝 놀라 팔짝 -> 왼쪽(목소리)을 보고 008 앞에 선다
            StageBeatHop(g);
            p.SetFacing(-1); p.AnimOverride = p.View.HasState("Fear") ? "Fear" : "Idle";
            if (g.Companion != null) g.Companion.View.Face(-1);
            if (k8 != null)
            {
                k8.view.Play(k8.view.HasState("Hide") ? "Hide" : "Idle");
                Cutscene.Parallel(g, Cutscene.Walk(k8, LuPos(g).x + 0.6f, 3f, "Walk", k8.view.HasState("Hide") ? "Hide" : "Idle"));
            }
            yield return Cutscene.Wait(0.5f);
            // F 가 파이프에서 나와 걸어온다
            ShowActor("f_hall", true);
            yield return null;
            var f = A("f_hall");
            if (f != null)
            {
                float stop = (g.Companion != null ? g.Companion.transform.position.x : LuPos(g).x) - 1.9f;
                float start = M("f_pipe", new Vector2(stop - 4f, 0)).x;
                if (start > stop - 1f) start = stop - 4f;
                f.transform.position = new Vector3(start, f.transform.position.y, 0);
                f.view.Face(1);
                yield return Cutscene.Walk(f, stop, Mathf.Abs(stop - start) / Mathf.Max(0.5f, ReportFWalkSeconds), f.view.HasState("Limp") ? "Limp" : "Walk");
                f.view.Face(1); f.view.Play("Idle");
            }
            yield return Cutscene.Wait(0.2f);
            yield return g.Say("n_k_report2");
            ShowActor("f_hall", false);
            if (g.Companion != null) g.Companion.HoldPose = null;
        }

        // ============================================================ I~J 텐트 뒤, 밤 (M60 콘크리트 파이프 아래, 옛 M19)
        static IEnumerator NightScene(Game g)
        {
            var s = g.State;
            if (!s.Has("i_out_done")) s.Set("i_out_done");
            if (!s.Has("i_gap_lit"))
            {
                DarkUntilLight(g, true);
                yield return Cutscene.Play(g, "i_gap", GapBody(g, VA(g)), gg =>
                {
                    DarkUntilLight(gg, false); gg.State.Set("i_gap_lit");
                    if (gg.Companion != null) { gg.Companion.gameObject.SetActive(true); gg.Companion.View.SetVisible(true); if (gg.Companion.View.sr != null) gg.Companion.View.sr.color = Color.white; if (VA(gg)) gg.Companion.HoldPose = "SitQuiet"; }
                });
            }
            if (VA(g))
            {
                // 2026-11-26 플레이 메모 B7: 루와 베넬의 대화는 베넬이 앉은 채로 (팔다리를 움직이지 않는다)
                if (g.Player != null) { g.Player.ScriptControl = true; g.Player.Teleport(M("sit_lu", LuPos(g))); g.Player.SetFacing(1); g.Player.AnimOverride = g.Player.View.HasState("Sit") ? "Sit" : "Crouch"; }
                if (g.Companion != null)
                {
                    g.Companion.transform.position = M("sit_venelle", LuPos(g) + Vector2.right);
                    g.Companion.View.Face(-1);
                    g.Companion.HoldPose = "SitQuiet";
                }
                // 파이프 밖: 베넬이 그 앞에서 가만히 서 있다 -> 린든도 누나가 간부라 싫니? [좋아 / 싫어]
                if (s.GetVar("linden_answer") == 0)
                {
                    yield return g.AskEx("n_j_ask", null, true);
                    s.SetVar("linden_answer", g.LastChoice == 0 ? 1 : 2);
                }
                yield return Cutscene.Play(g, "j_night", NightBody(g, true), FinNight);
            }
            else yield return Cutscene.Play(g, "j_night", NightBody(g, false), FinNight);
        }

        /// <summary>2026-11-26 플레이 메모 M18: 콘크리트 파이프 아래에 앉은 채 대화. 008 은 배경에 미리 있지 않고, 대사가 나온 뒤 오른쪽에서 걸어온다.</summary>
        static IEnumerator NightBody(Game g, bool ally)
        {
            yield return Lock(g);
            var p = g.Player;
            p.Teleport(M("sit_lu", LuPos(g))); p.AnimOverride = p.View.HasState("Sit") ? "Sit" : "Crouch";
            if (g.Companion != null) { g.Companion.transform.position = M("sit_venelle", LuPos(g) + Vector2.right); g.Companion.HoldPose = "SitQuiet"; }
            if (ally) yield return g.Say("n_j_night");
            yield return g.UI.Fade(1f, 0.8f);
            yield return Cutscene.Wait(0.6f);
            yield return g.UI.Fade(0f, 0.8f);
            // 2026-11-26 플레이 메모 B7: 008 은 모습을 먼저 보이지 않는다. "??? 진짜로 나갈꺼야?" 뒤에 오른쪽에서 쭈뼛대며 걸어와 중간에 멈춘다 (지문 박자 shyin)
            ShowActor("kid008_night", true);
            // 2026-11-30 연출 검사: 켠 그 프레임에 바로 숨긴다 (예전에는 한 프레임 동안 원래 자리에 보였다 -> 대사보다 먼저 보임)
            var k = A("kid008_night");
            if (k != null)
            {
                k.transform.position = M("kid008_enter", k.transform.position);
                var sp = k.GetComponent<ActorSpawn>(); if (sp != null) { sp.HideForCutscene = true; sp.ForceRefresh(); }
                if (k.view != null) k.view.SetVisible(false);
            }
            yield return null;
            yield return g.Say(ally ? "n_j_008_v" : "n_j_008_solo");
            ShowActor("kid008_night", false);
            p.AnimOverride = null;
            if (g.Companion != null) g.Companion.HoldPose = null;
        }

        static void FinNight(Game g)
        {
            var s = g.State;
            if (g.Companion != null) g.Companion.HoldPose = null;
            s.Set("j_night_done");
            ShowActor("kid008_night", false);
            s.D.chapterId = "ch5";
            g.SaveNow("ch5_start", false);
        }

        // ============================================================ H, K 분쇄기 홀 (M50)
        static IEnumerator GrinderHallEnter(Game g)
        {
            var s = g.State;
            var start = g.Map != null ? g.Map.GetSpawn("start") : null;
            float floor = start != null ? start.transform.position.y : g.Player != null ? g.Player.transform.position.y : 0;
            // 2026-11-26 플레이 메모 B8: 작전 날. 들어오자마자 시작하지 않는다. 깨어 있는 포식자의 어그로를 끌며 분쇄기 배선관까지 가서 상호작용하면 시작
            if (s.Has("k_ready") && !s.Has("k_grind_done"))
            {
                TimeAttack.Stop(g);
                GrinderMission.Apply(g);   // 2026-11-27 5차 2-1: 목표 문구는 미션 상태에서
                PredatorPatrol.Spawn(30f, floor, 8f, 58f, false);
                yield break;
            }
            if (s.Has("k_grind_done")) { SpawnGrinderTop(g); SpawnCorpse(g, true); GrinderMission.Apply(g); yield break; }
            if (s.Has("j_night_done") && !s.Has("k_report_done"))
            {
                ChapterStart(g, "ch5", "ch5_prep");
                if (SkipSolution(g)) MarkSolutionSkipped(s);   // 2026-11-27 4차 6-1: 혼자면 전선만 찾으면 된다
                s.Once("k_prep_said");
                GrinderMission.Apply(g);   // 2026-11-27 5차 2-1: 목표 문구(남은 용액 자리 수)와 뿌린 웅덩이를 미션 상태로 되돌린다
                PredatorPatrol.Spawn(36f, floor, 12f, 58f, true);
                yield break;
            }
            // 2026-11-26 플레이 메모 B5: 부품 셋을 다 줍고 죽어 되살아나도 (h_parts_done, 아직 F 에게 돌아가지 않음) 포식자가 남아 있다
            if (s.Has("g2_net_done") && !s.Has("h_return_done"))
            {
                ChapterStart(g, "ch4", "ch4_start");
                if (!s.Has("h_parts_done") && s.Once("h_hint_said")) g.MonologueId("n_h_hint", 4f);
                else GrinderMission.Apply(g);
                PredatorPatrol.Spawn(36f, floor, 12f, 58f, false);
            }
        }

        /// <summary>
        /// 2026-11-27 4차 6-1: 베넬이 없으면 (VA false) 포식자에게 용액을 뿌리는 단계를 모두 건너뛴다.
        /// 용액 뿌리기 3곳, 용액 설명 대사, 준비 혼잣말, 위쪽 파이프 조사, 작전 중 파이프 떨어뜨리기(슬로 타이밍 3번)와 그 키 안내.
        /// 준비 조건은 끊긴 전선 하나만 남고, 작전은 전기 충전(분쇄기 전원 미니게임) 완료가 다음 단계(차단 문, 포식자 돌진)의 조건이다.
        /// </summary>
        public static bool SkipSolution(Game g) => !VA(g);
        public static readonly string[] SolutionSkipList = { "k_spray_1~3 (용액 뿌리기 조사 3곳, Space 꾹 누르기 안내)", "n_k_spray_how_solo (용액 설명)", "n_k_spray", "n_k_prep (용액을 뿌리자 혼잣말)", "k_pipes (n_k_pipes_solo, 위쪽 파이프 조사)", "작전 중 PipeShot 3번 (스페이스바: 파이프를 떨어뜨린다 안내)", "n_k_come_solo 의 파이프 줄", "n_k_report 의 용액, 파이프 설명" };

        /// <summary>혼자일 때 용액·파이프 준비를 끝난 것으로 표시한다 (조사 지점이 hideFlag 로 숨는다).</summary>
        static void MarkSolutionSkipped(GameState s)
        {
            foreach (var f in new[] { "k_spray_1", "k_spray_2", "k_spray_3", "k_spray_done", "k_spray_how", "k_pipes_found", "k_prep_said", "k_solution_skipped" }) if (!s.Has(f)) s.Set(f);
        }

        static IEnumerator SprayPoint(Game g, int n)
        {
            var s = g.State;
            if (SkipSolution(g)) { MarkSolutionSkipped(s); PrepCheck(g); yield break; }
            if (!GrinderMission.CanSpray(s, n, false)) yield break;
            // 2026-11-26 플레이 메모 B8: 처음 한 번은 베넬이 용액 쓰는 법을 대화창으로 알려 준다. 스페이스바를 꾹 누르면 베넬이 바닥에 흩뿌린다 (혼자면 루가 약품을)
            bool ally = VA(g) && g.Companion != null;
            if (s.Once("k_spray_how")) yield return g.Say(VS(g, "n_k_spray_how"));
            if (ally)
            {
                var cv = g.Companion;
                cv.HoldPose = cv.View.HasState("Spray") ? "Spray" : "Attack";
                cv.transform.position = new Vector3(LuPos(g).x - 0.9f, cv.transform.position.y, 0);
                cv.View.Face(1);
            }
            var sprayCo = g.StartCoroutine(SprayMist(g, ally));
            yield return Minigames.Hold(g, ally ? "Space 를 꾹 누르고 있으면 베넬이 바닥에 용액을 뿌린다" : "Space 를 꾹 누르고 있으면 약품을 바닥에 뿌린다", 1.4f);
            if (sprayCo != null) g.StopCoroutine(sprayCo);
            if (ally) g.Companion.HoldPose = null;
            GrinderMission.Puddle(g, n, M("spray" + n, LuPos(g)));
            s.Set("k_spray_" + n);
            Sfx.Play("sfx_bubble", 0.8f);
            yield return g.Say("n_k_spray");
            if (s.Has("k_spray_1") && s.Has("k_spray_2") && s.Has("k_spray_3")) s.Set("k_spray_done");
            PrepCheck(g);
        }

        static IEnumerator SprayMist(Game g, bool ally)
        {
            while (true)
            {
                Vector2 from = ally && g.Companion != null ? (Vector2)g.Companion.transform.position + new Vector2(0.4f, 0.9f) : g.Player.Chest;
                Fx.Spawn("ToxicMist", from + new Vector2(Random.Range(0.6f, 2.2f), Random.Range(-0.9f, -0.3f)), false, 31, 0.6f);
                if (Random.value < 0.25f) Sfx.Play("sfx_acid", 0.35f, 1.3f);
                yield return Cutscene.Wait(0.08f);
            }
        }


        static IEnumerator GrinderWire(Game g)
        {
            var s = g.State;
            if (!s.Has("j_night_done")) yield break;
            yield return g.Say("n_k_wire");
            s.Set("k_wire_found");
            PrepCheck(g);
        }

        static IEnumerator GrinderPipes(Game g)
        {
            var s = g.State;
            if (!s.Has("j_night_done")) yield break;
            if (SkipSolution(g)) { MarkSolutionSkipped(s); PrepCheck(g); yield break; }
            yield return g.Say(VS(g, "n_k_pipes"));
            s.Set("k_pipes_found");
            PrepCheck(g);
        }

        /// <summary>준비 한 단계를 마칠 때마다: 미션 상태(플래그)를 체크포인트로 저장하고 (되살아나면 맵 시작 자리에서 이 상태로), 목표 문구를 갱신한다.</summary>
        static void PrepCheck(Game g)
        {
            var s = g.State;
            if (s.Has("k_spray_done") && s.Has("k_wire_found") && s.Has("k_pipes_found") && s.Once("k_prep_all")) g.MonologueId("n_k_back", 3f);
            if (g.CurrentMapId == "M50") g.SaveNow("k_prep", false, "start");
            GrinderMission.Apply(g);
        }

        /// <summary>2026-11-27 5차 2-1: 준비가 덜 됐을 때 008 에게 말을 걸면, 남은 일을 그대로 말한다 (예전: "아직 둘러볼 곳이 남았어.").</summary>
        static string NeedLine(Game g)
        {
            var s = g.State;
            int left = SkipSolution(g) ? 0 : GrinderMission.SprayLeft(s).Count;
            if (left > 0) return "n_k_need_spray" + left;
            if (!s.Has("k_wire_found")) return "n_k_need_wire";
            if (!SkipSolution(g) && !s.Has("k_pipes_found")) return "n_k_need_pipes";
            return "n_k_need";
        }

        /// <summary>
        /// K 분쇄기 작전: 008 유인 (연출) -> 연타 게이지 3칸으로 분쇄기 가동 -> 차단 문이 올라감 -> 포식자 접근 ->
        /// 슬로모션 3번 타이밍 (베넬 용액 / 혼자면 약품으로 천장 파이프를 떨어뜨림) -> 포식자 분쇄 -> 관제실 유리창.
        /// 조작 부분은 컷신 밖이다 (건너뛰기로 지나가지 않는다).
        /// </summary>
        /// <summary>분쇄기 배선관 (작전 날): 상호작용하면 008 이 괴물을 끌고 타임어택이 시작된다.</summary>
        static IEnumerator GrinderWireOp(Game g)
        {
            var s = g.State;
            if (!s.Has("k_ready") || s.Has("k_grind_done")) yield break;
            yield return GrinderOperation(g);
            if (s.Has("k_grind_done")) g.UI.hud.SetGoal("");
        }

        /// <summary>
        /// K 분쇄기 작전 (2026-11-26 플레이 메모 B8 순서):
        /// 배선관 상호작용 -> 008 이 괴물의 어그로를 끈다, 타임어택 시작 (전체 GrinderOpSettings.TotalSeconds) ->
        /// 그 안의 PowerSeconds 안에 전원 미니게임 -> 차단 문이 올라가고 괴물이 아주 빠르게 달려온다 ->
        /// 베넬 용액으로 파이프를 떨어뜨린다 (세 번, 맞을 때마다 괴물이 느려진다) -> 마지막에 "껙" 하며 비틀대다 분쇄기 앞에 쓰러진다 ->
        /// 쓰러진 괴물을 밟고 오른 사람들 "이제 어떻게 올라가지?" -> 루가 늘어진 전선을 타고 사람들을 옮긴다 (계단은 만들지 않는다).
        /// 실패 (시간 초과, 너무 많이 놓침) -> 008 이 잡힌다 -> 체크포인트에서 다시.
        /// </summary>
        static IEnumerator GrinderOperation(Game g)
        {
            var s = g.State;
            s.Set("k_grind_started");
            foreach (var pp in Object.FindObjectsByType<PredatorPatrol>()) Object.Destroy(pp.gameObject);   // 008 이 어그로를 가져간다 (연출 괴물로 바꾼다)
            OpLureStart = Time.time;
            if (!s.Has("k_lure_done"))
            {
                yield return Cutscene.Play(g, "k_lure", Body(g, VS(g, "n_k_lure")), gg => gg.State.Set("k_lure_done"));
                // 2026-11-27 5차 2-1: 작전(타임어택) 단계를 체크포인트로 저장 (되살아나면 분쇄기 앞에서, 유인 연출 없이 다시)
                g.SaveNow("k_op", false, "grinder");
                GrinderMission.Apply(g);
            }
            TimeAttack.Begin(g, GrinderOpSettings.TotalSeconds, "008 이 버티는 시간");
            yield return Cutscene.Play(g, "k_grind_line", StartPowerBody(g), null);
            float powerLimit = Mathf.Min(GrinderOpSettings.PowerSeconds, Mathf.Max(1f, TimeAttack.Left));
            HoldPowerPose(g, true);
            yield return Minigames.Grinder(g, 3, n => { Sfx.Play("sfx_pc_on", 0.7f, 0.5f + n * 0.15f); Cutscene.Shake(0.03f * n, 0.4f); }, powerLimit, GrinderOpSettings.PowerMaxMiss);
            HoldPowerPose(g, false);
            if (!Minigames.LastResult || (TimeAttack.Expired && !GameInput.AutoAdvance))
            {
                TimeAttack.Stop(g);
                yield return Cutscene.Play(g, "k_fail", Body(g, "n_k_fail"), null);
                g.OnPlayerDown();
                yield break;
            }
            s.Set("k_power_done");   // 전기 충전 완료: 다음 단계(차단 문, 포식자 돌진)의 조건
            yield return Cutscene.Play(g, "k_gate", GateCome(g), null);
            try { yield return MonsterCharge(g); }
            finally
            {
                TimeCtl.Clear(CoopTime);
                g.InPredatorTiming = false;
                if (g.Companion != null) g.Companion.HoldPose = null;
                if (g.Player != null)
                {
                    g.Player.Frozen = false;
                    g.Player.AnimOverride = null;
                }
                DoorTouch.End();   // 3-1: 발사가 끝나면 손을 뗀다
                var rig = CameraRig.Main; if (rig != null) rig.Release();   // 3-2: 원래 구도로 (중간에 끊겨도)
            }
            bool failed = TimeAttack.Expired && !GameInput.AutoAdvance && PredatorPuppet.Current != null && !PredatorPuppet.Current.collapsed;
            TimeAttack.Stop(g);
            if (failed)
            {
                yield return Cutscene.Play(g, "k_fail", Body(g, "n_k_fail"), null);
                g.OnPlayerDown();
                yield break;
            }
            yield return Cutscene.Play(g, "k_grinder", CrushBody(g), gg => { gg.State.Set("k_grind_done"); });
            yield return Cutscene.Play(g, "k_wire_up", WireUpBody(g), gg => { gg.State.Set("k_wire_up_done"); SpawnGrinderTop(gg); });
        }

        // ============================================================ 2026-11-27 5차 2-2 ~ 2-6: 분쇄기까지 달려가 전기 공급, 용액 발사와 방전, 포식자 반응과 쓰러짐
        /// <summary>테스트 기록: 유인 연출 시작, "시작하자!" 시작, 베넬이 달려 도착하는 데 걸린 시간, 그때 두 사람의 방향.</summary>
        public static float OpLureStart, OpStartLineAt, OpVenelleRunSeconds = -1;
        public static int OpStartFacingLu, OpStartFacingVen;
        /// <summary>테스트 기록: 발사/방전 한 번마다 (번호, 루 방전, 베넬 발사, 포식자 감전 횟수, 밀려난 거리, 그때 접근 속도).</summary>
        public static readonly List<(int k, bool lu, bool ven, int shocks, float knock, float speed)> ShockLog = new List<(int, bool, bool, int, float, float)>();
        /// <summary>포식자 접근 속도 (1, 2, 3 번째: 처음엔 아주 빠르고 점점 느리다), 맞을 때 밀려나는 거리, 분쇄기와의 간격.</summary>
        public static readonly float[] ApproachSpeeds = { 11f, 5f, 2.4f };
        public static readonly float[] KnockDist = { 1.2f, 1.8f, 2.6f };
        public const float CorpseGap = 1f;

        /// <summary>
        /// 유인 연출 뒤: 루와 베넬이 분쇄기 옆 자리로 달려가 (베넬은 2초 안에 도착하도록 달리는 속도를 정한다) 둘 다 왼쪽(포식자가 오는 쪽)을 보고
        /// 루가 "시작하자!" 하면 바로 전기 공급(분쇄기 전원 미니게임)이 시작된다.
        /// 예전 원인: 유인 연출 마지막 박자(move:venelle:4)가 베넬을 걷게 하는 동안 동료 따라가기(Companion.Update)가 매 프레임 루의 발자취 쪽으로
        /// 되돌려서 제자리걸음처럼 천천히 움직였고, 연출은 그 걷기가 끝날 때까지(최대 8초) 기다렸다. 이제 연출 이동 중에는 따라가기를 멈춘다 (Cutscene.Walk).
        /// </summary>
        static IEnumerator StartPowerBody(Game g)
        {
            yield return Lock(g);
            float floor = LuPosFloor(g);
            // 2026-11-28 6차 3-1: 루는 분쇄기 문(왼쪽 면)에 붙어 서서 뒤로 뻗은 손이 문의 스파크 접점에 닿는다
            Vector2 luSpot = new Vector2(DoorContact(g).x - DoorTouch.Reach, floor), venSpot = M("grind_ven", luSpot + Vector2.left * 1f);
            OpVenelleRunSeconds = -1;
            var c = VA(g) ? g.Companion : null;
            float runStart = Time.time;
            bool venDone = c == null;
            if (c != null)
            {
                float dist = Mathf.Abs(c.transform.position.x - venSpot.x);
                float speed = Mathf.Max(6.5f, dist / 1.6f);   // 달려서 1.6초 안에
                g.StartCoroutine(RunThen(Cutscene.Walk(c.Actor, venSpot.x, speed, c.View.HasState("Run") ? "Run" : "Walk", "Idle"), () => { venDone = true; OpVenelleRunSeconds = Time.time - runStart; }));
            }
            yield return Cutscene.LuMove(g, luSpot.x, 6f, g.Player.View.HasState("Run") ? "Run" : "Walk", 3f);
            for (float t = 0; !venDone && t < 3f; t += Time.deltaTime) yield return null;
            if (c != null && OpVenelleRunSeconds < 0) OpVenelleRunSeconds = Time.time - runStart;
            HoldPowerPose(g, true);
            OpStartFacingLu = g.Player.Facing; OpStartFacingVen = c != null ? c.View.Facing : 0;
            OpStartLineAt = Time.time;
            yield return g.Say("n_k_start");
            yield return g.Say(VS(g, "n_k_grind"));
        }

        /// <summary>2026-11-27 5차 2: 검수 도구 시작 지점. 작전 날 분쇄기 배선관 앞에서 바로 작전을 시작한다 (유인 -> 전기 공급 -> 발사와 방전 -> 쓰러짐).</summary>
        static IEnumerator ReviewGrinderOp(Game g)
        {
            if (g.Player != null) g.Player.Teleport(new Vector2(57.4f, LuPosFloor(g)));
            yield return null;
            yield return GrinderWireOp(g);
        }

        static IEnumerator RunThen(IEnumerator e, System.Action done) { yield return e; done?.Invoke(); }

        /// <summary>분쇄기 문의 스파크 접점 (문 왼쪽 면, 루 손 높이).</summary>
        internal static Vector2 DoorContact(Game g)
        {
            var b = g.Map.bounds; float floor = LuPosFloor(g);
            float x = M("grinder_left", new Vector2(b.xMax - 7f, floor)).x;
            return new Vector2(x - 0.05f, floor + DoorTouch.HandHeight);
        }

        /// <summary>전기 공급 자세: 루는 왼쪽(포식자 쪽)을 보며 뒤로 뻗은 손을 분쇄기 문 접점에 댄다 (DoorTouch: 팔 블록 + 전기 아크). 베넬은 핸드휠 (Wind).</summary>
        static void HoldPowerPose(Game g, bool on)
        {
            var p = g.Player;
            if (p != null) { p.SetFacing(-1); p.AnimOverride = on ? (p.View.HasState("Electrify") ? "Electrify" : "Idle") : null; }
            if (on && p != null) DoorTouch.Begin(g, DoorContact(g));
            var c = VA(g) ? g.Companion : null;
            if (c != null) { c.View.Face(-1); c.HoldPose = on ? (c.View.HasState("Wind") ? "Wind" : "Idle") : "Idle"; }
        }

        /// <summary>
        /// 차단 문 너머에서 포식자가 달려온다. 스페이스바 타이밍 3번: 한 번 누르면 베넬의 용액 발사와 루의 바닥 방전이 함께 나간다.
        /// 맞으면 감전(떨림, 색 깜빡임, 울부짖음) -> 뒤로 밀려남 -> 다시 접근 (1번째 아주 빠르게, 3번째 느리게). 입력을 기다리는 동안에도 계속 다가온다.
        /// 3번째 뒤 비틀대며 분쇄기 앞으로 와서 앞발을 중심으로 쓰러져 눕는다 (분쇄기와 1칸 간격). 루와 베넬은 뛰어올라 피해 쓰러진 몸 위에 내려선다.
        /// </summary>
        static IEnumerator MonsterCharge(Game g)
        {
            ShockLog.Clear();
            CoopTimingTrace.Clear();
            StrainLog.Clear();
            float floor = LuPosFloor(g);
            var b = g.Map.bounds;
            float grinderLeft = M("grinder_left", new Vector2(b.xMax - 7f, floor)).x;
            float lieX = grinderLeft - CorpseGap - PredatorPuppet.TorsoH;   // 쓰러질 때 앞발 자리: 누운 몸의 오른쪽 끝이 분쇄기 1칸 앞
            var mon = PredatorPuppet.Create(g, b.xMin + 6f, floor);
            HoldPowerPose(g, false);
            g.Player.SetFacing(-1);
            g.Player.Frozen = !SkipSolution(g);   // 손은 계속 문에
            // 2026-11-28 6차 3-2: 카메라가 맵 왼쪽 포식자 출발 지점에서 시작해 포식자를 따라 분쇄기 쪽으로 오고, 가까워지면 포식자와 루, 베넬이 함께 들어오는 구도
            ChargeCam.Clear();
            if (!SkipSolution(g)) g.Player.AnimOverride = "Crouch";
            var camCo = SkipSolution(g) ? Cutscene.Parallel(g, FollowCharge(g, mon)) : null;
            if (VA(g) && g.Companion != null) { g.Companion.View.Face(-1); g.Companion.HoldPose = "Idle"; }
            if (!SkipSolution(g))
            {
                for (int i = 0; i < 3; i++)
                {
                    var pipe = i == 2 ? GameObject.Find("HugePipe") : null;
                    if (i == 2 && pipe == null) { TimeAttack.Stop(g); g.OnPlayerDown(); yield break; }
                    var pipeBody = pipe != null ? pipe.transform.Find("DecoPipe_H")?.GetComponent<SpriteRenderer>() : null;
                    Vector2 solution = i == 2
                        ? new Vector2(pipeBody != null ? pipeBody.bounds.center.x : pipe.transform.position.x + 4.5f, floor)
                        : new Vector2(M("spray" + (i + 1), new Vector2(33.5f + i * 3f, floor)).x, floor);
                    if (VA(g) && g.Companion != null)
                        yield return VenelleAim(g.Companion, solution);
                    var puddle = new GameObject("CoopSolution");
                    puddle.transform.position = solution + Vector2.up * 0.04f;
                    var pool = puddle.AddComponent<SpriteRenderer>();
                    pool.sprite = g.Config.pixel;
                    pool.color = new Color(0.4f, 1f, 0.18f, 0.65f);
                    pool.sortingOrder = 9;
                    float pixelWidth = pool.sprite != null ? pool.sprite.bounds.size.x : 0.125f;
                    puddle.transform.localScale = new Vector3(2f * CoopSolutionHalfWidth / pixelWidth, 0.11f / pixelWidth, 1);
                    try
                    {
                        yield return LurePredator(g, mon, solution, i + 1);
                        if (mon == null || (TimeAttack.Expired && !GameInput.AutoAdvance)) yield break;
                        float spd = mon.approachSpeed;
                        if (i == 2)
                        {
                            yield return Cutscene.Play(g, "k_coop_pipe", DropCoopPipe(g, mon, pipe.transform), _ =>
                            {
                                if (mon != null && !mon.collapsed) mon.SetCollapsed();
                                if (pipe != null) pipe.transform.position = new Vector3(pipe.transform.position.x, floor + 0.7f, pipe.transform.position.z);
                            });
                            ShockLog.Add((3, true, VA(g) && g.Companion != null, mon.shockCount, 0f, spd));
                            if (camCo != null) g.StopCoroutine(camCo);
                            yield break;
                        }
                        yield return ShockVolley(g, mon, i + 1);
                        yield return Cutscene.Pan(g.Player.transform.position + Vector3.up * 1.5f, 0.4f);
                        ShockLog.Add((i + 1, true, VA(g) && g.Companion != null, mon.shockCount, KnockDist[i], spd));
                    }
                    finally { if (puddle != null) Object.Destroy(puddle); }
                }
                // 마지막: 비틀대며 분쇄기 앞 (쓰러질 자리) 으로
                Sfx.Play("sfx_robot_hit", 1f, 0.5f);   // 2026-11-27 플레이 메모 3차 10: 화면에 "껙" 글자를 쓰지 않는다 (비틀대는 움직임만)
                for (float t = 0; t < 0.8f && mon != null; t += Time.deltaTime) { mon.transform.rotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 14f) * 6f * (0.8f - t)); mon.KeepAboveFloor(); yield return null; }
                if (mon != null) { mon.transform.rotation = Quaternion.identity; mon.SettleOnFloor(); }
            }
            else Sfx.Play("sfx_step_drag", 0.9f, 0.6f);   // 2026-11-27 4차 6-1: 혼자면 008 을 쫓던 포식자가 그대로 분쇄기로 달려든다
            if (mon == null) yield break;
            mon.Approach(lieX, SkipSolution(g) ? 7f : 4.5f);
            // 루(와 베넬)는 덮쳐 오는 몸을 뛰어올라 피한다 -> 쓰러진 몸 위에 내려선다
            var hops = new List<Coroutine>();
            float hopAt = Mathf.Max(0f, (lieX - mon.transform.position.x) / Mathf.Max(0.1f, mon.approachSpeed) - 0.1f);
            System.Func<float> landY = () => (mon != null ? mon.TopY : floor + PredatorPuppet.TorsoW) + 0.02f;   // 누운 몸통 윗면
            hops.Add(g.StartCoroutine(HopOver(g.Player.transform, hopAt, landY, g.Player)));
            if (VA(g) && g.Companion != null) hops.Add(g.StartCoroutine(HopOver(g.Companion.transform, hopAt + 0.05f, landY, null)));
            while (mon != null && mon.approaching) yield return null;
            if (mon == null) yield break;
            SoundDirector.Fire("code:predator_collapse");   // 2026-11-30 사운드 설정: 포식자 쓰러지는 소리
            yield return mon.Collapse(0.9f);
            SoundDirector.Fire("code:predator_collapse_end");   // 땅에 쓰러지는 순간: 폭발소리
            foreach (var h in hops) yield return h;
            if (camCo != null) g.StopCoroutine(camCo);
        }

        const float CoopSolutionHalfWidth = 1.65f;
        public const float CoopSlowScale = 0.2f;
        const float CoopRushSpeed = 4.25f;
        const float CoopSlowRushSpeed = 2.7f;
        const float PredatorLeadingFoot = 0.55f;
        const string CoopTime = "predator-coop";
        public static readonly List<string> CoopTimingTrace = new List<string>();

        static Vector2 CoopPairFrame(Game g)
        {
            Vector2 lu = g.Player.transform.position;
            var ally = VA(g) ? g.Companion : null;
            return (ally != null ? (lu + (Vector2)ally.transform.position) * 0.5f : lu) + Vector2.up * 1.5f;
        }

        static void TraceCoop(Game g, PredatorPuppet mon, int stage, string beat, Transform target = null)
        {
            CoopTimingTrace.Add($"{stage},{beat},{Time.frameCount},{Time.unscaledTime:F3},{Time.timeScale:F2}," +
                $"{mon.transform.position.x:F3},{(mon.approaching ? mon.approachSpeed : 0f):F3}," +
                $"{g.Player.transform.position.x:F3},{g.Player.transform.position.y:F3}," +
                $"{(target != null ? target.name : "")}");
        }

        static IEnumerator LurePredator(Game g, PredatorPuppet mon, Vector2 solution, int stage)
        {
            var player = g.Player;
            player.ScriptControl = player.Frozen = true;
            player.AnimOverride = "Crouch";
            float edge = solution.x - CoopSolutionHalfWidth;
            float runPast = Mathf.Max(solution.x + CoopSolutionHalfWidth + 0.5f, player.transform.position.x);
            while (mon != null && (!TimeAttack.Expired || GameInput.AutoAdvance))
            {
                if (mon.transform.position.x + PredatorLeadingFoot >= edge)
                {
                    mon.Approach(edge - PredatorLeadingFoot - 1.2f, CoopRushSpeed);
                    while (mon != null && mon.approaching && !TimeAttack.Expired)
                    {
                        Cutscene.CamSnap(new Vector2(mon.transform.position.x, mon.floorY + 1.5f));
                        yield return null;
                    }
                }
                if (mon == null || (TimeAttack.Expired && !GameInput.AutoAdvance)) yield break;
                mon.Approach(runPast, CoopRushSpeed);
                while (mon != null && mon.transform.position.x + PredatorLeadingFoot < edge && !TimeAttack.Expired)
                {
                    Cutscene.CamSnap(new Vector2(mon.transform.position.x + 1.1f, mon.floorY + 1.5f));
                    yield return null;
                }
                if (mon == null || (TimeAttack.Expired && !GameInput.AutoAdvance)) yield break;

                TimeCtl.Set(CoopTime, CoopSlowScale);
                mon.approachSpeed = CoopSlowRushSpeed;
                TraceCoop(g, mon, stage, "solution-contact");
                Fx.Spawn("Spark", new Vector2(edge, solution.y + 0.1f), false, 30, 0.5f);
                Vector2 start = CameraRig.Main != null ? CameraRig.Main.Position : solution;
                Vector2 frame = CoopPairFrame(g);
                for (float time = 0f; time < 0.28f; time += Time.unscaledDeltaTime)
                {
                    Cutscene.CamSnap(Vector2.Lerp(start, frame, Mathf.SmoothStep(0f, 1f, time / 0.28f)));
                    yield return null;
                }
                Cutscene.CamSnap(frame);
                if (VA(g) && g.Companion != null)
                {
                    g.Companion.HoldPose = "Spray";
                    g.Companion.View.Face(mon.transform.position.x < g.Companion.transform.position.x ? -1 : 1);
                }
                TraceCoop(g, mon, stage, "qte-start");
                g.InPredatorTiming = true;
                try
                {
                    yield return Minigames.SlowTiming(g, "Space  " + stage + "/3",
                        () => mon != null && !TimeAttack.Expired, singleAttempt: true);
                }
                finally { g.InPredatorTiming = false; }
                if (Minigames.LastResult && mon != null)
                {
                    TraceCoop(g, mon, stage, "qte-success");
                    yield break;
                }
                TimeCtl.Clear(CoopTime);
                if (g.Companion != null) g.Companion.HoldPose = "Idle";
            }
        }

        static IEnumerator VenelleAim(Companion ally, Vector2 target)
        {
            ally.View.Face(target.x >= ally.transform.position.x ? 1 : -1);
            ally.HoldPose = "Spray";
            ally.View.Play("Spray", true);
            Vector2 origin = ally.View.VenelleMuzzle;
            const float flight = 0.36f;
            Sfx.Play("sfx_acid", 0.8f);
            for (float t = 0; t < flight; t += Time.deltaTime)
            {
                float u = t / flight;
                Fx.Spawn("ToxicMist", Vector2.Lerp(origin, target, u) + Vector2.up * Mathf.Sin(u * Mathf.PI) * 0.65f, false, 32, 0.6f);
                yield return null;
            }
            Fx.Spawn("AcidSplash", target, false, 32, 0.8f);
            ally.HoldPose = "Idle";
        }

        static IEnumerator DropCoopPipe(Game g, PredatorPuppet mon, Transform pipe)
        {
            yield return FireCoopVolley(g, mon, 3, pipe);
            if (mon == null || pipe == null) yield break;
            Cutscene.Parallel(g, mon.Shock(3));
            Fx.Spawn("Spark", pipe.position, false, 32, 1f);
            Sfx.Play("sfx_metal_creak", 0.85f);
            yield return Cutscene.Wait(0.20f);
            Vector3 from = pipe.position;
            const float tipAngle = 7f;
            var metal = pipe.Find("DecoPipe_H")?.GetComponent<SpriteRenderer>();
            float halfThickness = metal != null ? metal.bounds.extents.y : 0.8f;
            float tiltAtPredator = (mon.transform.position.x - from.x) * Mathf.Tan(tipAngle * Mathf.Deg2Rad);
            Vector3 impact = new Vector3(from.x, mon.ImpactHeight + halfThickness - tiltAtPredator, from.z);
            for (float t = 0; t < 0.65f; t += Time.deltaTime)
            {
                float u = t / 0.65f;
                pipe.position = Vector3.Lerp(from, impact, u * u);
                pipe.localRotation = Quaternion.Euler(0, 0, tipAngle * u);
                yield return null;
            }
            pipe.position = impact;
            SoundDirector.Fire("code:predator_collapse_end");
            Fx.Spawn("Smoke", new Vector2(mon.transform.position.x, mon.ImpactHeight), false, 32, 1.3f);
            Cutscene.Shake(0.36f, 0.65f);
            yield return mon.Collapse(0.55f);
            pipe.position = new Vector3(impact.x, mon.floorY + 0.4f, impact.z);
            g.Player.AnimOverride = "Crouch";
        }

        /// <summary>3-2 카메라 기록 (테스트용): 시각, 카메라 x, 포식자 x, 루 x.</summary>
        public static readonly List<Vector4> ChargeCam = new List<Vector4>();

        /// <summary>포식자를 따라가는 카메라 구도: 멀면 포식자를 화면 왼쪽 1/4 쯤에, 가까우면 포식자와 루(와 베넬) 사이 가운데. 맵 경계 안, 부드럽게.</summary>
        static IEnumerator FollowCharge(Game g, PredatorPuppet mon)
        {
            var rig = CameraRig.Main;
            if (rig == null || mon == null) yield break;
            rig.SceneFocusRate = 3.2f;
            rig.SnapTo(new Vector2(mon.transform.position.x + rig.HalfW * 0.5f, rig.Position.y));   // 출발 지점에서 시작
            while (mon != null && g.Player != null)
            {
                float mx = mon.transform.position.x, lx = g.Player.transform.position.x;
                float right = lx;
                if (g.Companion != null && VA(g)) right = Mathf.Max(lx, g.Companion.transform.position.x);
                float pairMid = (mx + right) / 2f;
                rig.SceneFocusX = Mathf.Min(mx + rig.HalfW * 0.5f, pairMid);
                ChargeCam.Add(new Vector4(Time.time, rig.Position.x, mx, lx));
                yield return null;
            }
        }

        /// <summary>delay 뒤 위로 뛰어올라 (포물선) landY 높이에 내려선다 (쓰러지는 포식자를 피해 그 몸 위로).</summary>
        static IEnumerator HopOver(Transform t, float delay, System.Func<float> landAt, PlayerController pl)
        {
            for (float k = 0; k < delay; k += Time.deltaTime) yield return null;
            if (t == null) yield break;
            if (pl != null) { pl.Frozen = true; pl.AnimOverride = "Jump"; }
            var comp = t.GetComponent<Companion>(); if (comp != null) { comp.HoldPose = comp.View.HasState("Jump") ? "Jump" : "Idle"; comp.ScriptAir = true; }
            Vector3 from = t.position; float dur = 1.3f, h = 2.6f;
            // 6차 3-1: 루가 분쇄기 문 앞(시체 오른쪽 끝 너머)에 서 있으면 시체 위로 내려서게 조금 왼쪽으로
            float corpseRight = Game.I != null && Game.I.Map != null ? DoorContact(Game.I).x + 0.05f - CorpseGap : from.x + 1f;
            float toX = Mathf.Min(from.x, corpseRight - 0.45f);
            if (DoorTouch.Active && pl != null) DoorTouch.End();
            for (float k = 0; k < dur && t != null; k += Time.deltaTime)
            {
                float u = k / dur;
                t.position = new Vector3(Mathf.Lerp(from.x, toX, u), Mathf.Lerp(from.y, landAt(), u) + Mathf.Sin(u * Mathf.PI) * h, 0);
                yield return null;
            }
            if (t == null) yield break;
            t.position = new Vector3(toX, landAt(), 0);
            Sfx.Play("sfx_land", 0.8f);
            if (pl != null) { pl.Frozen = false; pl.AnimOverride = null; pl.ClearTrail(); pl.RecordTrail(false, false); }
            if (comp != null) { comp.HoldPose = "Idle"; comp.ScriptAir = false; }
        }

        /// <summary>
        /// 입력 한 번: 베넬의 용액 발사와 루의 바닥 방전을 같은 프레임에 시작한다. 방전은 루 발밑에서 바닥을 따라 포식자 쪽으로 퍼지는 스파크 줄,
        /// 포식자 자리에서 터지는 스파크. k = 1, 2, 3 으로 점점 세게 (스파크 수와 크기, 소리, 화면 흔들림). 맞은 포식자는 감전되어 뒤로 밀려난다.
        /// </summary>
        static IEnumerator ShockVolley(Game g, PredatorPuppet mon, int k)
        {
            yield return FireCoopVolley(g, mon, k);
            if (mon == null) yield break;
            var shock = g.StartCoroutine(mon.Shock(k));
            yield return mon.Knockback(KnockDist[k - 1], 0.25f + 0.05f * k, 0.25f + 0.15f * k);
            yield return shock;
            g.Player.AnimOverride = "Crouch";
        }

        static IEnumerator FireCoopVolley(Game g, PredatorPuppet mon, int stage, Transform pipe = null)
        {
            var player = g.Player;
            var ally = VA(g) ? g.Companion : null;
            Vector2 start = player.transform.position;
            start.y += 0.38f;
            Vector2 electricTarget = new Vector2(mon.transform.position.x, mon.floorY + 0.18f);
            Vector2 acidTarget = pipe != null ? (Vector2)pipe.position : electricTarget + Vector2.up * 0.9f;
            Vector2 acidStart = acidTarget;
            Vector2 cameraStart = CoopPairFrame(g);
            player.SetFacing(electricTarget.x < start.x ? -1 : 1);
            player.AnimOverride = "Crouch";
            g.UI.Toast("발사!", 0.65f);
            Cutscene.CamSnap(cameraStart);
            Sfx.Play("sfx_zap_shot", 0.7f + 0.1f * stage);
            TraceCoop(g, mon, stage, "lu-fire", mon.transform);
            int strainSparks = 2 + stage * 2;
            float strainRadius = 0.08f * stage;
            for (int i = 0; i < strainSparks; i++)
                Fx.Spawn("Spark", start + Random.insideUnitCircle * strainRadius, false, 32, 0.4f);
            StrainLog.Add(new Vector3(stage, strainSparks, strainRadius));
            if (ally != null)
            {
                ally.View.Face(acidTarget.x < ally.transform.position.x ? -1 : 1);
                ally.HoldPose = "Spray";
                ally.View.Play("Spray", true);
                acidStart = ally.View.VenelleMuzzle;
                Sfx.Play("sfx_acid", 0.8f);
                TraceCoop(g, mon, stage, "venelle-fire", pipe != null ? pipe : mon.transform);
            }

            const float flight = 0.55f;
            for (float time = 0; time < flight; time += Time.unscaledDeltaTime)
            {
                if (mon == null) yield break;
                float u = time / flight;
                electricTarget.x = mon.transform.position.x;
                if (pipe == null) acidTarget.x = electricTarget.x;
                Vector2 head = Vector2.Lerp(start, electricTarget, u);
                Vector2 acid = Vector2.Lerp(acidStart, acidTarget, u) + Vector2.up * (Mathf.Sin(u * Mathf.PI) * 0.5f);
                Fx.Spawn("Spark", head + Random.insideUnitCircle * 0.17f, false, 31, 0.55f);
                if (ally != null) Fx.Spawn("ToxicMist", acid, false, 32, 0.6f);
                Vector2 focus = new Vector2(electricTarget.x, mon.floorY + 1.5f);
                Cutscene.CamSnap(Vector2.Lerp(cameraStart, focus, Mathf.SmoothStep(0f, 1f, u)));
                ChargeCam.Add(new Vector4(Time.time, CameraRig.Main != null ? CameraRig.Main.Position.x : head.x,
                    electricTarget.x, player.transform.position.x));
                yield return null;
            }

            if (mon == null) yield break;
            Cutscene.CamSnap(new Vector2(mon.transform.position.x, mon.floorY + 1.5f));
            mon.approaching = false;
            if (ally != null)
            {
                Fx.Spawn("AcidSplash", pipe != null ? (Vector2)pipe.position : new Vector2(mon.transform.position.x, mon.floorY + 0.9f), false, 32, 0.8f);
                ally.HoldPose = "Idle";
            }
            Fx.Spawn("Spark", new Vector2(mon.transform.position.x, mon.floorY + 0.8f), false, 31, 1.3f);
            SoundDirector.Fire("code:predator_shot_" + stage);
            TraceCoop(g, mon, stage, "impact", mon.transform);
            TimeCtl.Clear(CoopTime);
            Cutscene.Shake(0.08f + 0.07f * stage, 0.25f + 0.1f * stage);
        }

        /// <summary>발사 기록 (테스트용): 회차, 몸 스파크 수, 떨림 세기.</summary>
        public static readonly List<Vector3> StrainLog = new List<Vector3>();

        /// <summary>
        /// 2026-11-28 6차 3-2: 루가 무리해서 몸 전체에서 스파크가 파바방 터진다. 떨림(그림만 흔들림)과 움찔(잠깐 낮아짐), 회차 k 가 오를수록 세게 (1 작게, 3 크게).
        /// 루의 위치(발)는 움직이지 않아 문에 댄 손이 떨어지지 않는다.
        /// </summary>
        /// <summary>쓰러진 포식자 시체 (작전 뒤 다시 들어왔을 때 같은 자리에 눕혀 둔다).</summary>
        static void SpawnCorpse(Game g, bool lying)
        {
            if (PredatorPuppet.Current != null) return;
            var b = g.Map.bounds; float floor = LuPosFloor(g);
            float grinderLeft = M("grinder_left", new Vector2(b.xMax - 7f, floor)).x;
            var mon = PredatorPuppet.Create(g, grinderLeft - CorpseGap - PredatorPuppet.TorsoH, floor);
            if (lying) mon.SetCollapsed();
        }

        static IEnumerator Squash(Transform t, float time)
        {
            Vector3 s0 = t.localScale;
            for (float k = 0; k < time && t != null; k += Time.deltaTime) { float u = Mathf.Sin(k / time * Mathf.PI); t.localScale = new Vector3(s0.x * (1 + 0.12f * u), s0.y * (1 - 0.18f * u), 1); yield return null; }
            if (t != null) t.localScale = s0;
        }

        /// <summary>월드 위치 위에 잠깐 뜨는 글자 (괴물 소리 등).</summary>
        static void FloatText(Game g, Vector3 world, string text, float seconds)
        {
            var canvas = UIKit.MakeCanvas("FloatText", 12, g.transform);
            Cutscene.Temp(canvas.gameObject);
            var rt = UIKit.Rect("T", canvas.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.pivot = new Vector2(0.5f, 0);
            var tx = UIKit.Label(rt, "L", text, 14, TextAnchor.MiddleCenter, new Color(1f, 0.55f, 0.45f));
            tx.horizontalOverflow = HorizontalWrapMode.Overflow;
            rt.sizeDelta = new Vector2(tx.preferredWidth + 8, 18);
            rt.anchoredPosition = g.UI.WorldToCanvas(world);
            Object.Destroy(canvas.gameObject, Mathf.Max(seconds, ActionTuning.ReadableSeconds(text)));
        }

        /// <summary>쓰러진 괴물을 밟고 올라선 사람들 -> "이제 어떻게 올라가지?" -> 루가 늘어진 전선을 타고 사람들을 분쇄기 위로 옮긴다.</summary>
        static IEnumerator WireUpBody(Game g)
        {
            yield return Lock(g);
            yield return g.Say(VS(g, "n_k_howup"));
            SpawnGrinderTop(g);
            // 2026-11-27 플레이 메모 3차 9: 저절로 오가는 전기 신호 (WireRide) 대신 플레이어가 위쪽 늘어진 전선을 F 키로 탄다
            g.UI.Toast("F: 늘어진 전선을 타고 분쇄기 위로", 3f);
        }

        /// <summary>늘어진 전선을 타고 분쇄기 위 (관제실 유리창 앞) 로. 사람들을 옮겼다는 처리는 대사로, 루가 몇 번 오간다.</summary>
        static IEnumerator WireRide(Game g)
        {
            var p = g.Player; if (p == null) yield break;
            var b = g.Map.bounds;
            Vector2 bottom = LuPos(g), top = M("corpse1", new Vector2(b.xMax - 6f, bottom.y + 9.6f));
            SpawnGrinderTop(g);
            int trips = GameInput.AutoAdvance ? 1 : 3;
            for (int i = 0; i < trips; i++)
            {
                yield return Zip(g, bottom, top);
                if (i < trips - 1) yield return Zip(g, top, bottom);
            }
            p.Teleport(top);
        }

        static IEnumerator Zip(Game g, Vector2 from, Vector2 to)
        {
            var p = g.Player;
            p.View.SetVisible(false);
            Sfx.Play("sfx_wire_arc", 0.7f);
            for (float t = 0; t < 0.45f; t += Time.deltaTime)
            {
                Vector2 q = Vector2.Lerp(from, to, t / 0.45f) + Vector2.up * Mathf.Sin(t / 0.45f * Mathf.PI) * 0.6f;
                Fx.Spawn("Spark", q + Vector2.up * 0.6f, false, 31, 0.5f);
                yield return null;
            }
            p.Teleport(to);
            p.View.SetVisible(true);
            yield return Cutscene.Wait(0.15f);
        }

        /// <summary>분쇄기 위 발판 (관제실 유리창 앞). 예전의 늘어진 포식자 계단 대신 (플레이 메모 B8: 이상한 계단을 만들지 않는다).</summary>
        static void SpawnGrinderTop(Game g)
        {
            if (GameObject.Find("GrinderTop") != null) return;
            var b = g.Map.bounds;
            var go = new GameObject("GrinderTop");
            Vector2 top = M("corpse1", new Vector2(b.xMax - 6f, 9.6f));
            go.transform.position = new Vector3(b.xMax - 4f, top.y - 0.25f, 0);
            var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(6f, 0.5f);
            // 다시 들어왔을 때 위로 가는 늘어진 전선
            var down = new GameObject("GrinderWireDown");
            down.transform.position = new Vector3(top.x - 3.5f, LuPosFloor(g), 0);
        }

        static float LuPosFloor(Game g) { var sp = g.Map != null ? g.Map.GetSpawn("start") : null; return sp != null ? sp.transform.position.y : LuPos(g).y; }

        /// <summary>작전이 끝난 뒤 다시 들어왔을 때: 늘어진 전선을 타고 분쇄기 위로.</summary>
        static IEnumerator GrinderWireUp(Game g)
        {
            if (!g.State.Has("k_grind_done")) yield break;
            yield return Cutscene.Play(g, "k_wire_ride", WireRideBody(g), null);
        }

        static IEnumerator WireRideBody(Game g)
        {
            yield return Lock(g);
            var b = g.Map.bounds;
            Vector2 top = M("corpse1", new Vector2(b.xMax - 6f, LuPos(g).y + 9.6f));
            SpawnGrinderTop(g);
            yield return Zip(g, LuPos(g), top);
        }

        /// <summary>분쇄기에 머리를 박고 가로로 축 늘어진 포식자: 그 몸을 밟고 관제실 유리창까지 올라간다 (회색 박스 발판).</summary>
        static void SpawnCorpseSteps(Game g)
        {
            if (GameObject.Find("PredatorCorpse") != null) return;
            var root = new GameObject("PredatorCorpse");
            Vector2 a = M("corpse0", LuPos(g) + new Vector2(2f, 0)), b = M("corpse1", a + new Vector2(8f, 8f));
            int n = 6;
            for (int i = 0; i < n; i++)
            {
                var st = new GameObject("CorpseStep" + i); st.transform.SetParent(root.transform, false);
                float k = (i + 0.5f) / n;
                st.transform.position = new Vector3(Mathf.Lerp(a.x, b.x, k), Mathf.Lerp(a.y, b.y, k), 0);
                var col = st.AddComponent<BoxCollider2D>(); col.size = new Vector2((b.x - a.x) / n + 0.3f, 0.5f);
                var vis = new GameObject("Vis"); vis.transform.SetParent(st.transform, false);
                var sr = vis.AddComponent<SpriteRenderer>(); sr.sprite = g.Config.pixel; sr.color = new Color(0.25f, 0.14f, 0.14f); sr.sortingOrder = 4;
                float s = sr.sprite != null ? sr.sprite.bounds.size.x : 0.125f;
                vis.transform.localScale = new Vector3(col.size.x / s, col.size.y / s, 1);
            }
        }

        /// <summary>관제실 유리창: 베넬이 "에잇! 부숴버릴게~" (혼자면 루가 약품과 전기로 녹인다) -> 관제실 (M51).</summary>
        static IEnumerator GrinderGlass(Game g)
        {
            var s = g.State;
            if (!s.Has("k_grind_done")) yield break;
            yield return Cutscene.Play(g, "k_glass", Body(g, VS(g, "n_k_glass")), gg => gg.State.Set("k_glass_done"));
            Sfx.Play("sfx_glass_break", 1f);
            yield return g.LoadMap("M51", "start");
        }

        static IEnumerator GateCome(Game g)
        {
            yield return Lock(g);
            Sfx.Play("sfx_door_slide", 1f, 0.6f);
            yield return g.Say("n_k_gate");
            yield return g.Say(VS(g, "n_k_come"));
        }

        static IEnumerator CrushBody(Game g)
        {
            yield return Lock(g);
            Cutscene.Shake(0.3f, 0.8f); Sfx.Play("sfx_debris", 1f, 0.5f);
            yield return g.Say(SkipSolution(g) ? "n_k_crush_solo" : "n_k_crush");
            yield return g.Say(VS(g, "n_k_after"));
        }

        // ============================================================ 추격 (M48 타임러시, M22 포식자, M52 실험동)
        static void StartChase(Game g, float speed, float endX, Color c, float shootEvery, string name)
        {
            if (g.Player == null) return;
            float floor = g.Player.transform.position.y;
            ChaseWall.Spawn(g.Player.transform.position.x - 7f, floor, endX, speed, c, shootEvery, name);
        }

        static void StartRush(Game g)
        {
            // 2026-11-26 플레이 메모: 더 빨리 쫓아오고 (3.0 -> 3.6), 기계 에셋을 겹친 기계 무리, 총알은 방향과 높이가 무작위
            // 2026-11-30 사운드 설정 문서: "경비봇들 속도 조금만 상승시켜주고, 빔도 조금 더 많이" -> 3.6 -> 3.85, 발사 간격 1.1 -> 0.88초
            StartChase(g, 4.60f, g.Map.bounds.xMax - 5.5f, new Color(0.3f, 0.15f, 0.35f, 0.25f), 0.88f, "RushMonsters");
            if (ChaseWall.Current != null) ChaseWall.Current.MakeCrowd(new[] { "droid01", "droid02", "droid03" }, 16);
            float floor = g.Player != null ? g.Player.transform.position.y : 0;
            TimedGate.Spawn(new Vector2(30f, floor), 3.2f, 0f);
            TimedGate.Spawn(new Vector2(46f, floor), 3.2f, 1.3f);
            g.MonologueId("n_e_rush_hint", 3f);
        }

        /// <summary>큰 파이프를 떨어뜨려 쫓아오는 것을 잠깐 멈춘다 (포식자 추격).</summary>
        /// <summary>
        /// 2026-11-26 플레이 메모 M22: 스페이스(조사)를 누르면 루가 전기 스파크를 쏘아 매달린 파이프를 맞히고, 파이프가 실제로 떨어져 포식자 위로 덮친다.
        /// 파이프를 떨어뜨리지 않으면 결국 잡힌다 (추격 속도는 루보다 느리지만 쓰레기 더미에서 따라잡는다).
        /// </summary>
        static IEnumerator DropPipe(Game g)
        {
            var c = ChaseWall.Current;
            var p = g.Player;
            // 가장 가까운 매달린 파이프
            Transform pipe = null; float best = 99f;
            foreach (var t in Object.FindObjectsByType<Transform>())
                if (t.name == "HangingPipe" && Mathf.Abs(t.position.x - LuPos(g).x) < best) { best = Mathf.Abs(t.position.x - LuPos(g).x); pipe = t; }
            if (p != null) { p.ActionLock = 0.35f; if (p.View.HasState("Discharge")) p.AnimOverride = "Discharge"; }
            Sfx.Play("sfx_zap_shot", 0.9f);
            if (pipe != null)
            {
                // 스파크가 파이프까지 날아간다
                Vector2 from = p != null ? p.Chest : LuPos(g), to = pipe.position;
                for (float t = 0; t < 0.18f; t += Time.deltaTime) { Fx.Spawn("Spark", Vector2.Lerp(from, to, t / 0.18f), false, 31, 0.6f); yield return null; }
                Sfx.Play("sfx_metal_creak", 0.9f, 0.7f);
                // 파이프가 포식자 쪽으로 기울며 떨어진다
                Vector3 start = pipe.position;
                float targetX = c != null ? Mathf.Clamp(c.X - 0.5f, start.x - 4f, start.x + 1f) : start.x;
                float floor = c != null ? c.floorY : start.y - 5f;
                for (float t = 0; t < 0.45f && pipe != null; t += Time.deltaTime)
                {
                    float k = t / 0.45f;
                    pipe.position = new Vector3(Mathf.Lerp(start.x, targetX, k), Mathf.Lerp(start.y, floor + 0.4f, k * k), 0);
                    pipe.rotation = Quaternion.Euler(0, 0, -50f * k);
                    yield return null;
                }
                Sfx.Play("sfx_debris", 1f, 0.7f); Cutscene.Shake(0.15f, 0.3f);
            }
            if (p != null) p.AnimOverride = null;
            if (c != null && LuPos(g).x - c.X < 12f) c.Stall(2.8f);
        }

        /// <summary>방전으로 방화벽을 떨어뜨려 뒤쫓는 경비를 잠깐 막는다 (실험동 복도).</summary>
        static IEnumerator DropFirewall(Game g)
        {
            var c = ChaseWall.Current;
            Fx.Spawn("Arc", (Vector2)g.Player.Chest + Vector2.up * 0.6f, false, 31, 0.8f);
            g.StartCoroutine(FloorSparks(g, LuPos(g), -1, 6));   // 2026-11-26 플레이 메모 M52
            Sfx.Play("sfx_discharge_big", 0.6f, 1.3f);
            if (c != null && LuPos(g).x - c.X < 14f) c.Stall(3.2f);
            yield break;
        }

        /// <summary>바닥을 따라 뒤쪽으로 퍼지는 스파크 (방전).</summary>
        static IEnumerator FloorSparks(Game g, Vector2 from, int dir, int n)
        {
            for (int i = 1; i <= n; i++)
            {
                Fx.Spawn("Spark", from + new Vector2(dir * i * 0.9f, 0.15f), dir < 0, 31, 0.9f);
                Sfx.Play("sfx_spark_small", 0.5f, 1f + i * 0.05f);
                yield return Cutscene.Wait(0.05f);
            }
        }

        // ============================================================ L 쓰레기장 관제실 (M51)
        static IEnumerator Talk008Control(Game g)
        {
            var s = g.State;
            if (!s.Has("l_in_done") || s.Has("l_out_done")) yield break;
            if (s.Has("l_008_done")) { yield return g.Say("n_l_008_why"); yield break; }
            bool hasChoc = s.Count("chocolate") > 0;
            yield return g.AskEx("n_l_008", new[] { true, hasChoc, true }, true);
            int c = g.LastChoice;
            if (c == 1 && !hasChoc) c = 2;
            s.SetVar("c008", c + 1);
            s.Set("l_008_done");
            switch (c)
            {
                case 0: yield return g.Say("n_l_008_promise"); break;
                case 1:
                    s.UseItem("chocolate");
                    yield return g.Say(VS(g, "n_l_008_choc"));
                    s.AddItem("silicone_spray");
                    g.UI.Toast("실리콘 스프레이", 2f);
                    break;
                default: yield return g.Say("n_l_008_why"); break;
            }
        }

        static IEnumerator ExitCard(Game g)
        {
            var s = g.State;
            if (!s.Has("l_in_done") || s.Has("has_exit_card")) yield break;
            if (!s.Has("l_out_done"))
            {
                yield return Cutscene.Play(g, "l_out", Body(g, VS(g, "n_l_out")), gg =>
                {
                    gg.State.Set("l_out_done"); gg.State.Set("venelle_knows_lu");
                    ShowActor("f_control", false); ShowActor("kid008_control", false);
                    foreach (var id in new[] { "sv_control", "sv_control_b", "sv_control_c", "sv_control_d" }) ShowActor(id, false);   // 6차 0번: 지문 leave 로 나가는 생존자 (건너뛰어도 나간 상태)
                });
            }
            yield return g.Say(VS(g, "n_l_card"));
            s.AddItem("exit_card");
            s.Set("has_exit_card");
            g.Checkpoint("l_card");
        }

        // ============================================================ M 숙소 복도, 베넬의 방 (M24, M25)
        static IEnumerator DormEnter(Game g)
        {
            var s = g.State;
            ChapterStart(g, "ch6", "ch6_start");
            if (!VA(g))
            {
                // 혼자: 베넬의 방에 들르지 않는다 (결정 3-2)
                if (!s.Has("m_ready")) { s.Set("m_ready"); yield return Play(g, "m_holding_said", Body(g, "n_m_holding_solo")); }
                yield break;
            }
            if (!s.Has("m_stop_done")) yield return Play(g, "m_stop_done", Body(g, "n_m_stop"));
            if (s.Has("m_room_seen") && !s.Has("m_room_done"))
            {
                // 방을 나서기 전: 코트를 머리 위로 -> (복도로 나와서) 수용소 쪽 안내
                yield return Cutscene.Play(g, "m_coat", CoatBody(g), gg => { gg.State.Set("m_room_done"); gg.State.Set("m_ready"); });
            }
        }

        static IEnumerator CoatBody(Game g)
        {
            yield return Lock(g);
            yield return g.Say("n_m_coat");
            yield return g.Say("n_m_holding_v");
        }

        static IEnumerator RoomHack(Game g)
        {
            var s = g.State;
            if (!VA(g) || !s.Has("m_stop_done")) { yield return g.Say("sys_locked"); yield break; }
            if (!s.Has("m_room_open"))
                yield return Cutscene.Play(g, "m_hack", HackBody(g), gg => gg.State.Set("m_room_open"));
            yield return g.LoadMap("M25", "start");
        }

        static IEnumerator HackBody(Game g)
        {
            yield return Lock(g);
            g.Player.AnimOverride = g.Player.View.HasState("ReachPC") ? "ReachPC" : "Point";
            Sfx.Play("sfx_spark_small", 0.8f);
            Fx.Spawn("Spark", g.Player.Chest + new Vector2(g.Player.Facing * 0.6f, 0.2f), false, 31, 0.6f);
            yield return g.Say("n_m_hack");
            if (!SoundDirector.FireIf("code:venelle_door")) Sfx.Play("sfx_door_slide", 0.9f);   // 2026-11-30 사운드 추가 지시: 3. 문 열리는 소리
        }

        static IEnumerator RoomClothes(Game g) { yield return g.Say(VA(g) ? "n_m_clothes" : "n_m_look"); }

        static IEnumerator RoomCabinet(Game g)
        {
            var s = g.State;
            yield return g.Say("n_m_cabinet");
            if (s.Once("got_room_chocolate")) { s.AddItem("chocolate", 2); g.UI.Toast("초콜릿 2개", 2f); }
        }

        static IEnumerator RoomLetter(Game g)
        {
            var s = g.State;
            yield return g.Say("n_m_letter");
            var doc = g.Dialogue.Doc("D_LETTER");
            if (doc != null && GameState.AddUnique(s.D.docs, "D_LETTER")) yield return DocPickup.DocView(g, doc);
        }
    }
}
