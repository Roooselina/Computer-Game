using System.Collections.Generic;
using UnityEngine;

namespace EW.EditorTools
{
    /// <summary>
    /// 2026-11-27 4차 5번: 지하 쓰레기 처리소 맵의 파이프 장식. 모두 가로로 놓는다.
    /// 꺾이는 곳은 1칸 이내의 짧은 연결 조각으로 계단처럼 어긋나게 이어 "길고 중간에 꺾인 파이프"로 만든다.
    /// 굵기가 다른 파이프를 뒤(시차 이동)·가운데·앞(시차 이동) 레이어에 겹치고, 이음 플랜지, 밸브 휠, 가는 보조 배관을 섞는다.
    /// 색은 EW.PipePalette 한 곳에서 가져온다. 맵 id 로 난수 씨앗을 정해 맵마다 배치가 다르다.
    /// 색 블록(Tile_Pixel)으로 만든 임시 그림이다 (그림 목록: 가로 파이프 타일, 플랜지, 밸브).
    /// 오브젝트 이름: DecoPipe_H(가로 몸통), DecoPipe_J(꺾임 연결, 높이 1 이하), DecoPipe_F(플랜지), DecoPipe_V(밸브), DecoPipe_R(윤곽), DecoPipe_C(매단 사슬).
    /// </summary>
    public static partial class EWRooms
    {
        public const float PipeJointMax = 1.0f;
        /// <summary>맵 id 로 정하는 씨앗 (실행마다 같은 배치. string.GetHashCode 는 실행마다 달라질 수 있어 쓰지 않는다).</summary>
        static int Seed(string id) { int h = 17; foreach (char ch in id) h = h * 31 + ch; return h & 0x7fffffff; }

        static GameObject PipeBlock(Ctx c, Transform parent, string name, Vector2 center, Vector2 size, Color col, int order, float rotZ = 0f)
        {
            var px = Ctx.P0("Tile_Pixel"); float s = px != null ? px.bounds.size.x : 0.125f;
            var go = c.Obj(name, center, parent);
            var sr = c.Sprite(go, px, order); sr.color = col;
            go.transform.localScale = new Vector3(size.x / s, size.y / s, 1);
            if (rotZ != 0) go.transform.localRotation = Quaternion.Euler(0, 0, rotZ);
            return go;
        }

        static Transform PipeGroup(Ctx c, string name, float follow)
        {
            var go = c.Obj(name, c.Ref);
            if (Mathf.Abs(follow) > 0.001f) { var px = go.AddComponent<Parallax>(); px.follow = follow; px.reference = c.Ref; px.vertical = 0.5f; }
            return go.transform;
        }

        /// <summary>
        /// 가로 파이프 한 줄: x0 에서 x1 까지 몸통을 잇고, bends 면 중간에 계단처럼 위아래로 어긋난다 (연결 조각 높이 1 이하).
        /// 플랜지를 일정하지 않은 간격으로, 가끔 밸브 휠을 단다. 월드 좌표 기준 (부모의 위치는 c.Ref).
        /// </summary>
        static void PipeRun(Ctx c, Transform parent, float x0, float x1, float y, float thick, Color col, int order, System.Random rng, bool bends, bool details)
        {
            Color flange = PipePalette.Shade(col, PipePalette.FlangeShade);
            Color rim = PipePalette.Lift(col, PipePalette.RimLift);
            float x = x0, cy = y;
            while (x < x1 - 0.01f)
            {
                float len = bends ? Mathf.Lerp(3.5f, 9f, (float)rng.NextDouble()) : x1 - x0;
                float xe = Mathf.Min(x1, x + len);
                if (x1 - xe < 1.5f) xe = x1;
                PipeBlock(c, parent, "DecoPipe_H", new Vector2((x + xe) / 2f, cy), new Vector2(xe - x, thick), col, order);
                PipeBlock(c, parent, "DecoPipe_R", new Vector2((x + xe) / 2f, cy + thick * 0.32f), new Vector2(xe - x, Mathf.Max(0.04f, thick * 0.12f)), rim, order + 1);
                if (details)
                {
                    for (float fx = x + Mathf.Lerp(1.2f, 2.6f, (float)rng.NextDouble()); fx < xe - 0.6f; fx += Mathf.Lerp(2.2f, 4.8f, (float)rng.NextDouble()))
                    {
                        PipeBlock(c, parent, "DecoPipe_F", new Vector2(fx, cy), new Vector2(Mathf.Max(0.1f, thick * 0.3f), thick * 1.35f), flange, order + 2);
                        if (rng.NextDouble() < 0.18 && thick >= 0.3f)
                        {
                            // 밸브 휠: 짧은 줄기 + 기울인 네모 바퀴 + 가운데 축
                            float wx = fx + 0.7f, top = cy + thick / 2f;
                            PipeBlock(c, parent, "DecoPipe_V", new Vector2(wx, top + 0.14f), new Vector2(0.08f, 0.28f), flange, order + 2);
                            PipeBlock(c, parent, "DecoPipe_V", new Vector2(wx, top + 0.36f), new Vector2(0.34f, 0.34f), PipePalette.Valve, order + 3, 45f);
                            PipeBlock(c, parent, "DecoPipe_V", new Vector2(wx, top + 0.36f), new Vector2(0.12f, 0.12f), PipePalette.Shade(PipePalette.Valve, 0.6f), order + 4);
                        }
                    }
                }
                if (xe >= x1) break;
                // 꺾임: 계단처럼 어긋나게 (연결 조각은 1칸 이내)
                float maxStep = Mathf.Max(0.2f, PipeJointMax - thick);
                float dy = Mathf.Lerp(0.25f, maxStep, (float)rng.NextDouble()) * (rng.NextDouble() < 0.5 ? -1 : 1);
                float ny = cy + dy;
                float jh = Mathf.Abs(dy) + thick;
                PipeBlock(c, parent, "DecoPipe_J", new Vector2(xe, (cy + ny) / 2f), new Vector2(thick * 1.05f, Mathf.Min(PipeJointMax, jh)), PipePalette.Shade(col, 0.9f), order + 1);
                if (details) PipeBlock(c, parent, "DecoPipe_F", new Vector2(xe, ny), new Vector2(thick * 1.3f, Mathf.Max(0.08f, thick * 0.22f)), flange, order + 2);
                cy = ny; x = xe;
            }
        }

        /// <summary>
        /// 맵 하나의 파이프 장식. 뒤 레이어(시차 0.06, 굵은 관 2~3줄), 가운데(시차 없음, 보통 굵기와 가는 보조 배관), 앞(시차 -0.12, 천장 가까이 한 줄).
        /// yLo~yHi 는 장식을 깔 높이 범위 (월드 좌표). 진행 대상(문, 조사 지점)보다 어둡다.
        /// </summary>
        static void Pipes(Ctx c, string mapId, float yLo, float yHi, int backRuns = 3, int midRuns = 3, bool front = true)
        {
            var rng = new System.Random(Seed(mapId));
            // 연구소 공용 레이어의 앞쪽 가로 파이프 띠도 쓰레기 처리소에서는 어두운 팔레트로
            var fore = c.root.Find("ForePipe"); if (fore != null && fore.GetComponent<SpriteRenderer>() != null) fore.GetComponent<SpriteRenderer>().color = PipePalette.Shade(PipePalette.Lift(PipePalette.Slate, 0.25f), 0.9f);
            float x0 = -2f, x1 = c.room.W + 2f;
            var colors = PipePalette.Bodies;
            var back = PipeGroup(c, "DecoPipes_Back", 0.06f);
            for (int i = 0; i < backRuns; i++)
            {
                float y = Mathf.Lerp(yLo + 0.6f, yHi, (i + (float)rng.NextDouble() * 0.6f) / Mathf.Max(1, backRuns));
                float thick = Mathf.Lerp(0.45f, 0.75f, (float)rng.NextDouble());
                PipeRun(c, back, x0, x1, y, thick, PipePalette.Shade(colors[rng.Next(colors.Length)], PipePalette.BackShade), -33, rng, true, true);
            }
            var mid = PipeGroup(c, "DecoPipes_Mid", 0f);
            for (int i = 0; i < midRuns; i++)
            {
                float y = Mathf.Lerp(yLo, yHi - 0.5f, (i + (float)rng.NextDouble() * 0.7f) / Mathf.Max(1, midRuns));
                float thick = Mathf.Lerp(0.22f, 0.42f, (float)rng.NextDouble());
                float a = Mathf.Lerp(x0, c.room.W * 0.4f, (float)rng.NextDouble()), b = Mathf.Min(x1, a + Mathf.Lerp(8f, 26f, (float)rng.NextDouble()));
                var col = colors[rng.Next(colors.Length)];
                PipeRun(c, mid, a, b, y, thick, col, -24, rng, true, true);
                // 가는 보조 배관 (나란히)
                PipeRun(c, mid, a + 0.8f, b - 0.8f, y + thick / 2f + 0.16f, Mathf.Lerp(0.08f, 0.12f, (float)rng.NextDouble()), PipePalette.Shade(col, 0.85f), -25, rng, rng.NextDouble() < 0.5, false);
            }
            if (front)
            {
                var fr = PipeGroup(c, "DecoPipes_Front", -0.12f);
                PipeRun(c, fr, x0 - 4f, x1 + 4f, yHi + 0.9f, Mathf.Lerp(0.3f, 0.5f, (float)rng.NextDouble()), PipePalette.Shade(colors[rng.Next(colors.Length)], PipePalette.FrontShade), 58, rng, true, true);
            }
        }

        /// <summary>
        /// 가로 파이프 입구 (008 이나 F 가 드나드는 파이프, 벽면 파이프). dirOut 쪽 끝이 열려 있다 (검은 구멍 + 테두리).
        /// </summary>
        static GameObject PipeMouth(Ctx c, string name, Vector2 mouth, int dirOut, float len, float thick, Color col, int order = -3)
        {
            var root = c.Obj(name, mouth);
            var t = root.transform;
            float cx = -dirOut * len / 2f;
            PipeBlock(c, t, "DecoPipe_H", (Vector2)t.position + new Vector2(cx, 0), new Vector2(len, thick), col, order);
            PipeBlock(c, t, "DecoPipe_R", (Vector2)t.position + new Vector2(cx, thick * 0.32f), new Vector2(len, Mathf.Max(0.05f, thick * 0.12f)), PipePalette.Lift(col, PipePalette.RimLift), order + 1);
            PipeBlock(c, t, "DecoPipe_F", (Vector2)t.position + new Vector2(-dirOut * 0.08f, 0), new Vector2(0.18f, thick * 1.25f), PipePalette.Shade(col, PipePalette.FlangeShade), order + 2);
            PipeBlock(c, t, "PipeHole", (Vector2)t.position + new Vector2(dirOut * 0.01f, 0), new Vector2(0.1f, thick * 0.8f), new Color(0.01f, 0.01f, 0.015f), order + 3);
            return root;
        }

        /// <summary>천장에 짧은 사슬로 매단 가로 파이프 (떨어뜨리는 파이프). 부모 이름이 name 이고 회전 중심이 파이프 가운데.</summary>
        static GameObject HangingHPipe(Ctx c, string name, Vector2 center, float len, float thick, Color col, int order = -3)
        {
            var root = c.Obj(name, center);
            var t = root.transform;
            PipeBlock(c, t, "DecoPipe_H", (Vector2)t.position + Vector2.zero, new Vector2(len, thick), col, order);
            PipeBlock(c, t, "DecoPipe_R", (Vector2)t.position + new Vector2(0, thick * 0.32f), new Vector2(len, Mathf.Max(0.05f, thick * 0.12f)), PipePalette.Lift(col, PipePalette.RimLift), order + 1);
            foreach (var fx in new[] { -len / 2f + 0.1f, len / 2f - 0.1f }) PipeBlock(c, t, "DecoPipe_F", (Vector2)t.position + new Vector2(fx, 0), new Vector2(0.14f, thick * 1.3f), PipePalette.Shade(col, PipePalette.FlangeShade), order + 2);
            foreach (var cx in new[] { -len * 0.3f, len * 0.3f }) PipeBlock(c, t, "DecoPipe_C", (Vector2)t.position + new Vector2(cx, thick / 2f + 0.35f), new Vector2(0.05f, 0.7f), new Color(0.1f, 0.1f, 0.11f), order - 1);
            return root;
        }

        /// <summary>바닥에 눕혀 쌓은 가로 파이프 (숨는 곳 가림막).</summary>
        static GameObject PipePile(Ctx c, string name, Vector2 bottomCenter, float len, int count, float thick, int order = -3)
        {
            var root = c.Obj(name, bottomCenter);
            var t = root.transform;
            for (int i = 0; i < count; i++)
            {
                var col = PipePalette.Bodies[i % PipePalette.Bodies.Length];
                float off = (i % 2 == 0 ? 0 : 0.25f);
                PipeBlock(c, t, "DecoPipe_H", (Vector2)t.position + new Vector2(off, thick * (i + 0.5f)), new Vector2(len - off, thick * 0.96f), col, order + i);
                PipeBlock(c, t, "DecoPipe_R", (Vector2)t.position + new Vector2(off, thick * (i + 0.5f) + thick * 0.3f), new Vector2(len - off, 0.05f), PipePalette.Lift(col, PipePalette.RimLift), order + i);
                PipeBlock(c, t, "DecoPipe_F", (Vector2)t.position + new Vector2(off - (len - off) / 2f + 0.1f, thick * (i + 0.5f)), new Vector2(0.14f, thick * 1.1f), PipePalette.Shade(col, PipePalette.FlangeShade), order + i);
            }
            return root;
        }
            /// <summary>
        /// 2026-11-27 5차 1번: 사람이 걸어 들어가는 파이프 입구 (문 대신). mouthFloor = 입구 아래 끝 (바닥 위). dirOut = 입구가 향하는 쪽.
        /// 입구 안쪽 몸통은 인물 앞(정렬 13)에 그려서, 입구를 지나 들어가는 인물이 파이프에 가려진다. 끝의 검은 구멍과 플랜지가 입구를 표시한다.
        /// 색 블록 임시 그림 (그림 목록: 사람이 들어갈 수 있는 큰 파이프 입구).
        /// </summary>
        static PipeEntrance EntrancePipe(Ctx c, string name, Vector2 mouthFloor, int dirOut, float len, float inner, Color col)
        {
            float thick = inner + 0.3f;
            var root = c.Obj(name, mouthFloor);
            var t = root.transform;
            Vector2 m = mouthFloor + new Vector2(0, thick / 2f - 0.12f);
            PipeBlock(c, t, "EntryPipe_Body", m + new Vector2(-dirOut * len / 2f, 0), new Vector2(len, thick), col, 13);
            PipeBlock(c, t, "EntryPipe_Rim", m + new Vector2(-dirOut * len / 2f, thick * 0.4f), new Vector2(len, 0.1f), PipePalette.Lift(col, PipePalette.RimLift), 14);
            PipeBlock(c, t, "EntryPipe_Hole", m + new Vector2(-dirOut * 0.2f, 0), new Vector2(0.4f, inner), new Color(0.01f, 0.01f, 0.015f), 14);
            PipeBlock(c, t, "EntryPipe_Flange", m + new Vector2(dirOut * 0.02f, 0), new Vector2(0.2f, thick * 1.12f), PipePalette.Shade(col, PipePalette.FlangeShade), 15);
            var pe = root.AddComponent<PipeEntrance>();
            pe.promptText = "파이프로 들어가기"; pe.mouthX = mouthFloor.x; pe.range = 1.3f; pe.promptOffset = new Vector2(dirOut * 0.6f, thick + 0.4f);
            return pe;
        }

}
}
