using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace EW.EditorTools
{
    /// <summary>
    /// 2026-11-30 맵 수정본 PPT (31장) 반영. 방 코드(EWRooms*.cs) 위에 얹는 층이다.
    /// - PreBuild: 칸(그리드) 구조를 바꾸는 지시 (계단, 바닥 구멍, 벽 지우기, 맵 길이). 씬 만들기 전에 RoomDef.rows 를 고친다.
    /// - Apply: 방 코드가 끝난 뒤 장식 추가, 지우기, 옮기기. 장식에는 충돌체를 넣지 않는다 (밟는 파이프 발판만 예외, 지시가 있는 곳).
    /// 좌표는 PPT 그림을 MapShots 의 좌표 변환으로 월드 좌표로 바꾼 값.
    /// 지시 원문은 각 블록의 주석. 생성형 이미지나 PPT 캡처는 쓰지 않는다: 기존 스프라이트, 픽셀 블록, 선, 사용자가 PPT 에 넣은 아이콘 두 개만.
    /// </summary>
    /// <summary>PPT 에 사용자가 넣은 아이콘 두 개 (P03): 스프라이트 가져오기 설정을 맞춰 읽는다.</summary>
    public static class EWAssetIcons
    {
        public static Sprite Load(string name)
        {
            string path = "Assets/Game/Art/Placeholder/Scene/" + name + ".png";
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return null;
            if (ti.textureType != TextureImporterType.Sprite || Mathf.Abs(ti.spritePixelsPerUnit - 48f) > 0.01f)
            {
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.spritePixelsPerUnit = 48f;
                var st = new TextureImporterSettings(); ti.ReadTextureSettings(st); st.spriteAlignment = (int)SpriteAlignment.BottomCenter; ti.SetTextureSettings(st);
                ti.filterMode = FilterMode.Bilinear; ti.mipmapEnabled = false; ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }

    public static class EWFinalPolishMaps
    {
        static readonly Color Cable = new Color(0.06f, 0.06f, 0.07f);
        static readonly Color CableBlue = new Color(0.2f, 0.24f, 0.32f);
        static readonly Color Steel = new Color(0.16f, 0.18f, 0.2f);

        // ================================================================ 칸 구조
        public static void PreBuild(RoomDef r)
        {
            var rows = r.rows.Select(s => s.ToCharArray()).ToArray();
            int H = rows.Length, W = rows[0].Length;
            void Set(float x, float y, char ch) { int col = Mathf.FloorToInt(x), row = H - 1 - Mathf.FloorToInt(y); if (col >= 0 && col < W && row >= 0 && row < H) rows[row][col] = ch; }
            float floor = EWSceneBuilder.FloorTop(r);
            switch (r.id)
            {
                case "M16":
                    // 슬라이드 7: "아래로 내려가는 계단형식으로(기존 문 삭제 아래에 배치)". x 22 부터 오른쪽으로 두 칸마다 한 칸씩 내려가 y 1 까지 (맨 아래 한 줄은 남김)
                    for (int x = 22; x < W - 1; x++)
                    {
                        int depth = Mathf.Min(4, (x - 22) / 2 + 1);
                        for (int d = 1; d <= depth; d++) Set(x, floor - d, '.');
                    }
                    r.steelWall = true;
                    break;
                case "M59":
                    // 슬라이드 26: "한 블럭 정도 남기고 아래 땅 비운 다음, 다시 십자 형태로 엘리베이터 표현. 바닥을 비웠기 때문에 떨어질 때 여기로 떨어지는 게 보임"
                    // 바닥 한 줄은 남긴다 (승강기 안에 서 있어야 한다). 그 아래 채움 칸을 비워 통로가 보이게.
                    for (int x = 19; x <= 23; x++) for (int y = 0; y < floor - 1; y++) Set(x, y, '.');
                    break;
                case "M54":
                case "M62":
                    // 슬라이드 23, 24: "땅을 제외하고 양 옆, 위에 있는 벽은 전부 삭제". 경계는 보이지 않는 벽('|')으로 남긴다 (맵 밖으로 나가지 않게)
                    for (int row = 0; row < H; row++)
                        for (int col = 0; col < W; col++)
                        {
                            float y = H - 1 - row;
                            if (y < floor) continue;
                            if (rows[row][col] != '#') continue;
                            rows[row][col] = (col == 0 || col == W - 1) ? '|' : '.';
                        }
                    break;
                case "M16x": break;
            }
            if (new[] { "M21", "M49", "M50", "M25", "M28", "M61", "M65" }.Contains(r.id)) r.steelWall = true;   // 유리벽 -> 철판
            r.rows = rows.Select(a => new string(a)).ToArray();
        }

        // ================================================================ 장식
        public static void Apply(Ctx c, Transform gen, MapController map)
        {
            var r = c.room;
            float f = EWSceneBuilder.FloorTop(r);
            // 슬라이드 4, 5, 11, 15, 17, 18, 20, 22, 28, 31: 숫자판 (보관함 번호 31~42 그림, S_Lockers) 은 모든 맵에서 삭제
            foreach (var sr in gen.GetComponentsInChildren<SpriteRenderer>(true).Where(s => s.sprite != null && s.sprite.name.StartsWith("S_Lockers")).ToList())
                Remove(sr.transform);
            switch (r.id)
            {
                case "P01": P01(c, gen, map, f); break;
                case "P02": P02(c, gen, map, f); break;
                case "P03": P03(c, gen); break;
                case "C01": C01(c, gen, f); break;
                case "C02": C02(c, gen, f); break;
                case "M15": M15(c, gen, f); break;
                case "M16": M16(c, gen, f); break;
                case "M20": M20(c, gen, c.Cell(15, 10).y); break;
                case "M21": M21(c, gen, f); break;
                case "M22": M22(c, gen, f); break;
                case "M17": M17(c, gen, f); break;
                case "M49": M49(c, gen, f); break;
                case "M60": M60(c, gen, f); break;
                case "M50": M50(c, gen, f); break;
                case "M51": M51(c, gen, f); break;
                case "M23": foreach (var t in Named(gen, "Window")) Remove(t); break;   // 슬라이드 16: "네모 전체 삭제" (파란 창문 네모)
                case "M27": M27(c, gen, f); break;
                case "M28": M28(c, gen, f); break;
                case "M61": M61(c, gen, f); break;
                case "M31": M31(c, gen, f); break;
                case "M33": M33(c, gen, f); break;
                case "M54": M54(c, gen, f); break;
                case "M62": M62(c, gen, f); break;
                case "M55": M55(c, gen, f); break;
                case "M59": M59(c, gen, f, false); break;
                case "M57": M59(c, gen, f, true); break;
                case "M65": M65(c, gen, f); break;
                case "M40": M40(c, gen); break;
                case "M44": M44(c, gen, f); break;
                case "M46": M46(c, gen, f); break;
            }
        }

        // ---------------------------------------------------------------- 공통
        static IEnumerable<Transform> Named(Transform gen, string name) => gen.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name == name).ToList();

        /// <summary>그림만 있는 장식은 지우고, 다른 기능(조사, 충돌, 사건)이 붙은 것은 그림만 끈다 (기능은 남긴다).</summary>
        static void Remove(Transform t)
        {
            if (t == null) return;
            bool pure = t.GetComponentsInChildren<Component>(true).All(x => x is Transform || x is SpriteRenderer || x is Parallax);
            if (pure) Object.DestroyImmediate(t.gameObject);
            else foreach (var sr in t.GetComponents<SpriteRenderer>()) sr.enabled = false;
        }

        static void HideSprite(Transform t) { if (t == null) return; foreach (var sr in t.GetComponents<SpriteRenderer>()) sr.enabled = false; }

        static GameObject Screen(Ctx c, string name, Vector2 center, Vector2 size, float angle, bool lit, int order, string offFlag = null)
        {
            var root = c.Obj(name, center);
            c.Block("Frame", center, size + new Vector2(0.3f, 0.3f), new Color(0.05f, 0.05f, 0.06f), order, 0, root.transform);
            var on = c.Block("ScreenOn", center, size, new Color(0.86f, 0.91f, 0.97f), order + 1, 0, root.transform);
            var off = c.Block("ScreenOff", center, size, new Color(0.1f, 0.12f, 0.14f), order + 1, 0, root.transform);
            var glow = lit ? c.Glow(center, Mathf.Max(size.x, size.y) * 0.8f, new Color(0.75f, 0.88f, 1f, 0.16f), 41, root.transform, true) : null;
            if (offFlag != null)
            {
                off.SetActive(false);   // 처음에는 켜진 화면 (플래그가 켜지면 FlagVisual 이 바꾼다)
                c.FlagSwitch(name, offFlag, new[] { off }, glow != null ? new[] { on, glow.gameObject } : new[] { on });
            }
            else { off.SetActive(!lit); on.SetActive(lit); }
            root.transform.rotation = Quaternion.Euler(0, 0, angle);
            return root;
        }

        /// <summary>천장에서 팔로 매달린 모니터 (슬라이드 4, 15, 21, 22).</summary>
        static void HangingMonitor(Ctx c, string name, Vector2 screenCenter, Vector2 size, float angle, float ceilingY, int side, bool lit, string offFlag = null)
        {
            var armTop = new Vector2(screenCenter.x - side * (size.x * 0.45f), ceilingY);
            var armBot = new Vector2(screenCenter.x - side * (size.x * 0.42f), screenCenter.y + size.y * 0.35f);
            c.Cable(name + "_Arm", new[] { armTop, (armTop + armBot) / 2f + new Vector2(-side * 0.15f, 0), armBot }, 0.28f, new Color(0.06f, 0.06f, 0.07f), -6);
            Screen(c, name, screenCenter, size, angle, lit, -5, offFlag);
        }

        /// <summary>제시한 모양의 제어 컴퓨터: 사다리꼴 받침, 화면 둘, 노란 버튼 줄, 오른쪽 손잡이 (슬라이드 15, 21, 22, 30).</summary>
        static void Console2(Ctx c, string name, float x0, float x1, float floorY, int order = -3)
        {
            float w = x1 - x0, cx = (x0 + x1) / 2f;
            var root = c.Obj(name, new Vector2(cx, floorY));
            // 받침 (층층이 좁아지는 사다리꼴 느낌)
            for (int i = 0; i < 4; i++) c.Block("Base", new Vector2(cx, floorY + 0.15f + i * 0.28f), new Vector2(w - i * 0.35f, 0.3f), new Color(0.13f, 0.13f, 0.15f), order, 0, root.transform);
            c.Block("Panel", new Vector2(x0 + w * 0.3f, floorY + 1.2f), new Vector2(w * 0.45f, 0.3f), new Color(0.1f, 0.12f, 0.16f), order + 1, 0, root.transform);
            for (int i = 0; i < 4; i++) c.Block("Button", new Vector2(x0 + w * 0.12f + i * 0.28f, floorY + 1.2f), new Vector2(0.14f, 0.14f), new Color(1f, 0.9f, 0.2f), order + 2, 0, root.transform);
            foreach (var sx in new[] { x0 + w * 0.22f, x0 + w * 0.68f })
            {
                c.Block("ScreenBack", new Vector2(sx, floorY + 1.75f), new Vector2(1.2f, 1.0f), new Color(0.07f, 0.07f, 0.08f), order + 1, 0, root.transform);
                c.Block("Screen", new Vector2(sx, floorY + 1.8f), new Vector2(0.95f, 0.7f), new Color(0.86f, 0.91f, 0.97f), order + 2, 0, root.transform);
            }
            c.Block("Lever", new Vector2(x1 + 0.2f, floorY + 0.7f), new Vector2(0.2f, 1.4f), new Color(0.12f, 0.12f, 0.13f), order, 0, root.transform);
            c.Block("LeverArm", new Vector2(x1 - 0.5f, floorY + 0.9f), new Vector2(1.4f, 0.16f), new Color(0.12f, 0.12f, 0.13f), order, 0, root.transform);
            c.Glow(new Vector2(cx, floorY + 1.8f), 1.6f, new Color(0.75f, 0.88f, 1f, 0.12f), 41, root.transform, true);
        }

        /// <summary>깨진 유리 (검은 별 모양): 가운데 + 사방으로 뻗은 금 (슬라이드 19, 21).</summary>
        static GameObject Crack(Ctx c, string name, Vector2 center, float size, int order)
        {
            var root = c.Obj(name, center);
            c.Block("Core", center, new Vector2(size * 0.35f, size * 0.35f), Color.black, order, 45f, root.transform);
            for (int i = 0; i < 10; i++)
            {
                float a = i * 36f + (i % 2) * 11f; float len = size * (i % 2 == 0 ? 0.55f : 0.38f);
                var dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                c.Block("Shard", center + dir * len / 2f, new Vector2(len, size * 0.09f), Color.black, order, a, root.transform);
            }
            return root;
        }

        static void Move(Transform t, Vector2 to) { if (t != null) t.position = new Vector3(to.x, to.y, t.position.z); }

        /// <summary>밟고 올라갈 수 있는 두꺼운 파이프 발판 (한쪽 통과 발판 + 파이프 그림).</summary>
        static void PipeStep(Ctx c, string name, float x0, float x1, float top, Color col)
        {
            float cx = (x0 + x1) / 2f, w = x1 - x0;
            c.TiltPipe(name, new Vector2(cx, top - 0.35f), w, 0.7f, 0, col, -1);
            var solids = c.root.Find("Solids");
            var go = c.Obj("OneWay", new Vector2(cx, top - 0.15f), solids);
            var bc = go.AddComponent<BoxCollider2D>(); bc.size = new Vector2(w, 0.3f);
            go.AddComponent<OneWayPlatform>();
        }

        // ---------------------------------------------------------------- 맵별
        static void P01(Ctx c, Transform gen, MapController map, float f)
        {
            // 슬라이드 1: "돌 지형같은거 추가하기 / 바닥 아래부분 자르기"
            foreach (var t in Named(gen, "ForeRubble")) Remove(t);   // 바닥 아래 전경 잔해 띠
            CutBelow(map, f, 4.5f);
            c.Block("IntroTerrainFill", new Vector2(c.room.W / 2f, f - 2.8f),
                new Vector2(c.room.W, 3.4f), new Color(0.06f, 0.04f, 0.05f), -10, 0f, gen);
            // "대포알? 유성우같은거 떨어뜨리고, 화면 진동 효과 주기"
            var ms = c.Obj("MeteorShower", new Vector2(36f, f)).AddComponent<MeteorShower>();
            ms.x0 = 4f; ms.x1 = r(c) - 4f; ms.skyY = f + 12f; ms.groundY = f; ms.pixel = Ctx.P0("Tile_Pixel"); ms.glow = Ctx.S("FX_GlowSoft");
        }
        static float r(Ctx c) => c.room.W;

        /// <summary>카메라가 바닥 아래를 keep 유닛까지만 보이게 맵 경계 아래쪽을 올린다 (슬라이드 1, 2 "바닥 자르기").</summary>
        static void CutBelow(MapController map, float floorY, float keep)
        {
            var b = map.bounds; float y0 = Mathf.Max(b.yMin, floorY - keep);
            map.bounds = new Rect(b.xMin, y0, b.width, b.yMax - y0);
        }

        static void P02(Ctx c, Transform gen, MapController map, float f)
        {
            CutBelow(map, f, 1.4f);   // 슬라이드 2: "바닥 자르기"
            // "파이프들 많이 배치하기": 기울어진 검은 파이프 둘
            c.TiltPipe("FallenPipe", new Vector2(2.5f, f + 0.9f), 5.2f, 0.45f, 22f, new Color(0.07f, 0.07f, 0.08f), -2);
            c.TiltPipe("FallenPipe", new Vector2(2.0f, f + 7.0f), 5.4f, 0.45f, 32f, new Color(0.07f, 0.07f, 0.08f), -3);
            // "전선들 늘어뜨리고, 여기서 스파크 발생"
            c.Cable("HangCable", new[] { new Vector2(0.4f, f + 9.4f), new Vector2(0.8f, f + 6f), new Vector2(1.6f, f + 3.6f), new Vector2(2.3f, f + 6f), new Vector2(2.4f, f + 9.4f) }, 0.09f, Cable, -2, new Vector2(1.6f, f + 3.7f));
            c.Cable("HangCable", new[] { new Vector2(1.15f, f + 9.4f), new Vector2(1.2f, f + 5f), new Vector2(1.15f, f + 1.8f) }, 0.08f, CableBlue, -2, new Vector2(1.15f, f + 1.8f));
            c.Cable("HangCable", new[] { new Vector2(2.0f, f + 9.2f), new Vector2(2.2f, f + 5.3f), new Vector2(2.8f, f + 4.6f), new Vector2(3.3f, f + 6.5f), new Vector2(3.3f, f + 9.2f) }, 0.08f, Cable, -2, new Vector2(2.8f, f + 4.7f));
            // "나무판자, 파이프 많이 떨어뜨리고 곳곳에 전기 스파크 효과"
            c.Plank("FallenPlank", new Vector2(10.7f, f + 4.8f), 4.6f, 58f, -3);
            c.Plank("FallenPlank", new Vector2(6.0f, f + 8.3f), 4.4f, -12f, -4);
            c.Block("MetalShard", new Vector2(11.1f, f + 8.4f), new Vector2(0.5f, 1.4f), new Color(0.45f, 0.45f, 0.47f), -3, 20f);
            c.Sparks(new Vector2(10.9f, f + 4.6f), null, 0.3f);
            c.Cable("HangCable", new[] { new Vector2(13.4f, f + 8.3f), new Vector2(14f, f + 6.8f), new Vector2(13.4f, f + 5.5f), new Vector2(13.3f, f + 4.4f) }, 0.08f, CableBlue, -2, new Vector2(13.3f, f + 4.4f));
            // "전선 연결된거 바닥에 늘어뜨리고, 스파크 튀기기 / 컴퓨터 크기 키우기"
            var pc = gen.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "PC");
            if (pc != null) pc.localScale = pc.localScale * 1.35f;
            c.Cable("PcCable", new[] { new Vector2(13.4f, f + 1.4f), new Vector2(14f, f + 1.3f), new Vector2(14.2f, f + 0.5f), new Vector2(14.4f, f + 0.08f), new Vector2(15.3f, f + 0.08f) }, 0.08f, Cable, -1, new Vector2(15.3f, f + 0.12f));
        }

        static void P03(Ctx c, Transform gen)
        {
            // 슬라이드 3: "아이콘 및 텍스트 이렇게 바꾸기" (PPT 에 사용자가 넣은 아이콘 두 개를 그대로 쓴다)
            var guide = EWAssetIcons.Load("D_Icon_guide_v2"); var net = EWAssetIcons.Load("D_Icon_internet_v2");
            foreach (var t in gen.GetComponentsInChildren<Inspect>(true))
            {
                var sr = t.GetComponent<SpriteRenderer>(); if (sr == null) continue;
                if (t.name == "Inspect_pc_guide" && guide != null) { sr.sprite = guide; t.promptText = "E-005 보안 문서"; }
                if (t.name == "Inspect_pc_internet" && net != null) { sr.sprite = net; t.promptText = "Internet"; }
            }
        }

        static void C01(Ctx c, Transform gen, float f)
        {
            float top = c.room.H - 1.2f;
            foreach (var t in Named(gen, "Confiscated")) Remove(t);   // 슬라이드 4: "이 맵에서 삭제" (압수품 바구니)
            // "파이프 추가": 왼쪽 천장 가로 파이프 둘
            c.TiltPipe("CeilPipe", new Vector2(4.2f, f + 9.5f), 8.6f, 0.55f, 0, PipePalette.Slate, -6);
            c.TiltPipe("CeilPipe", new Vector2(3.4f, f + 8.8f), 7.0f, 0.45f, 0, PipePalette.Bodies[3], -7);
            c.TiltPipe("CeilPipeDrop", new Vector2(8.3f, f + 10.0f), 1.6f, 0.5f, 90f, PipePalette.Slate, -6);
            // "모니터 추가 - 빛을 내다가 루가 전기 폭발시켜서 연구원들 쓰러지면 얘도 꺼짐"
            HangingMonitor(c, "LabMonitorL", new Vector2(23.0f, f + 8.0f), new Vector2(4.4f, 3.1f), -3f, top, -1, true, "c1_researchers_down");
            HangingMonitor(c, "LabMonitorR", new Vector2(34.0f, f + 8.1f), new Vector2(4.4f, 3.1f), 3f, top, 1, true, "c1_researchers_down");
            // "전선 추가 - 이따금 위에서부터 아래로 전기신호 주르륵 받는 느낌으로" (실험 통 28.5 위로 굵은 전선 셋, 스파크가 위에서 아래로)
            float tank = 28.5f;
            var a = c.Cable("TankCable", new[] { new Vector2(26.3f, top), new Vector2(26.4f, f + 7f), new Vector2(27.2f, f + 4.2f), new Vector2(27.9f, f + 3.3f) }, 0.42f, Color.black, -4);
            var b = c.Cable("TankCable", new[] { new Vector2(30.3f, top), new Vector2(30.2f, f + 7f), new Vector2(29.6f, f + 4.3f), new Vector2(29.1f, f + 3.3f) }, 0.38f, Color.black, -4);
            var d = c.Cable("TankCable", new[] { new Vector2(31.6f, top), new Vector2(31.5f, f + 7.5f), new Vector2(30.8f, f + 5f), new Vector2(29.6f, f + 3.4f) }, 0.32f, Color.black, -4);
            foreach (var (x, y) in new[] { (26.4f, f + 7.5f), (30.2f, f + 5.8f), (27.4f, f + 4.0f) }) c.Sparks(new Vector2(x, y), null, 0.25f);
            _ = tank; _ = a; _ = b; _ = d;
        }

        static void C02(Ctx c, Transform gen, float f)
        {
            // 슬라이드 5: "오른쪽 오브젝트로부터 방전(중복 사용 가능. 스파크 계속 튀겨주는 효과) 왼쪽 파이프랑 겹치지 않게"
            var box = gen.GetComponentsInChildren<JunctionHazard>(true).FirstOrDefault();
            if (box != null)
            {
                c.Sparks((Vector2)box.transform.position + new Vector2(0, 0.9f), null, 0.35f);
                foreach (var jar in Named(gen, "Jar")) if (Mathf.Abs(jar.position.x - box.transform.position.x) < 1.6f) jar.position += new Vector3(-1.3f, 0, 0);
            }
            // 오른쪽 위 파이프 (천장에서 내려와 오른쪽으로)
            c.TiltPipe("CeilPipe", new Vector2(18.0f, f + 6.3f), 2.4f, 0.5f, 90f, PipePalette.Bodies[3], -6);
            c.TiltPipe("CeilPipe", new Vector2(21.0f, f + 5.2f), 6.4f, 0.55f, 0, PipePalette.Bodies[3], -6);
        }

        static void M15(Ctx c, Transform gen, float f)
        {
            foreach (var t in Named(gen, "ForePillarR")) Remove(t);   // 슬라이드 6: "여기 있는 파이프는 없애기"
            // "맵 유리창 뒤에 이런식으로 용액 보관소 같은 느낌의 병들 많이 세워두기" (유리 띠 뒤 = 정렬 -42)
            var green = new Color(0.2f, 0.85f, 0.25f, 0.9f);
            for (float x = 2.5f; x < c.room.W - 2f; x += 2.6f)
            {
                if (x > 10f && x < 15f) continue;   // 상자 더미 뒤는 비움
                float h = 1.6f + Mathf.PingPong(x * 0.37f, 0.9f);
                c.Block("SolutionJar", new Vector2(x, f + 1.6f + h / 2f), new Vector2(1.1f, h), green, -42);
                c.Block("SolutionJarSide", new Vector2(x + 0.38f, f + 1.6f + h / 2f), new Vector2(0.3f, h), new Color(0.13f, 0.6f, 0.17f, 0.9f), -42);
                c.Block("SolutionJarCap", new Vector2(x, f + 1.6f + h + 0.1f), new Vector2(0.8f, 0.2f), new Color(0.05f, 0.05f, 0.06f), -42);
                c.Block("SolutionPipe", new Vector2(x, f + 1.6f + h + 1.2f), new Vector2(0.45f, 2.2f), new Color(0.05f, 0.05f, 0.06f), -43);
            }
        }

        static void M16(Ctx c, Transform gen, float f)
        {
            // 슬라이드 7: 계단 아래로 문 옮기기 (칸은 PreBuild 에서 깎았다: x 22~ 에서 y 1 까지)
            float low = f - 4f;
            Move(Named(gen, "GrimGate").FirstOrDefault(), new Vector2(29.5f, low));
            Move(Named(gen, "Inspect_m16_gate").FirstOrDefault(), new Vector2(29.5f, low));
            foreach (var g in gen.GetComponentsInChildren<SpriteRenderer>(true).Where(s => s.name == "Glow" && Mathf.Abs(s.transform.position.x - 27.5f) < 0.2f).ToList()) Move(g.transform, new Vector2(29.5f, low + 3f));
            foreach (var t in Named(gen, "Rubble")) if (t.position.x > 21.5f) Remove(t);
            // 계단 칸 그림 (어두운 철판)
            for (int x = 22; x < c.room.W - 1; x++)
            {
                int depth = Mathf.Min(4, (x - 22) / 2 + 1);
                c.Block("StairPlate", new Vector2(x + 0.5f, f - depth - 0.05f), new Vector2(1f, 0.1f), new Color(0.32f, 0.34f, 0.37f), 1);
            }
            // "끊겨서 떨어진 전선들 표시하고, 전선 끝 혹은 중간에서 스파크 튀기기"
            float top = c.room.H - 1.2f;
            c.Cable("BrokenCable", new[] { new Vector2(3.2f, top), new Vector2(3.1f, f + 7f), new Vector2(3.3f, f + 4.2f) }, 0.12f, CableBlue, -3, new Vector2(3.3f, f + 4.2f));
            c.Cable("BrokenCable", new[] { new Vector2(4.0f, top), new Vector2(4.2f, f + 8.2f), new Vector2(4.9f, f + 7.7f), new Vector2(5.6f, f + 8.4f), new Vector2(5.8f, top) }, 0.1f, Cable, -3, new Vector2(4.9f, f + 7.75f));
            // "파이프들 추가 설치" (오른쪽 위)
            c.TiltPipe("CeilPipe", new Vector2(27.6f, f + 9.3f), 2.2f, 0.5f, 90f, PipePalette.Bodies[3], -6);
            c.TiltPipe("CeilPipe", new Vector2(30.0f, f + 8.3f), 5.0f, 0.55f, 0, PipePalette.Bodies[3], -6);
            c.TiltPipe("CeilPipe", new Vector2(31.9f, f + 9.3f), 2.2f, 0.5f, 90f, PipePalette.Bodies[3], -6);
            // "파이프 잔재들 바닥에 엄청 많이 배치해두기"
            var rnd = new System.Random(16);
            for (int i = 0; i < 9; i++)
            {
                float x = 0.8f + i * 2.2f + (float)rnd.NextDouble();
                if (x > 21f) break;
                c.TiltPipe("PipeScrap", new Vector2(x, f + 0.2f), 1.2f + (float)rnd.NextDouble() * 1.6f, 0.3f + (float)rnd.NextDouble() * 0.15f, (float)rnd.NextDouble() * 50f - 25f, PipePalette.Bodies[i % PipePalette.Bodies.Length], 2);
            }
        }

        static void M20(Ctx c, Transform gen, float f)
        {
            // 슬라이드 8: "바닥은 평평하지 않고, 쓰레기와 온갖 고물이 쌓여 마치 파도가 치는 듯 바닥을 울퉁불퉁히"
            c.TrashHeaps("TrashBack", 7.6f, c.room.W - 0.5f, f, 20, true, groundJunk: true);
            // "캡슐 비스듬하게 여기저기 배치(땅에 파묻힌 것 같은 이미지로)" (앞 더미가 아래를 덮는다)
            foreach (var (x, y, a) in new[] { (12.8f, f + 0.9f, 51f), (24.0f, f + 0.65f, -28f), (35.0f, f + 0.08f, 7f) })
            {
                var cap = c.Decor(new Vector2(x, y), Ctx.S("U_Capsule"), 3, 1f, "BuriedCapsule");
                cap.transform.rotation = Quaternion.Euler(0, 0, a);
            }
            c.TrashHeaps("TrashFront", 7.6f, c.room.W - 0.5f, f, 21, false);
        }

        static void M21(Ctx c, Transform gen, float f)
        {
            float top = c.room.H - 1.2f;
            // 슬라이드 9 ("M20 지하 처리소 2" = M21): 끊겨서 떨어진 전선들 + 스파크
            c.Cable("BrokenCable", new[] { new Vector2(1.25f, top), new Vector2(1.3f, f + 6f), new Vector2(1.2f, f + 2.4f) }, 0.12f, CableBlue, -3, new Vector2(1.2f, f + 2.4f));
            c.Cable("BrokenCable", new[] { new Vector2(2.3f, top), new Vector2(2.4f, f + 4.6f), new Vector2(3.2f, f + 3.8f), new Vector2(4.1f, f + 4.8f), new Vector2(4.2f, top) }, 0.1f, Cable, -3, new Vector2(3.2f, f + 3.9f));
            c.Cable("BrokenCable", new[] { new Vector2(26f, top), new Vector2(26.4f, f + 5.4f), new Vector2(29.2f, f + 4.4f), new Vector2(32.6f, f + 5.4f), new Vector2(32.8f, top) }, 0.12f, Cable, -3, new Vector2(29.2f, f + 4.5f));
            c.Cable("BrokenCable", new[] { new Vector2(28.8f, top), new Vector2(29.3f, f + 6.6f), new Vector2(31.6f, f + 5.3f), new Vector2(35f, f + 6.4f), new Vector2(35.3f, top) }, 0.1f, Cable, -3, new Vector2(31.6f, f + 5.4f));
            c.Cable("BrokenCable", new[] { new Vector2(44.2f, top), new Vector2(44.3f, f + 6f), new Vector2(44.2f, f + 3.1f) }, 0.12f, CableBlue, -3, new Vector2(44.2f, f + 3.1f));
            // 울퉁불퉁한 바닥
            c.TrashHeaps("TrashBack", 0.5f, c.room.W - 0.5f, f, 21, true);
            // "땅에서 솟아 벽과 연결된 파이프들도 몇 개 설치" (가로 파이프만 쓰던 쓰레기장 규칙보다 이 지시가 우선)
            c.TiltPipe("GroundPipe", new Vector2(27.6f, f + 1.6f), 3.2f, 0.55f, 90f, PipePalette.Bodies[3], -4);
            c.TiltPipe("GroundPipe", new Vector2(26.3f, f + 3.0f), 2.8f, 0.55f, 0, PipePalette.Bodies[3], -4);
            c.TiltPipe("GroundPipe", new Vector2(13.0f, f + 1.4f), 2.8f, 0.45f, 90f, PipePalette.Rust, -4);
            c.TiltPipe("GroundPipe", new Vector2(14.3f, f + 2.6f), 2.8f, 0.45f, 0, PipePalette.Rust, -4);
            c.TrashHeaps("TrashFront", 0.5f, c.room.W - 0.5f, f, 22, false);
        }

        static void M22(Ctx c, Transform gen, float f)
        {
            float top = c.room.H - 1.2f;
            // 슬라이드 10: 늘어진 전선 + 울퉁불퉁한 바닥
            c.Cable("BrokenCable", new[] { new Vector2(1.05f, top), new Vector2(1.1f, f + 5.4f), new Vector2(1.0f, f + 2.8f) }, 0.12f, CableBlue, -3, new Vector2(1.0f, f + 2.8f));
            c.Cable("BrokenCable", new[] { new Vector2(1.9f, top), new Vector2(2.1f, f + 5f), new Vector2(2.9f, f + 4.2f), new Vector2(3.8f, f + 5.2f), new Vector2(3.9f, top) }, 0.1f, Cable, -3, new Vector2(2.9f, f + 4.3f));
            c.Cable("BrokenCable", new[] { new Vector2(40.4f, top), new Vector2(40.5f, f + 6f), new Vector2(40.4f, f + 3.0f) }, 0.12f, CableBlue, -3, new Vector2(40.4f, f + 3.0f));
            c.TrashHeaps("TrashBack", 0.5f, c.room.W - 0.5f, f, 22, true);
            c.TrashHeaps("TrashFront", 0.5f, c.room.W - 0.5f, f, 23, false);
        }

        static void M17(Ctx c, Transform gen, float f)
        {
            // 슬라이드 11: "네모 말고, 물이 똑똑 흐르는 파이프로 교체 (배수 펌프)"
            foreach (var t in Named(gen, "DrainPump")) Remove(t);
            c.TiltPipe("DrainPipe", new Vector2(14.8f, f + 2.7f), 2.6f, 0.55f, 90f, PipePalette.Bodies[3], -3);
            c.TiltPipe("DrainPipe", new Vector2(15.4f, f + 1.45f), 1.4f, 0.55f, 0, PipePalette.Bodies[3], -3);
            c.Block("DrainMouth", new Vector2(16.05f, f + 1.3f), new Vector2(0.25f, 0.75f), new Color(0.12f, 0.12f, 0.13f), -2);
            var drip = c.Obj("Drip", new Vector2(16.05f, f + 0.9f)).AddComponent<Drip>();
            drip.floorY = f; drip.pixel = Ctx.P0("Tile_Pixel");
            c.Block("Puddle", new Vector2(16.05f, f + 0.03f), new Vector2(1.1f, 0.06f), new Color(0.35f, 0.5f, 0.65f, 0.6f), 1);
        }

        static void M49(Ctx c, Transform gen, float f)
        {
            // 슬라이드 12: 유리창 -> 철판 문 (steelWall 위에 문 이음매)
            SteelDoors(c, f, c.room.W);
            // "생존자 거처로 향하는 파이프 모양 (파이프 옆면이 아니라 정면)"
            foreach (var t in Named(gen, "WallPipeMouth")) Remove(t);
            var pipe = Named(gen, "Marker_pipe").FirstOrDefault();
            Vector2 at = pipe != null ? (Vector2)pipe.position : new Vector2(32.5f, f);
            PipeFront(c, "ShelterPipeFront", at + new Vector2(0, 1.15f), 2.3f);
            // 울퉁불퉁한 바닥
            c.TrashHeaps("TrashBack", 0.5f, c.room.W - 0.5f, f, 49, true);
            c.TrashHeaps("TrashFront", 0.5f, c.room.W - 0.5f, f, 50, false);
            // "거처 통로 파이프 기준 오른쪽 맵을 2/3 정도 길이로 축소": 칸·사건이 많아 진행 위험이 커서 이번에는 하지 않음 (보고서 BLOCKED)
        }

        /// <summary>정면에서 본 둥근 파이프 입구: 회색 테두리 + 검은 구멍 (픽셀 원).</summary>
        static void PipeFront(Ctx c, string name, Vector2 center, float d)
        {
            var root = c.Obj(name, center);
            for (float y = -d / 2f; y < d / 2f; y += 0.125f)
            {
                float hw = Mathf.Sqrt(Mathf.Max(0, d * d / 4f - y * y));
                c.Block("Rim", center + new Vector2(0, y + 0.0625f), new Vector2(hw * 2f, 0.13f), new Color(0.42f, 0.44f, 0.47f), -2, 0, root.transform);
                float hi = Mathf.Sqrt(Mathf.Max(0, (d * 0.42f) * (d * 0.42f) - y * y));
                if (hi > 0) c.Block("Hole", center + new Vector2(0, y + 0.0625f), new Vector2(hi * 2f, 0.13f), new Color(0.01f, 0.01f, 0.01f), -1, 0, root.transform);
            }
        }

        /// <summary>철판 벽 위의 문 모양 (슬라이드 12, 14 "철판 문으로 교체").</summary>
        static void SteelDoors(Ctx c, float f, float w)
        {
            for (float x = 4f; x < w - 3f; x += 9f)
            {
                c.Block("SteelDoor", new Vector2(x, f + 4f), new Vector2(2.6f, 4.6f), new Color(0.12f, 0.13f, 0.15f), -37);
                c.Block("SteelDoorSeam", new Vector2(x, f + 4f), new Vector2(0.06f, 4.4f), new Color(0.05f, 0.05f, 0.06f), -36);
                c.Block("SteelDoorTop", new Vector2(x, f + 6.35f), new Vector2(2.8f, 0.12f), new Color(0.24f, 0.26f, 0.28f), -36);
            }
        }

        static void M60(Ctx c, Transform gen, float f)
        {
            // 슬라이드 13: "파이프 조금 더 설치"
            c.TiltPipe("MorePipe", new Vector2(0.6f, f + 2.4f), 3.0f, 0.4f, 0, PipePalette.Rust, -3);
            c.TiltPipe("MorePipe", new Vector2(2.2f, f + 2.9f), 1.2f, 0.4f, 90f, PipePalette.Rust, -3);
            c.TiltPipe("MorePipe", new Vector2(16.9f, f + 1.2f), 4.4f, 0.45f, 0, PipePalette.Bodies[3], -3);
            c.TiltPipe("MorePipe", new Vector2(14.8f, f + 0.6f), 1.2f, 0.45f, 90f, PipePalette.Bodies[3], -3);
        }

        static void M50(Ctx c, Transform gen, float f)
        {
            float top = c.room.H - 1.2f;
            var grey = new Color(0.36f, 0.38f, 0.41f);
            // 슬라이드 14: "벽면의 유리창 제거하고 철판 문으로 교체"
            SteelDoors(c, f, c.room.W);
            // "발판은 빛나는 발판이 아니라 두꺼운 파이프로 (옆면의 갈색 파이프처럼 두꺼운 것으로)"
            foreach (var ow in gen.GetComponentsInChildren<OneWayPlatform>(true))
            {
                var sr = ow.GetComponent<SpriteRenderer>(); if (sr == null || !sr.enabled) continue;
                sr.enabled = false;
                var bc = ow.GetComponent<BoxCollider2D>();
                float w = bc != null ? bc.size.x : 2f;
                c.TiltPipe("PlatformPipe", (Vector2)ow.transform.position + new Vector2(0, -0.25f), w, 0.75f, 0, grey, -1);
            }
            // "바닥은 평평하지 않고, 쓰레기와 온갖 고물이 쌓여 마치 파도가 치는 듯"
            c.TrashHeaps("TrashBack", 0.5f, c.room.W - 7f, f, 50, true);
            c.TrashHeaps("TrashFront", 0.5f, c.room.W - 7f, f, 51, false);
            // "딛고 올라갈 수 있는 파이프들 추가": 바닥에서 위쪽 통로(높이 f+8)까지 1.6 간격 발판 (점프 높이 2.1 안쪽)
            PipeStep(c, "ClimbPipe", 13f, 16.5f, f + 1.6f, grey);
            PipeStep(c, "ClimbPipe", 16.5f, 20f, f + 3.2f, grey);
            PipeStep(c, "ClimbPipe", 20f, 23.5f, f + 4.8f, grey);
            PipeStep(c, "ClimbPipe", 23.5f, 27f, f + 6.4f, grey);
            c.TiltPipe("ClimbPipeRiser", new Vector2(23.4f, f + 2.4f), 4.8f, 0.9f, 90f, grey, -2);
            // "늘어진 전선들도 추가"
            c.Cable("HangCable", new[] { new Vector2(0.6f, top), new Vector2(1.2f, f + 10.6f), new Vector2(3.0f, f + 9.6f), new Vector2(5.2f, f + 10.8f), new Vector2(5.8f, top) }, 0.12f, Cable, -3, new Vector2(3.0f, f + 9.7f));
            c.Cable("HangCable", new[] { new Vector2(2.3f, top), new Vector2(3.0f, f + 11.6f), new Vector2(5.0f, f + 10.8f), new Vector2(7.5f, f + 12f), new Vector2(7.7f, top) }, 0.1f, Cable, -3);
            c.Cable("HangCable", new[] { new Vector2(53.1f, top), new Vector2(53.8f, f + 11.2f), new Vector2(55.8f, f + 10.4f), new Vector2(58.3f, f + 11.6f), new Vector2(58.5f, top) }, 0.12f, Cable, -3, new Vector2(55.8f, f + 10.5f));
            // "전선이 파이프에서 늘어져 스파크가 튀기고 있어 루가 이곳을 통해 위로 이동 가능" / "모니터링 실로 이어지는 전선은 이렇게 생김"
            foreach (var lr in gen.GetComponentsInChildren<LineRenderer>(true).Where(l => l.name.StartsWith("Cable_M50")))
            {
                lr.startWidth = lr.endWidth = 0.16f; lr.startColor = lr.endColor = new Color(0.92f, 0.78f, 0.45f);
                int n = lr.positionCount;
                for (int i = 1; i < n - 1; i++) c.Sparks(lr.GetPosition(i), null, 0.22f);
            }
            // "루가 전기 신호를 주어 분쇄기 작동에 성공하면 이 이빨이 아래로 내려와 포식자를 씹어먹게 됨" (분쇄기 위 이빨, k_grind_done 에 내려온다)
            var grinder = Named(gen, "Grinder").FirstOrDefault();
            if (grinder != null)
            {
                float gx = grinder.position.x, gTop = f + 8.6f;
                var teeth = c.Obj("GrinderTeeth", new Vector2(gx, gTop));
                for (int i = 0; i < 9; i++)
                    c.Block("Tooth", new Vector2(gx - 2.6f + i * 0.65f, gTop - 0.3f), new Vector2(0.42f, 0.42f), new Color(0.72f, 0.74f, 0.78f), -4, 45f, teeth.transform);
                c.Block("TeethBar", new Vector2(gx, gTop), new Vector2(6f, 0.35f), new Color(0.3f, 0.31f, 0.33f), -4, 0, teeth.transform);
                var mover = teeth.AddComponent<TeethDrop>(); mover.flag = "k_grind_done"; mover.drop = 3.4f;
            }
        }

        static void M51(Ctx c, Transform gen, float f)
        {
            // 슬라이드 15: "아래쪽에 있는 모니터 3개는 삭제" / "여기 있는 4대의 모니터는 불이 들어와 있어야 해"
            foreach (var t in Named(gen, "ControlMon")) Remove(t);
            foreach (var t in Named(gen, "ControlMonTop"))
            {
                var fs = t.GetComponent<FrameSet>(); if (fs != null) fs.Show(Mathf.Min(1, fs.frames != null ? fs.frames.Length - 1 : 0));
                c.Glow((Vector2)t.position + new Vector2(0, 0.4f), 1.1f, new Color(0.7f, 0.9f, 1f, 0.16f), 41, t, true);
            }
            // "모니터링 컴퓨터 모양 이렇게 바꿔"
            foreach (var t in Named(gen, "Console")) Remove(t);
            Console2(c, "MonitorConsole", 2.2f, 9.6f, f);
        }

        static void M27(Ctx c, Transform gen, float f)
        {
            // 슬라이드 18: "철창 뒤에 원근법 때문에 살짝 어두워진 철창 하나 더 놓고 여기도 사람 가둬둬"
            var bars = Named(gen, "CellBars").ToList();
            foreach (var b in bars)
            {
                var back = c.Frames(new Vector2(b.position.x + 1.9f, f + 0.15f), Ctx.SF("U_CellBars"), 13, "CellBarsBack");
                back.transform.localScale = new Vector3(1.3f, 1.3f, 1);
                foreach (var sr in back.GetComponentsInChildren<SpriteRenderer>()) sr.color = new Color(0.5f, 0.5f, 0.55f);
                var art = AssetDatabase.LoadAssetAtPath<CharacterArt>("Assets/Game/Data/Art/Art_" + (Mathf.RoundToInt(b.position.x) % 2 == 0 ? "survivorA" : "survivorB") + ".asset");
                if (art != null && art.defaultSprite != null)
                {
                    var who = c.Decor(new Vector2(b.position.x + 1.9f, f + 0.15f), art.defaultSprite, 12, 0.9f, "HeldBack");
                    foreach (var sr in who.GetComponentsInChildren<SpriteRenderer>()) sr.color = new Color(0.32f, 0.3f, 0.34f);
                }
            }
            // "책장 같은 걸 숨기 위한 에셋으로 두지 말고 박스를 여러 개 둬"
            var crate = Ctx.S("S_Crate"); var crateS = Ctx.S("S_CrateS"); var crateT = Ctx.S("S_CrateTall");
            foreach (var hc in gen.GetComponentsInChildren<HideSpot>(true))
            {
                var sr = hc.GetComponent<SpriteRenderer>(); if (sr == null) continue;
                if (crateT != null) sr.sprite = crateT;
                var x = hc.transform.position.x;
                if (crateS != null) c.Decor(new Vector2(x - 1.2f, f), crateS, -2, 1, "CrateExtra");
                if (crate != null && x > 50f) c.Decor(new Vector2(x - 2.1f, f), crate, -2, 1, "CrateExtra");
            }
        }

        static void M28(Ctx c, Transform gen, float f)
        {
            // 슬라이드 19: "메이린 등장 씬에 생기는 크랙 효과" (바늘이 꽂힐 때 m28_glass_cracked)
            var crack = Crack(c, "GlassCrack", new Vector2(8.7f, f + 9.0f), 6.5f, -5);
            c.FlagSwitch("GlassCrack", "m28_glass_cracked", new[] { crack });
            // "아래쪽 유리를 철판으로 바꾸고, 그 위에 길게 유리판을 배치" (아래 철판은 steelWall, 위 유리는 기존 GlassWall)
        }

        static void M61(Ctx c, Transform gen, float f)
        {
            // 슬라이드 20: "벽면에 난간 설치" (계단 코를 따라 0.9 위)
            var pts = new List<Vector2>();
            for (int i = 0; i <= 9; i++) pts.Add(new Vector2(4.2f + i, f + 1f + i + 0.95f));
            pts.Add(new Vector2(15.8f, f + 10.95f));
            c.Cable("Handrail", pts.ToArray(), 0.12f, new Color(0.05f, 0.05f, 0.06f), 2);
            for (int i = 0; i <= 9; i++) c.Block("RailPost", new Vector2(4.6f + i, f + 1f + i + 0.5f), new Vector2(0.07f, 0.9f), new Color(0.05f, 0.05f, 0.06f), 2);
        }

        static void M31(Ctx c, Transform gen, float f)
        {
            float top = c.room.H - 1.2f;
            // 슬라이드 21: "기존 모니터 삭제 후, 제시한 모양과 같은 모니터 설치" / "컴퓨터 모니터 뒤로 유리 깨진 모양 필수"
            foreach (var t in Named(gen, "ObsMon")) Remove(t);
            Crack(c, "BrokenGlass", new Vector2(8.8f, f + 3.0f), 5.0f, -12);
            HangingMonitor(c, "ObsMonitorL", new Vector2(4.1f, f + 4.4f), new Vector2(3.6f, 2.6f), -3f, top, -1, true);
            HangingMonitor(c, "ObsMonitorR", new Vector2(13.9f, f + 4.6f), new Vector2(3.6f, 2.6f), 3f, top, 1, true);
            // "기존 컴퓨터 삭제 후, 제시한 모양과 같은 컴퓨터 설치 (루가 신호도 끄고, 백업된 파일 보는 상호작용하는 컴퓨터)": 조사 기능은 그대로, 그림만 바꾼다
            foreach (var t in Named(gen, "MonitorRig")) Remove(t);
            Console2(c, "ObsConsole", 5.3f, 12.3f, f);
        }

        static void M33(Ctx c, Transform gen, float f)
        {
            float top = c.room.H - 1.2f;
            // 슬라이드 22: "기존 벽 뒤의 모니터 삭제 후 다음과 같은 모니터들 벽면에 설치" (밝은 화면 격자)
            foreach (var t in Named(gen, "WallMon")) Remove(t);
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 5; col++)
                    c.Block("WallScreen", new Vector2(1.6f + col * 2.75f, f + 3.6f + row * 2.7f), new Vector2(2.45f, 2.4f), new Color(0.73f, 0.84f, 0.93f), -30);
            c.Block("WallScreenFrame", new Vector2(7.1f, f + 6.3f), new Vector2(14.3f, 8.3f), new Color(0.02f, 0.02f, 0.03f), -31);
            // "기존 모니터 삭제 후, 제시한 모양과 같은 모니터 설치"
            HangingMonitor(c, "ResearchMonitorL", new Vector2(3.6f, f + 6.0f), new Vector2(3.4f, 2.4f), -3f, top, -1, true);
            HangingMonitor(c, "ResearchMonitorR", new Vector2(10.6f, f + 6.1f), new Vector2(3.4f, 2.4f), 3f, top, 1, true);
            // "모니터 뒤에 전선들 있음"
            c.Cable("MonitorCable", new[] { new Vector2(3.6f, f + 3.4f), new Vector2(3.9f, f + 2.3f), new Vector2(4.7f, f + 1.3f) }, 0.12f, Cable, -11);
            c.Cable("MonitorCable", new[] { new Vector2(10.3f, f + 3.4f), new Vector2(10.1f, f + 2.3f), new Vector2(9.3f, f + 1.3f) }, 0.12f, Cable, -11);
            // "기존 컴퓨터 삭제 후, 제시한 모양과 같은 컴퓨터 설치" (조사 기능 m33_monitor 는 그대로)
            Console2(c, "ResearchConsole", 4.0f, 11.1f, f);
            Move(Named(gen, "Inspect_m33_monitor").FirstOrDefault(), new Vector2(7.6f, f));
            // "테이블 겸용 탁자. 여기에서 상호작용 가능" (기존 책상 조사 r_desk 를 왼쪽 탁자로)
            foreach (var t in Named(gen, "Desk")) Remove(t);
            foreach (var t in Named(gen, "ExamTable")) Remove(t);
            c.Block("Table", new Vector2(2.7f, f + 0.75f), new Vector2(2.8f, 0.2f), new Color(0.13f, 0.13f, 0.15f), -2);
            foreach (var lx in new[] { 1.5f, 3.9f }) c.Block("TableLeg", new Vector2(lx, f + 0.35f), new Vector2(0.15f, 0.7f), new Color(0.13f, 0.13f, 0.15f), -2);
            Move(Named(gen, "Inspect_m33_desk").FirstOrDefault(), new Vector2(2.7f, f));
            // "회색 캐비넷들. 여기서 간부 정보 대략 열람 가능" (기존 서류철 조사 r_files 를 캐비닛으로)
            for (int i = 0; i < 3; i++)
            {
                c.Block("Cabinet", new Vector2(11.4f + i * 1.0f, f + 1.2f), new Vector2(0.95f, 2.4f), new Color(0.13f, 0.13f, 0.14f), -2);
                c.Block("CabinetSeam", new Vector2(11.4f + i * 1.0f, f + 1.6f), new Vector2(0.8f, 0.05f), new Color(0.25f, 0.25f, 0.27f), -1);
            }
            Move(Named(gen, "Inspect_m33_files").FirstOrDefault(), new Vector2(12.4f, f));
        }

        static void M54(Ctx c, Transform gen, float f)
        {
            // 슬라이드 23: "나무와 배경도 이렇게 배치하기" (PPT 의 나무 그림은 워터마크가 있는 외부 이미지라 쓰지 않고, 기존 나무 블록을 그 자리에)
            foreach (var t in Named(gen, "Tree")) Remove(t);
            Forest(c, f, new[] { 2.0f, 5.6f, 22.0f, 25.3f, 28.6f }, new[] { 0.5f, 3.5f, 6.8f, 18.6f, 21.6f, 24.6f, 27.6f });
            c.Block("ForestBack", new Vector2(c.room.W / 2f, f + 6f), new Vector2(c.room.W + 6f, 12f), new Color(0.35f, 0.5f, 0.4f), -60);
        }

        static void M62(Ctx c, Transform gen, float f)
        {
            // 슬라이드 24: 나무·풀숲 배치, "나무 막대 풀숲 앞으로 이동시키고, 여기서 상호작용. 이 틈새로 사라지기"
            foreach (var t in Named(gen, "PosterTree")) { t.position = new Vector3(t.position.x, t.position.y, t.position.z); foreach (var sr in t.GetComponents<SpriteRenderer>()) sr.sortingOrder = 6; }
            Forest(c, f, new[] { 3.3f, 8.5f, 12.4f, 16.6f, 27.3f }, new[] { 1.2f, 5.3f, 9.4f, 13.4f, 17.6f, 21.9f, 25.8f, 29.2f });
            c.Block("ForestBack", new Vector2(c.room.W / 2f, f + 6f), new Vector2(c.room.W + 6f, 12f), new Color(0.35f, 0.5f, 0.4f), -60);
        }

        /// <summary>숲: 나무(줄기+잎 덩어리)와 앞쪽 풀숲. 기존 Tree/Leaves 블록과 같은 방식 (그림 자리).</summary>
        static void Forest(Ctx c, float f, float[] trees, float[] bushes)
        {
            foreach (var x in trees)
            {
                c.Block("Trunk", new Vector2(x, f + 2.2f), new Vector2(0.6f, 4.4f), new Color(0.36f, 0.22f, 0.14f), -8);
                c.Block("Canopy", new Vector2(x, f + 5.6f), new Vector2(4.2f, 3.4f), new Color(0.15f, 0.36f, 0.27f), -9);
                c.Block("CanopyDark", new Vector2(x - 0.9f, f + 5.2f), new Vector2(2.4f, 2.2f), new Color(0.1f, 0.27f, 0.2f), -9);
            }
            foreach (var x in bushes)
                c.Block("Bush", new Vector2(x, f + 0.8f), new Vector2(3.4f, 1.6f), new Color(0.43f, 0.72f, 0.64f), -6);
        }

        static void M55(Ctx c, Transform gen, float f)
        {
            // 슬라이드 25 (라벨은 M65, 내용은 라비엘의 집 M55): "문 위에 나무 벽 설치"
            c.Block("WoodWallAboveDoor", new Vector2(13.2f, f + 6.3f), new Vector2(1.25f, 8.6f), new Color(0.45f, 0.3f, 0.2f), -3);
            // "바닥을 나무 바닥이 아니라 루의 회상 때 나왔던 땅으로" (집 밖 x 13.8 부터)
            float w = c.room.W - 13.8f;
            c.Block("ForestGround", new Vector2(13.8f + w / 2f, f - 2.5f), new Vector2(w, 5f), new Color(0.28f, 0.26f, 0.32f), 1);
            c.Block("ForestGroundTop", new Vector2(13.8f + w / 2f, f - 0.18f), new Vector2(w, 0.36f), new Color(0.45f, 0.43f, 0.4f), 2);
            // "가구 배치 위와 같이 수정 테이블 옆에 의자 하나만 놔두기"
            var chair = Ctx.P0("Prop_Chair");
            if (chair != null) c.Decor(new Vector2(9.9f, f), chair, -2, 1, "Chair");
            else { c.Block("Chair", new Vector2(9.9f, f + 0.4f), new Vector2(0.5f, 0.8f), new Color(0.4f, 0.27f, 0.17f), -2); c.Block("ChairBack", new Vector2(10.12f, f + 0.9f), new Vector2(0.08f, 1.0f), new Color(0.4f, 0.27f, 0.17f), -2); }
        }

        static void M59(Ctx c, Transform gen, float f, bool upper)
        {
            // 슬라이드 26 (M59) / 27 (M57 "이전에 나왔던 맵 그대로 활용하되 검은 네모만 추가, 불이 들어왔던 것도 꺼지게 회색 처리")
            var shaft = Named(gen, "U_LiftShaft").FirstOrDefault() ?? gen.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(s => s.sprite != null && s.sprite.name.StartsWith("U_LiftShaft"))?.transform;
            float sx = shaft != null ? shaft.position.x : (upper ? 26f : 20.5f);
            float hTop = c.room.H - 0.6f;
            // "승강기 양 옆, 위에 이런 식으로 벽? 설치해두기"
            c.Block("ShaftWallL", new Vector2(sx - 3.2f, (f + hTop) / 2f), new Vector2(1.7f, hTop - f), Steel, -15);
            c.Block("ShaftWallR", new Vector2(sx + 3.2f, (f + hTop) / 2f), new Vector2(1.7f, hTop - f), Steel, -15);
            c.Block("ShaftHeader", new Vector2(sx, hTop - 1.6f), new Vector2(5.3f, 1.4f), Steel, -15);
            // 신호등 (승강기 왼쪽 벽): M59 빨강·노랑, M57 은 꺼진 회색
            c.Block("SignalPanel", new Vector2(sx - 2.9f, f + 1.5f), new Vector2(0.9f, 2.9f), new Color(0.08f, 0.08f, 0.09f), -14);
            c.Block("SignalA", new Vector2(sx - 2.9f, f + 2.2f), new Vector2(0.45f, 0.45f), upper ? new Color(0.35f, 0.35f, 0.37f) : new Color(1f, 0.1f, 0.1f), -13, 45f);
            c.Block("SignalB", new Vector2(sx - 2.9f, f + 1.3f), new Vector2(0.45f, 0.45f), upper ? new Color(0.35f, 0.35f, 0.37f) : new Color(1f, 0.92f, 0.1f), -13, 45f);
            if (upper)
            {
                c.Block("ShaftOpening", new Vector2(sx, f + 1.6f), new Vector2(2.6f, 3.2f), new Color(0.04f, 0.04f, 0.04f), -12);
            }
            else if (shaft != null)
            {
                // 바닥 아래로 이어지는 승강로 (PreBuild 에서 채움 칸을 비웠다)
                var below = c.Decor(new Vector2(sx, 0f), shaft.GetComponent<SpriteRenderer>().sprite, -20, 1f, "LiftShaftBelow");
                below.transform.localScale = new Vector3(shaft.localScale.x, 1.0f, 1);
            }
        }

        static void M65(Ctx c, Transform gen, float f)
        {
            // 슬라이드 28: "바닥 없애기" (발 딛는 충돌은 남기고 그림만), "아래쪽 철판들도 위에 것처럼 세로로 된 거 넣어주기"
            foreach (var sr in gen.GetComponentsInChildren<SpriteRenderer>(true).Where(s => s.name == "Solid" && s.transform.position.y < f && s.bounds.size.x > 3f).ToList()) sr.enabled = false;
            foreach (var t in gen.GetComponentsInChildren<Transform>(true).Where(t => t.name == "SolidTop" && t.position.y < f + 0.1f).ToList()) Remove(t);
            for (int i = 0; i < 4; i++) c.Block("ShaftBarLow", new Vector2(3.9f + i * 0.4f, f / 2f), new Vector2(0.12f, f), new Color(0.35f, 0.36f, 0.4f), -4);
            for (int j = 1; j <= Mathf.FloorToInt(f / 2f); j++) c.Block("ShaftRungLow", new Vector2(4.5f, f - j * 2f), new Vector2(1.6f, 0.12f), new Color(0.3f, 0.31f, 0.35f), -4);
            c.Block("ShaftDark", new Vector2(c.room.W / 2f, f / 2f), new Vector2(c.room.W, f), new Color(0.03f, 0.03f, 0.04f), -5);
        }

        static void M40(Ctx c, Transform gen)
        {
            // 슬라이드 29: "기존 맵에 회로 모양 추가"
            float H = c.room.H;
            c.Circuit("CircuitL1", new[] { new Vector2(2.0f, H - 0.2f), new Vector2(2.0f, 8.5f), new Vector2(1.0f, 8.5f), new Vector2(1.0f, 5.2f) }, -30);
            c.Circuit("CircuitL2", new[] { new Vector2(2.0f, 9.6f), new Vector2(3.0f, 9.6f), new Vector2(3.0f, 6.6f) }, -30);
            c.Circuit("CircuitR1", new[] { new Vector2(19.0f, H - 0.2f), new Vector2(19.0f, 10.4f), new Vector2(18.0f, 10.4f), new Vector2(18.0f, 7.0f) }, -30, false);
            c.Circuit("CircuitR2", new[] { new Vector2(19.2f, 6.2f), new Vector2(19.2f, 3.2f), new Vector2(18.2f, 3.2f), new Vector2(18.2f, 0.2f) }, -30, false);
            c.Circuit("CircuitR3", new[] { new Vector2(18.7f, 2.4f), new Vector2(18.7f, 1.4f), new Vector2(19.2f, 1.4f), new Vector2(19.2f, 0.2f) }, -30, false);
        }

        static void M44(Ctx c, Transform gen, float f)
        {
            // 슬라이드 30: "바닥에 있는 이상한 모양들 전부 제거 후 모니터 설치. 여기서 루가 추후에 튀어나옴" (BurningComputer 의 자리와 사건은 그대로, 그림만)
            foreach (var t in Named(gen, "BurningComputer")) HideSprite(t);
            Console2(c, "FinalConsole", 2.9f, 12.0f, f, -3);
            c.Block("ServerRack", new Vector2(2.2f, f + 2.0f), new Vector2(1.4f, 4.0f), new Color(0.12f, 0.13f, 0.15f), -4);
            for (int i = 0; i < 6; i++) c.Block("RackLight", new Vector2(2.2f, f + 0.6f + i * 0.55f), new Vector2(1.0f, 0.06f), new Color(0.3f, 0.7f, 0.55f), -3);
        }

        static void M46(Ctx c, Transform gen, float f)
        {
            // 슬라이드 31: "그림처럼 수많은 파이프들 설치하기" (무너진 큰 파이프들), "늘어진 전선 그리기 (여기서 스파크 엄청나게 튀어야 함)"
            var dark = new Color(0.06f, 0.06f, 0.08f);
            foreach (var (x, y, len, th, a) in new[] {
                (4.5f, f + 5.8f, 8.5f, 1.4f, 20f), (12.6f, f + 6.6f, 9.0f, 1.3f, -22f), (8.4f, f + 4.4f, 9.6f, 1.0f, -12f), (14.9f, f + 2.7f, 8.0f, 1.3f, 30f),
                (2.8f, f + 1.6f, 6.5f, 1.4f, 70f), (16.6f, f + 4.4f, 6.0f, 1.1f, -55f), (6.5f, f + 7.6f, 7.5f, 0.9f, -8f), (10.8f, f + 1.2f, 6.0f, 0.8f, 15f) })
                c.TiltPipe("CrushedPipe", new Vector2(x, y), len, th, a, dark, 30);
            var cable = c.Cable("SparkCable", new[] { new Vector2(10.0f, f + 5.4f), new Vector2(10.1f, f + 2.6f), new Vector2(10.4f, f + 1.0f), new Vector2(11.4f, f + 0.9f), new Vector2(12.6f, f + 0.25f), new Vector2(13.6f, f + 0.2f) }, 0.12f, new Color(0.72f, 0.55f, 0.38f), 31);
            for (int i = 0; i < 5; i++) c.Sparks(cable.GetPosition(Mathf.Min(cable.positionCount - 1, 6 + i * 7)), null, 0.45f);
            c.Sparks(new Vector2(13.6f, f + 0.3f), null, 0.6f);
        }
    }
}
