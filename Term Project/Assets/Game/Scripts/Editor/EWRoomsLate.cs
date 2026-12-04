using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EW.EditorTools
{
    /// <summary>
    /// 7~11장 맵. 2026-11-25 스토리 재구성으로 27, 28, 31, 32, 33, 37, 40, 44, 46 만 남았다 (Docs/기획/REBUILD_PLAN.md 2장).
    /// 메이린(28), 라비엘(32), 라크리모사(37), 아우렐리우스(44) 경기장은 기존 보스 코드에 맞춘 배치를 그대로 쓴다 (단계 3 에서 Notes 패턴으로 재작성).
    /// 출구는 Resources/EW/world_layout.json 의 출입구 ID 로 만든다 (LExit/LDoor): 도착 맵·스폰·잠금 조건을 데이터에서 읽는다.
    /// 지형은 GDD 기준 임시 배치 — 건물 도면이 오면 이 파일의 격자·좌표와 배치 데이터를 함께 고친다 (Docs/가이드/BUILDING_LAYOUT_GUIDE.md).
    /// 그림은 기존 개별 도트(연구소 타일·소품·패럴랙스 레이어)와 Tools/ch7_11_art_gen.py 의 개별 임시 소품·인물로 조립 — 통짜 배경 없음.
    /// 화면 밖 '촬영 구역'(feed_*)은 시설 카메라 영상용 무대다 (FeedView).
    /// </summary>
    public static partial class EWRooms
    {
        static IEnumerable<RoomDef> LateRooms()
        {
            yield return M27(); yield return M28(); yield return M61(); yield return M31(); yield return M64(); yield return M32(); yield return M33();
            yield return M37(); yield return M40(); yield return M44(); yield return M46();
        }

        // ---------------------------------------------------------------- 배치 데이터 출구
        static EW.WorldLayout layoutCache;
        static EW.WorldLayout Layout
        {
            get
            {
                if (layoutCache == null)
                {
                    var path = "Assets/Game/Resources/EW/world_layout.json";
                    layoutCache = EW.WorldLayout.Parse(System.IO.File.ReadAllText(path));
                    foreach (var e in layoutCache.Errors) Debug.LogError("[EW] 배치 데이터: " + e);
                }
                return layoutCache;
            }
        }
        public static void ResetLayoutCache() { layoutCache = null; }

        static EW.WorldLayout.Exit LX(string exitId)
        {
            var e = Layout.FindExit(exitId);
            if (e == null) throw new System.Exception("배치 데이터에 없는 출구: " + exitId);
            return e;
        }

        /// <summary>가장자리 출구 (배치 데이터의 도착 맵·스폰·잠금).</summary>
        static void LExit(Ctx c, string exitId, int c0, int r0, int c1, int r1)
        {
            var e = LX(exitId);
            var z = c.Exit(c0, r0, c1, r1, e.to, e.spawn, string.IsNullOrEmpty(e.block) ? null : e.block, string.IsNullOrEmpty(e.blocked) ? null : e.blocked, string.IsNullOrEmpty(e.require) ? null : e.require);
            z.name = "Exit_" + exitId;
        }

        /// <summary>
        /// 2026-11-27 5차 1번: 파이프 입구 출구. exitIds 순서대로 경로를 넣는다 (조건이 맞는 첫 경로로 간다).
        /// edge 를 주면 그 가장자리 칸도 같은 경로를 쓰는 출구가 된다 (왼쪽 끝으로 걸어가도 넘어간다).
        /// </summary>
        static PipeEntrance LPipe(Ctx c, string name, Vector2 mouthFloor, int dirOut, string[] exitIds, (int c0, int r0, int c1, int r1)? edge = null)
        {
            var pe = EntrancePipe(c, name, mouthFloor, dirOut, 4.5f, 2.0f, PipePalette.Rust);
            pe.id = exitIds[0];
            foreach (var id in exitIds)
            {
                var e = LX(id);
                pe.routes.Add(new PipeEntrance.Route { exitId = id, map = e.to, spawn = e.spawn, requireFlag = e.require, blockFlag = e.block });
                if (!string.IsNullOrEmpty(e.blocked) && string.IsNullOrEmpty(pe.lockedDialogue)) pe.lockedDialogue = e.blocked;
            }
            if (edge.HasValue)
            {
                var r = edge.Value; var last = pe.routes[pe.routes.Count - 1];
                var z = c.Exit(r.c0, r.r0, r.c1, r.r1, last.map, last.spawn);
                z.pipe = pe; z.name = "Exit_" + exitIds[0] + "_edge";
            }
            return pe;
        }

        /// <summary>문 출구 (조사 키로 연다).</summary>
        static DoorExit LDoor(Ctx c, string exitId, int col, int row, string prompt, Sprite s = null)
        {
            var e = LX(exitId);
            var d = c.Door(col, row, e.to, e.spawn, prompt, s);
            d.id = exitId;
            if (!string.IsNullOrEmpty(e.require)) d.requireFlag = e.require;
            if (!string.IsNullOrEmpty(e.blocked)) d.lockedDialogue = e.blocked;
            d.gameObject.name = "Door_" + exitId;
            return d;
        }

        /// <summary>표준 인물: 기본으로 보이면 hide_id 로 숨기고, 기본으로 숨으면 show_id 로 보인다 (StoryEvents.ShowActor).</summary>
        static void Who(Ctx c, int col, int row, string id, string art, int facing, bool hidden = false, string idle = "Idle", string hideFlag2 = null, float dx = 0)
            => c.Actor(col, row, id, art, facing, hidden ? "show_" + id : null, "hide_" + id, hideFlag2, idle, dx);

        static void Lamps(Ctx c, float y, params float[] xs) { foreach (var x in xs) c.WorkLamp(new Vector2(x, y), null, 2.6f); }

        /// <summary>화면 밖 촬영 구역의 배경 (벽·바닥 띠). 시설 카메라 영상에만 보인다.</summary>
        static void FeedSet(Ctx c, string id, Vector2 at, float w, Color wall)
        {
            var px = Ctx.P0("Tile_Pixel"); float s = px != null ? px.bounds.size.x : 0.125f;
            var bg = c.Obj("FeedBg_" + id, at + new Vector2(0, 2.6f)); var sr = c.Sprite(bg, px, -40); sr.color = wall; bg.transform.localScale = new Vector3(w / s, 5.4f / s, 1);
            var fl = c.Obj("FeedFloor_" + id, at + new Vector2(0, -0.25f)); var fsr = c.Sprite(fl, px, -39); fsr.color = new Color(0.16f, 0.17f, 0.19f); fl.transform.localScale = new Vector3(w / s, 0.5f / s, 1);
            c.Mark(id, at);
        }

        static int FeedRow(Ctx c, float y) => Mathf.RoundToInt(c.H - 1 - y);

        // ================================================================ 27 임시 수용소 (2026-11-25, Notes N): 레이저, 순찰, 철창 실험체 (지나감 / 도와줌)
        static RoomDef M27()
        {
            var g = Box(66, 12);
            g.Rect(0, 7, 0, 10, '.');
            var r = R("M27", "M27_HoldingBlock", "임시 수용소", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark";
            r.layers = c => UnderLayers(c, 1, 0.24f);
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(2, 10, "start", 1);
                LExit(c, "M27.west", 0, 7, 0, 10);
                c.Checkpoint(1, 7, 2, 10);
                // 2026-11-26 플레이 메모 B11: 감시는 땅 위 경비(부채꼴 시야)와 막대 레이저가 아니라, 위에서 날아다니며 빨간 레이저를 쏘는 감시봇 (LaserDrone, 들어올 때 배치)
                // 철창 안에 사람을 제대로 가둔다: 사람을 철창 한가운데에, 철창을 사람 앞(위 순서)에
                int k = 1;
                foreach (var x in new[] { 22f, 28f, 34f })
                {
                    var bars = c.Frames(new Vector2(x, f), Ctx.SF("U_CellBars"), 15, "CellBars");
                    bars.transform.localScale = new Vector3(1.5f, 1.5f, 1);
                    c.Decor(new Vector2(x, f), Ctx.S("U_CrateBed"), -4, 1, "CellBed");
                }
                foreach (var (col, art, dx) in new[] { (21, "survivorA", 0.5f), (27, "survivorB", 0.1f), (33, "survivorA", 0.5f) })
                { Who(c, col, 10, "held" + k, art, 1, false, "Sit", null, dx); k++; }
                Who(c, 28, 10, "caged_voice", "survivorB", -1, false, "Idle", null, -0.1f);   // 가운데 철창 안에서 루를 부른다
                c.EventZone(30, 7, 31, 10, "n_caged", null, "n_choice_done");
                c.HideCover(13.2f, f, "S_HideRack"); c.HideCover(40.4f, f, "S_HideSacks");
                c.HideCover(53.5f, f, "S_HideRack");   // 2026-11-27 플레이 메모 3차 10: 가장 오른쪽 감시봇 (48~59) 구간에도 숨을 곳
                // 2026-11-30 R 키 기믹 3 (전투 결합, 선택): 60초 버티기 구역(38~43) 양옆의 파손된 배전함. 몰려오는 경비를 전력으로 쓰러뜨린다.
                c.PowerSrc(new Vector2(36.2f, f), "M27_power_w", 3, "파손된 배전함");
                c.PowerSrc(new Vector2(46.4f, f), "M27_power_e", 3, "파손된 배전함");
                c.Tip(36.2f, f, "tut_pull", "R   외부 전력 (전원의 전력으로 기계를 크게 부순다)", 1.4f);
                c.Decor(new Vector2(64f, f), Ctx.SF("L_Door").FirstOrDefault(), -3, 1, "HoldingExit");
                c.EventZone(62, 7, 64, 10, "n_holding_exit");
                Lamps(c, f + 4.6f, 9f, 26f, 50f);
            };
            r.useAlarmAmbience = false;
            return r;
        }

        // ================================================================ 28 2F-C03 인체 개조실 (Notes O2): 메이린. 기존 보스 경기장을 그대로 쓴다 (세로로 긴 방 sk_65 는 단계 3~4)
        // 2026-11-26 플레이 메모: 가로 46 -> 18 (2/5), 세로 (안쪽 12 -> 24) 2배. 세로 절반 위쪽은 유리, 그 너머로 관찰실이 보인다.
        static RoomDef M28()
        {
            var g = Box(18, 26);
                        var r = R("M28", "M28_ReceptionHall", "2F-C03 인체 개조실", Theme.Lab, g.Rows());
            r.ambience = "amb_lab"; r.music = "bgm_battle";
            r.layers = c => { EWSceneBuilder.LabLayers(c, 0); };
            r.extra = c =>
            {
                float f = c.H - 25;
                c.Spawn(2, 24, "start", 1);
                c.Checkpoint(1, 21, 2, 24);
                c.Mark("floor", new Vector2(0, f)); c.Mark("arena0", new Vector2(2f, f)); c.Mark("arena1", new Vector2(16f, f));
                // 세로 절반 위쪽: 유리벽 (그 너머 관찰실 바닥과 모니터가 보인다). 그림 자리: 반투명 색 사각형
                Block(c, new Vector2(9f, f + 12f), 16f, 12f, new Color(0.45f, 0.65f, 0.75f, 0.18f), -6, "GlassWall");
                Block(c, new Vector2(9f, f + 15.5f), 16f, 0.5f, new Color(0.25f, 0.27f, 0.3f, 0.9f), -7, "ObservationFloor");
                foreach (var x in new[] { 5f, 9f, 13f }) c.Frames(new Vector2(x, f + 16f), Ctx.SF("U_Monitor"), -8, "ObservationMon");
                c.Mark("glass_top", new Vector2(9f, f + 12f));
                // 총이 내려오는 자리 (천장)
                foreach (var x in new[] { 5f, 13f }) { Block(c, new Vector2(x, f + 11f), 0.5f, 0.8f, new Color(0.2f, 0.2f, 0.22f), -5, "GunMount"); c.Mark(x < 9 ? "gun0" : "gun1", new Vector2(x, f + 11f)); }
                // 실리콘 스프레이: 008 에게 받았으면 가운데 바닥에 뿌릴 수 있다 (롤러가 미끄러진다)
                var sp = c.Inspect(c.Cell(9, 24), null, "m28_spray", null, ev: "o2_spray", prompt: "실리콘 스프레이 뿌리기", range: 1.2f);
                sp.requireFlag = "has_spray"; sp.promptOffset = new Vector2(0, 1.6f);
                Who(c, 12, 24, "meilin", "meilin", -1, true);
                Who(c, 15, 24, "venelle_m28", "venelle", -1, true);
                c.Decor(new Vector2(0.9f, f), Ctx.SF("L_Door").FirstOrDefault(), -3, 1, "SealedDoor");
                c.Mark("throw_door", new Vector2(0.9f, f));
                Lamps(c, f + 6.6f, 4f, 14f);
            };
            return r;
        }

        // ================================================================ 61 관찰실 계단 (2026-11-26 플레이 메모 M31): 개조실 문 밖 -> 계단 (사다리 아님) -> 관찰실
        // 정사각형 맵. 계단은 한 칸씩 올라가는 턱이다.
        static RoomDef M61()
        {
            var g = Box(16, 16);
            for (int i = 0; i < 9; i++) g.Rect(4 + i, 14 - i, 4 + i, 14, '%');      // 왼쪽 아래에서 오른쪽 위로 한 칸씩 (어두운 남색 계단 칸)
            g.Rect(13, 6, 14, 14, '#');                                             // 계단 끝 층계참
            g.Rect(15, 2, 15, 5, '.');
            var r = R("M61", "M61_ObservationStairs", "관찰실 계단", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_alarm";
            r.layers = c => UnderLayers(c, 0, 0.2f);
            r.extra = c =>
            {
                float f = c.H - 15;
                c.Spawn(2, 14, "outside", 1); c.Spawn(13, 5, "from_obs", -1);
                LExit(c, "M61.top", 15, 2, 15, 5);
                c.Checkpoint(1, 11, 3, 14);
                // 2F-C03 문 (베넬이 카드키 섹션을 고장내 닫았다)
                c.Decor(new Vector2(1.0f, f), Ctx.SF("L_Door").FirstOrDefault(), -2, 1, "SealedDoor");
                c.Mark("door_knock", new Vector2(1.9f, f));   // 2026-11-27 플레이 메모 3차 11: 루가 문을 두드리는 자리
                var door = c.Inspect(c.Cell(1, 14), null, "m31_door", null, ev: "p_door", prompt: "문", range: 1.2f);
                door.requireFlag = "o2_outside_done"; door.promptOffset = new Vector2(0, 2.6f);
                c.EventZone(7, 6, 8, 11, "p_climb");
            };
            return r;
        }

        // ================================================================ 31 관찰실 (2026-11-25, Notes P, sk_67): 경보와 CCTV 끄기, 모니터
        // 2026-11-26 플레이 메모: 계단(M61)과 나눴다. 가로는 인체 개조실(M28)과 같은 18, 세로는 일반 맵의 1/2 (안쪽 5).
        // 벽은 전부 유리이고 피칠갑이 되어 있다.
        static RoomDef M31()
        {
            var g = Box(18, 7);
            g.Rect(0, 2, 0, 5, '.').Rect(17, 2, 17, 5, '.');
            var r = R("M31", "M31_ControlTower", "관찰실", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_alarm";
            r.layers = c =>
            {
                UnderLayers(c, 0, 0.2f);
                float up0 = c.H - 6;
                // 유리벽 전체 + 피칠갑 (그림 자리: 반투명 사각형과 붉은 얼룩)
                Block(c, new Vector2(9f, up0), 16f, 5f, new Color(0.45f, 0.65f, 0.75f, 0.16f), -20, "GlassWall");
                foreach (var (x, w, h) in new[] { (4f, 2.6f, 2.2f), (8.5f, 3.4f, 3.2f), (12.5f, 2.2f, 1.6f), (15f, 1.6f, 2.6f) })
                    Block(c, new Vector2(x, up0 + 1.2f), w, h, new Color(0.45f, 0.04f, 0.04f, 0.75f), -19, "Blood");
            };
            r.extra = c =>
            {
                float up = c.H - 6;
                c.Spawn(2, 5, "start", 1); c.Spawn(15, 5, "from_corridor", -1);
                LExit(c, "M31.west", 0, 2, 0, 5);
                LExit(c, "M31.east", 17, 2, 17, 5);
                c.EventZone(3, 2, 4, 5, "p_enter");
                // 가운데 모니터링 장치
                c.Decor(new Vector2(8.5f, up), Ctx.SF("L_Console").FirstOrDefault(), -2, 1, "MonitorRig");
                var con = c.Inspect(new Vector2(8.5f, up), null, "m31_console", null, ev: "p_console", prompt: "경보와 CCTV", range: 1.1f);
                con.promptOffset = new Vector2(0, 2.2f);
                foreach (var x in new[] { 11f, 13f }) c.Frames(new Vector2(x, up + 1.6f), Ctx.SF("U_Monitor"), -2, "ObsMon");
                var mon = c.Inspect(new Vector2(12f, up), null, "m31_monitor", null, ev: "p_monitor", prompt: "컴퓨터", range: 1.1f);
                mon.promptOffset = new Vector2(0, 2.4f);
            };
            return r;
        }

        // ================================================================ 64 상층 회랑 입구 (2026-11-26 플레이 메모 B14): 관찰실에서 나와 라비엘을 만나기 전에 걷는 복도.
        // 베넬의 마지막을 본 뒤라 걷다가 중간중간 멈춰 구역질한다 (q_stop, q_retch_1, q_retch_2). 오른쪽 끝이 라비엘이 있는 회랑(M32).
        static RoomDef M64()
        {
            // 2026-11-27 플레이 메모 3차 13: 가로 36 -> 29 (4/5). 출구, 도착점, 구역질 자리, 등을 같은 비율로 옮겼다. 구역질은 한 번 (q_retch_2 삭제)
            var g = Box(29, 12);
            g.Rect(0, 7, 0, 10, '.').Rect(28, 7, 28, 10, '.');
            var r = R("M64", "M64_UpperCorridorEntry", "상층 회랑 입구", Theme.Lab, g.Rows());
            r.ambience = "amb_lab"; r.limp = false;
            r.layers = c => EWSceneBuilder.LabLayers(c, 1);
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(2, 10, "start", 1); c.Spawn(26, 10, "from_m32", -1);
                LExit(c, "M64.west", 0, 7, 0, 10);
                LExit(c, "M64.east", 28, 7, 28, 10);
                c.Checkpoint(1, 7, 2, 10);
                c.EventZone(4, 7, 5, 10, "q_stop", null, "q_stop_done");
                c.EventZone(15, 7, 16, 10, "q_retch_1", "q_stop_done", "q_retch_1");
                Lamps(c, f + 4.6f, 5f, 13f, 22f);
            };
            return r;
        }

        // ================================================================ 32 상층 회랑 (8장): 라비엘
        // 2026-11-26 플레이 메모: 가로 84 -> 42 (1/2). 사건 자리, 셔터, 도착점을 같은 비율로 옮겼다.
        static RoomDef M32()
        {
            var g = Box(42, 12);
            g.Rect(0, 7, 0, 10, '.').Rect(41, 7, 41, 10, '.');
            g.Set(15, 10, 'k');
            var r = R("M32", "M32_UpperCorridor", "상층 회랑", Theme.Lab, g.Rows());
            r.ambience = "amb_lab"; r.music = "bgm_tension";
            r.layers = c => EWSceneBuilder.LabLayers(c, 1);
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(2, 10, "start", 1); c.Spawn(39, 10, "from_room", -1); c.Spawn(21, 10, "from_exit", 1);
                LDoor(c, "M32.mid", 20, 10, "회랑 중간 문");
                // 2026-11-26 플레이 메모 B14: 구역질 멈춤은 앞 복도(M64)로 옮겼다
                LExit(c, "M32.west", 0, 7, 0, 10);
                LExit(c, "M32.east", 41, 7, 41, 10);
                c.Checkpoint(1, 7, 2, 10);
                c.Mark("floor", new Vector2(0, f)); c.Mark("meet", c.Cell(7, 10));
                c.Mark("arena0", new Vector2(3f, f)); c.Mark("arena1", new Vector2(20f, f));
                c.Mark("chase0", new Vector2(2f, f)); c.Mark("chase1", new Vector2(39f, f)); c.Mark("goal", new Vector2(37.5f, f));
                Who(c, 12, 10, "raviel", "raviel", -1, false, "Idle", "c8_met");
                Who(c, 12, 10, "ravielBeast", "ravielBeast", -1, true, "Idle");
                c.EventZone(6, 7, 7, 10, "c8_meet", "q_stop_done", "c8_duel_done");
                // 멈춰 세우기: 옆 문 둘 (돌진을 유도하면 부서진다)
                foreach (var (x, i) in new[] { (5.5f, 0), (17.5f, 1) })
                {
                    var d = c.Decor(new Vector2(x, f), Ctx.P("Prop_Door").ElementAtOrDefault(1), 2, 1, "SideDoor");
                    c.Mark("bdoor" + i, Vector2.zero, d);
                }
                // 도망: 셔터 셋 (패널을 누르면 4초, 라비엘만 막힌다)
                for (int i = 0; i < 3; i++)
                {
                    float sx = 24f + i * 5.5f;
                    var sh = c.Obj("ChaseShutter" + i, new Vector2(sx, f));
                    var sr = c.Sprite(sh, Ctx.SF("L_Door").ElementAtOrDefault(1) ?? Ctx.SF("L_Door").FirstOrDefault(), 5); sr.enabled = false;
                    var col = sh.AddComponent<BoxCollider2D>(); col.size = new Vector2(0.8f, 3.4f); col.offset = new Vector2(0, 1.7f); col.enabled = false;
                    c.Mark("cshutter" + i, Vector2.zero, sh);
                    var pn = c.Obj("ChasePanel" + i, new Vector2(sx - 2.2f, f));
                    c.Sprite(pn, Ctx.S("S_ShutterPanel"), 1);
                    var sw = pn.AddComponent<EW.ArenaSwitch>(); sw.kind = "cshutter" + i; sw.id = "m32_cshutter" + i; sw.promptText = "셔터"; sw.promptOffset = new Vector2(0, 1.4f); sw.range = 1.2f;
                }
                c.Decor(new Vector2(38.5f, f), Ctx.P("Prop_Door").ElementAtOrDefault(0), -2, 1, "GoalDoor");
                Lamps(c, f + 4.6f, 4f, 12f, 20f, 28f, 36f);
            };
            return r;
        }

        // ================================================================ 33 라비엘 연구실 (Notes R): 모니터, 서류철, 책상 초코바
        // 2026-11-26 플레이 메모: 가로 28 -> 14 (1/2). 나무 벽 대신 연구소 복도 같은 회색 벽, 벽 전체를 덮는 큰 모니터 (이전의 3배 이상 수, 크기 3배),
        // 모니터 빛 때문에 방 전체가 살짝 푸르다.
        static RoomDef M33()
        {
            var g = Box(14, 12);
            g.Rect(0, 7, 0, 10, '.');
            var r = R("M33", "M33_RavielRoom", "라비엘 연구실", Theme.Lab, g.Rows());
            r.ambience = "amb_lab"; r.bg = new Color(0.05f, 0.07f, 0.1f);
            r.layers = c =>
            {
                EWSceneBuilder.LabLayers(c, 0);
                float f0 = c.H - 11;
                // 벽을 덮는 모니터 (4열 x 3행, 한 대가 예전의 3배 크기)
                for (int row = 0; row < 3; row++)
                    for (int col = 0; col < 4; col++)
                    {
                        var m = c.Frames(new Vector2(2.8f + col * 2.9f, f0 + 3.0f + row * 2.3f), Ctx.SF("U_Monitor"), -12, "WallMon");
                        m.transform.localScale = new Vector3(3f, 3f, 1);
                    }
                // 모니터 빛의 푸른 기 (방 전체)
                var px = Ctx.P0("Tile_Pixel"); float ps = px != null ? px.bounds.size.x : 0.125f;
                var tint = c.Layer(px, new Vector2(c.room.W / 2f, c.room.H / 2f), 40, 0, new Color(0.25f, 0.5f, 1f, 0.12f), 1, "MonitorBlue");
                tint.transform.localScale = new Vector3((c.room.W + 4) / ps, (c.room.H + 4) / ps, 1);
            };
            r.extra = c =>
            {
                float f = c.H - 11;
                c.Spawn(2, 10, "start", 1); c.Spawn(4, 10, "table", 1);
                LExit(c, "M33.west", 0, 7, 0, 10);
                // 실험용 테이블, 서류철, 책상, 모니터링 장비 (벽의 모니터는 r.layers)
                c.Decor(new Vector2(9.5f, f), Ctx.SF("L_Console").FirstOrDefault(), -2, 1, "MonitorRig");
                c.Mark("monitor_rig", new Vector2(9.5f, f));
                c.Inspect(new Vector2(9.5f, f), null, "m33_monitor", null, ev: "r_monitor", prompt: "모니터링 장비", range: 1.0f).promptOffset = new Vector2(0, 2.4f);
                c.Decor(new Vector2(4.2f, f), Ctx.P0("Prop_Desk"), -2, 1, "ExamTable");
                c.Decor(new Vector2(6.6f, f), Ctx.P0("Prop_Cupboard"), -3, 1, "FileShelf");
                var files = c.Inspect(new Vector2(6.6f, f), null, "m33_files", null, ev: "r_files", prompt: "서류철", range: 0.9f);
                files.requireFlag = "r_truth_done"; files.promptOffset = new Vector2(0, 2.2f);
                c.Decor(new Vector2(12f, f), Ctx.P0("Prop_Desk"), -2, 1, "Desk");
                var desk = c.Inspect(new Vector2(12f, f), null, "m33_desk", null, ev: "r_desk", prompt: "책상", range: 0.9f);
                desk.requireFlag = "r_truth_done"; desk.hideFlag = "got_chocobar"; desk.promptOffset = new Vector2(0, 2.0f);
                Who(c, 6, 10, "raviel_lab", "raviel", -1, false, "Idle", "r_truth_done");
                c.Glow(new Vector2(7f, f + 3.4f), 5f, new Color(0.6f, 0.8f, 1f, 0.16f), 41, null, true);
            };
            return r;
        }

        // ================================================================ 37 5층 복도 (Notes T, U): 라크리모사. 기존 보스 경기장 (스피커 파괴 패턴은 단계 3)
        static RoomDef M37()
        {
            // 2026-11-27 플레이 메모 3차 15: 가로 50 -> 25 (1/2). 라크리모사가 맵 끝에서 나와 화면에 안 보였다. 무대 장치와 인물 자리를 같은 비율로 옮겼다
            var g = Box(25, 16);
            var r = R("M37", "M37_ResonanceHall", "5층 복도", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark"; r.music = "bgm_battle";
            r.layers = c => UnderLayers(c, 1, 0.3f);
            r.extra = c =>
            {
                float f = c.H - 15;
                c.Spawn(2, 14, "start", 1);
                c.Checkpoint(1, 11, 2, 14);
                c.Mark("floor", new Vector2(0, f)); c.Mark("arena0", new Vector2(3f, f)); c.Mark("arena1", new Vector2(22f, f));
                c.Mark("stage_stop", c.Cell(8, 14));
                // 무대 장치
                var mic = c.Decor(new Vector2(14.5f, f), Ctx.SF("U_Mic").FirstOrDefault(), 3, 1, "Mic"); c.Mark("mic", Vector2.zero, mic);
                var sl = c.Decor(new Vector2(9f, f), Ctx.SF("U_Speaker").ElementAtOrDefault(1), 2, 1, "SpeakerL"); c.Mark("spkL", Vector2.zero, sl);
                var srr = c.Decor(new Vector2(20.5f, f), Ctx.SF("U_Speaker").ElementAtOrDefault(1), 2, 1, "SpeakerR"); c.Mark("spkR", Vector2.zero, srr);
                var mxo = c.Obj("Mixer", c.Cell(6, 14));
                var mxs = c.Sprite(mxo, Ctx.SF("U_Mixer").FirstOrDefault(), 2);
                var msw = mxo.AddComponent<EW.ArenaSwitch>(); msw.kind = "mixer"; msw.id = "m37_mixer"; msw.art = mxs; msw.frames = Ctx.SF("U_Mixer"); msw.promptText = "믹서"; msw.promptOffset = new Vector2(0, 1.3f);
                c.Mark("mixer_art", Vector2.zero, mxo);
                c.Mark("gauge", c.Cell(6, 14) + new Vector2(0, 2.0f));
                for (int i = 0; i < 3; i++) c.Decor(new Vector2(6f + i * 6.5f, f + 12.2f), Ctx.S("U_Truss"), -2, 1, "Truss");
                Who(c, 15, 14, "lacrimosa", "lacrimosa", -1, false, "Idle", "t_lac_done");
                // 2026-11-28 6차 4번: 라크리모사는 만남 연출에서 오른쪽에서 걸어 들어올 때 처음 보인다 (맵을 불러온 첫 프레임부터 그림을 끈다)
                foreach (var asp in c.root.GetComponentsInChildren<EW.ActorSpawn>(true)) if (asp.actorId == "lacrimosa") asp.hiddenUntilFlag = "t_lac_met";
                Who(c, 5, 14, "raviel_t", "raviel", 1, true);
                // 회상 무대 (화면 밖): 어린 에드워드와 TV / 음향실의 에드워드
                float y = -24f;
                FeedSet(c, "mem_edward", new Vector2(14f, y), 16f, new Color(0.16f, 0.13f, 0.12f));
                Who(c, 13, FeedRow(c, y), "edwardKid", "edwardKid", 1, true, "Listen");
                Who(c, 15, FeedRow(c, y), "edward", "edward", 1, true, "Write");
                c.Decor(new Vector2(18f, y), Ctx.P0("Prop_Desk"), -30, 1, "MemDesk");
            };
            return r;
        }

        // ================================================================ 40 바이너리 분석기 (Notes V)
        static RoomDef M40()
        {
            var g = new Grid(20, 12);
            g.Rect(0, 0, 0, 10, '|').Rect(19, 0, 19, 10, '|').Rect(0, 0, 19, 0, '|').Rect(0, 11, 19, 11, '|');
            var r = RNoPad("M40", "M40_CaptureTerminal", "바이너리 분석기", Theme.Desktop, g.Rows());
            r.hidePlatforms = true; r.zeroG = true; r.noCompanion = true;
            r.bg = new Color(0.12f, 0.06f, 0.08f);
            r.layers = c =>
            {
                var px = Ctx.P0("Tile_Pixel"); float s = px != null ? px.bounds.size.x : 0.125f;
                var bg = c.Layer(px, new Vector2(10f, 6f), -60, 1, new Color(0.18f, 0.08f, 0.1f), 1, "CaptureBg"); bg.transform.localScale = new Vector3(22 / s, 14 / s, 1);
                c.Particles("Dots", Ctx.P0("FX_LightDot"), 10, new Vector2(0f, -0.3f), new Vector2(0.15f, 0.1f), new Color(1f, 0.6f, 0.5f, 0.45f), new Color(1f, 0.4f, 0.4f, 0.15f), 6f, 30, true);
                // 2026-11-26 플레이 메모 M40: 바닥에 쌓인 폴더 더미와 그 사이로 흐르는 전기 신호
                for (int i = 0; i < 14; i++)
                {
                    var fo = c.Decor(new Vector2(1.5f + i * 1.25f + (i % 3) * 0.2f, 1.2f + (i % 2) * 0.35f), Ctx.S("U_IconFolder"), -20 + (i % 3), 0.7f + (i % 3) * 0.15f, "FolderPile");
                    var fsr = fo.GetComponent<SpriteRenderer>(); if (fsr != null) fsr.color = new Color(0.75f, 0.6f, 0.6f, 0.8f);
                }
                c.Particles("Signal", Ctx.P0("FX_LightDot"), 16, new Vector2(1.2f, 0f), new Vector2(0.2f, 0.02f), new Color(0.6f, 0.9f, 1f, 0.8f), new Color(0.4f, 0.7f, 1f, 0.3f), 3f, 31, true);
            };
            r.extra = c =>
            {
                c.Spawn(5, 8, "start", 1);
                // 2026-11-27 5차 4번: 예전의 출구 네모칸 (m40_exit 조사, NetworkGate) 은 지웠다. 보안 프로그램 뒤 회로 탈출은 런타임에 만든다 (CircuitEscape).
            };
            return r;
        }

        // ================================================================ 44 최종 홀 (Notes W): 아우렐리우스. 기존 보스 경기장 (1단계 검은 손, UI 간섭 단계는 단계 3)
        static RoomDef M44()
        {
            var g = Box(48, 16);
            var r = R("M44", "M44_TransferChamber", "최종 홀", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_alarm"; r.music = "bgm_battle"; r.noCompanion = true;
            r.layers = c => UnderLayers(c, 1, 0.28f);
            r.extra = c =>
            {
                float f = c.H - 15;
                c.Spawn(3, 14, "start", 1);
                c.Mark("floor", new Vector2(0, f)); c.Mark("arena0", new Vector2(3f, f)); c.Mark("arena1", new Vector2(45f, f));
                c.Mark("confront", c.Cell(12, 14));
                Who(c, 32, 14, "aurelius", "aurelius", -1, false, "Idle", "w_end_done");
                Who(c, 30, 14, "raviel_inj", "raviel", 1, true, "Injured");
                Who(c, 40, 14, "lacrimosa_down", "lacrimosa", -1, false, "Down");
                // 2026-11-27 5차 5번: 벽면 서버 컴퓨터 (루가 여기서 스파크와 함께 튕겨져 나온다). 색 블록 임시 그림 (그림 목록: 서버 랙)
                Block(c, new Vector2(1.9f, f), 1.6f, 4.4f, new Color(0.13f, 0.14f, 0.16f), -4, "ServerRack");
                for (int i = 0; i < 6; i++) Block(c, new Vector2(1.9f, f + 0.5f + i * 0.65f), 1.3f, 0.08f, new Color(0.25f, 0.6f, 0.45f, 0.8f), -3, "ServerLed");
                c.Mark("server", new Vector2(2.2f, f + 2.4f));
                c.Sparks(new Vector2(2.4f, f + 2.6f), null, 0.5f);
                // 튀어나와 불타는 컴퓨터 (그림 자리)
                Block(c, new Vector2(6f, f), 2f, 1.6f, new Color(0.3f, 0.2f, 0.15f), -3, "BurningComputer");
                c.Sparks(new Vector2(6f, f + 1.6f), null, 0.5f);
                c.Alarm(new Vector2(24f, f + 10f));
            };
            return r;
        }

        // ================================================================ 46 콘크리트 아래 (Notes X): 루와 라비엘, 마지막 방전
        // 2026-11-26 플레이 메모: 괴물 토끼가 가로로 누워 있고 루가 그 사이에 누워 있는 크기만 남긴 아주 어두운 콘크리트 속.
        // 2026-11-27 5차 6번: 라비엘(거대 토끼)은 바닥에 가로로 눕혀 루를 감싸듯 루 바로 옆(뒤)에 둔다 (원본 그림은 그대로, ActorSpawn.lying 으로 회전).
        // 걸을 수 있는 높이 = 누운 라비엘의 두께 + RavielHeadroom (천장 판 CeilingSlab 으로 맞춘다). 그 위와 양옆은 가로 파이프(어두운 색),
        // 위에서 늘어진 전선과 파이프 조각, 위쪽 여러 곳에서 불규칙하게 튀는 스파크로 채운다. 바닥에는 어두운 붉은 핏자국을 아주 많이.
        // 루의 발광은 흐릿하게 깜빡인다 (dimGlow, LuGlowSettings).
        public const float RavielHeadroom = 0.5f;

        /// <summary>눕힌 라비엘 그림(RavielBeast_Down)의 보이는 영역 (피벗 기준 유닛: xMin, yMin, xMax, yMax). 원본 PNG 의 알파에서 잰다.</summary>
        public static Vector4 OpaqueRectOf(string placeholderName)
        {
            var sp = Ctx.P0(placeholderName);
            string file = EWArtSpecs.Placeholder + placeholderName + ".png";
            if (sp == null || !System.IO.File.Exists(file)) return new Vector4(-0.8f, 0, 0.8f, 2.4f);
            var tex = new Texture2D(2, 2);
            tex.LoadImage(System.IO.File.ReadAllBytes(file));
            var r = sp.rect; float ppu = sp.pixelsPerUnit;
            int x0 = (int)r.x, y0 = (int)r.y, w = (int)r.width, h = (int)r.height;
            int minX = w, maxX = -1, minY = h, maxY = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (tex.GetPixel(x0 + x, y0 + y).a > 0.1f) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
            Object.DestroyImmediate(tex);
            if (maxX < 0) return new Vector4(-0.8f, 0, 0.8f, 2.4f);
            float px = sp.pivot.x, py = sp.pivot.y;   // 픽셀 (스프라이트 왼쪽 아래 기준)
            return new Vector4((minX - px) / ppu, (minY - py) / ppu, (maxX + 1 - px) / ppu, (maxY + 1 - py) / ppu);
        }

        static RoomDef M46()
        {
            var op = OpaqueRectOf("RavielBeast_Down");
            var beastArt = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterArt>(EWAssetSetup.ArtDir + "/Art_ravielBeast.asset");
            float beastScale = beastArt != null ? beastArt.visualScale : 1.6f;
            float thick = (op.z - op.x) * beastScale;        // 누우면 보이는 가로 폭이 두께가 된다
            float walk = thick + RavielHeadroom;            // 걸을 수 있는 높이
            int inner = Mathf.CeilToInt(walk);              // 격자 안쪽 칸 수 (나머지는 천장 판으로 낮춘다)
            const int top = 4;                              // 천장 위 파이프, 전선 공간 (콘크리트 칸)
            int rows = top + inner + 1;
            var g = new Grid(18, rows);
            g.Rect(0, 0, 17, top - 1, '#');
            g.Rect(0, 0, 0, rows - 1, '#').Rect(17, 0, 17, rows - 1, '#').Rect(0, rows - 1, 17, rows - 1, '#');
            var r = R("M46", "M46_CollapsedCourt", "콘크리트 아래", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark"; r.noCompanion = true; r.dimGlow = true;
            r.bg = new Color(0.04f, 0.04f, 0.06f);
            r.layers = c =>
            {
                UnderLayers(c, 0, 0.45f);
                c.Particles("Ash", Ctx.S("FX_Dust"), 18, new Vector2(0.05f, -0.25f), new Vector2(0.1f, 0.05f), new Color(0.8f, 0.8f, 0.85f, 0.25f), new Color(0.6f, 0.6f, 0.7f, 0.1f), 8f, 30, false);
            };
            r.extra = c =>
            {
                float f = c.Cell(1, rows - 2).y;           // 바닥 윗면
                float ceil = f + walk;                     // 천장 판 아랫면
                float concreteTop = c.Cell(1, 0).y + 1f;   // 격자 맨 위
                c.Spawn(9, rows - 2, "start", 1);
                c.Mark("floor", new Vector2(0, f)); c.Mark("ceiling", new Vector2(0, ceil));
                // 천장 판: 걸을 수 있는 높이를 라비엘 두께 + 0.5 로 맞춘다 (충돌체 + 어두운 콘크리트)
                float slabH = c.Cell(1, top).y + 1f - ceil;
                if (slabH > 0.01f)
                {
                    var slab = Block(c, new Vector2(c.room.W / 2f, ceil), c.room.W - 2f, slabH, new Color(0.07f, 0.07f, 0.08f), -6, "CeilingSlab");
                    var col = slab.AddComponent<BoxCollider2D>();
                    var sr0 = slab.GetComponent<SpriteRenderer>();
                    col.size = sr0 != null && sr0.sprite != null ? (Vector2)sr0.sprite.bounds.size : Vector2.one;
                    col.offset = sr0 != null && sr0.sprite != null ? (Vector2)sr0.sprite.bounds.center : Vector2.zero;
                }
                // 위쪽 (천장과 그 위 콘크리트) 가로 파이프 가득
                Pipes(c, "M46", ceil + 0.35f, concreteTop - 0.4f, 3, 3, false);
                var rng = new System.Random(4646);
                float Rf(float a, float b) => a + (float)rng.NextDouble() * (b - a);
                // 천장에서 늘어진 전선 (가는 세로 줄, 파이프가 아니다) 과 매달린 짧은 가로 파이프 조각
                for (int i = 0; i < 26; i++)
                {
                    float x = Rf(1.3f, c.room.W - 1.3f), len = Rf(0.25f, Mathf.Min(1.0f, walk - thick - 0.05f + 0.6f));
                    Block(c, new Vector2(x, ceil - len), Rf(0.04f, 0.07f), len, i % 3 == 0 ? new Color(0.22f, 0.1f, 0.06f) : new Color(0.06f, 0.06f, 0.07f), -2, "HangWire");
                    if (i % 4 == 0) Block(c, new Vector2(x, ceil - len - 0.04f), 0.1f, 0.08f, new Color(0.55f, 0.45f, 0.25f), -2, "HangWireTip");
                }
                for (int i = 0; i < 7; i++)
                    HangingHPipe(c, "HangPipe", new Vector2(Rf(2f, c.room.W - 2f), ceil - Rf(0.15f, 0.35f)), Rf(0.7f, 1.6f), Rf(0.18f, 0.28f), PipePalette.Bodies[i % PipePalette.Bodies.Length], -3);
                // 양옆 벽에도 가로 파이프 토막
                for (int i = 0; i < 4; i++)
                {
                    PipeMouth(c, "SidePipeL", new Vector2(1.2f + Rf(0.2f, 1.2f), f + 0.4f + i * (walk / 4f)), 1, Rf(1f, 2f), Rf(0.2f, 0.32f), PipePalette.Bodies[(i + 1) % PipePalette.Bodies.Length], -4);
                    PipeMouth(c, "SidePipeR", new Vector2(c.room.W - 1.2f - Rf(0.2f, 1.2f), f + 0.3f + i * (walk / 4f)), -1, Rf(1f, 2f), Rf(0.2f, 0.32f), PipePalette.Bodies[(i + 2) % PipePalette.Bodies.Length], -4);
                }
                // 스파크: 위쪽 여러 곳에서 불규칙하게 (간격 무작위)
                for (int i = 0; i < 9; i++)
                {
                    var se = c.Sparks(new Vector2(Rf(1.6f, c.room.W - 1.6f), ceil - Rf(0.05f, 0.4f)), null, Rf(0.15f, 0.4f));
                    se.interval = new Vector2(Rf(0.3f, 0.8f), Rf(1.6f, 3.2f));
                    se.name = "SparksTop";
                }
                c.Mark("wire", new Vector2(9.2f, ceil - 0.3f));
                // 라비엘: 바닥에 가로로 눕혀 루 바로 뒤에서 감싸듯 (루 그림이 앞)
                // 눕히면 몸이 발(피벗)에서 머리 쪽(왼쪽)으로 뻗으므로 피벗을 루 오른쪽에 두어 루가 몸 가운데에 오게 한다
                float centerShift = (op.y + op.w) * 0.5f * (beastScale - 1f);
                Who(c, 10, rows - 2, "raviel_end", "ravielBeast", 1, false, "Down", null, 0.25f + centerShift);
                var rs = c.root.GetComponentsInChildren<ActorSpawn>(true).First(a => a.actorId == "raviel_end");
                rs.lying = false; rs.opaqueRect = op;
                // 핏자국: 라비엘 주변에 많이, 바닥 전반에도
                for (int i = 0; i < 46; i++)
                {
                    bool near = i < 28;
                    float x = near ? 9.5f + Rf(-3.4f, 3.4f) : Rf(1.4f, c.room.W - 1.4f);
                    float w = near ? Rf(0.25f, 1.7f) : Rf(0.15f, 1.1f);
                    var col = Color.Lerp(new Color(0.24f, 0.02f, 0.03f, 0.95f), new Color(0.42f, 0.05f, 0.06f, 0.8f), Rf(0f, 1f));
                    Block(c, new Vector2(x, f), w, Rf(0.04f, 0.13f), col, -1, "BloodStain");
                    if (i % 5 == 0) Block(c, new Vector2(x + Rf(-0.4f, 0.4f), f + Rf(0.15f, 0.9f)), Rf(0.06f, 0.16f), Rf(0.06f, 0.2f), col, 12, "BloodDrop");
                }
                // 벽 아래쪽 튄 자국
                foreach (var x in new[] { 1.1f, 1.3f, c.room.W - 1.2f })
                    Block(c, new Vector2(x, f + Rf(0.2f, 0.8f)), Rf(0.12f, 0.3f), Rf(0.3f, 0.8f), new Color(0.3f, 0.03f, 0.04f, 0.85f), -3, "BloodWall");
                foreach (var x in new[] { 1.5f, c.room.W - 1.5f }) c.Decor(new Vector2(x, f), Ctx.S("U_Rubble"), -2, 0.7f, "Rubble");
                // 화면을 거의 검게 덮는다. 빛은 루의 흐릿하게 깜빡이는 발광뿐 (예전의 가운데 밝은 빛은 지웠다)
                c.Darkness(0.84f, 40);
            };
            return r;
        }
    }
}
