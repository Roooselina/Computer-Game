using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace EW.EditorTools
{
    /// <summary>
    /// 2026-11-30 맵 수정본 PPT 반영용 장식 도우미 (모두 충돌체 없음: 장식은 걸리거나 밟히지 않는다).
    /// 늘어진 전선, 기울어진 파이프·나무판자, 쓰레기 더미, 돌 지형, 회로 선. 기존 픽셀 블록(Tile_Pixel)과 선 재질(EW_Line)만 쓴다.
    /// </summary>
    public static class EWDecor
    {
        static Sprite Px => Ctx.P0("Tile_Pixel");
        static float PxS => Px != null ? Px.bounds.size.x : 0.125f;

        /// <summary>색 블록 (가운데, 크기, 기울기).</summary>
        public static GameObject Block(this Ctx c, string name, Vector2 center, Vector2 size, Color col, int order, float angle = 0f, Transform parent = null)
        {
            var go = c.Obj(name, center, parent);
            var sr = c.Sprite(go, Px, order); sr.color = col;
            go.transform.localScale = new Vector3(size.x / PxS, size.y / PxS, 1);
            if (angle != 0) go.transform.rotation = Quaternion.Euler(0, 0, angle);
            return go;
        }

        /// <summary>기울어진 파이프: 몸통 + 윗면 밝은 줄 + 플랜지들. 가운데, 길이, 굵기, 각도(도).</summary>
        public static GameObject TiltPipe(this Ctx c, string name, Vector2 center, float length, float thick, float angle, Color col, int order)
        {
            var root = c.Obj(name, center);
            var body = c.Block("Body", center, new Vector2(length, thick), col, order, 0, root.transform);
            var rim = c.Block("Rim", center + new Vector2(0, thick * 0.32f), new Vector2(length, Mathf.Max(0.05f, thick * 0.12f)), PipePalette.Lift(col, PipePalette.RimLift), order + 1, 0, root.transform);
            int n = Mathf.Max(2, Mathf.RoundToInt(length / 1.6f));
            for (int i = 0; i <= n; i++)
            {
                float x = -length / 2f + 0.12f + i * (length - 0.24f) / n;
                c.Block("Flange", center + new Vector2(x, 0), new Vector2(0.18f, thick * 1.35f), PipePalette.Shade(col, PipePalette.FlangeShade), order + 2, 0, root.transform);
            }
            root.transform.rotation = Quaternion.Euler(0, 0, angle);
            return root;
        }

        /// <summary>나무판자 (갈색, 결 한 줄).</summary>
        public static GameObject Plank(this Ctx c, string name, Vector2 center, float length, float angle, int order = -2)
        {
            var root = c.Obj(name, center);
            c.Block("Board", center, new Vector2(length, 0.32f), new Color(0.36f, 0.26f, 0.18f), order, 0, root.transform);
            c.Block("Grain", center + new Vector2(0, 0.04f), new Vector2(length * 0.92f, 0.04f), new Color(0.27f, 0.19f, 0.13f), order + 1, 0, root.transform);
            root.transform.rotation = Quaternion.Euler(0, 0, angle);
            return root;
        }

        /// <summary>
        /// 늘어진 전선: 점들을 부드러운 곡선(Catmull-Rom)으로 잇는다. sparkAt 에 스파크 지점 (전선 끝·중간).
        /// 실제 R 키 전원(PowerSource)이 아닌 장식이다 (판정 없음).
        /// </summary>
        public static LineRenderer Cable(this Ctx c, string name, Vector2[] pts, float width = 0.09f, Color? col = null, int order = -2, params Vector2[] sparkAt)
        {
            var go = c.Obj(name, pts[0]);
            var lr = go.AddComponent<LineRenderer>();
            var smooth = new List<Vector3>();
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Length - 1, i + 2)];
                for (int k = 0; k < 8; k++)
                {
                    float t = k / 8f, t2 = t * t, t3 = t2 * t;
                    smooth.Add(0.5f * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3));
                }
            }
            smooth.Add(pts[pts.Length - 1]);
            lr.positionCount = smooth.Count; lr.SetPositions(smooth.ToArray());
            lr.useWorldSpace = true; lr.startWidth = lr.endWidth = width; lr.numCapVertices = 2; lr.numCornerVertices = 2;
            lr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Data/EW_Line.mat");
            lr.sortingOrder = order;
            lr.startColor = lr.endColor = col ?? new Color(0.07f, 0.07f, 0.08f);
            foreach (var s in sparkAt) c.Sparks(s, null, 0.25f, go.transform);
            return lr;
        }

        /// <summary>
        /// 쓰레기 더미 (울퉁불퉁한 바닥): 1/8 유닛 폭 기둥으로 쌓은 언덕. 뒤 더미(back)는 캐릭터 뒤에 높게,
        /// 앞 더미는 바닥 띠를 덮고 바닥선 위로 0.25 안쪽만 솟는다 (발이 서는 높이와 보이는 바닥이 어긋나지 않게).
        /// 충돌체 없음 (걷는 바닥은 그대로).
        /// </summary>
        public static GameObject TrashHeaps(this Ctx c, string name, float x0, float x1, float floorY, int seed, bool back, Color? col = null, bool groundJunk = false)
        {
            var root = c.Obj(name, new Vector2((x0 + x1) / 2f, floorY));
            var rnd = new System.Random(seed);
            Color baseCol = col ?? (back ? new Color(0.13f, 0.14f, 0.14f) : new Color(0.15f, 0.16f, 0.16f));
            int order = back ? -6 : 4;
            float colW = 0.25f;
            // 겹친 사인파로 높이를 만든다
            double a1 = rnd.NextDouble() * 6, a2 = rnd.NextDouble() * 6, a3 = rnd.NextDouble() * 6;
            float HeightAt(float x) => back
                    ? 0.35f + 0.55f * (float)(System.Math.Sin(x * 0.45 + a1) * 0.5 + 0.5) + 0.45f * (float)(System.Math.Sin(x * 1.3 + a2) * 0.5 + 0.5) * (float)(System.Math.Sin(x * 0.17 + a3) * 0.5 + 0.5)
                    : 0.05f + 0.2f * (float)(System.Math.Sin(x * 0.9 + a1) * 0.5 + 0.5);
            for (float x = x0; x < x1; x += colW)
            {
                float h = HeightAt(x);
                float bottom = back ? floorY : floorY - 1.05f;
                float top = floorY + h;
                var shade = baseCol * (0.9f + 0.2f * (float)rnd.NextDouble()); shade.a = 1;
                c.Block("Heap", new Vector2(x + colW / 2f, (bottom + top) / 2f), new Vector2(colW + 0.01f, top - bottom), shade, order, 0, root.transform);
            }
            // 더미 위 잡동사니 (작은 색 조각)
            if (back)
                for (float x = x0 + 1f; x < x1 - 1f; x += 1.5f + (float)rnd.NextDouble() * 2f)
                {
                    var bit = new Color(0.32f + (float)rnd.NextDouble() * 0.2f, 0.26f, 0.22f);
                    float y = floorY + 0.4f + (float)rnd.NextDouble() * 0.5f;
                    if (groundJunk) y = floorY + HeightAt(x0 + Mathf.Floor((x - x0) / colW) * colW) + 0.045f;
                    c.Block("Junk", new Vector2(x, y), new Vector2(0.3f + (float)rnd.NextDouble() * 0.3f, 0.12f), bit, order + 1, (float)rnd.NextDouble() * 40f - 20f, root.transform);
                }
            return root;
        }

        /// <summary>돌 지형 실루엣 (전경): 가운데가 솟은 바위 덩어리를 기둥으로 쌓는다.</summary>
        public static GameObject Rock(this Ctx c, string name, Vector2 baseCenter, float width, float height, int order, Color col, int seed)
        {
            var root = c.Obj(name, baseCenter);
            var rnd = new System.Random(seed);
            float colW = 0.25f;
            for (float x = -width / 2f; x < width / 2f; x += colW)
            {
                float k = 1f - Mathf.Abs(x / (width / 2f));
                float h = height * Mathf.Pow(k, 0.7f) * (0.85f + 0.3f * (float)rnd.NextDouble());
                if (h < 0.1f) h = 0.1f;
                c.Block("Rock", baseCenter + new Vector2(x + colW / 2f, h / 2f - 0.6f), new Vector2(colW + 0.01f, h + 1.2f), col, order, 0, root.transform);
            }
            return root;
        }

        /// <summary>회로 선 (얇은 금색 꺾은선 + 끝 점).</summary>
        public static GameObject Circuit(this Ctx c, string name, Vector2[] pts, int order = -30, bool dotEnd = true)
        {
            var root = c.Obj(name, pts[0]);
            var col = new Color(0.95f, 0.85f, 0.55f, 0.75f);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1];
                var mid = (a + b) / 2f; var d = b - a;
                c.Block("Trace", mid, new Vector2(Mathf.Abs(d.x) + 0.05f, Mathf.Abs(d.y) + 0.05f), col, order, 0, root.transform);
            }
            if (dotEnd) c.Block("Node", pts[pts.Length - 1], new Vector2(0.22f, 0.22f), new Color(1f, 0.95f, 0.8f), order + 1, 45f, root.transform);
            return root;
        }
    }
}
