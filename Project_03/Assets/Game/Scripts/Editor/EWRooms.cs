using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EW.EditorTools
{
    /// <summary>
    /// 시연판 맵 정의 (사이드뷰). 오프닝 4장면 + 첫 탈출 구역부터 베넬 동행까지.
    /// 범례: '#' 벽/바닥, '|' 보이지 않는 벽, '=' 위에서만 밟히는 발판, 'H' 사다리, '^' 사다리 꼭대기(덮개), 'k' 과자, 'b' 회복 붕대, '1'~'9' 연구동 장식.
    /// 모든 방은 맨 아래에 바닥 4줄을 덧대어(R) 바닥이 화면 아래 약 40% 높이에 오게 한다 — 화면 아래 대화창이 발을 가리지 않도록.
    /// 맵 통합 기록 (옛 ID → 새 ID): M00~M03 → P01~P03 (새 오프닝), M04 → C01, M05+M06 → C02, M07+M08 → C03, M10 → C04, M12 → C05.
    /// 저장 호환은 SaveSystem.Migrate (v1 → v2).
    /// </summary>
    public static partial class EWRooms
    {
        public const int FloorPad = 4;

        static RoomDef R(string id, string scene, string title, Theme th, params string[] rows)
        {
            int w = rows[0].Length;
            for (int i = 0; i < rows.Length; i++)
                if (rows[i].Length != w) throw new Exception(id + " 행 " + i + " 길이 " + rows[i].Length + " ≠ " + w);
            var all = rows.ToList();
            for (int i = 0; i < FloorPad; i++) all.Add(new string('#', w));
            var r = new RoomDef { id = id, scene = scene, title = title, theme = th, rows = all.ToArray() };
            r.legend['k'] = (c, x, y) => c.Pickup(x, y, "snack", id + "_snack_" + x + "_" + y);
            r.legend['b'] = (c, x, y) => c.Pickup(x, y, "bandage", id + "_bandage_" + x + "_" + y);
            for (int i = 1; i <= 9; i++)
            {
                int k = i - 1;
                r.legend[(char)('0' + i)] = (c, x, y) => c.Decor(c.Cell(x, y), Ctx.Named("Foozle_SciFiLab_Tileset/full_decor_tiles.png", "decor_" + k), -4, 1, "Decor_" + k);
            }
            switch (th)
            {
                case Theme.Lab: r.bg = new Color(0.05f, 0.06f, 0.09f); r.ambience = "amb_lab"; break;
                case Theme.Village: r.bg = new Color(0.06f, 0.03f, 0.05f); r.ambience = "amb_fire"; break;
                case Theme.House: r.bg = new Color(0.08f, 0.05f, 0.05f); r.ambience = "amb_house"; break;
                case Theme.Desktop: r.bg = new Color(0.1f, 0.18f, 0.28f); r.ambience = "amb_digital"; break;
            }
            return r;
        }

        /// <summary>바닥 덧대기 없는 방 (컴퓨터 안: 화면 한 장, 맨 아래 줄이 작업표시줄).</summary>
        static RoomDef RNoPad(string id, string scene, string title, Theme th, params string[] rows)
        {
            var r = new RoomDef { id = id, scene = scene, title = title, theme = th, rows = rows };
            r.ambience = "amb_digital";
            return r;
        }

        /// <summary>격자 그리기 도우미. (열, 행) 행은 위에서부터.</summary>
        class Grid
        {
            public readonly char[,] c; public readonly int W, H;
            public Grid(int w, int h, char fill = '.') { W = w; H = h; c = new char[h, w]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) c[y, x] = fill; }
            public Grid Rect(int x0, int y0, int x1, int y1, char ch) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) c[y, x] = ch; return this; }
            public Grid Set(int x, int y, char ch) { c[y, x] = ch; return this; }
            public string[] Rows() { var l = new string[H]; for (int y = 0; y < H; y++) { var a = new char[W]; for (int x = 0; x < W; x++) a[x] = c[y, x]; l[y] = new string(a); } return l; }
        }

        static string Fill(char wall, int w, char inner = '.') => wall + new string(inner, w - 2) + wall;

        /// <summary>맵 이동 출구: 해당 열의 벽을 행 범위만큼 연다.</summary>
        static void Open(RoomDef r, int col, int r0, int r1)
        {
            for (int i = r0; i <= r1; i++)
            {
                var a = r.rows[i].ToCharArray();
                if (a[col] == '#' || a[col] == '|') a[col] = '.';
                r.rows[i] = new string(a);
            }
        }

        static List<RoomDef> cache;
        public static List<RoomDef> All()
        {
            if (cache != null) return cache;
            cache = new List<RoomDef> { P01(), P02(), P03(), C01(), M58(), M63(), C02(), M15() };
            cache.AddRange(UndergroundRooms().Concat(LateRooms()).Concat(RebuildRooms()));   // EWRoomsUnderground.cs, EWRoomsLate.cs, EWRoomsRebuild.cs
            return cache;
        }

        public static void ClearCache() { cache = null; }

        static readonly Color Ink = new Color(0.07f, 0.04f, 0.06f);

        // ================================================================ 오프닝 A: 불타는 마을 (연출 전용)
        static RoomDef P01()
        {
            var g = new Grid(72, 14);
            g.Rect(0, 0, 0, 12, '|').Rect(71, 0, 71, 12, '|').Rect(0, 13, 71, 13, '#');
            var r = R("P01", "P01_BurningVillage", "불타는 마을", Theme.Village, g.Rows());
            r.hideHud = true;
            r.layers = c =>
            {
                float floor = c.H - 13;                 // 바닥 윗면 y
                var sky = c.Layer(Ctx.S("V_Sky"), new Vector2(c.Ref.x, c.Ref.y - 5.625f), -70, 1f, null, 1f, "Sky");
                sky.transform.localScale = new Vector3(220, 1, 1); sky.GetComponent<Parallax>().vertical = 1f;
                // 원경: 멀리 불타는 성벽·지붕·연기 기둥
                c.Band(Ctx.S("V_Far"), new Vector2(c.Ref.x, floor - 0.6f), r.W + 50, -60, 0.75f, new Color(0.85f, 0.7f, 0.72f), "FarTown");
                var smokeFr = Ctx.SF("FX_Smoke");
                foreach (var x in new[] { 8f, 24f, 41f, 58f, 70f })
                {
                    var sm = c.Anim(new Vector2(x, floor + 5.5f), smokeFr, 3, -58, "SmokeColumn");
                    sm.transform.localScale = new Vector3(4f, 6f, 1f); sm.GetComponent<SpriteRenderer>().color = new Color(0.4f, 0.3f, 0.32f, 0.28f);
                    var px = sm.AddComponent<EW.Parallax>(); px.follow = 0.6f; px.reference = c.Ref;
                }
                // 연기 낀 하늘과 지평선의 뜨거운 아지랑이 (참고 이미지의 연무)
                var fade = Ctx.S("FX_FadeDown"); var band = Ctx.S("FX_HazeBand");
                var smokeTop = c.Layer(fade, new Vector2(c.Ref.x, floor + 9.0f), -59, 0.9f, new Color(0.06f, 0.04f, 0.06f, 0.7f), 1f, "SmokeCeiling");
                smokeTop.transform.localScale = new Vector3((r.W + 60) / 0.125f, 3.2f, 1);
                var haze = c.Layer(band, new Vector2(c.Ref.x, floor + 1.4f), -55, 0.6f, new Color(1f, 0.55f, 0.28f, 0.35f), 1f, "HorizonHaze");
                haze.transform.localScale = new Vector3((r.W + 60) / 0.125f, 1.6f, 1);
                // 중경: 불타는 집들 (어둡게, 지붕 불)
                string[] houses = { "V_HouseA", "V_HouseB", "V_HouseC", "V_HouseA", "V_HouseC", "V_HouseB", "V_HouseA", "V_HouseC" };
                for (int i = 0; i < houses.Length; i++)
                {
                    float x = 4 + i * 9.5f;
                    var h = c.Layer(Ctx.S(houses[i]), new Vector2(x, floor - 0.1f), -40, 0.35f, new Color(0.62f, 0.44f, 0.42f), 1f, "MidHouse");
                    if (houses[i] != "V_HouseB")
                    {
                        var f = c.Anim(new Vector2(x + 0.4f, floor + 2.6f), Ctx.SF("FX_FireBig"), 10, -39, "RoofFire");
                        f.transform.SetParent(h.transform, true);
                        c.Glow(new Vector2(x + 0.4f, floor + 3.0f), 2.2f, new Color(1f, 0.45f, 0.15f, 0.16f), -38, h.transform);
                    }
                }
                // 가까운 중경: 크게 무너진 집 실루엣 (가까울수록 어둡게, 불빛 테두리)
                foreach (var (x, n) in new[] { (12f, "V_HouseC"), (31f, "V_HouseA"), (50f, "V_HouseC"), (69f, "V_HouseA") })
                {
                    var nh = c.Layer(Ctx.S(n), new Vector2(x, floor - 0.2f), -20, 0.12f, new Color(0.3f, 0.2f, 0.2f), 1.6f, "NearHouse");
                    var nf = c.Anim(new Vector2(x - 0.8f, floor + 3.6f), Ctx.SF("FX_FireBig"), 9, -19, "NearFire");
                    nf.transform.SetParent(nh.transform, true); nf.transform.localScale = Vector3.one * 0.9f;
                }
                var groundHaze = c.Layer(Ctx.S("FX_HazeBand"), new Vector2(c.Ref.x, floor + 0.5f), -18, 0.1f, new Color(0.95f, 0.45f, 0.22f, 0.22f), 1f, "GroundHaze");
                groundHaze.transform.localScale = new Vector3((r.W + 30) / 0.125f, 0.8f, 1);
                // 근경(플레이 영역): 잔해·수레·울타리·무너진 벽·작은 불
                c.Decor(new Vector2(5f, floor), Ctx.S("V_RuinWall"), -8, 1, "RuinWall");
                c.Decor(new Vector2(9f, floor), Ctx.S("V_RubbleM"), -6, 1, "Rubble");
                c.Decor(new Vector2(21f, floor), Ctx.S("V_Cart"), -6, 1, "Cart");
                c.Decor(new Vector2(27f, floor), Ctx.S("V_Fence"), -6, 1, "Fence");
                c.Decor(new Vector2(33f, floor), Ctx.S("V_RubbleL"), -6, 1, "Rubble");
                c.Decor(new Vector2(40f, floor), Ctx.S("V_RuinWall"), -8, 1, "RuinWall");
                c.Decor(new Vector2(46f, floor), Ctx.S("V_RubbleS"), -6, 1, "Rubble");
                c.Decor(new Vector2(52f, floor), Ctx.S("V_RubbleL"), -6, 1, "Rubble");
                c.Decor(new Vector2(67.5f, floor), Ctx.S("V_RubbleM"), -6, 1, "Rubble");
                foreach (var x in new[] { 9.6f, 22.4f, 33.6f, 47f, 52.8f, 68f })
                {
                    c.Anim(new Vector2(x, floor + 0.15f), Ctx.SF("FX_Fire"), 10, -5, "Fire");
                    c.Glow(new Vector2(x, floor + 0.6f), 1.6f, new Color(1f, 0.5f, 0.2f, 0.16f), 41, null);
                }
                // 마을 사이에 숨겨진 작은 집 (루의 집)
                c.Decor(new Vector2(62.2f, floor), Ctx.S("V_LuHouse"), -7, 1, "LuHouse").GetComponent<SpriteRenderer>().color = new Color(0.78f, 0.62f, 0.56f);
                c.Mark("house_door", new Vector2(62f, floor));
                c.Mark("cam_open", new Vector2(44f, floor + 4.6f));
                // 전경: 카메라 가까운 그을린 기둥과 잔해 (상호작용 대상 없음)
                foreach (var x in new[] { 0.7f, 55.2f, 75f })
                    c.Layer(Ctx.S("V_ForeBeam"), new Vector2(x, floor - 4.6f), 60, -0.4f, null, 1f, "ForeBeam");
                c.Band(Ctx.S("V_ForeRubble"), new Vector2(c.Ref.x, floor - 3.2f), r.W + 40, 61, -0.25f, null, "ForeRubble");
                // 불티(위로)와 재(아래로)
                c.Particles("Embers", Ctx.S("FX_Ember"), 46, new Vector2(0.25f, 0.75f), new Vector2(0.35f, 0.3f), new Color(1f, 0.75f, 0.3f, 0.9f), new Color(1f, 0.4f, 0.15f, 0.6f), 5f, 45, true);
                c.Particles("Ash", Ctx.S("FX_Ash"), 34, new Vector2(0.2f, -0.35f), new Vector2(0.25f, 0.12f), new Color(0.7f, 0.66f, 0.66f, 0.7f), new Color(0.5f, 0.46f, 0.46f, 0.4f), 9f, 44, false, null, 0.6f);
            };
            r.legend['.'] = (c, x, y) => { };
            r.extra = c => c.Spawn(14, 12, "start", 1);
            return r;
        }

        // ================================================================ 오프닝 B: 무너진 작은 집 (연출 전용, 2026-11-15 축소)
        // 집은 14유닛 폭으로 줄이고 뒤쪽 벽이 날아간 그림(H_RuinBack)만 둔다. 집 바깥은 아무것도 그리지 않아 카메라 배경(검정)이 보인다.
        static RoomDef P02()
        {
            var g = new Grid(16, 10);
            g.Rect(0, 0, 0, 8, '|').Rect(15, 0, 15, 8, '|').Rect(0, 9, 15, 9, '#');
            var r = R("P02", "P02_RuinedHouse", "무너진 작은 집", Theme.House, g.Rows());
            r.hideHud = true;
            r.bg = Color.black;
            r.layers = c =>
            {
                float floor = c.H - 9;
                c.Decor(new Vector2(8f, floor), Ctx.S("H_RuinBack"), -45, 1, "RuinBack");
                c.Decor(new Vector2(2.4f, floor), Ctx.S("H_Shelf"), -6, 1, "Shelf");
                c.Decor(new Vector2(4.6f, floor), Ctx.S("H_Bed"), -4, 1, "Bed");
                c.Decor(new Vector2(7.6f, floor), Ctx.S("H_MaterialsA"), -3, 1, "Materials");
                c.Decor(new Vector2(12.6f, floor), Ctx.S("H_Desk"), -5, 1, "Desk");
                var pc = c.Frames(new Vector2(12.6f, floor + 0.69f), Ctx.SF("H_PC"), -4, "PC");
                c.Mark("pc", Vector2.zero, pc.gameObject);
                c.Mark("pc_screen", new Vector2(12.6f, floor + 1.3f));
                c.Mark("pc_touch", new Vector2(12.2f, floor + 1.15f));
                c.Darkness(0.16f, 40);
                c.Particles("Dust", Ctx.S("FX_Dust"), 10, new Vector2(0.05f, -0.05f), new Vector2(0.08f, 0.05f), new Color(0.9f, 0.8f, 0.7f, 0.3f), new Color(0.8f, 0.6f, 0.5f, 0.12f), 9f, 45, false);
            };
            r.extra = c => c.Spawn(9, 8, "start", 1);
            return r;
        }

        // ================================================================ 오프닝 C: 컴퓨터 안 (직접 탐색, 2026-11-15)
        // 화면 한 장 = 방 한 개 (20x12, 바닥 덧대기 없음). 작업표시줄은 맨 아래 한 줄에 한 개만 (보이지 않는 바닥 '|' 위에 그림 한 장).
        // 아이콘·창 제목줄이 발판(보이지 않는 '='). 안내서(J) → 연습 대상(Q/W/E/R) → 접속 기록·출구 조사 → 강제 전송.
        static RoomDef P03()
        {
            var g = new Grid(20, 12);
            g.Rect(0, 0, 0, 10, '|').Rect(19, 0, 19, 10, '|').Rect(0, 0, 19, 0, '|').Rect(0, 11, 19, 11, '|');
            var r = RNoPad("P03", "P03_FriendDesktop", "컴퓨터 안", Theme.Desktop, g.Rows());
            r.hideHud = false;
            r.hidePlatforms = true;
            r.bg = new Color(0.08f, 0.12f, 0.2f);
            r.layers = c =>
            {
                c.Decor(new Vector2(10f, 1f), Ctx.S("D_Desktop"), -60, 1, "Desktop");
                c.Decor(new Vector2(10f, 0f), Ctx.S("D_Taskbar"), -2, 1, "Taskbar");

                c.Particles("Dots", Ctx.P0("FX_LightDot"), 8, new Vector2(0f, 0.2f), new Vector2(0.15f, 0.1f), new Color(0.7f, 0.9f, 1f, 0.45f), new Color(0.5f, 0.8f, 1f, 0.15f), 6f, 30, true);
            };
            r.extra = c =>
            {
                c.Spawn(5, 10, "start", 1);
                c.Mark("land", c.Cell(5, 10));
                Inspect Icon(float x, float yTop, string sprite, string id, string dlg, string ev, string prompt)
                {
                    var it = c.Inspect(new Vector2(x, yTop), Ctx.S(sprite), id, dlg, ev: ev, order: -5, prompt: prompt, range: 1.0f);
                    it.promptOffset = new Vector2(0, 1.25f);
                    return it;
                }
                // 2026-11-26 플레이 메모 P03: 맵 한가운데가 아니라 보통 컴퓨터 바탕화면처럼 왼쪽 위부터 세로로 정렬
                Icon(1.6f, 9.0f, "D_Icon_guide", "pc_guide", null, "pc_guide", "E-D05-47 안내서");
                Icon(1.6f, 6.8f, "D_Icon_status", "pc_internet", null, "pc_internet", "인터넷");
                c.EventZone(1, 1, 18, 10, "pc_enter");
            };
            return r;
        }

        // ================================================================ 오프닝 D·E + 정전된 실험실 (첫 조작: 조사 → 깨달음 → 경보 → 문틈)
        // 왼쪽(0~24)은 인체 개조 실험실(조사 공간), 가운데(28.5)는 실험 통, 오른쪽(43.5)은 연구원이 들어온 문(방전에 비틀림).
        static RoomDef C01()
        {
            // 2026-11-26 플레이 메모 C01: 이 맵에서는 절뚝거리며 걷는다 (아래 r.limp)
            const float OX = 22f;   // 옛 실험 통 방 좌표를 오른쪽으로 옮긴 양
            var g = new Grid(48, 13);
            g.Rect(0, 0, 47, 0, '#').Rect(0, 0, 0, 11, '#').Rect(45, 0, 47, 11, '#').Rect(0, 12, 47, 12, '#');
            // 낮은 단 (1칸, 구속대 침대·용기 구역) — 쉬운 높낮이
            g.Rect(1, 11, 9, 11, '#');
            var r = R("C01", "C01_TankLab", "실험실", Theme.Lab, g.Rows());
            r.altAmbienceFlag = "c1_tank_broken"; r.altAmbience = "amb_lab_dark";
            r.useAlarmAmbience = true; r.limp = true;
            r.layers = c => EWSceneBuilder.LabLayers(c, 0, c.H - 12 + 1.6f, c.H - 2.6f);
            r.extra = c =>
            {
                float floor = c.H - 12;
                // ---- 실험 통 (뒤판은 루 뒤, 유리는 루 앞)
                var tankPos = new Vector2(6.5f + OX, floor);
                c.Frames(tankPos, Ctx.SF("L_TankBack"), 5, "TankBack", ("c1_tank_broken", 1));
                c.Frames(tankPos, Ctx.SF("L_TankGlass"), 14, "TankGlass", ("c1_tank_broken", 1));
                c.Mark("tank", tankPos);
                c.Spawn(28, 11, "tank", -1);
                c.Spawn(28, 11, "start", -1);
                // 2026-11-27 4차 3번: 두 출발점이 바닥 높이라 통 받침(높이 0.5, TankWall) 안에 몸이 묻힌 채 시작했다 (일어서면 겹쳐 움직이지 못함). 받침 윗면으로 올린다
                foreach (var sn in new[] { "Spawn_tank", "Spawn_start" }) { var st = c.root.Find(sn); if (st != null) st.position += Vector3.up * 0.52f; }
                var walls = new List<Collider2D>();
                // 통 안 바닥 (받침 윗면 0.5): 루가 받침 위에 서서 몸 전체가 유리 안쪽에 들어간다
                foreach (var (ox, oy, w, h) in new[] { (-1.1f, 1.7f, 0.15f, 3.4f), (1.1f, 1.7f, 0.15f, 3.4f), (0f, 3.4f, 2.4f, 0.12f), (0f, 0.25f, 2.05f, 0.5f) })
                {
                    var wgo = c.Obj("TankWall", tankPos + new Vector2(ox, oy));
                    var bc = wgo.AddComponent<BoxCollider2D>(); bc.size = new Vector2(w, h); walls.Add(bc);
                }
                foreach (var (i, ex) in new[] { (1, -0.8f), (2, 0f), (3, 0.8f) }) c.Mark("electrode_" + i, tankPos + new Vector2(ex, 2.95f));
                c.Decor(new Vector2(9.2f + OX, floor), Ctx.S("L_Cables"), -3, 1, "Cables");
                // 통 표식 (핵심 단서): 깨진 통 옆 판
                var label = c.Decor(tankPos + new Vector2(-1.5f, 1.3f), Ctx.S("S_TankLabel"), 6, 1, "TankLabel");
                c.Mark("clue_tank", tankPos + new Vector2(-1.5f, 1.5f));
                var tl = c.Inspect(tankPos + new Vector2(-1.6f, 0f), null, "c01_tank_label", null, ev: "lab_tank_label", prompt: "통 표식", range: 0.8f);
                tl.requireFlag = "op_tank_done"; tl.promptOffset = new Vector2(0, 2.2f);
                // ---- 문 (닫힘 → 벌컥 열림 → 비틀려 멈춤). 문틈은 핵심 단서이자 출구
                var doorPos = new Vector2(21.5f + OX, floor);
                var door = c.Frames(doorPos, Ctx.SF("L_Door"), -2, "LabDoor", ("c1_tank_broken", 2), ("op_r_in", 1));
                c.Mark("door", Vector2.zero, door.gameObject);
                c.Decor(doorPos + new Vector2(0, 3.0f), Ctx.S("S_SignIsolation"), -1, 1, "SignIsolation");
                c.Mark("clue_gap", doorPos + new Vector2(0, 2.2f));
                var gap = c.Inspect(doorPos, null, "c01_door", null, ev: "c01_door", prompt: "문", range: 1.3f);
                gap.requireFlag = "op_tank_done"; gap.promptOffset = new Vector2(0, 2.8f);
                // ---- 압수품 바구니 (탈출 경로 위): 루의 겉옷 주머니에 초콜릿이 남아 있다 (베넬에게 건넬 수 있는 근거)
                var basket = c.Decor(new Vector2(18.6f + OX, floor), Ctx.P0("Prop_Clothes"), -1, 1, "Confiscated");
                // ---- 제어 콘솔 (켜짐 → 파손, 잔류 스파크)
                foreach (var (x, n) in new[] { (10.6f + OX, 1), (14.8f + OX, 2) })
                {
                    c.Frames(new Vector2(x, floor), Ctx.SF("L_Console"), -2, "Console" + n, ("c1_tank_broken", 2));
                    c.Sparks(new Vector2(x, floor + 0.9f), "c1_tank_broken", 0.4f);
                }
                // ---- 천장 조명 (방전 때 꺼짐)
                var glows = new List<GameObject>();
                var lightFr = Ctx.P("Prop_CeilingLight");
                foreach (var x in new[] { 4.5f + OX, 11.5f + OX, 18.5f + OX })
                {
                    var cord = c.Decor(new Vector2(x, floor + 9.3f), Ctx.P0("Tile_Pixel"), 2, 1, "LightCord");
                    cord.transform.localScale = new Vector3(0.5f, 40f, 1); cord.GetComponent<SpriteRenderer>().color = new Color(0.2f, 0.22f, 0.28f);
                    c.Frames(new Vector2(x, floor + 6.7f), lightFr, 3, "CeilingLight", ("c1_tank_broken", 1));
                    glows.Add(c.Glow(new Vector2(x, floor + 5.6f), 3.6f, new Color(0.75f, 0.9f, 1f, 0.2f), 41, null, true).gameObject);
                }
                // ---- 독립 비상등 (배터리: 정전에도 켜짐) — 정전 동안 거의 유일한 빛
                var em = Ctx.P("Prop_EmergencyLight");
                c.Decor(new Vector2(17f + OX, floor + 3.6f), em.FirstOrDefault(), 2, 1, "EmergencyLight");
                c.Glow(new Vector2(17f + OX, floor + 3.8f), 1.6f, new Color(1f, 0.25f, 0.2f, 0.45f), 42, null, true);
                c.Decor(new Vector2(5f, floor + 4.2f), em.FirstOrDefault(), 2, 1, "EmergencyLight2");
                c.Glow(new Vector2(5f, floor + 4.4f), 1.4f, new Color(1f, 0.3f, 0.22f, 0.35f), 42, null, true);
                // ---- 정전된 실험실 (조사 공간). 진행 대상은 밝게, 장식은 어둡게.
                float step = floor + 1f;   // 낮은 단 윗면
                // 불투명 실험 용기 (소리만)
                c.Decor(new Vector2(2.2f, step), Ctx.S("S_Jar1"), -2, 1, "Jar"); c.Decor(new Vector2(3.2f, step), Ctx.S("S_Jar0"), -2, 1, "Jar");
                // 구속대 침대 + 꺼진 수술등 (다가가기 꺼림)
                c.Decor(new Vector2(6.5f, step), Ctx.S("S_RestraintBed"), -1, 1, "RestraintBed");
                c.Decor(new Vector2(6.5f, floor + 6.2f), Ctx.S("S_SurgLamp"), 2, 1, "SurgLamp");
                c.Mark("bed", new Vector2(6.5f, step));
                // 의료 도구 쟁반 (만지는 동작)
                var tray = c.Decor(new Vector2(11.5f, floor), Ctx.S("S_ToolTray"), -1, 1, "ToolTray");
                c.Mark("tools", Vector2.zero, tray);
                // 신체 도식 판 (핵심 단서: 확대)
                c.Decor(new Vector2(14.5f, floor + 1.2f), Ctx.S("S_BodyBoard"), -3, 1, "BodyBoard");
                c.Mark("clue_board", new Vector2(14.5f, floor + 1.9f));
                // 개조 부품 수거함 (소리만 들리는 반응)
                var bin = c.Decor(new Vector2(17.6f, floor), Ctx.S("S_PartsBin"), -1, 1, "PartsBin");
                c.Mark("bin", Vector2.zero, bin);
                // 관찰창 (유리 뒤 실루엣)
                c.Decor(new Vector2(20.8f, floor + 1.2f), Ctx.S("S_ObsWindow"), -20, 1, "ObsWindow");
                // 번호가 붙은 보관함
                c.Decor(new Vector2(24.2f, floor), Ctx.S("S_Lockers"), -3, 1, "Lockers");
                // ---- 작업등 4개 (깨달음 뒤 차례로 켜짐) + 경광등 (경보 때만)
                int li = 1;
                foreach (var x in new[] { 26f, 18f, 10f, 3.5f }) c.WorkLamp(new Vector2(x, floor + 6.4f), "lab_power_" + (li++));
                foreach (var x in new[] { 8.5f, 33f, 41.5f }) c.Alarm(new Vector2(x, floor + 7.2f));
                // ---- 방전 후 상태 (파편·그을음·연기·어둠). 정전 중에는 짙게, 전력 복구 뒤에는 옅게.
                var after = new List<GameObject>();
                var dark = c.Darkness(0.5f, 40); after.Add(dark);
                var d1 = c.Decor(new Vector2(8.8f + OX, floor), Ctx.S("L_FallenPanel"), 3, 1, "Debris1"); d1.AddComponent<EW.DebrisHome>(); c.Mark("debris_1", Vector2.zero, d1); after.Add(d1);
                var d2 = c.Decor(new Vector2(18.3f + OX, floor), Ctx.S("L_DebrisS"), 3, 1, "Debris2"); d2.AddComponent<EW.DebrisHome>(); c.Mark("debris_2", Vector2.zero, d2); after.Add(d2);
                after.Add(c.Decor(new Vector2(6.5f + OX, floor + 0.02f), Ctx.S("L_Scorch"), 4, 1, "Scorch"));
                after.Add(c.Particles("Smoke", Ctx.S("FX_Smoke"), 10, new Vector2(0.05f, 0.25f), new Vector2(0.1f, 0.1f), new Color(0.35f, 0.35f, 0.4f, 0.35f), new Color(0.25f, 0.25f, 0.3f, 0.2f), 7f, 35, false, "c1_tank_broken").gameObject);
                c.Sparks(tankPos + new Vector2(0, 3.0f), "c1_tank_broken", 0.8f);
                c.FlagSwitch("TankBroken", "c1_tank_broken", after.ToArray(), glows.ToArray(), walls.ToArray());
                c.FlagSwitch("PowerBack", "lab_power", null, new[] { dark });
                var darkLight = c.Darkness(0.22f, 40, "DarknessLight");
                c.FlagSwitch("PowerBackLight", "lab_power", new[] { darkLight });
                // ---- 연구원 두 명 (문 → 진입 → 대화 → 접근 → 방전에 쓰러짐). 생사는 확정하지 않는다.
                c.ActorEx(doorPos, "r1", "researcher", -1, "op_r_in", "c1_researchers_down", new Vector2(12.2f + OX, floor));
                c.ActorEx(doorPos + new Vector2(0.6f, 0), "r2", "researcher2", -1, "op_r_in", "c1_researchers_down", new Vector2(15.6f + OX, floor));
                c.Mark("r1_stop", new Vector2(17.6f + OX, floor)); c.Mark("r2_stop", new Vector2(19.3f + OX, floor));
                c.Mark("r1_near", new Vector2(9.0f + OX, floor)); c.Mark("r2_near", new Vector2(10.3f + OX, floor));
                c.Mark("r1_down", new Vector2(12.2f + OX, floor)); c.Mark("r2_down", new Vector2(15.6f + OX, floor));
                c.Mark("cam_lab", new Vector2(14f + OX, floor + 1.9f));
            };
            return r;
        }

        // ================================================================ M58 격리 실험동 복도 (2026-11-26 플레이 메모 C02: 베넬을 만나기 전 걷던 복도 복원)
        // 2026-11-26 플레이 메모 B1: 튜토리얼 구간 1. 경보등이 돌고 경비봇이 순찰한다 (실험실 문을 나서면 경보가 켜진다).
        // 이동 -> 점프 (낮은 턱) -> 대시 -> 엎드리기 (천장이 낮은 배관 밑) -> 숨기 (순찰 경비봇 앞 엄폐물) 를 차례로 한 번씩 안내한다.
        static RoomDef M58()
        {
            var g = new Grid(58, 12);
            g.Rect(0, 0, 57, 0, '#').Rect(0, 0, 0, 11, '#').Rect(57, 0, 57, 11, '#').Rect(0, 11, 57, 11, '#');
            g.Rect(57, 6, 57, 10, '.');
            g.Rect(11, 10, 12, 10, '#');                 // 낮은 턱 (점프)
            g.Rect(25, 1, 30, 9, '#');                   // 낮은 배관 (밑으로 엎드려 지나간다, 틈 높이 1)
            var r = R("M58", "M58_IsolationHall", "격리 실험동 복도", Theme.Lab, g.Rows());
            r.useAlarmAmbience = true;
            r.layers = c => EWSceneBuilder.LabLayers(c, 1);
            r.extra = c =>
            {
                float floor = c.H - 11;
                c.Spawn(2, 10, "start", 1);
                c.Decor(new Vector2(1.3f, floor), Ctx.SF("L_Door").ElementAtOrDefault(2), -6, 1, "GapDoor");
                c.Checkpoint(2, 6, 4, 10);
                foreach (var x in new[] { 6f, 20f, 34f, 50f }) c.Alarm(new Vector2(x, floor + 5.6f));
                c.Tip(4.5f, floor, "tut_move", "A  D   좌우 이동", 3f);
                c.Tip(9.2f, floor, "tut_jump", "Space   점프");
                c.Tip(17f, floor, "tut_dash", "같은 방향키 두 번   대시");
                c.Tip(23.2f, floor, "tut_crouch", "S   엎드리기 (낮은 곳을 지나간다)");
                // 숨기: 순찰 경비봇이 오가는 앞에 엄폐물
                c.Tip(33.5f, floor, "tut_hide", "엄폐물 앞에서 Space   숨기");
                c.HideCover(35.6f, floor, "S_HideSacks");
                c.HideCover(43.4f, floor, "S_HideRack");
                c.Crate(39.0f, floor, "S_CrateS");
                c.Guard(48, 10, "M58_g1", "patrol_guard", 37f, 54f, -1);
                c.Spawn(55, 10, "from_m63", -1);
                LExit(c, "M58.east", 57, 6, 57, 10);
            };
            return r;
        }

        // ================================================================ M63 실험동 배선실 (2026-11-26 플레이 메모 B1: 튜토리얼 구간 2)
        // 경비봇 둘 (Q 전기 방출로 멈추기, E 간섭으로 잠깐 끄기), 높은 출구까지 전선 (F 전선 타기). 경보등이 돈다.
        static RoomDef M63()
        {
            var g = new Grid(32, 12);
            g.Rect(0, 0, 31, 0, '#').Rect(0, 0, 0, 11, '#').Rect(31, 0, 31, 11, '#').Rect(0, 11, 31, 11, '#');
            g.Rect(0, 6, 0, 10, '.');
            g.Rect(26, 6, 30, 10, '#');                  // 높은 층계 (점프로는 못 오른다, 전선으로)
            g.Rect(31, 2, 31, 5, '.');
            var r = R("M63", "M63_WiringRoom", "실험동 배선실", Theme.Lab, g.Rows());
            r.useAlarmAmbience = true;
            r.layers = c => EWSceneBuilder.LabLayers(c, 0);
            r.extra = c =>
            {
                float floor = c.H - 11;
                c.Spawn(2, 10, "start", 1);
                c.Checkpoint(1, 6, 3, 10);
                foreach (var x in new[] { 7f, 18f, 28f }) c.Alarm(new Vector2(x, floor + 5.6f));
                c.Tip(4.5f, floor, "tut_tok", "Q   전기 방출 (가까운 기계를 멈춘다)", 3f);
                c.Guard(10, 10, "M63_g1", "patrol_guard", 7f, 13f, -1);
                c.Tip(15f, floor, "tut_jam", "E   간섭 (앞쪽 기계를 잠깐 끈다)", 2.4f);
                // 2026-11-30 R 키 기믹 1 (학습, 선택): 끊어진 굵은 전선에서 전력을 끌어와 순찰 경비봇을 쓰러뜨린다. E 로 지나가도 된다.
                c.PowerSrc(new Vector2(16.8f, floor), "M63_power", 3, "끊어진 굵은 전선");
                c.Tip(17.6f, floor, "tut_pull", "R   외부 전력 (전원의 전력으로 기계를 크게 부순다)", 1.4f);
                c.Guard(20, 10, "M63_g2", "patrol_guard", 18f, 23.5f, -1);
                c.Tip(23.8f, floor, "tut_wire", "전선 입구 옆에서 F   전선 타기", 2.4f);
                c.PowerLinePair("M63_line", 24, 10, 28, 5, new[] { c.Cell(24, 3), c.Cell(28, 3) });
                LExit(c, "M63.west", 0, 6, 0, 10);
                LExit(c, "M63.east", 31, 2, 31, 5);
            };
            return r;
        }

        // ================================================================ C02 격리 복도 (2026-11-25, Notes C): 베넬 전투장
        // 2026-11-26 플레이 메모: 가로 48 -> 24 (1/2), 베넬이 나오는 문은 맵 오른쪽 끝. 들어오는 쪽(왼쪽)은 M58 복도.
        static RoomDef C02()
        {
            var g = new Grid(24, 8);
            g.Rect(0, 0, 23, 0, '#').Rect(0, 0, 0, 7, '#').Rect(23, 0, 23, 7, '#').Rect(0, 7, 23, 7, '#');
            g.Rect(23, 3, 23, 6, '.');
            var r = R("C02", "C02_EscapeWing", "격리 복도", Theme.Lab, g.Rows());
            r.useAlarmAmbience = true;
            r.layers = c => EWSceneBuilder.LabLayers(c, 0);
            r.extra = c =>
            {
                float floor = c.H - 7;
                c.Spawn(2, 6, "start", 1);
                c.Spawn(21, 6, "from_box", -1);
                // 2026-11-27 플레이 메모 3차 2: 시작 1.2 는 왼쪽 벽 칸 (0~1) 과 몸 폭 (0.56) 이 겹쳐 벽에 끼어 제자리걸음을 했다. 벽에서 띄우고 더 멀리 걷는다
                c.Mark("lu_enter", new Vector2(2.0f, floor));
                c.Mark("lu_lean", new Vector2(6.8f, floor));
                // 베넬이 나오는 문: 맵 오른쪽 끝 (출구 문 바로 앞)
                c.Mark("venelle_start", new Vector2(21.6f, floor));
                var entry = c.Frames(new Vector2(21.6f, floor), Ctx.SF("L_Door"), -2, "VenelleEntrance");
                c.Mark("venelle_door", Vector2.zero, entry.gameObject);
                c.Mark("venelle_stop", new Vector2(13.8f, floor));   // 2026-11-27 3차 2: 루가 멈추는 자리를 1.6 옮긴 만큼 (전투 시작 간격 7.45 유지)
                // 루 뒤의 문: 들어올 땐 열려 있고, 루가 숨을 고르는 순간 '쾅' 닫힌다 (뒤로 도망칠 수 없음)
                var bdoor = c.Frames(new Vector2(3.4f, floor), Ctx.SF("L_Door"), 2, "BackDoor", ("c6_door_open", 1));
                c.Mark("back_door", Vector2.zero, bdoor.gameObject);
                c.Mark("v_alarm", new Vector2(8f, floor + 5.4f));
                foreach (var x in new[] { 6f, 12f, 18f }) c.Alarm(new Vector2(x, floor + 5.4f));
                foreach (var x in new[] { 8f, 16f }) c.WorkLamp(new Vector2(x, floor + 5.6f), "lab_power", 2.6f);
                // 베넬 (등장 연출 → 실시간 전투). 상자 장면으로 옮긴 뒤(살림)에는 숨긴다. 처치 루트는 쓰러진 채 남는다.
                var v = c.ActorEx(new Vector2(21.6f, floor), "venelle", "venelle", -1, null, null, Vector2.zero);
                v.hideFlag = "venelle_spared";
                var boss = v.gameObject.AddComponent<VenelleBoss>();
                boss.corridorMin = 3.6f; boss.corridorMax = 20.4f;
                var jgo = c.Obj("Junction", new Vector2(12.5f, floor + 0.6f));
                c.Sprite(jgo, Ctx.S("S_Junction"), 2);
                var jh = jgo.AddComponent<JunctionHazard>(); jh.id = "C02_junction"; jh.displayName = "과부하 분전함"; jh.size = new Vector2(0.8f, 0.9f); jh.aimOffset = new Vector2(0, 0.45f);
                boss.junction = jgo.transform;
                LExit(c, "C02.east", 23, 3, 23, 6);
            };
            return r;
        }

        // ================================================================ M15 상자가 있는 방 (2026-11-25, Notes D): 살림 루트의 상자 장면
        static RoomDef M15()
        {
            var g = new Grid(30, 10);
            g.Rect(0, 0, 29, 0, '#').Rect(0, 0, 0, 9, '#').Rect(29, 0, 29, 9, '#').Rect(0, 9, 29, 9, '#');
            g.Rect(0, 5, 0, 8, '.').Rect(29, 5, 29, 8, '.');
            var r = R("M15", "M15_ObservationLounge", "상자가 있는 방", Theme.Lab, g.Rows());
            r.ambience = "amb_lab_dark";
            r.layers = c => EWSceneBuilder.LabLayers(c, 1);
            r.extra = c =>
            {
                float floor = c.H - 9;
                c.Spawn(2, 8, "start", 1);
                c.Spawn(27, 8, "from_rush", -1);
                c.Spawn(13, 8, "box", -1);
                // 적당한 상자 (베넬을 앉히는 곳)
                c.Decor(new Vector2(11.5f, floor), Ctx.S("S_CrateS"), -1, 1, "Box");
                c.Actor(11, 8, "venelle_box", "venelle", 1, "show_venelle_box", "hide_venelle_box", "d_box_done", "Sit", 0f);
                foreach (var x in new[] { 6f, 20f }) c.BgBox(x, floor);
                c.WorkLamp(new Vector2(12f, floor + 4.6f), null, 2.8f);
                LExit(c, "M15.west", 0, 5, 0, 8);
                LExit(c, "M15.east", 29, 5, 29, 8);
            };
            return r;
        }
    }
}
