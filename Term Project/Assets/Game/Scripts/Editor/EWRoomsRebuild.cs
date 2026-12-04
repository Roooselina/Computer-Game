using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EW.EditorTools
{
    /// <summary>
    /// 2026-11-25 스토리 재구성 신규 맵 10개 (Docs/기획/REBUILD_PLAN.md 2.2): 회색 박스.
    /// 48 승강장 복도 / 49 거대 쓰레기 홀 / 50 분쇄기 홀 / 51 쓰레기장 관제실 / 52 실험동 복도 / 53 대기소 /
    /// 54 숲 공터 (회상) / 55 라비엘의 집 (회상) / 56 비상구 복도 / 57 상층 승강장과 승강기 통로.
    /// 그림 자리는 Block(색 사각형)과 기존 소품으로 채운다. 메카닉(타임러시, 잠입 감지, 1분 생존 등)은 단계 3, 그림과 구도는 단계 4.
    /// </summary>
    public static partial class EWRooms
    {
        static IEnumerable<RoomDef> RebuildRooms()
        {
            yield return M48(); yield return M49(); yield return M50(); yield return M51(); yield return M52();
            yield return M53(); yield return M54(); yield return M62(); yield return M55(); yield return M56(); yield return M57(); yield return M65();
        }

        // ================================================================ 48 승강장 복도 (Notes E): 경보, 괴물들, 타임러시, 격벽, 다리, 열린 승강기
        static RoomDef M48()
        {
            var g = Box(72, 12);
            g.Rect(0, 7, 0, 10, '.');
            var r = R("M48", "M48_PlatformRush", "승강장 복도", Theme.Lab, g.Rows());
            r.ambience = "amb_lab"; r.useAlarmAmbience = true; r.music = "bgm_tension";
            r.layers = c => EWSceneBuilder.LabLayers(c, 1);
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(3, 10, "start", 1);
                LExit(c, "M48.west", 0, 7, 0, 10);
                c.Checkpoint(2, 7, 3, 10);
                foreach (var x in new[] { 10f, 26f, 42f, 58f }) c.Alarm(new Vector2(x, f + 5.6f));
                // 격벽 자리 (단계 3: 내려오는 격벽) 와 다리
                Block(c, new Vector2(60f, f - 0.05f), 10f, 0.15f, new Color(0.4f, 0.4f, 0.45f), 1, "Bridge");
                // 다행히도 열려 있는 승강기
                PropU(c, new Vector2(68.5f, f), "U_LiftDeck", -3);
                c.Decor(new Vector2(68.5f, f), Ctx.SF("L_Door").ElementAtOrDefault(1), -4, 1, "OpenLift");
                c.EventZone(67, 7, 69, 10, "e_lift");
            };
            return r;
        }

        // ================================================================ 49 거대 쓰레기 홀 (Notes G, sk_33): 008, 벽면 파이프
        // 2026-11-26 플레이 메모: 바닥을 울퉁불퉁하게 (오르내릴 수 있는 낮은 턱), 늘어진 전선에서 이따금 스파크.
        static RoomDef M49()
        {
            var g = Box(58, 14);
            g.Rect(57, 9, 57, 12, '.');
            foreach (var (x0, x1) in new[] { (6, 8), (17, 18), (24, 27), (38, 39), (43, 45) }) g.Rect(x0, 12, x1, 12, '#');   // 쓰레기 턱 (한 칸)
            g.Rect(25, 11, 26, 11, '#');                                                                                  // 조금 더 높은 더미
            var r = R("M49", "M49_TrashHall", "거대 쓰레기 홀", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark";
            r.layers = c =>
            {
                UnderLayers(c, 1, 0.35f);
                Pipes(c, "M49", c.H - 13f + 3.2f, c.H - 13f + 8.2f, 3, 4);   // 2026-11-27 4차 5번: 세로 TopPipe 대신 가로 파이프
                c.Darkness(0.62f, 40);   // 2026-11-26 플레이 메모 B3: 추격 맵(M22)과 같은 어둠 (루만 빛난다)
            };
            r.extra = c =>
            {
                float f = c.H - 13;
                c.Spawn(3, 12, "start", 1); c.Spawn(31, 12, "from_pipe", -1); c.Spawn(55, 12, "from_grinder", -1);
                LExit(c, "M49.east", 57, 9, 57, 12);
                var wallPipe = LDoor(c, "M49.pipe", 32, 12, "벽면 파이프");
                wallPipe.GetComponent<SpriteRenderer>().enabled = false;   // 2026-11-27 4차 5번: 세로 파이프 그림 대신 가로 파이프 입구
                PipeMouth(c, "WallPipeMouth", c.Cell(32, 12) + new Vector2(-0.3f, 0.1f), -1, 3.2f, 1.1f, PipePalette.Slate);
                c.Mark("pipe", c.Cell(32, 12));
                c.Checkpoint(2, 9, 3, 12);
                foreach (var (x, s) in new[] { (9f, 1.4f), (15f, 1.1f), (21f, 1.6f), (40f, 1.3f), (47f, 1.5f) }) c.Decor(new Vector2(x, f), Ctx.S("U_Rubble"), -2, s, "TrashPile");
                foreach (var x in new[] { 11f, 29f, 50f }) { PipeBlock(c, null, "HangingCable", new Vector2(x, f + 5.3f), new Vector2(0.05f, 1.2f), new Color(0.09f, 0.09f, 0.1f), -3); c.Sparks(new Vector2(x, f + 4.8f), null, 0.4f); }
                Who(c, 12, 12, "kid008_meet", "kid008", -1, true);
                Who(c, 52, 12, "kid008_hall", "kid008", -1, true);
                Talk(c, c.Cell(52, 12), "m49_008", "m49_008", "008", "show_kid008_hall");
                Who(c, 34, 12, "f_hall", "f", -1, true);
                // 2026-11-27 플레이 메모 3차 8: F 가 걸어 나오는 벽 파이프 (008 과 이야기하는 자리 왼쪽)
                PipeMouth(c, "FPipe", new Vector2(44.6f, f + 0.75f), 1, 3f, 1.35f, PipePalette.Moss);   // F 가 걸어 나오는 가로 파이프 입구
                c.Mark("f_pipe", new Vector2(44.6f, f));
                c.EventZone(48, 9, 49, 12, "h_brief", "g2_net_done", "h_briefed");
            };
            return r;
        }

        // ================================================================ 50 분쇄기 홀 (Notes H, K): 포식자, 펌프 부품, 용액, 끊긴 전선, 위쪽 파이프, 분쇄기
        static RoomDef M50()
        {
            var g = Box(66, 16);
            g.Rect(0, 11, 0, 14, '.');                 // 2026-11-26 플레이 메모 B5: 왼쪽 출구 칸 (벽이 막혀 거대 쓰레기 홀로 돌아갈 수 없었다)
            g.Rect(28, 7, 52, 7, '=');                 // 위쪽 통로 (거대한 파이프가 있는 곳)
            g.Set(27, 7, '^');
            for (int y = 8; y <= 14; y++) g.Set(27, y, 'H');
            var r = R("M50", "M50_GrinderHall", "분쇄기 홀", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark";
            r.layers = c => { UnderLayers(c, 1, 0.38f); Pipes(c, "M50", c.H - 15f + 2.6f, c.H - 15f + 6.0f, 2, 3, false); Pipes(c, "M50_up", c.H - 7f + 2.2f, c.H - 7f + 4.6f, 1, 2); };
            r.extra = c =>
            {
                float f = c.H - 15, up = c.H - 7;
                c.Spawn(3, 14, "start", 1); c.Spawn(9, 14, "pipe_hide", 1); c.Spawn(56, 14, "grinder", -1);
                LExit(c, "M50.west", 0, 11, 0, 14);
                c.Checkpoint(2, 11, 3, 14);
                // 분쇄기 (오른쪽 벽 하나를 다 차지) 와 그 위 관제실 창
                Block(c, new Vector2(62f, f), 6f, 9f, new Color(0.22f, 0.2f, 0.2f), -6, "Grinder");
                Block(c, new Vector2(61f, f + 10.5f), 4f, 2f, new Color(0.3f, 0.45f, 0.5f, 0.8f), -5, "ControlWindow");
                // 2026-11-26: 분쇄기에 머리를 박은 포식자를 밟고 오르는 범위, 떨어뜨릴 파이프 자리 셋, 관제실 유리창 조사
                c.Mark("corpse0", new Vector2(53.8f, f)); c.Mark("corpse1", new Vector2(59f, f + 9.6f));
                // 2026-11-27 5차 2-2, 2-5: 분쇄기 왼쪽 끝 (쓰러진 포식자는 이곳에서 1칸 떨어져 눕는다), 전기 공급 때 루와 베넬이 서는 자리
                c.Mark("grinder_left", new Vector2(59f, f)); c.Mark("grind_lu", new Vector2(56.2f, f)); c.Mark("grind_ven", new Vector2(55.0f, f));
                for (int i = 0; i < 3; i++) c.Mark("pipe_drop" + i, new Vector2(50f + i * 2.2f, f + 8f));
                var glass = c.Inspect(new Vector2(59.6f, f + 10.1f), null, "m50_glass", null, ev: "k_glass", prompt: "관제실 유리창", range: 1.4f);
                glass.requireFlag = "k_grind_done"; glass.promptOffset = new Vector2(0, 1.6f);
                // 2026-11-26 플레이 메모 B8: 작전 날 분쇄기 배선관 (상호작용하면 008 이 괴물을 끌고 타임어택 시작)
                var op = c.Inspect(new Vector2(57.6f, f), null, "m50_wire_op", null, ev: "k_wire_op", prompt: "분쇄기 배선관", range: 1.3f);
                op.requireFlag = "k_ready"; op.hideFlag = "k_grind_done"; op.promptOffset = new Vector2(0, 1.8f);
                // 2026-11-27 플레이 메모 3차 9: 작전 뒤 분쇄기 위 (관제실 유리창 앞) 로 가는 길. 예전의 저절로 오가는 전기 신호 대신
                // 위쪽에 늘어진 전선을 걸어 두고 F 키 전선 타기 (기존 전원선 기능) 로 오른다. 작전이 끝나야 연결된다 (fixFlag)
                c.PowerLinePair("M50_up", 53, 14, 59, 4, new[] { new Vector2(54.5f, f + 6.5f), new Vector2(57.5f, f + 9.4f) }, "k_grind_done");
                // 시체 포식자 (그림 자리, 단계 3 에서 움직인다)
                foreach (var x in new[] { 22.5f, 31f, 47f, 54f }) c.HideCover(x, f, "S_HideRack");
                PipePile(c, "HidePipe", new Vector2(8.5f, f), 2.2f, 2, 0.48f);   // 눕혀 쌓은 가로 파이프 (숨는 곳)
                foreach (var x in new[] { 14f, 20f, 45f, 50f }) c.Decor(new Vector2(x, f), Ctx.S("U_Rubble"), -2, 1.2f, "Trash");
                // 4장: 펌프 부품 셋 (펌프, 파이프, 필터)
                void Part(int col, int row, string id, string prompt)
                {
                    var it = c.Inspect(c.Cell(col, row), Ctx.S("U_Part"), "m50_" + id, null, ev: "h_part_" + id, order: 1, prompt: prompt, range: 0.9f);
                    it.requireFlag = "g2_net_done"; it.hideFlag = "part_" + id; it.consumable = true;
                }
                Part(17, 14, "pump", "펌프");
                Part(40, 6, "pipe", "파이프");
                Part(52, 14, "filter", "필터");
                // 5장: 쉬는 포식자 주변 용액 뿌릴 자리 셋, 끊긴 전선, 위쪽 파이프
                for (int i = 1; i <= 3; i++)
                {
                    var sp = c.Inspect(c.Cell(30 + i * 3, 14), null, "m50_spray" + i, null, ev: "k_spray_" + i, prompt: "용액 뿌리기", range: 0.9f);
                    sp.requireFlag = "j_night_done"; sp.hideFlag = "k_spray_" + i;
                    c.Mark("spray" + i, c.Cell(30 + i * 3, 14));   // 2026-11-27 5차 2-1: 되살아나면 웅덩이를 이 자리에 다시 놓는다
                }
                c.Sparks(new Vector2(57.5f, f + 0.6f), null, 0.3f);
                var wire = c.Inspect(c.Cell(57, 14), null, "m50_wire", null, ev: "k_wire", prompt: "끊긴 전선", range: 1.0f);
                wire.requireFlag = "j_night_done"; wire.hideFlag = "k_wire_found";
                PipeMouth(c, "HugePipe", new Vector2(47f, up + 1.0f), -1, 9f, 1.6f, PipePalette.Rust);   // 위쪽 통로의 거대한 가로 파이프
                var pipes = c.Inspect(new Vector2(44f, up), null, "m50_pipes", null, ev: "k_pipes", prompt: "거대한 파이프", range: 1.2f);
                pipes.requireFlag = "j_night_done"; pipes.hideFlag = "k_pipes_found"; pipes.promptOffset = new Vector2(0, 2.6f);
            };
            return r;
        }

        // ================================================================ 51 쓰레기장 관제실 (Notes L): F, 008 선택, 비상구 카드키
        // 2026-11-26 플레이 메모: 가로 32 -> 11 (1/3), 세로 (안쪽 10 -> 7). 아주 큰 모니터를 여러 대, 방 안에 NPC 가 우글우글.
        static RoomDef M51()
        {
            var g = Box(11, 9);
            g.Rect(10, 4, 10, 7, '.');
            var r = R("M51", "M51_ControlRoom", "쓰레기장 관제실", Theme.Lab, g.Rows());
            r.ambience = "amb_lab";
            r.layers = c => { EWSceneBuilder.LabLayers(c, 0); Pipes(c, "M51", c.H - 8f + 4.0f, c.H - 8f + 5.6f, 2, 1, false); };
            r.extra = c =>
            {
                float f = c.H - 8;
                c.Spawn(2, 7, "start", 1);   // 2026-11-26 플레이 메모 B9: 왼쪽 벽에 끼지 않게 한 칸 안쪽
                LExit(c, "M51.east", 10, 4, 10, 7);
                Block(c, new Vector2(1.6f, f), 2.4f, 0.4f, new Color(0.5f, 0.75f, 0.8f, 0.4f), 1, "MeltedGlass");
                // 큰 모니터 셋 (2026-11-26 플레이 메모 B9: 조금 줄이고, 가운데는 정면 직사각형, 양옆은 비스듬히 돌린 평행사변형처럼)
                for (int i = 0; i < 3; i++)
                {
                    var m = c.Frames(new Vector2(2.6f + i * 2.9f, f + 2.7f), Ctx.SF("U_Monitor"), -8, "ControlMon");
                    bool side = i != 1;
                    m.transform.localScale = new Vector3(side ? 2.2f : 2.6f, 2.6f, 1);
                    m.transform.localRotation = Quaternion.Euler(0, 0, i == 0 ? 7f : i == 2 ? -7f : 0f);
                }
                for (int i = 0; i < 4; i++) { var m = c.Frames(new Vector2(1.8f + i * 2.3f, f + 5.2f), Ctx.SF("U_Monitor"), -9, "ControlMonTop"); m.transform.localScale = new Vector3(1.6f, 1.6f, 1); }
                c.Decor(c.Cell(5, 7), Ctx.SF("L_Console").FirstOrDefault(), -2, 1, "Console");
                c.Alarm(new Vector2(5.5f, f + 6.0f));   // 경고등 (대화가 끝나면 왱왱 돈다: 경보 플래그)
                // 2026-11-26 플레이 메모 B9: 방이 좁아 사람들이 벽에 끼어 있었다. 모두 조금씩 오른쪽으로, 사람 사이는 조금 좁게
                Who(c, 2, 7, "sv_control", "survivorA", 1, false, "Idle", "l_out_done", 0.9f);
                Who(c, 3, 7, "f_control", "f", -1, false, "Idle", null, 0.8f);
                Who(c, 4, 7, "sv_control_b", "survivorB", -1, false, "Sit", "l_out_done", 0.5f);
                Who(c, 5, 7, "sv_control_c", "survivorA", 1, false, "Idle", "l_out_done", 0.3f);
                Who(c, 6, 7, "sv_control_d", "survivorB", -1, false, "Sit", "l_out_done", 0.1f);
                Who(c, 7, 7, "kid008_control", "kid008", -1, false, "Idle", null, 0.3f);
                Talk(c, c.Cell(8, 7), "m51_008", "l_008", "008", "l_in_done");
                var card = c.Inspect(c.Cell(9, 7), Ctx.P0("Prop_Doc"), "m51_card", null, ev: "l_card", order: 1, prompt: "카드키", range: 0.8f);
                card.requireFlag = "l_in_done"; card.hideFlag = "has_exit_card"; card.consumable = true;
            };
            return r;
        }

        // ================================================================ 52 실험동 복도 (Notes O): 직선 질주, 방화벽
        static RoomDef M52()
        {
            var g = Box(82, 12);
            g.Rect(81, 7, 81, 10, '.');
            var r = R("M52", "M52_LabWing", "실험동 복도", Theme.Lab, g.Rows());
            r.ambience = "amb_lab"; r.useAlarmAmbience = true; r.music = "bgm_tension";
            r.layers = c => EWSceneBuilder.LabLayers(c, 1);
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(3, 10, "start", 1);
                LExit(c, "M52.east", 81, 7, 81, 10);
                c.Checkpoint(2, 7, 3, 10);
                c.Decor(new Vector2(1.5f, f), Ctx.SF("L_Door").FirstOrDefault(), -2, 1, "SealedIronDoor");
                int fw = 1;
                foreach (var x in new[] { 18f, 38f, 58f })
                {
                    Block(c, new Vector2(x, f + 5.4f), 0.6f, 0.5f, new Color(0.5f, 0.2f, 0.15f), -3, "FirewallSlot");
                    var it = c.Inspect(new Vector2(x, f), null, "m52_wall" + fw, null, ev: "o_wall_" + fw, prompt: "방전: 방화벽", range: 1.2f);
                    it.promptOffset = new Vector2(0, 2.2f); fw++;
                }
                foreach (var x in new[] { 10f, 30f, 50f, 70f }) c.Alarm(new Vector2(x, f + 5.6f));
            };
            return r;
        }

        // ================================================================ 53 대기소 (Notes N2): 경비 제압, 1분 생존, 통제 컴퓨터, 철문
        static RoomDef M53()
        {
            var g = Box(46, 12);
            g.Rect(45, 7, 45, 10, '.');
            var r = R("M53", "M53_WaitStation", "대기소", Theme.Lab, g.Rows());
            r.ambience = "amb_lab"; r.useAlarmAmbience = true;
            r.layers = c => UnderLayers(c, 1, 0.2f);
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(3, 10, "start", 1);
                LExit(c, "M53.east", 45, 7, 45, 10);
                c.Checkpoint(2, 7, 3, 10);
                int k = 0;
                foreach (var x in new[] { 12f, 20f, 28f })
                {
                    c.Frames(new Vector2(x, f), Ctx.SF("U_CellBars"), 3, "CellBars", ("n2_done", 1));
                    Who(c, (int)x, 10, "caged" + (k++), k % 2 == 0 ? "survivorA" : "survivorB", -1, false, "Sit", "n2_done");
                }
                c.Decor(c.Cell(35, 10), Ctx.SF("L_Console").FirstOrDefault(), -2, 1, "ControlPC");
                c.Decor(new Vector2(42.5f, f), Ctx.SF("L_Door").FirstOrDefault(), -3, 1, "IronDoor");
                c.EventZone(41, 7, 43, 10, "n2_door", "n2_done");
                foreach (var x in new[] { 8f, 24f, 40f }) c.Alarm(new Vector2(x, f + 5.6f));
            };
            return r;
        }

        // ================================================================ 54 숲 공터 (회상 1, Notes R): 어린 루와 라비엘, 꼬마들, 열매, 고민 상담소 전단지
        // 2026-11-26 플레이 메모: 열매 따기와 전단지는 다음 맵(M62). 루와 라비엘은 회상 속 다른 아이들과 같은 크기 (그림 크기는 그대로, 필요한 그림 목록).
        static RoomDef M54()
        {
            var g = Box(28, 12);
            g.Rect(27, 7, 27, 10, '.');
            var r = R("M54", "M54_ForestClearing", "숲 공터", Theme.Exterior, g.Rows());
            r.bg = new Color(0.08f, 0.12f, 0.08f); r.ambience = null; r.noCompanion = true; r.hideHud = true; r.heroScale = 0.75f;
            r.layers = c =>
            {
                var px = Ctx.P0("Tile_Pixel"); float s = px != null ? px.bounds.size.x : 0.125f;
                var sky = c.Layer(px, new Vector2(c.room.W / 2f, c.room.H / 2f), -40, 0.1f, new Color(0.35f, 0.5f, 0.4f), 1, "Sky");
                sky.transform.localScale = new Vector3((c.room.W + 10) / s, (c.room.H + 6) / s, 1);
            };
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(9, 10, "start", 1); c.Spawn(25, 10, "from_berry", -1);
                LExit(c, "M54.east", 27, 7, 27, 10);
                foreach (var x in new[] { 4f, 16f, 22f }) Block(c, new Vector2(x, f), 0.6f, 5.5f, new Color(0.2f, 0.28f, 0.18f), -8, "Tree");
                Who(c, 7, 10, "raviel_child", "raviel", 1, false, "Idle");
                Who(c, 12, 10, "kid1", "edwardKid", -1, true);
                Who(c, 14, 10, "kid2", "edwardKid", -1, true);
            };
            return r;
        }

        // ================================================================ 62 숲 열매터 (2026-11-26 플레이 메모 M54): 나무를 건드려 열매를 따고, 붙어 있던 전단지를 본다. 오른쪽은 막히지 않고 숲이 이어진다.
        static RoomDef M62()
        {
            var g = Box(30, 12);
            g.Rect(0, 7, 0, 10, '.');
            var r = R("M62", "M62_ForestBerries", "숲 열매터", Theme.Exterior, g.Rows());
            r.bg = new Color(0.08f, 0.12f, 0.08f); r.ambience = null; r.noCompanion = true; r.hideHud = true; r.heroScale = 0.75f;
            r.layers = c =>
            {
                var px = Ctx.P0("Tile_Pixel"); float s = px != null ? px.bounds.size.x : 0.125f;
                var sky = c.Layer(px, new Vector2(c.room.W / 2f, c.room.H / 2f), -40, 0.1f, new Color(0.35f, 0.5f, 0.4f), 1, "Sky");
                sky.transform.localScale = new Vector3((c.room.W + 10) / s, (c.room.H + 6) / s, 1);
                // 오른쪽 끝은 벽 대신 숲이 이어지는 것처럼 (뒤쪽 나무를 경계 밖까지 늘어놓는다)
                foreach (var x in new[] { 27f, 29.5f, 31.5f, 33f }) Block(c, new Vector2(x, c.H - 11f), 0.9f, 7.5f, new Color(0.14f, 0.2f, 0.13f), -30, "FarTree");
            };
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(2, 10, "start", 1);
                LExit(c, "M62.west", 0, 7, 0, 10);
                // 나무 (줄기와 잎): 그림 자리. 열매 나무 둘
                foreach (var (x, n) in new[] { (8, 1), (15, 2) })
                {
                    Block(c, new Vector2(x + 0.5f, f), 0.7f, 3.4f, new Color(0.3f, 0.22f, 0.14f), -8, "Trunk");
                    Block(c, new Vector2(x + 0.5f, f + 3.0f), 3.2f, 2.6f, new Color(0.2f, 0.38f, 0.18f), -7, "Leaves");
                    Block(c, new Vector2(x + 0.2f, f + 3.4f), 0.35f, 0.35f, new Color(0.75f, 0.15f, 0.2f), -6, "Berry");
                    Block(c, new Vector2(x + 1.0f, f + 3.1f), 0.35f, 0.35f, new Color(0.75f, 0.15f, 0.2f), -6, "Berry");
                    c.Mark("tree" + n, new Vector2(x + 0.5f, f));
                    var it = c.Inspect(c.Cell(x, 10), null, "m54_berry" + n, null, ev: "r_berry_" + n, prompt: "열매", range: 1.0f);
                    it.requireFlag = "r_fb1_talk"; it.hideFlag = "r_berry_" + n;
                }
                Block(c, new Vector2(22f, f), 0.7f, 4.6f, new Color(0.3f, 0.22f, 0.14f), -8, "PosterTree");
                Block(c, new Vector2(22f, f + 1.6f), 0.7f, 0.9f, new Color(0.85f, 0.82f, 0.7f), -2, "Flyer");
                var fl = c.Inspect(c.Cell(21, 10), null, "m54_flyer", null, ev: "r_flyer", prompt: "전단지", range: 1.0f);
                fl.requireFlag = "r_fb1_talk";
            };
            return r;
        }

        // ================================================================ 55 라비엘의 집 (회상 2, Notes R): 작은 집, 문 앞, 계절, 어른 라비엘과 전단지
        static RoomDef M55()
        {
            var g = Box(38, 12);
            var r = R("M55", "M55_RavielHouse", "라비엘의 집", Theme.Home, g.Rows());
            r.bg = new Color(0.07f, 0.08f, 0.07f); r.ambience = null; r.noCompanion = true; r.hideHud = true;
            r.layers = c =>
            {
                var wall = c.Layer(Ctx.P0("Tile_HomeWall"), new Vector2(7f, c.room.H / 2f), -30, 0, new Color(0.5f, 0.45f, 0.4f), 1, "HouseWall");
                var wsr = wall.GetComponent<SpriteRenderer>(); wsr.drawMode = SpriteDrawMode.Tiled; wsr.size = new Vector2(13f, c.room.H);
            };
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(2, 10, "start", 1);
                c.Decor(new Vector2(5f, f), Ctx.P0("Prop_Bed"), -2, 1, "Bed");
                // 2026-11-26 플레이 메모 M55: 일반 나무 문 (그림 자리: 갈색 판), 침대 말고 다른 가구, 집 밖은 풀 바닥
                Block(c, new Vector2(13.5f, f), 1.2f, 2.4f, new Color(0.45f, 0.3f, 0.18f), -3, "WoodDoor");
                Block(c, new Vector2(13.85f, f + 1.2f), 0.12f, 0.12f, new Color(0.85f, 0.75f, 0.3f), -2, "DoorKnob");
                c.Decor(new Vector2(8.6f, f), Ctx.P0("Prop_Desk"), -2, 1, "Table");
                c.Decor(new Vector2(11f, f), Ctx.P0("Prop_Cupboard"), -3, 1, "Cupboard");
                Block(c, new Vector2(2.6f, f + 2.4f), 1.2f, 0.9f, new Color(0.55f, 0.7f, 0.8f, 0.7f), -4, "Window");
                Block(c, new Vector2(26f, f - 0.05f), 24f, 0.35f, new Color(0.25f, 0.45f, 0.2f), 2, "Grass");
                Who(c, 5, 10, "raviel_young", "raviel", 1, false, "Sit");
                c.Mark("outside", new Vector2(16f, f));
                c.Mark("flyer", new Vector2(30f, f));
                foreach (var x in new[] { 22f, 27f, 34f }) Block(c, new Vector2(x, f), 0.6f, 5.5f, new Color(0.2f, 0.28f, 0.18f), -8, "Tree");
                Block(c, new Vector2(31f, f + 1.2f), 0.7f, 0.9f, new Color(0.85f, 0.82f, 0.7f), -2, "Flyer");
            };
            return r;
        }

        // ================================================================ 56 비상구 복도 (Notes S): 전투 상태 기계, 비상구 카드 거절
        static RoomDef M56()
        {
            var g = Box(52, 12);
            g.Rect(51, 7, 51, 10, '.');
            var r = R("M56", "M56_ExitHall", "비상구 복도", Theme.Lab, g.Rows());
            r.ambience = "amb_lab"; r.useAlarmAmbience = true; r.music = "bgm_tension";
            r.layers = c => EWSceneBuilder.LabLayers(c, 0);
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(4, 10, "start", 1); c.Spawn(49, 10, "from_lift", -1);
                LDoor(c, "M56.west", 2, 10, "회랑으로");
                LExit(c, "M56.east", 51, 7, 51, 10);
                c.Checkpoint(3, 7, 4, 10);
                foreach (var x in new[] { 14f, 22f }) Block(c, new Vector2(x, f), 1.2f, 1.6f, new Color(0.3f, 0.32f, 0.36f), -3, "Machine");
                // 2026-11-30 R 키 기믹 4 (후반 종합, 선택): 비상구 복도의 전투 기계(15, 23, 31, 38 위를 난다)를 끊어진 전선의 전력으로 떨어뜨린다
                foreach (var (x, n) in new[] { (11.5f, "a"), (27f, "b"), (42.5f, "c") }) c.PowerSrc(new Vector2(x, f), "M56_power_" + n, 2, "끊어진 굵은 전선");
                c.Decor(new Vector2(31.5f, f), Ctx.SF("L_Door").FirstOrDefault(), -3, 1, "EmergencyExit");
                c.Glow(new Vector2(31.5f, f + 3.2f), 1f, new Color(0.3f, 1f, 0.4f, 0.35f), -1);
                var ex = c.Inspect(c.Cell(31, 10), null, "m56_exit", null, ev: "s_exit", prompt: "비상구", range: 1.1f);
                ex.requireFlag = "s_lockdown"; ex.promptOffset = new Vector2(0, 2.6f);
                foreach (var x in new[] { 10f, 26f, 42f }) c.Alarm(new Vector2(x, f + 5.6f));
            };
            return r;
        }

        // ================================================================ 57 상층 승강장과 승강기 통로 (Notes S): 라비엘 변신, 올라타기
        static RoomDef M57()
        {
            var g = Box(32, 12);
            g.Rect(0, 7, 0, 10, '.');
            var r = R("M57", "M57_LiftShaft", "상층 승강장", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark"; r.useAlarmAmbience = true; r.noCompanion = true;
            r.layers = c => UnderLayers(c, 1, 0.25f);
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(4, 10, "start", 1);
                LExit(c, "M57.west", 0, 7, 0, 10);
                var shaft = PropU(c, new Vector2(26f, f), "U_LiftShaft", -20); shaft.transform.localScale = new Vector3(1f, 2.4f, 1);
                Block(c, new Vector2(26f, f), 2.4f, 3.2f, new Color(0.05f, 0.05f, 0.06f), -5, "BrokenLiftDoor");
                c.Mark("shaft", new Vector2(26f, f + 0.5f));   // 2026-11-26: 라비엘이 매달려 오르는 통로 안쪽
                Who(c, 14, 10, "raviel_lift", "raviel", -1, true);
                Who(c, 18, 10, "ravielBeast_lift", "ravielBeast", -1, true);
                Talk(c, c.Cell(18, 10), "m57_ride", "s_ride", "라비엘에게 올라탄다", "show_ravielBeast_lift", 1.6f);
            };
            return r;
        }

        // ================================================================ 65 승강기 통로 안 (2026-11-26 플레이 메모 B16): 아주 비좁다. 가운데 쇠창살, 바깥은 2~3칸
        static RoomDef M65()
        {
            var g = Box(9, 26);
            var r = R("M65", "M65_LiftShaftInside", "승강기 통로 안", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark"; r.noCompanion = true; r.hideHud = true;
            r.layers = c => UnderLayers(c, 0, 0.4f);
            r.extra = c =>
            {
                float f = c.H - 25;
                c.Spawn(3, 24, "start", 1);
                // 쇠창살 (그림 자리: 세로 막대와 가로대). 가운데 칸 4~5
                for (int i = 0; i < 4; i++) Block(c, new Vector2(3.9f + i * 0.4f, f + 12f), 0.12f, 24f, new Color(0.35f, 0.36f, 0.4f), -4, "ShaftBar");
                for (int j = 0; j < 12; j++) Block(c, new Vector2(4.5f, f + j * 2f), 1.6f, 0.12f, new Color(0.3f, 0.31f, 0.35f), -4, "ShaftRung");
                Who(c, 4, 24, "ravielBeast_shaft", "ravielBeast", 1, false, "Idle");
            };
            return r;
        }
    }
}
