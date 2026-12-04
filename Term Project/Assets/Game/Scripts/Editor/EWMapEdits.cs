using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace EW.EditorTools
{
    /// <summary>
    /// 2026-11-27 5차 8번: 맵 구조 편집 목록 (Assets/Game/Data/MapEdits/&lt;맵ID&gt;.json) 을 씬 만들기 끝에 적용한다.
    /// 맵 구조는 코드(EWRooms*.cs 의 방 함수)가 만들고, 이 데이터는 그 위에 덮어쓰는 층이다 (추가, 이동, 삭제, 변경).
    /// 대상은 생성 루트(Map/Generated) 아래 경로로 찾는다. 경로 한 칸은 "이름" 또는 같은 이름 형제 중 k 번째면 "이름#k" (0부터).
    /// 형식과 사용법: Docs/가이드/MAP_EDIT_FORMAT.md. 편집 목록을 이 파일들로 합치는 도구: Tools/map_edit.py.
    /// </summary>
    public static class EWMapEdits
    {
        public const string Dir = "Assets/Game/Data/MapEdits";
        public const string AddRoot = "MapEdits";
        public const string DeletedPrefix = "_Deleted_";

        [System.Serializable] public class Edit
        {
            public string op;        // add / move / delete / modify
            public string target;    // move, delete, modify: 생성 루트 아래 경로 (예 "Layers/DecoPipes_Mid/DecoPipe_H#2")
            public string kind;      // add: pipe / block / wire / blood / spark
            public float x, y;       // add, move: 월드 좌표 (가운데). move 는 이 위치로
            public float w, h;       // add, modify: 크기 (유닛). 0 이면 그대로 / 기본값
            public string dir;       // add pipe: h (가로, 기본). 세로 파이프는 받지 않는다 (쓰레기장 규칙)
            public string color;     // add, modify: 팔레트 이름 (Slate, Rust, Moss, Dark, Brown, Valve, Blood, Black) 또는 #RRGGBB
            public int order;        // add, modify: 정렬 순서 (0 이면 기본값)
            public float rotation;   // modify: 회전 (도)
            public string name;      // add: 오브젝트 이름 (비우면 Edit_종류_번호)
            public string note;      // 메모 (적용에 쓰지 않음)
        }
        [System.Serializable] public class EditFile { public string map; public List<Edit> edits = new List<Edit>(); }

        public static string PathFor(string mapId) => Dir + "/" + mapId + ".json";

        public static EditFile Load(string mapId)
        {
            var p = PathFor(mapId);
            if (!File.Exists(p)) return null;
            return JsonUtility.FromJson<EditFile>(File.ReadAllText(p));
        }

        /// <summary>팔레트 이름 -> 색 (어두운 파이프 팔레트 상수, 그 밖의 몇 가지).</summary>
        public static bool TryColor(string name, out Color c)
        {
            c = Color.white;
            if (string.IsNullOrEmpty(name)) return false;
            switch (name.Trim().ToLowerInvariant())
            {
                case "slate": c = PipePalette.Slate; return true;
                case "rust": c = PipePalette.Rust; return true;
                case "moss": c = PipePalette.Moss; return true;
                case "dark": c = PipePalette.Bodies[3]; return true;
                case "brown": c = PipePalette.Bodies[4]; return true;
                case "valve": c = PipePalette.Valve; return true;
                case "blood": c = new Color(0.32f, 0.04f, 0.05f, 0.9f); return true;
                case "black": c = new Color(0.01f, 0.01f, 0.015f); return true;
            }
            return ColorUtility.TryParseHtmlString(name.StartsWith("#") ? name : "#" + name, out c);
        }

        /// <summary>생성 루트 아래 경로로 찾기 ("이름#k" 지원).</summary>
        public static Transform Resolve(Transform root, string path)
        {
            if (root == null || string.IsNullOrEmpty(path)) return null;
            var cur = root;
            foreach (var seg in path.Split('/'))
            {
                if (seg.Length == 0) continue;
                string nm = seg; int k = 0;
                int hash = seg.LastIndexOf('#');
                if (hash > 0 && int.TryParse(seg.Substring(hash + 1), out int kk)) { nm = seg.Substring(0, hash); k = kk; }
                Transform hit = null; int seen = 0;
                for (int i = 0; i < cur.childCount; i++)
                {
                    var ch = cur.GetChild(i);
                    if (ch.name != nm) continue;
                    if (seen++ == k) { hit = ch; break; }
                }
                if (hit == null) return null;
                cur = hit;
            }
            return cur;
        }

        /// <summary>Resolve 와 반대: 생성 루트에서 t 까지의 경로 (같은 이름 형제가 있으면 #k).</summary>
        public static string PathOf(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (var cur = t; cur != null && cur != root; cur = cur.parent)
            {
                var par = cur.parent; int k = 0, same = 0;
                if (par != null)
                    for (int i = 0; i < par.childCount; i++)
                    {
                        var ch = par.GetChild(i);
                        if (ch.name != cur.name) continue;
                        if (ch == cur) k = same;
                        same++;
                    }
                parts.Add(same > 1 ? cur.name + "#" + k : cur.name);
            }
            parts.Reverse();
            return string.Join("/", parts);
        }

        /// <summary>파이프 몸통(DecoPipe_H)이면 그 몸통에 붙은 형제 조각 (윤곽 R, 플랜지 F, 밸브 V, 꺾임 J): 몸통 경계와 겹치는 것.</summary>
        static List<Transform> PipeParts(Transform body)
        {
            var o = new List<Transform>();
            if (body == null || body.name != "DecoPipe_H" || body.parent == null) return o;
            var sr = body.GetComponent<SpriteRenderer>(); if (sr == null) return o;
            var b = sr.bounds; b.Expand(new Vector3(0.1f, 0.1f, 10f));
            foreach (Transform s in body.parent)
            {
                if (s == body || !(s.name == "DecoPipe_R" || s.name == "DecoPipe_F" || s.name == "DecoPipe_V")) continue;
                var ss = s.GetComponent<SpriteRenderer>(); if (ss == null) continue;
                if (b.Contains(ss.bounds.center)) o.Add(s);
            }
            return o;
        }

        /// <summary>씬 만들기(EWSceneBuilder.BuildRoom) 끝에서 부른다. 적용한 개수와 문제 목록을 돌려준다.</summary>
        public static List<string> ApplyToRoom(string mapId, Transform gen, Rect bounds)
        {
            var problems = new List<string>();
            var f = Load(mapId);
            if (f == null || f.edits == null) return problems;
            var addRoot = new GameObject(AddRoot).transform; addRoot.SetParent(gen, false);
            int n = 0;
            // 삭제는 마지막에 (같은 목록 안의 경로가 앞 삭제로 밀리지 않게)
            var toDelete = new List<GameObject>();
            foreach (var e in f.edits)
            {
                n++;
                switch ((e.op ?? "").ToLowerInvariant())
                {
                    case "add":
                        {
                            var go = Add(e, addRoot, n, problems);
                            if (go != null && !bounds.Contains(new Vector2(e.x, e.y))) problems.Add(mapId + " #" + n + ": 맵 경계 밖에 추가 (" + e.x + ", " + e.y + ")");
                            break;
                        }
                    case "move":
                        {
                            var t = Resolve(gen, e.target);
                            if (t == null) { problems.Add(mapId + " #" + n + ": 이동 대상 없음 " + e.target); break; }
                            var delta = new Vector3(e.x, e.y, t.position.z) - t.position;
                            foreach (var part in PipeParts(t)) part.position += delta;   // 같은 파이프의 윤곽, 플랜지, 밸브도 함께
                            t.position = new Vector3(e.x, e.y, t.position.z);
                            if (!bounds.Contains(new Vector2(e.x, e.y))) problems.Add(mapId + " #" + n + ": 맵 경계 밖으로 이동 " + e.target);
                            break;
                        }
                    case "delete":
                        {
                            var t = Resolve(gen, e.target);
                            if (t == null) { problems.Add(mapId + " #" + n + ": 삭제 대상 없음 " + e.target); break; }
                            toDelete.Add(t.gameObject);
                            foreach (var part in PipeParts(t)) toDelete.Add(part.gameObject);
                            break;
                        }
                    case "modify":
                        {
                            var t = Resolve(gen, e.target);
                            if (t == null) { problems.Add(mapId + " #" + n + ": 변경 대상 없음 " + e.target); break; }
                            var sr = t.GetComponent<SpriteRenderer>();
                            if (sr != null && TryColor(e.color, out var c)) sr.color = c;
                            if (sr != null && e.order != 0) sr.sortingOrder = e.order;
                            if (e.rotation != 0) t.localRotation = Quaternion.Euler(0, 0, e.rotation);
                            if ((e.w > 0 || e.h > 0) && sr != null && sr.sprite != null)
                            {
                                var sz = sr.sprite.bounds.size; var ls = t.localScale;
                                t.localScale = new Vector3(e.w > 0 ? e.w / sz.x : ls.x, e.h > 0 ? e.h / sz.y : ls.y, 1);
                            }
                            break;
                        }
                    default: problems.Add(mapId + " #" + n + ": 알 수 없는 op " + e.op); break;
                }
            }
            // 지운 것은 실제로 없애지 않고 끄기만 한다 (이름도 그대로): 같은 이름 형제의 순서(이름#k)가 밀리지 않아 다른 편집의 경로가 그대로 맞는다
            foreach (var go in toDelete) if (go != null) go.SetActive(false);
            if (problems.Count > 0) foreach (var p in problems) Debug.LogWarning("[EW] 맵 편집: " + p);
            else Debug.Log("[EW] 맵 편집 " + mapId + ": " + f.edits.Count + "건 적용");
            return problems;
        }

        static GameObject Block(Transform parent, string name, Vector2 center, Vector2 size, Color col, int order)
        {
            var px = Ctx.P0("Tile_Pixel"); float s = px != null ? px.bounds.size.x : 0.125f;
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = center;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = px; sr.color = col; sr.sortingOrder = order;
            go.transform.localScale = new Vector3(size.x / s, size.y / s, 1);
            return go;
        }

        static GameObject Add(Edit e, Transform parent, int n, List<string> problems)
        {
            string kind = (e.kind ?? "block").ToLowerInvariant();
            Color col;
            if (!TryColor(e.color, out col)) col = kind == "blood" ? new Color(0.32f, 0.04f, 0.05f, 0.9f) : kind == "wire" ? new Color(0.08f, 0.08f, 0.09f) : PipePalette.Slate;
            string name = string.IsNullOrEmpty(e.name) ? "Edit_" + kind + "_" + n : e.name;
            switch (kind)
            {
                case "pipe":
                    {
                        if (!string.IsNullOrEmpty(e.dir) && e.dir.ToLowerInvariant().StartsWith("v")) { problems.Add("#" + n + ": 세로 파이프는 추가하지 않는다 (쓰레기장 규칙, 가로로 바꿔 넣음)"); }
                        if (PipePalette.Luminance(col) > PipePalette.MaxLuminance) { problems.Add("#" + n + ": 파이프 색이 밝아 어두운 팔레트로 바꿈"); col = PipePalette.Slate; }
                        float w = e.w > 0 ? e.w : 3f, h = e.h > 0 ? e.h : 0.5f;
                        if (h > w) { var tmp = w; w = h; h = tmp; }
                        int order = e.order != 0 ? e.order : -3;
                        var root = new GameObject(name); root.transform.SetParent(parent, false); root.transform.position = new Vector2(e.x, e.y);
                        Block(root.transform, "DecoPipe_H", new Vector2(e.x, e.y), new Vector2(w, h), col, order);
                        Block(root.transform, "DecoPipe_R", new Vector2(e.x, e.y + h * 0.32f), new Vector2(w, Mathf.Max(0.05f, h * 0.12f)), PipePalette.Lift(col, PipePalette.RimLift), order + 1);
                        foreach (var fx in new[] { -w / 2f + 0.1f, w / 2f - 0.1f }) Block(root.transform, "DecoPipe_F", new Vector2(e.x + fx, e.y), new Vector2(0.14f, h * 1.3f), PipePalette.Shade(col, PipePalette.FlangeShade), order + 2);
                        return root;
                    }
                case "wire":
                    {
                        // 위에서 늘어진 전선 (가는 세로 줄. 파이프가 아니라 세로 규칙 대상이 아니다)
                        float h = e.h > 0 ? e.h : 1.5f;
                        return Block(parent, name.StartsWith("Edit_") ? "HangWire_Edit_" + n : name, new Vector2(e.x, e.y), new Vector2(e.w > 0 ? e.w : 0.06f, h), col, e.order != 0 ? e.order : -2);
                    }
                case "spark":
                    {
                        var go = new GameObject(name.StartsWith("Edit_") ? "SparkSpot_Edit_" + n : name); go.transform.SetParent(parent, false); go.transform.position = new Vector2(e.x, e.y);
                        var em = go.AddComponent<SparkEmitter>(); em.radius = e.w > 0 ? e.w : 0.3f;
                        return go;
                    }
                default:   // block, blood, prop
                    return Block(parent, name, new Vector2(e.x, e.y), new Vector2(e.w > 0 ? e.w : 1f, e.h > 0 ? e.h : 1f), col, e.order != 0 ? e.order : -2);
            }
        }
    }
}
