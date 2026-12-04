using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EW.EditorTools
{
    /// <summary>
    /// 2026-11-25 스토리 재구성 (Docs/기획/REBUILD_PLAN.md 2장): 기존 ID 를 다시 쓰는 맵.
    /// 16 화물 승강기 / 17 생존자 거처 / 18 텐트 / 19 쓰레기집과 매점 / 20, 21 지하 처리소 / 22 포식자 추격 수로 /
    /// 23 비상 계단 / 24 숙소 복도 / 25 베넬의 방.
    /// 회색 박스 단계: 지형과 출구, 사건 위치만 맞춘다. 그림과 스케치 구도는 단계 4. 출구는 world_layout.json (LExit, LDoor).
    /// 그림은 기존 개별 도트와 소품만 쓴다 (새 그림 없음).
    /// </summary>
    public static partial class EWRooms
    {
        static IEnumerable<RoomDef> UndergroundRooms()
        {
            yield return M59(); yield return M16(); yield return M17(); yield return M18(); yield return M60();   // 2026-11-26: M19 삭제 (M17 로 합침), 밤 장면은 M60
            yield return M20(); yield return M21(); yield return M22(); yield return M23();
            yield return M24(); yield return M25();
        }

        static GameObject PropU(Ctx c, Vector2 pos, string name, int order = -3, float scale = 1f) => c.Decor(pos, Ctx.S(name), order, scale, name);

        static Grid Box(int w, int h)
        {
            var g = new Grid(w, h);
            g.Rect(0, 0, w - 1, 0, '#').Rect(0, 0, 0, h - 1, '#').Rect(w - 1, 0, w - 1, h - 1, '#').Rect(0, h - 1, w - 1, h - 1, '#');
            return g;
        }

        /// <summary>지하 공용 깊이: 연구소 레이어 + 어둡게 깔린 낮은 조명. 장식은 진행 대상보다 어둡게.</summary>
        static void UnderLayers(Ctx c, int variant, float dim = 0.28f)
        {
            EWSceneBuilder.LabLayers(c, variant);
            var px = Ctx.P0("Tile_Pixel"); float s = px != null ? px.bounds.size.x : 0.125f;
            var shade = c.Layer(px, new Vector2(c.room.W / 2f, c.room.H / 2f), -35, 0, new Color(0.02f, 0.02f, 0.04f, dim), 1, "UnderShade");
            shade.transform.localScale = new Vector3((c.room.W + 4) / s, (c.room.H + 4) / s, 1);
        }

        /// <summary>높이 걸린 물건: 조사 지점은 발밑(상호작용 높이 제한 안), 안내 표시는 물건 높이에.</summary>
        static Inspect High(Ctx c, Vector2 floorPos, Sprite s, string id, string dialogue, string prompt, string ev, float promptY)
        {
            var it = c.Inspect(floorPos, s, id, dialogue, ev: ev, prompt: prompt, range: 1.0f);
            it.promptOffset = new Vector2(0, promptY);
            return it;
        }

        static Inspect Talk(Ctx c, Vector2 pos, string id, string ev, string prompt, string requireFlag = null, float range = 1.0f)
        {
            var it = c.Inspect(pos, null, id, null, ev: ev, prompt: prompt, range: range);
            it.requireFlag = requireFlag;
            it.promptOffset = new Vector2(0, 2.0f);
            return it;
        }

        /// <summary>회색 박스용 큰 덩어리 (그림 자리: 포식자, 분쇄기, 기계 등). 색만 다른 사각형.</summary>
        static GameObject Block(Ctx c, Vector2 bottomCenter, float w, float h, Color col, int order = -6, string name = "Block")
        {
            var px = Ctx.P0("Tile_Pixel"); float s = px != null ? px.bounds.size.x : 0.125f;
            var go = c.Obj(name, bottomCenter + new Vector2(0, h / 2f));
            var sr = c.Sprite(go, px, order); sr.color = col;
            go.transform.localScale = new Vector3(w / s, h / s, 1);
            return go;
        }

        static readonly Color Dim = new Color(0.16f, 0.15f, 0.17f);

        // ================================================================ 59 화물 승강기 승강장 (2026-11-26 플레이 메모 M16): 탑승과 추락
        static RoomDef M59()
        {
            var g = Box(26, 12);
            var r = R("M59", "M59_LiftLanding", "화물 승강기 승강장", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_alarm"; r.useAlarmAmbience = true;
            r.layers = c => EWSceneBuilder.LabLayers(c, 1);
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(2, 10, "start", 1);
                // 승강기 통로와 승강기 칸 (오른쪽). 칸은 연출에서 아래로 떨어진다
                var shaft = PropU(c, new Vector2(20.5f, f), "U_LiftShaft", -20); shaft.transform.localScale = new Vector3(1.2f, 1.8f, 1);
                var deck = PropU(c, new Vector2(20.5f, f - 0.2f), "U_LiftDeck", 3);
                c.Mark("lift_deck", Vector2.zero, deck);
                c.Mark("lift_in", new Vector2(20.2f, f)); c.Mark("lift_in2", new Vector2(21.3f, f));
                foreach (var x in new[] { 6f, 14f }) c.Alarm(new Vector2(x, f + 5.2f));
            };
            return r;
        }

        // ================================================================ 16 화물 승강기 (Notes E2): 추락한 자리 -> 찌그러진 문 -> 음산한 입구 해킹 (탑승과 추락은 M59)
        static RoomDef M16()
        {
            var g = Box(32, 12);
            var r = R("M16", "M16_CargoLift", "화물 승강기", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark";
            r.layers = c => UnderLayers(c, 1, 0.3f);
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(4, 10, "start", 1); c.Spawn(13, 10, "crash", 1);
                var shaft = PropU(c, new Vector2(5f, f), "U_LiftShaft", -20); shaft.transform.localScale = new Vector3(1f, 1.6f, 1);
                PropU(c, new Vector2(5f, f - 0.2f), "U_LiftDeck", 3);
                foreach (var x in new[] { 9f, 17f, 21f }) c.Decor(new Vector2(x, f), Ctx.S("U_Rubble"), -2, 1f, "Rubble");
                c.Decor(new Vector2(27.5f, f), Ctx.SF("L_Door").FirstOrDefault(), -3, 1, "GrimGate");
                var gate = c.Inspect(c.Cell(27, 10), null, "m16_gate", null, ev: "e2_gate", prompt: "음산한 입구", range: 1.2f);
                gate.requireFlag = "e2_crash_done"; gate.promptOffset = new Vector2(0, 2.6f);
                c.Glow(new Vector2(27.5f, f + 3f), 1.4f, new Color(0.5f, 0.9f, 0.6f, 0.2f), -1);
            };
            return r;
        }

        // ================================================================ 17 생존자 거처 (Notes G2, H2): 쇠그물, F, 펌프
        // 2026-11-26 플레이 메모: 가로 40 -> 20 (1/2), 세로 낮춤 (안쪽 10 -> 7), 위쪽은 검게 가리고 파이프를 많이, 누더기 NPC 둘 (앉음, 누움).
        // M19 (쓰레기집과 매점) 를 지우고 매점과 쓰레기 더미를 이 맵으로 합쳤다. 오른쪽 문은 바로 텐트(M18)로.
        static RoomDef M17()
        {
            var g = Box(20, 9);
            g.Rect(19, 4, 19, 7, '.');   // 2026-11-27 플레이 메모 3차 6: 텐트는 문이 아니라 오른쪽 끝으로 걸어가면 넘어간다
            g.Rect(0, 4, 0, 7, '.');     // 2026-11-27 5차 1번: 왼쪽 출구는 문이 아니라 파이프 (왼쪽 끝으로 걸어가도 넘어간다)
            var r = R("M17", "M17_WasteShelter", "생존자 거처", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark";
            r.layers = c =>
            {
                UnderLayers(c, 0, 0.3f);
                foreach (var (x, n) in new[] { (3f, "S_Lockers"), (9f, "S_Jar1"), (15f, "S_PartsBin") })
                    c.Layer(Ctx.S(n), new Vector2(x, c.H - 8f), -34, 0.05f, new Color(0.3f, 0.3f, 0.32f), 1f, "Junk");
                // 위쪽을 검게 가린다
                Block(c, new Vector2(c.room.W / 2f, c.H - 3.2f), c.room.W + 4, 3.4f, new Color(0.01f, 0.01f, 0.02f, 0.95f), 30, "TopDark");
                // 2026-11-27 4차 5번: 가로 파이프 장식 (세로 파이프 대신, 어두운 색)
                Pipes(c, "M17", c.H - 8f + 2.1f, c.H - 8f + 3.0f, 2, 2);
            };
            r.extra = c =>
            {
                float f = c.H - 8;
                c.Spawn(2, 7, "start", 1); c.Spawn(2, 7, "from_pipe", 1); c.Spawn(17, 7, "from_house", -1); c.Spawn(2, 7, "from_gap", 1);
                // 2026-11-27 5차 1번: 왼쪽 출구는 문 오브젝트 대신 파이프 입구. 쫓겨난 밤(i_out_done, j_night_done 전)에는 틈 통로(M60), 평소에는 쓰레기 홀(M49)
                LPipe(c, "LeftPipe", new Vector2(1.3f, f), 1, new[] { "M17.gap", "M17.pipe" }, (0, 4, 0, 7));
                c.Mark("pipe_left", new Vector2(1.3f, f));
                LExit(c, "M17.house", 19, 4, 19, 7);
                // 2026-11-27 플레이 메모 3차 5: 그물 장면 자리 (아이들이 왼쪽 끝 기둥에 가려지지 않게 안쪽으로)
                c.Mark("net_lu", new Vector2(5.4f, f)); c.Mark("net_venelle", new Vector2(4.2f, f)); c.Mark("net_008", new Vector2(2.9f, f));
                c.Mark("net_sv1", new Vector2(9.2f, f)); c.Mark("net_f_start", new Vector2(16.6f, f));
                // 2026-11-27 플레이 메모 3차 7 -> 5차 1번: 베넬이 먼저 들어가 사라지고 루가 따라 들어가는 곳은 가운데 틈이 아니라 왼쪽 파이프 입구
                c.Mark("gap", new Vector2(1.3f, f));
                c.Checkpoint(2, 4, 3, 7);
                PropU(c, new Vector2(9.5f, f + 3.0f), "U_Tarp", -4, 0.9f);
                c.Anim(new Vector2(10.1f, f), Ctx.SF("U_Stove"), 4, -1, "Stove");
                c.Glow(new Vector2(10.1f, f + 0.8f), 1.8f, new Color(1f, 0.6f, 0.25f, 0.22f), -2, null, true);
                PropU(c, new Vector2(12.2f, f), "U_CrateBed", -2);
                PropU(c, new Vector2(6.5f, f + 2.4f), "U_LaundryLine", -4);
                // 배수 펌프 (Notes: 망가져서 물이 흐르지 않는다). 부품을 전하면 생존자들이 고친다.
                Block(c, new Vector2(14.8f, f), 1.6f, 1.8f, new Color(0.25f, 0.3f, 0.32f), -3, "DrainPump");
                // M19 에서 옮긴 작은 매점과 쓰레기 더미
                PropU(c, new Vector2(5.2f, f), "U_StallA", -3);
                c.Inspect(c.Cell(5, 7), null, "m17_shop", null, ev: "i_shop", prompt: "작은 매점", range: 0.9f).promptOffset = new Vector2(0, 2.2f);
                foreach (var x in new[] { 16.4f, 17.4f }) c.Decor(new Vector2(x, f), Ctx.S("U_Rubble"), -2, 0.8f, "TrashPile");
                // 2026-11-26 플레이 메모 B4: 아이들(루, 베넬, 008)은 왼쪽 (파이프 입구 쪽), 어른 NPC 들은 오른쪽에 모여 있다
                Who(c, 3, 7, "kid008_shelter", "kid008", 1, true);
                Who(c, 8, 7, "sv1", "survivorA", -1, true);
                Who(c, 11, 7, "f_shelter", "f", -1, true);
                // 널브러져 있는 누더기 생존자 둘 (정상적이지 않게 앉아 있거나 누워 있다). 누더기 옷 그림은 필요한 그림 목록
                Who(c, 13, 7, "rag1", "survivorB", -1, false, "Sit");
                Who(c, 16, 7, "rag2", "survivorA", -1, false, "Down");
                // 그물 장면에만 나오는 막대 든 생존자 둘 (연출 중에만 보이고 끝나면 숨긴다)
                Who(c, 10, 7, "sv_stick1", "survivorB", -1, true, "Guard", null, 0.6f);
                Who(c, 11, 7, "sv_stick2", "survivorA", -1, true, "Guard", null, 0.9f);
                // 텐트에서 쫓겨난 뒤 밖에서 기다리던 008 (옛 M60 의 kid008_ball)
                c.Actor(12, 7, "kid008_out", "kid008", -1, "i_tent_done", "i_out_done", null, "Idle");
            };
            return r;
        }

        // ================================================================ 18 텐트 (Notes I): 생존자 회의
        // 2026-11-26 플레이 메모 B6: 회의 때 맵이 갑자기 넓어지지 않게 임시 거처(M17)처럼 천장이 낮고 물건이 잔뜩 쌓인 좁은 방 (가로 30 -> 20).
        // 드럼통 불을 기준으로 F 가 가장 앞(루 쪽)에 서고, 그 뒤로 사람들이 모두 왼쪽(루와 베넬)을 본다. 구석에는 생존자2가 검은 실루엣으로 웅크려 있다.
        static RoomDef M18()
        {
            var g = Box(20, 9);
            g.Rect(0, 4, 0, 7, '.');
            var r = R("M18", "M18_PumpRoom", "텐트", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark";
            r.layers = c =>
            {
                UnderLayers(c, 0, 0.32f);
                foreach (var (x, n) in new[] { (2.5f, "S_Lockers"), (7f, "S_PartsBin"), (12.5f, "S_Jar1"), (17.5f, "S_Lockers") })
                    c.Layer(Ctx.S(n), new Vector2(x, c.H - 8f), -34, 0.05f, new Color(0.3f, 0.28f, 0.28f), 1f, "Junk");
                Block(c, new Vector2(c.room.W / 2f, c.H - 3.2f), c.room.W + 4, 3.4f, new Color(0.01f, 0.01f, 0.02f, 0.95f), 30, "TopDark");   // 낮은 천장
                Pipes(c, "M18", c.H - 8f + 2.2f, c.H - 8f + 3.0f, 2, 2);   // 2026-11-27 4차 5번
            };
            r.extra = c =>
            {
                float f = c.H - 8;
                c.Spawn(2, 7, "start", 1);
                LExit(c, "M18.west", 0, 4, 0, 7);
                PropU(c, new Vector2(13f, f + 2.6f), "U_Tarp", -4, 1.1f);
                PropU(c, new Vector2(5.5f, f + 2.3f), "U_LaundryLine", -4);
                foreach (var (x, s) in new[] { (4f, 0.7f), (16.6f, 0.9f), (18.8f, 0.8f) }) c.Decor(new Vector2(x, f), Ctx.S("U_Rubble"), -2, s, "TrashPile");
                PropU(c, new Vector2(15.4f, f), "U_CrateBed", -3);
                PropU(c, new Vector2(8.4f, f), "U_StallA", -5, 0.8f);
                // 드럼통 불 (그림 자리: 기존 난로 그림 + 붉은 빛)
                Block(c, new Vector2(11.2f, f), 0.9f, 1.1f, new Color(0.3f, 0.25f, 0.22f), -3, "DrumBarrel");
                c.Anim(new Vector2(11.2f, f + 1.0f), Ctx.SF("U_Stove"), 4, -1, "DrumFire");
                c.Glow(new Vector2(11.2f, f + 1.4f), 2.6f, new Color(1f, 0.55f, 0.2f, 0.3f), -2, null, true);
                c.Mark("tent_fire", new Vector2(11.2f, f));
                // F 가 가장 앞 (불 앞, 루 쪽), 사람들은 그 뒤 오른쪽으로 모두 왼쪽을 본다
                Who(c, 10, 7, "f_tent", "f", -1, false, "Idle", "i_tent_done");
                Who(c, 12, 7, "tent_a", "survivorA", -1, false, "Idle", "i_tent_done");
                Who(c, 13, 7, "tent_b", "survivorB", -1, false, "Idle", "i_tent_done");
                Who(c, 14, 7, "tent_c", "survivorA", -1, false, "Idle", "i_tent_done");
                Who(c, 15, 7, "tent_d", "survivorB", -1, false, "Sit", "i_tent_done");
                Who(c, 16, 7, "tent_e", "survivorA", -1, false, "Idle", "i_tent_done");
                Who(c, 17, 7, "tent_f", "survivorB", -1, false, "Sit", "i_tent_done");
                Who(c, 18, 7, "sv2", "survivorB", -1, false, "Sit", "i_tent_done");   // 구석에 웅크린 생존자2 (연출이 검은 실루엣으로 시작)
            };
            return r;
        }

        // ================================================================ 60 콘크리트 파이프 아래 (2026-11-26 플레이 메모 M18, Notes I, J): 생존자 영역 바깥, 밤
        // 텐트에서 쫓겨난 뒤 루와 베넬이 몸을 꾸겨 넣는 콘크리트 파이프 아래. 작은 맵. 대화는 앉은 채로. 008 은 배경에 없다가 걸어 들어온다.
        static RoomDef M60()
        {
            // 2026-11-27 플레이 메모 3차 7: 파이프 옆 틈새 = 이 맵 (NOTES_STORY 의 "파이프 틈새에 몸을 꾸겨넣은 루와 베넬", 밤 장면 자리).
            // 문이 없는 검은 통로이고, 높이는 문 정도 (안쪽 2칸). 왼쪽 끝이 거처(M17)의 틈으로 이어진다.
            var g = Box(18, 4);
            g.Rect(0, 1, 0, 2, '.');
            var r = R("M60", "M60_ConcretePipe", "파이프 틈 통로", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark";
            r.bg = new Color(0.005f, 0.005f, 0.01f);
            r.layers = c => { c.Darkness(0.8f, 40); Pipes(c, "M60", c.H - 3f + 1.75f, c.H - 3f + 1.85f, 1, 1, false); };
            r.extra = c =>
            {
                float f = c.H - 3;
                c.Spawn(1, 2, "start", 1); c.Spawn(1, 2, "from_tent", 1); c.Spawn(10, 2, "night", 1);
                LExit(c, "M60.out", 0, 1, 0, 2);
                // 낮은 천장 (그림 자리: 검은 콘크리트 띠)
                Block(c, new Vector2(c.room.W / 2f, f + 2.5f), c.room.W + 2, 1f, new Color(0.05f, 0.05f, 0.06f), -3, "LowCeiling");
                c.Mark("lu_bump", new Vector2(6.2f, f));
                c.Mark("sit_lu", new Vector2(10.4f, f)); c.Mark("sit_venelle", new Vector2(11.5f, f));
                c.Mark("kid008_enter", new Vector2(16.6f, f)); c.Mark("kid008_stop", new Vector2(13.4f, f));
                // 008: 밤 장면에서 오른쪽 통로 안쪽에서 걸어 나온다 (처음에는 숨김)
                Who(c, 16, 2, "kid008_night", "kid008", -1, true);
            };
            return r;
        }

        // ================================================================ 20 지하 처리소 1 (Notes F): 어둠, 루가 빛을 켠다
        // 2026-11-26 플레이 메모: 가로 46 -> 38, 승강기에서 내린 높은 곳에서 계단을 따라 바닥으로 내려와야 오른쪽 문에 닿는다.
        static RoomDef M20()
        {
            var g = Box(38, 12);
            g.Rect(37, 7, 37, 10, '.');
            g.Rect(1, 6, 7, 10, '#');                                     // 승강기에서 내린 높은 곳 (바닥보다 4칸 위)
            g.Rect(8, 7, 8, 10, '%').Rect(9, 8, 9, 10, '%').Rect(10, 9, 10, 10, '%').Rect(11, 10, 11, 10, '%');   // 계단 (한 칸씩, 어두운 남색 계단 칸)
            var r = R("M20", "M20_MaintTunnel", "지하 처리소 1", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark";
            r.layers = c => { UnderLayers(c, 1, 0.45f); Pipes(c, "M20", c.H - 11f + 3.2f, c.H - 11f + 7.6f); };
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(3, 5, "start", 1); c.Spawn(35, 10, "from_m21", -1);
                LExit(c, "M20.east", 37, 7, 37, 10);
                c.Checkpoint(2, 2, 3, 5);
                c.Decor(new Vector2(15f, f), Ctx.SF("U_Capsule").FirstOrDefault(), -3, 1, "BrokenCapsule");
                c.Inspect(c.Cell(15, 10), null, "m20_capsule", null, ev: "f_capsule", prompt: "캡슐", range: 1.0f).promptOffset = new Vector2(0, 2.4f);
                foreach (var x in new[] { 20f, 23f, 27f, 30f }) c.Decor(new Vector2(x, f), Ctx.S("U_Rubble"), -2, 1.1f, "Trash");
                c.Inspect(c.Cell(25, 10), null, "m20_bodies", null, ev: "f_bodies", prompt: "바닥", range: 1.4f).promptOffset = new Vector2(0, 1.6f);
                c.Darkness(0.55f, 40);
            };
            return r;
        }

        // ================================================================ 21 지하 처리소 2 (Notes F): 파이프와 전선을 타고 건넌다
        static RoomDef M21()
        {
            var g = Box(46, 12);
            g.Rect(0, 7, 0, 10, '.').Rect(45, 7, 45, 10, '.');
            g.Rect(21, 2, 24, 10, '#');                 // 넘을 수 없는 폐기물 벽: 전선으로 건너간다
            var r = R("M21", "M21_Workshop", "지하 처리소 2", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark";
            r.layers = c => { UnderLayers(c, 0, 0.42f); Pipes(c, "M21", c.H - 11f + 3.2f, c.H - 11f + 7.6f, 3, 4); };
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(3, 10, "start", 1); c.Spawn(43, 10, "from_m22", -1);
                LExit(c, "M21.west", 0, 7, 0, 10);
                LExit(c, "M21.east", 45, 7, 45, 10);
                c.Checkpoint(2, 7, 3, 10);
                c.PowerLinePair("M21_line", 18, 10, 27, 10, new[] { c.Cell(19, 1), c.Cell(26, 1) });
                foreach (var x in new[] { 8f, 12f, 33f, 38f }) c.Decor(new Vector2(x, f), Ctx.S("U_Rubble"), -2, 1f, "Trash");
                c.Darkness(0.4f, 40);
            };
            return r;
        }

        // ================================================================ 22 포식자 추격 수로 (Notes F2): 긴 가로 추격로
        // 2026-11-26 플레이 메모: 가로 84 -> 42 (1/2). 쓰레기 더미, 파이프, 끝 지점을 같은 비율로 옮겼다.
        static RoomDef M22()
        {
            var g = Box(42, 12);
            g.Rect(0, 7, 0, 10, '.');
            foreach (var x in new[] { 10, 18, 27, 34 }) g.Set(x, 10, '#');    // 쓰레기 더미 (뛰어넘는다)
            var r = R("M22", "M22_ConveyorHall", "포식자 추격 수로", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark"; r.music = "bgm_tension";
            r.layers = c => { UnderLayers(c, 1, 0.38f); Pipes(c, "M22", c.H - 11f + 3.4f, c.H - 11f + 7.2f, 2, 3); c.Darkness(0.62f, 40); };   // 2026-11-26 플레이 메모 B3: 아주 어둡게 (루만 빛난다)
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(3, 10, "start", 1);
                LExit(c, "M22.west", 0, 7, 0, 10);
                c.Checkpoint(2, 7, 3, 10);
                foreach (var x in new[] { 10.5f, 18.5f, 27.5f, 34.5f }) c.Decor(new Vector2(x, f + 1f), Ctx.S("U_Rubble"), -2, 1.2f, "TrashHeap");
                // 큰 파이프 (끝에서 떨어져 포식자를 덮친다)
                HangingHPipe(c, "BigPipe", new Vector2(39f, f + 6f), 4.2f, 0.9f, PipePalette.Rust);   // 2026-11-27 4차 5번: 가로로 매단 큰 파이프
                int pi = 1;
                foreach (var x in new[] { 14f, 23f, 31f })
                {
                    HangingHPipe(c, "HangingPipe", new Vector2(x, f + 5.6f), 2.6f, 0.5f, PipePalette.Slate);
                    var it = c.Inspect(new Vector2(x + 1.5f, f), null, "m22_pipe" + pi, null, ev: "f2_pipe_" + pi, prompt: "파이프 떨어뜨리기", range: 1.4f);
                    it.promptOffset = new Vector2(0, 2.0f); pi++;
                    it.key = Act.MenuUp;   // 2026-11-26 플레이 메모 B3: 파이프 떨어뜨리기는 W (점프 Space 와 겹치지 않게)
                }
                c.EventZone(39, 7, 40, 10, "f2_end");
            };
            return r;
        }

        // ================================================================ 23 비상 계단 (Notes M): 4층쯤 오른다
        // 2026-11-26 플레이 메모: 세로 2배 (층 4 -> 8), 가로 22 -> 15 (2/3). 늘어진 전선 숏컷 둘 (두 층씩 건너뛴다), 중간중간 창문 배경.
        static RoomDef M23()
        {
            const int W = 15, H = 50;
            var g = Box(W, H);
            // 바닥에서 위로 층마다 6칸. 사다리는 왼쪽(3)과 오른쪽(11)을 번갈아.
            int[] floors = { 43, 37, 31, 25, 19, 13, 7 };
            for (int i = 0; i < floors.Length; i++)
            {
                int fy = floors[i], lx = i % 2 == 0 ? 3 : 11;
                g.Rect(1, fy, W - 2, fy, '#').Set(lx, fy, '^');
                for (int y = fy + 1; y <= fy + 5; y++) g.Set(lx, y, 'H');
            }
            g.Rect(W - 1, 3, W - 1, 6, '.');
            var r = R("M23", "M23_VerticalShaft", "비상 계단", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark";
            r.layers = c =>
            {
                UnderLayers(c, 1, 0.3f);
                // 창문 (밖의 희미한 빛). 그림 자리: 색 사각형
                foreach (int fy in new[] { 46, 34, 22, 10 }) Block(c, new Vector2(7.5f, c.H - fy - 1f), 2.2f, 1.6f, new Color(0.35f, 0.45f, 0.6f, 0.35f), -32, "Window");
            };
            r.extra = c =>
            {
                c.Spawn(6, 48, "start", 1); c.Spawn(12, 6, "from_dorm", -1);
                LExit(c, "M23.top", W - 1, 3, W - 1, 6);
                c.Checkpoint(5, 45, 7, 48);
                c.Checkpoint(5, 21, 7, 24);
                for (int i = 0; i < 8; i++) c.WorkLamp(new Vector2(i % 2 == 0 ? 9f : 5f, c.H - (1 + i * 6) - 1f), null, 2.4f);
                // 늘어진 전선 숏컷: 1층 -> 3층 (가로 7), 4층 -> 6층 (가로 7). 전선 이동으로 사다리 둘을 건너뛴다.
                c.PowerLinePair("M23_short1", 8, 48, 8, 36, new[] { c.Cell(9, 45), c.Cell(9, 39) });
                c.PowerLinePair("M23_short2", 6, 30, 6, 18, new[] { c.Cell(5, 27), c.Cell(5, 21) });
            };
            return r;
        }

        // ================================================================ 24 숙소 복도 (Notes M2): 베넬이 멈춘다, 베넬의 방 카드키 해킹
        // 2026-11-26 플레이 메모: 가로 52 -> 35 (2/3)
        static RoomDef M24()
        {
            var g = Box(35, 12);
            g.Rect(0, 7, 0, 10, '.').Rect(34, 7, 34, 10, '.');
            var r = R("M24", "M24_Laundry", "숙소 복도", Theme.Lab, g.Rows());
            r.ambience = "amb_lab";
            r.layers = c => UnderLayers(c, 0, 0.05f);
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(2, 10, "start", 1); c.Spawn(17, 10, "from_room", -1); c.Spawn(32, 10, "from_holding", -1);
                LExit(c, "M24.west", 0, 7, 0, 10);
                LExit(c, "M24.east", 34, 7, 34, 10);
                c.Checkpoint(1, 7, 2, 10);
                foreach (var x in new[] { 6f, 11f, 22f }) c.Decor(new Vector2(x, f), Ctx.P("Prop_Door").ElementAtOrDefault(1), -3, 1, "DormDoor");
                // 2026-11-30 R 키 기믹 2 (환경, 선택): 전력이 끊긴 숙소 문. 전선의 전력을 제어판에 넣으면 문이 열리고 안에 배터리 (전하 채우기)
                c.RPowerDoor("M24_dorm", 24.6f, 25.8f, 27f, f, Ctx.P("Prop_Door").ElementAtOrDefault(1), 27, 10);
                // 복도 가운데 베넬의 방 (카드키 섹션)
                c.Decor(new Vector2(16.5f, f), Ctx.P("Prop_Door").ElementAtOrDefault(0), -3, 1, "VenelleDoor");
                var door = c.Inspect(c.Cell(16, 10), null, "m24_room", null, ev: "m_hack", prompt: "방 문", range: 1.1f);
                door.promptOffset = new Vector2(0, 2.4f);
                Lamps(c, f + 4.6f, 7f, 16f, 25f);
            };
            return r;
        }

        // ================================================================ 25 베넬의 방 (Notes M2, sk_53/55): 옷 두 벌, 캐비닛, 편지, 사진, 초코바 묶음
        // 2026-11-26 플레이 메모: 가로 24 -> 12, 세로 (안쪽 10 -> 5) 1/2. 나무 느낌 대신 기계, 쇠 느낌 (연구소 벽).
        static RoomDef M25()
        {
            var g = Box(12, 7);
            var r = R("M25", "M25_VenelleRoom", "베넬의 방", Theme.Lab, g.Rows());
            r.ambience = "amb_lab"; r.bg = new Color(0.06f, 0.07f, 0.08f);
            r.layers = c =>
            {
                EWSceneBuilder.LabLayers(c, 0);
                var px = Ctx.P0("Tile_Pixel"); float ps = px != null ? px.bounds.size.x : 0.125f;
                float f0 = c.H - 6;
                var base0 = c.Layer(px, new Vector2(c.room.W / 2f, f0 + 0.35f), -29, 0, new Color(0.2f, 0.22f, 0.25f), 1, "Baseboard");
                base0.transform.localScale = new Vector3(c.room.W / ps, 0.7f / ps, 1);
                c.Particles("Dust", Ctx.S("FX_Dust"), 8, new Vector2(0.03f, 0.05f), new Vector2(0.05f, 0.03f), new Color(0.9f, 0.85f, 0.75f, 0.18f), new Color(0.8f, 0.75f, 0.7f, 0.08f), 9f, 30, false);
            };
            r.extra = c =>
            {
                float f = c.H - 6;
                c.Spawn(2, 5, "start", 1);
                LDoor(c, "M25.door", 1, 5, "복도로");
                c.Inspect(c.Cell(3, 5), null, "m25_floor", null, ev: "m_look", prompt: "바닥", range: 0.8f).promptOffset = new Vector2(0, 1.4f);
                c.Decor(new Vector2(4.4f, f), Ctx.P0("Prop_Mirror"), -3, 1, "Mirror");
                c.Decor(new Vector2(6.2f, f), Ctx.P0("Prop_Desk"), -2, 1, "Desk");
                c.Inspect(new Vector2(6.6f, f + 0.95f), Ctx.S("U_Photo"), "m25_photo", null, ev: "m_photo", order: 1, prompt: "사진", range: 0.7f);
                c.Inspect(new Vector2(5.6f, f + 0.95f), Ctx.S("U_Letter"), "m25_letter", null, ev: "m_letter", order: 1, prompt: "편지", range: 0.7f);
                c.Decor(new Vector2(8.4f, f), Ctx.P0("Prop_Cupboard"), -3, 1, "Cabinet");
                High(c, new Vector2(8.4f, f), null, "m25_cabinet", null, "캐비닛", "m_cabinet", 2.1f);
                c.Decor(new Vector2(8.2f, f + 1.55f), Ctx.S("U_Wrappers"), 1, 1, "Wrappers");
                c.Decor(new Vector2(9.0f, f + 1.55f), Ctx.S("U_ChocoBox"), 1, 1, "ChocoBars");
                High(c, new Vector2(9.2f, f), null, "m25_bars", null, "초코바 봉투", "m_bars", 1.8f);
                // 베넬 옷과 같은 셔츠와 치마 2벌이 걸린 행거 (sk_53)
                // 2026-11-26 플레이 메모 B10: 오른쪽 옷이 벽에 끼어 보이지 않았다. 왼쪽 옷과 살짝 겹치게 옮기고, 그 아래에 침대 하나
                c.Decor(new Vector2(9.7f, f + 1.6f), Ctx.P0("Prop_Clothes"), -3, 1, "Hanger1");
                c.Decor(new Vector2(10.2f, f + 1.6f), Ctx.P0("Prop_Clothes"), -2, 1, "Hanger2");
                c.Decor(new Vector2(10.0f, f), Ctx.P0("Prop_Bed"), -1, 1, "Bed");
                High(c, new Vector2(10.0f, f), null, "m25_clothes", null, "옷", "m_clothes", 3.0f);
                c.Glow(new Vector2(6f, f + 3.4f), 3.2f, new Color(0.8f, 0.9f, 1f, 0.12f), 41, null, true);
            };
            return r;
        }
    }
}
