using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EW.EditorTools
{
    /// <summary>
    /// 2026-11-27 5차 8번: 맵 구조 스크린샷과 오브젝트 목록 내보내기 (EW/Export Map Screens).
    /// 맵마다 맵 전체를 한 장에 담아 카메라를 RenderTexture 에 직접 렌더한다 (게임 뷰 캡처가 아님).
    /// - Docs/Redesign/MapShots/&lt;맵ID&gt;_&lt;이름&gt;_edit.png : 어둠 막, 빛, 경보등을 끈 밝은 구조 보기 + 1유닛 격자, 5유닛마다 좌표 눈금, 맵 경계 사각형, 오브젝트 ID 라벨
    /// - Docs/Redesign/MapShots/&lt;맵ID&gt;_&lt;이름&gt;_game.png : 실제 게임 모습 (같은 범위)
    /// - Docs/Redesign/MapShots/&lt;맵ID&gt;.json : 오브젝트 목록 (ID, 종류, 위치, 크기, 정렬, 색, 경로, 출처), 맵 경계, 픽셀과 월드 좌표 변환
    /// - Docs/Redesign/MapShots/INDEX.md : 맵 목록과 파일
    /// 씬은 저장하지 않는다 (라벨, 격자는 렌더 뒤 지우고, 열려 있던 씬으로 돌아간다).
    /// </summary>
    public static class EWMapExport
    {
        public const string OutDir = "Docs/Redesign/MapShots";
        const int MaxPx = 4096;
        const float MarginUnits = 1f;

        [System.Serializable] public class Obj
        {
            public string id, kind, name, path, source;
            public float x, y, w, h;
            public string sortingLayer; public int order; public string color;
        }
        [System.Serializable] public class Shot
        {
            public string map, scene, title, editImage, gameImage, roomSource;
            public float boundsX, boundsY, boundsW, boundsH;
            public float originWorldX, originWorldY;   // 이미지 왼쪽 위 픽셀 (0,0) 의 월드 좌표
            public float pixelsPerUnit; public int imageW, imageH;
            public string note = "월드 x = originWorldX + px / pixelsPerUnit, 월드 y = originWorldY - py / pixelsPerUnit (py 는 위에서 아래로)";
            public List<Obj> objects = new List<Obj>();
        }

        [MenuItem("EW/Export Map Screens", priority = 60)]
        public static void MenuExport() { var r = Export(null); Debug.Log("[EW] " + r); }

        /// <summary>ids 가 null 이면 모든 맵. 결과 요약 문자열.</summary>
        public static string Export(string ids)
        {
            var only = string.IsNullOrEmpty(ids) ? null : new HashSet<string>(ids.Split(',', ' ').Where(x => x.Length > 0));
            Directory.CreateDirectory(OutDir);
            var prev = EditorSceneManager.GetActiveScene().path;
            var sources = RoomSources();
            var index = new List<Shot>();
            int done = 0;
            foreach (var r in EWRooms.All())
            {
                if (only != null && !only.Contains(r.id)) continue;
                string path = "Assets/Game/Scenes/" + r.scene + ".unity";
                if (!File.Exists(path)) continue;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var shot = ExportOne(r, sources.TryGetValue(r.id, out var src) ? src : "code:EWRooms*.cs");
                if (shot != null) { index.Add(shot); done++; }
            }
            if (only == null) WriteIndex(index);
            else MergeIndex(index);
            if (!string.IsNullOrEmpty(prev) && File.Exists(prev)) EditorSceneManager.OpenScene(prev, OpenSceneMode.Single);
            return "맵 스크린샷 내보내기 " + done + "개 -> " + OutDir;
        }

        /// <summary>맵 ID -> 방을 만드는 코드 위치 (파일.함수).</summary>
        static Dictionary<string, string> RoomSources()
        {
            var d = new Dictionary<string, string>();
            foreach (var f in Directory.GetFiles("Assets/Game/Scripts/Editor", "EWRooms*.cs"))
                foreach (Match m in Regex.Matches(File.ReadAllText(f), @"static RoomDef (\w+)\(\)"))
                    d[m.Groups[1].Value] = "code:" + Path.GetFileName(f) + " " + m.Groups[1].Value + "()";
            return d;
        }

        static string FileName(RoomDef r) => r.id + "_" + Regex.Replace(r.title ?? r.scene, @"[\\/:*?""<>|\s]+", "_");

        static Shot ExportOne(RoomDef r, string roomSource)
        {
            var map = Object.FindFirstObjectByType<MapController>();
            if (map == null) return null;
            var gen = map.transform.Find(EWSceneBuilder.GeneratedRoot);
            var b = map.bounds;
            var view = new Rect(b.xMin - MarginUnits, b.yMin - MarginUnits, b.width + MarginUnits * 2, b.height + MarginUnits * 2);
            float ppu = Mathf.Min(64f, MaxPx / Mathf.Max(view.width, view.height));
            int w = Mathf.RoundToInt(view.width * ppu), h = Mathf.RoundToInt(view.height * ppu);
            var shot = new Shot
            {
                map = r.id, scene = r.scene, title = r.title, roomSource = roomSource,
                boundsX = b.xMin, boundsY = b.yMin, boundsW = b.width, boundsH = b.height,
                originWorldX = view.xMin, originWorldY = view.yMax, pixelsPerUnit = ppu, imageW = w, imageH = h,
                editImage = FileName(r) + "_edit.png", gameImage = FileName(r) + "_game.png",
            };
            shot.objects = Collect(gen, roomSource);
            // (b) 실제 게임 모습
            Render(view, w, h, map.background, Path.Combine(OutDir, shot.gameImage));
            // (a) 편집용: 어둠과 빛 끄기 + 격자, 눈금, 경계, 라벨
            var off = new List<Renderer>();
            foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                string n = sr.name;
                if (n.StartsWith("Darkness") || n.Contains("Glow") || n.StartsWith("Light") || n == "LuLight" || n.StartsWith("Vignette") || n.StartsWith("AlarmLight") || n == "TopDark" || n.StartsWith("Mask"))
                    if (sr.enabled) { sr.enabled = false; off.Add(sr); }
            }
            var overlay = new GameObject("_ExportOverlay");
            try
            {
                Grid(overlay.transform, b);
                foreach (var o in shot.objects) Label(overlay.transform, o);
                var bright = Color.Lerp(map.background, new Color(0.45f, 0.47f, 0.52f), 0.6f);
                Render(view, w, h, bright, Path.Combine(OutDir, shot.editImage));
            }
            finally
            {
                Object.DestroyImmediate(overlay);
                foreach (var r0 in off) if (r0 != null) r0.enabled = true;
            }
            File.WriteAllText(Path.Combine(OutDir, r.id + ".json"), JsonUtility.ToJson(shot, true));
            return shot;
        }

        // ------------------------------------------------------------ 오브젝트 목록
        static List<Obj> Collect(Transform gen, string roomSource)
        {
            var list = new List<Obj>();
            if (gen == null) return list;
            var counters = new Dictionary<string, int>();
            void Add(Transform t, string kind, string prefix)
            {
                if (list.Any(o => o.path == EWMapEdits.PathOf(gen, t))) return;
                counters.TryGetValue(prefix, out int k); counters[prefix] = ++k;
                var bnd = BoundsOf(t);
                var sr = t.GetComponent<SpriteRenderer>() ?? t.GetComponentInChildren<SpriteRenderer>();
                bool edited = t.GetComponentsInParent<Transform>(true).Any(p => p.name == EWMapEdits.AddRoot);
                list.Add(new Obj
                {
                    id = prefix + k, kind = kind, name = t.name, path = EWMapEdits.PathOf(gen, t),
                    source = edited ? "data:" + EWMapEdits.Dir + "/" + gen.GetComponentInParent<MapController>().mapId + ".json" : roomSource,
                    x = Round(bnd.center.x), y = Round(bnd.center.y), w = Round(bnd.size.x), h = Round(bnd.size.y),
                    sortingLayer = sr != null ? sr.sortingLayerName : "", order = sr != null ? sr.sortingOrder : 0,
                    color = sr != null ? "#" + ColorUtility.ToHtmlStringRGBA(sr.color) : "",
                });
            }
            foreach (var t in gen.GetComponentsInChildren<Transform>(true))
            {
                if (t == gen || t.name.StartsWith(EWMapEdits.DeletedPrefix) || !t.gameObject.activeInHierarchy) continue;
                if (t.GetComponent<PipeEntrance>() != null) Add(t, "pipe_entrance", "D");
                else if (t.GetComponent<DoorExit>() != null) Add(t, "door", "D");
                else if (t.GetComponent<TriggerZone>() is TriggerZone z && z.kind == TriggerZone.Kind.MapExit) Add(t, "exit", "X");
                else if (t.GetComponent<Interactable>() != null) Add(t, "interact", "I");
                else if (t.GetComponent<ActorSpawn>() != null) Add(t, "npc", "N");
                else if (t.GetComponent<SpawnPoint>() != null) Add(t, "spawn", "S");
                else if (t.GetComponent<Marker>() != null) Add(t, "marker", "M");
                else if (t.name == "DecoPipe_H") Add(t, "pipe", "P");
                else if (t.Find("DecoPipe_H") != null && !t.name.StartsWith("DecoPipes_")) Add(t, "pipe_group", "G");
                else if (t.Find("EntryPipe_Body") != null) Add(t, "pipe_entrance", "D");
                else if (t.parent == gen && t.GetComponent<SpriteRenderer>() != null && t.GetComponent<SpriteRenderer>().sortingOrder > -30) Add(t, "prop", "O");
                else if (t.parent != null && t.parent.name == EWMapEdits.AddRoot) Add(t, "edit", "E");
                else if (t.GetComponent<SparkEmitter>() != null) Add(t, "spark", "K");
            }
            return list;
        }

        static float Round(float v) => Mathf.Round(v * 100f) / 100f;

        static Bounds BoundsOf(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer)).ToArray();
            var col = t.GetComponent<BoxCollider2D>();
            if (rs.Length == 0)
            {
                if (col != null) return new Bounds(t.TransformPoint(col.offset), new Vector3(col.size.x * Mathf.Abs(t.lossyScale.x), col.size.y * Mathf.Abs(t.lossyScale.y), 0));
                return new Bounds(t.position, Vector3.zero);
            }
            var b = rs[0].bounds; foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds);
            return b;
        }

        // ------------------------------------------------------------ 그리기
        static Font font;
        static Sprite px;
        static Sprite Px => px != null ? px : (px = Ctx.P0("Tile_Pixel"));

        static void Line(Transform parent, Vector2 a, Vector2 b, float width, Color c, int order)
        {
            var go = new GameObject("L"); go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Px; sr.color = c; sr.sortingOrder = order;
            float s = Px != null ? Px.bounds.size.x : 0.125f;
            go.transform.position = (a + b) / 2f;
            float len = Vector2.Distance(a, b);
            bool horiz = Mathf.Abs(a.y - b.y) < 0.0001f;
            go.transform.localScale = horiz ? new Vector3(len / s, width / s, 1) : new Vector3(width / s, len / s, 1);
        }

        static void Text(Transform parent, Vector2 at, string s, float size, Color c, int order, TextAnchor anchor, Color? back = null)
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("T"); go.transform.SetParent(parent, false); go.transform.position = at;
            var tm = go.AddComponent<TextMesh>(); tm.font = font; tm.text = s; tm.fontSize = 64; tm.characterSize = size / 10f; tm.anchor = anchor; tm.color = c;
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = font.material; mr.sortingOrder = order;
            if (back.HasValue)
            {
                float wv = s.Length * size * 0.62f + 0.08f, hv = size * 1.05f;
                var bg = new GameObject("B"); bg.transform.SetParent(parent, false);
                var sr = bg.AddComponent<SpriteRenderer>(); sr.sprite = Px; sr.color = back.Value; sr.sortingOrder = order - 1;
                float sc = Px != null ? Px.bounds.size.x : 0.125f;
                Vector2 c0 = at;
                if (anchor == TextAnchor.LowerCenter) c0 += new Vector2(0, hv / 2f); else if (anchor == TextAnchor.UpperCenter) c0 -= new Vector2(0, hv / 2f);
                else if (anchor == TextAnchor.MiddleLeft) c0 += new Vector2(wv / 2f, 0); else if (anchor == TextAnchor.MiddleRight) c0 -= new Vector2(wv / 2f, 0);
                bg.transform.position = c0; bg.transform.localScale = new Vector3(wv / sc, hv / sc, 1);
            }
        }

        const int OverOrder = 30000;

        static void Grid(Transform parent, Rect b)
        {
            for (int x = Mathf.FloorToInt(b.xMin); x <= Mathf.CeilToInt(b.xMax); x++)
            {
                bool major = x % 5 == 0;
                Line(parent, new Vector2(x, b.yMin), new Vector2(x, b.yMax), major ? 0.05f : 0.02f, major ? new Color(1f, 1f, 0.6f, 0.55f) : new Color(1f, 1f, 1f, 0.22f), OverOrder);
                if (major) Text(parent, new Vector2(x, b.yMin - 0.15f), x.ToString(), 0.42f, new Color(1f, 1f, 0.7f), OverOrder + 3, TextAnchor.UpperCenter);
            }
            for (int y = Mathf.FloorToInt(b.yMin); y <= Mathf.CeilToInt(b.yMax); y++)
            {
                bool major = y % 5 == 0;
                Line(parent, new Vector2(b.xMin, y), new Vector2(b.xMax, y), major ? 0.05f : 0.02f, major ? new Color(1f, 1f, 0.6f, 0.55f) : new Color(1f, 1f, 1f, 0.22f), OverOrder);
                if (major) Text(parent, new Vector2(b.xMin - 0.15f, y), y.ToString(), 0.42f, new Color(1f, 1f, 0.7f), OverOrder + 3, TextAnchor.MiddleRight);
            }
            // 맵 경계 사각형
            var red = new Color(1f, 0.25f, 0.25f, 0.95f);
            Line(parent, new Vector2(b.xMin, b.yMin), new Vector2(b.xMax, b.yMin), 0.1f, red, OverOrder + 1);
            Line(parent, new Vector2(b.xMin, b.yMax), new Vector2(b.xMax, b.yMax), 0.1f, red, OverOrder + 1);
            Line(parent, new Vector2(b.xMin, b.yMin), new Vector2(b.xMin, b.yMax), 0.1f, red, OverOrder + 1);
            Line(parent, new Vector2(b.xMax, b.yMin), new Vector2(b.xMax, b.yMax), 0.1f, red, OverOrder + 1);
        }

        static void Label(Transform parent, Obj o)
        {
            Color c = o.kind.StartsWith("pipe") ? new Color(0.6f, 0.9f, 1f) : o.kind == "npc" ? new Color(1f, 0.75f, 0.5f) : o.kind == "interact" || o.kind == "door" || o.kind == "exit" || o.kind == "pipe_entrance" ? new Color(0.6f, 1f, 0.6f) : o.kind == "spawn" || o.kind == "marker" ? new Color(1f, 0.6f, 1f) : Color.white;
            // 작은 점 + ID
            var dot = new GameObject("D"); dot.transform.SetParent(parent, false); dot.transform.position = new Vector2(o.x, o.y);
            var sr = dot.AddComponent<SpriteRenderer>(); sr.sprite = Px; sr.color = c; sr.sortingOrder = OverOrder + 4;
            float s = Px != null ? Px.bounds.size.x : 0.125f; dot.transform.localScale = new Vector3(0.12f / s, 0.12f / s, 1);
            Text(parent, new Vector2(o.x, o.y + 0.08f), o.id, 0.3f, c, OverOrder + 6, TextAnchor.LowerCenter, new Color(0f, 0f, 0f, 0.6f));
        }

        static void Render(Rect view, int w, int h, Color bg, string file)
        {
            var go = new GameObject("_ExportCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.orthographic = true; cam.orthographicSize = view.height / 2f; cam.aspect = view.width / view.height;
                cam.transform.position = new Vector3(view.center.x, view.center.y, -50f);
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = bg; cam.nearClipPlane = 0.01f; cam.farClipPlane = 1000f;
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(file, tex.EncodeToPNG());
                cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ------------------------------------------------------------ 목록
        static void WriteIndex(List<Shot> shots)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# 맵 구조 스크린샷 (EW/Export Map Screens)");
            sb.AppendLine();
            sb.AppendLine("각 맵: `_edit.png` 밝은 구조 보기 (1유닛 격자, 5유닛 좌표 눈금, 빨간 맵 경계, 오브젝트 ID 라벨), `_game.png` 실제 게임 모습, `.json` 오브젝트 목록과 좌표 변환.");
            sb.AppendLine("ID 앞글자: P 파이프 몸통, G 파이프 묶음, D 문/파이프 입구, X 가장자리 출구, I 상호작용, N 인물, S 스폰, M 표시, O 소품/블록, K 스파크, E 편집으로 추가한 것.");
            sb.AppendLine("편집 형식: ../MAP_EDIT_FORMAT.md. `MapShots.pptx` 는 맵 한 장씩 (편집용 그림).");
            sb.AppendLine();
            sb.AppendLine("| 맵 | 이름 | 크기 (유닛) | 오브젝트 | 편집용 | 게임 | 목록 | 만드는 곳 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (var s in shots)
                sb.AppendLine("| " + s.map + " | " + s.title + " | " + s.boundsW + " x " + s.boundsH + " | " + s.objects.Count + " | [" + s.editImage + "](" + s.editImage + ") | [" + s.gameImage + "](" + s.gameImage + ") | [" + s.map + ".json](" + s.map + ".json) | " + s.roomSource + " |");
            File.WriteAllText(Path.Combine(OutDir, "INDEX.md"), sb.ToString());
        }

        static void MergeIndex(List<Shot> shots)
        {
            // 일부 맵만 다시 내보낸 경우: 모든 맵의 .json 으로 목록을 다시 만든다
            var all = new List<Shot>();
            foreach (var f in Directory.GetFiles(OutDir, "*.json"))
            {
                try { var s = JsonUtility.FromJson<Shot>(File.ReadAllText(f)); if (s != null && !string.IsNullOrEmpty(s.map)) all.Add(s); } catch { }
            }
            var order = EWRooms.All().Select(r => r.id).ToList();
            WriteIndex(all.OrderBy(s => order.IndexOf(s.map)).ToList());
        }
    }
}
