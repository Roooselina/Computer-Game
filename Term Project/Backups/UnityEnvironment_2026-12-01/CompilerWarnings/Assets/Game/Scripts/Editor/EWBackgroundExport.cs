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
    /// 2026-11-28 6차 9번: 모든 맵의 배경을 PNG 로 내보낸다 (EW/Export Backgrounds). 읽기 전용: 씬, 텍스처, 임포트 설정(.meta)을 바꾸지 않는다.
    /// - Docs/Redesign/BackgroundExport/&lt;맵ID&gt;_&lt;이름&gt;/composite.png : 배경만 합친 한 장 (인물, NPC, 조명/어둠, UI, 상호작용 오브젝트 제외).
    ///   맵 경계 전체, 유닛당 32픽셀 (PixelScreen.PPU, 원본 그림의 픽셀 크기), 포인트 샘플. 한 변이 8192 를 넘으면 composite_rRcC.png 타일로 나눈다.
    /// - .../layers/&lt;레이어&gt;.png : 배경 레이어별 투명 PNG (시차 원경/중경, 뒤 장식, 지형, 앞 장식, 전경)
    /// - assets/&lt;스프라이트&gt;.png : 배경에 쓰인 고유 스프라이트 (아틀라스에서는 그 영역만)
    /// - &lt;맵ID&gt;.json : 경계, 해상도, 좌표 변환, 레이어 목록 (이름, 정렬, 시차, 스프라이트 이름, 위치, 크기, 회전, 색)
    /// - INDEX.md : 맵 목록, 파일, 배경 그림이 있는 맵과 색 블록뿐인 맵, 에셋 사용 횟수
    /// 텍스처가 읽기 불가여도 임포트 설정을 바꾸지 않고 RenderTexture 로 복사(Graphics.Blit 후 ReadPixels)한다. 시차 레이어는 저작한 기준 위치 그대로 그린다.
    /// </summary>
    public static class EWBackgroundExport
    {
        public const string OutDir = "Docs/Redesign/BackgroundExport";
        public const int MaxSide = 8192;
        public static int PPU => PixelScreen.PPU;

        [System.Serializable] public class SpriteUse { public string sprite, texture, layer, path; public float x, y, w, h, rotation; public string color; public int order; public string sortingLayer; public bool tiled; }
        [System.Serializable] public class LayerInfo { public string name, file, sortingLayers; public int orderMin, orderMax, count; public float parallax; }
        [System.Serializable] public class MapInfo
        {
            public string map, title, scene, folder;
            public float boundsX, boundsY, boundsW, boundsH, pixelsPerUnit, originWorldX, originWorldY;
            public int imageW, imageH, tilesX = 1, tilesY = 1;
            public string note = "월드 x = originWorldX + px / pixelsPerUnit, 월드 y = originWorldY - py / pixelsPerUnit (py 는 그림 위에서 아래로). 타일은 composite_r{행}c{열}.png, 한 장 최대 8192 픽셀";
            public bool hasArt; public int artSprites, colorBlocks;
            public List<LayerInfo> layers = new List<LayerInfo>();
            public List<SpriteUse> sprites = new List<SpriteUse>();
        }

        public class Result { public int maps, layers, assets; public long bytes; public List<string> colorOnly = new List<string>(); public List<string> colorChecks = new List<string>(); public bool zipped; public string zipNote = ""; }
        public static Result Last;

        [MenuItem("EW/Export Backgrounds", priority = 61)]
        public static void Menu() { var r = Export(null); Debug.Log("[EW] 배경 내보내기: 맵 " + r.maps + ", 레이어 " + r.layers + ", 고유 에셋 " + r.assets + ", " + (r.bytes / 1048576f).ToString("0.0") + "MB, zip " + r.zipped); }

        static string Safe(string s) => Regex.Replace(s ?? "x", @"[\\/:*?""<>|\s]+", "_");

        /// <summary>제외: 인물, NPC, 동료, 루, 조명과 어둠, 상호작용, 위험 요소, UI.</summary>
        static bool Excluded(SpriteRenderer sr)
        {
            string n = sr.name;
            if (n.StartsWith("Darkness") || n.Contains("Glow") || n.StartsWith("Light") || n == "LuLight" || n.StartsWith("Vignette") || n.StartsWith("AlarmLight") || n == "TopDark" || n.StartsWith("Mask") || n.StartsWith("Telegraph")) return true;
            foreach (var t in sr.GetComponentsInParent<Transform>(true))
            {
                if (t.GetComponent<ActorSpawn>() != null || t.GetComponent<Interactable>() != null || t.GetComponent<Canvas>() != null) return true;
                if (t.name.StartsWith("Spawn") || t.name == "Player" || t.name.StartsWith("Marker_")) return true;
            }
            return false;
        }

        static string LayerOf(SpriteRenderer sr, out float parallax)
        {
            parallax = 0;
            var px = sr.GetComponentInParent<Parallax>();
            if (px != null)
            {
                parallax = px.follow;
                if (px.follow < 0) return "foreground";
                return px.follow >= 0.5f ? "parallax_far" : "parallax_mid";
            }
            foreach (var t in sr.GetComponentsInParent<Transform>(true)) if (t.name == "Solids") return "terrain";
            return sr.sortingOrder < 0 ? "decor_back" : sr.sortingOrder >= 20 ? "decor_front_high" : "decor_front";
        }
        static readonly string[] LayerOrder = { "parallax_far", "parallax_mid", "decor_back", "terrain", "decor_front", "decor_front_high", "foreground" };

        static bool IsColorBlock(Sprite s) => s == null || s.name == "Tile_Pixel" || s.name.StartsWith("Pixel") || (s.texture != null && s.texture.width <= 4 && s.texture.height <= 4);

        public static Result Export(string ids)
        {
            var only = string.IsNullOrEmpty(ids) ? null : new HashSet<string>(ids.Split(',', ' ').Where(x => x.Length > 0));
            var res = new Result();
            Directory.CreateDirectory(OutDir); Directory.CreateDirectory(Path.Combine(OutDir, "assets"));
            var prev = EditorSceneManager.GetActiveScene().path;
            var maps = new List<MapInfo>();
            var assetUse = new Dictionary<string, int>();
            var assetDone = new HashSet<string>();
            foreach (var r in EWRooms.All())
            {
                if (only != null && !only.Contains(r.id)) continue;
                string path = "Assets/Game/Scenes/" + r.scene + ".unity";
                if (!File.Exists(path)) continue;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var mi = ExportMap(r, res, assetUse, assetDone);
                if (mi != null) { maps.Add(mi); res.maps++; if (!mi.hasArt) res.colorOnly.Add(mi.map); }
            }
            res.assets = assetDone.Count;
            WriteIndex(maps, assetUse, res);
            if (!string.IsNullOrEmpty(prev) && File.Exists(prev)) EditorSceneManager.OpenScene(prev, OpenSceneMode.Single);
            res.bytes = Directory.GetFiles(OutDir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
            // zip (400MB 이하일 때)
            string zip = OutDir + ".zip";
            if (res.bytes <= 400L * 1024 * 1024)
            {
                try { if (File.Exists(zip)) File.Delete(zip); System.IO.Compression.ZipFile.CreateFromDirectory(OutDir, zip); res.zipped = true; res.zipNote = (new FileInfo(zip).Length / 1048576f).ToString("0.0") + "MB"; }
                catch (System.Exception e) { res.zipNote = "zip 실패: " + e.Message; }
            }
            else res.zipNote = "400MB 초과로 zip 생략";
            Last = res;
            File.WriteAllText("Temp/EWBridge/bg_export.txt", "maps=" + res.maps + " layers=" + res.layers + " assets=" + res.assets + " bytes=" + res.bytes + " zip=" + res.zipped + " " + res.zipNote + "\ncolorOnly=" + string.Join(",", res.colorOnly) + "\n" + string.Join("\n", res.colorChecks));
            return res;
        }

        static MapInfo ExportMap(RoomDef r, Result res, Dictionary<string, int> assetUse, HashSet<string> assetDone)
        {
            var map = Object.FindFirstObjectByType<MapController>();
            if (map == null) return null;
            var gen = map.transform.Find(EWSceneBuilder.GeneratedRoot);
            var b = map.bounds;
            string folder = r.id + "_" + Safe(r.title ?? r.scene);
            string dir = Path.Combine(OutDir, folder); Directory.CreateDirectory(Path.Combine(dir, "layers"));
            int W = Mathf.RoundToInt(b.width * PPU), H = Mathf.RoundToInt(b.height * PPU);
            var mi = new MapInfo { map = r.id, title = r.title, scene = r.scene, folder = folder, boundsX = b.xMin, boundsY = b.yMin, boundsW = b.width, boundsH = b.height, pixelsPerUnit = PPU, originWorldX = b.xMin, originWorldY = b.yMax, imageW = W, imageH = H };
            var all = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var bg = new List<(SpriteRenderer sr, string layer, float px)>();
            foreach (var sr in all)
            {
                if (!sr.enabled || sr.sprite == null) continue;
                if (gen != null && !sr.transform.IsChildOf(gen)) continue;
                if (Excluded(sr)) continue;
                var layer = LayerOf(sr, out float pf);
                bg.Add((sr, layer, pf));
            }
            foreach (var e in bg)
            {
                var sr = e.sr; var bb = sr.bounds;
                var use = new SpriteUse { sprite = sr.sprite.name, texture = sr.sprite.texture != null ? sr.sprite.texture.name : "", layer = e.layer, path = EWMapEdits.PathOf(gen, sr.transform), x = bb.center.x, y = bb.center.y, w = bb.size.x, h = bb.size.y, rotation = sr.transform.eulerAngles.z, color = "#" + ColorUtility.ToHtmlStringRGBA(sr.color), order = sr.sortingOrder, sortingLayer = sr.sortingLayerName, tiled = sr.drawMode != SpriteDrawMode.Simple };
                mi.sprites.Add(use);
                if (IsColorBlock(sr.sprite)) mi.colorBlocks++;
                else
                {
                    mi.artSprites++;
                    string key = AssetKey(sr.sprite);
                    assetUse.TryGetValue(key, out int n); assetUse[key] = n + 1;
                    if (assetDone.Add(key)) ExportSprite(sr.sprite, Path.Combine(OutDir, "assets", key + ".png"), res);
                }
            }
            mi.hasArt = mi.artSprites > 0;
            // 레이어별, 합친 그림
            var renderers = all.Cast<Renderer>().Concat(Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(x => !(x is SpriteRenderer))).Distinct().ToList();
            var state = renderers.ToDictionary(x => x, x => x.enabled);
            try
            {
                foreach (var ln in LayerOrder)
                {
                    var set = bg.Where(x => x.layer == ln).Select(x => (Renderer)x.sr).ToList();
                    if (set.Count == 0) continue;
                    foreach (var rr in renderers) rr.enabled = set.Contains(rr);
                    var li = new LayerInfo { name = ln, file = "layers/" + ln + ".png", count = set.Count, orderMin = set.Min(x => x.sortingOrder), orderMax = set.Max(x => x.sortingOrder), parallax = bg.Where(x => x.layer == ln).Select(x => x.px).DefaultIfEmpty(0).Average(), sortingLayers = string.Join(",", set.Select(x => x.sortingLayerName).Distinct()) };
                    RenderTiled(b, W, H, new Color(0, 0, 0, 0), Path.Combine(dir, "layers", ln), mi, false);
                    mi.layers.Add(li); res.layers++;
                }
                var allBg = bg.Select(x => (Renderer)x.sr).ToHashSet();
                foreach (var rr in renderers) rr.enabled = allBg.Contains(rr);
                var c = map.background; c.a = 1f;
                RenderTiled(b, W, H, c, Path.Combine(dir, "composite"), mi, true);
            }
            finally { foreach (var kv in state) if (kv.Key != null) kv.Key.enabled = kv.Value; }
            File.WriteAllText(Path.Combine(OutDir, r.id + ".json"), JsonUtility.ToJson(mi, true));
            return mi;
        }

        static string AssetKey(Sprite s)
        {
            string tex = s.texture != null ? s.texture.name : "notex";
            return Safe(s.name == tex ? s.name : tex + "__" + s.name);
        }

        /// <summary>한 변이 MaxSide 를 넘으면 타일로 나눠 렌더한다. 포인트 샘플, sRGB 그대로 (원본 색), 알파 유지.</summary>
        static void RenderTiled(Rect b, int W, int H, Color clear, string fileNoExt, MapInfo mi, bool composite)
        {
            int tx = Mathf.CeilToInt(W / (float)MaxSide), ty = Mathf.CeilToInt(H / (float)MaxSide);
            if (composite) { mi.tilesX = tx; mi.tilesY = ty; }
            for (int row = 0; row < ty; row++)
                for (int col = 0; col < tx; col++)
                {
                    int px0 = col * MaxSide, py0 = row * MaxSide;   // 픽셀 (왼쪽 위 기준)
                    int w = Mathf.Min(MaxSide, W - px0), h = Mathf.Min(MaxSide, H - py0);
                    var view = new Rect(b.xMin + px0 / (float)PPU, b.yMax - (py0 + h) / (float)PPU, w / (float)PPU, h / (float)PPU);
                    string file = tx * ty == 1 ? fileNoExt + ".png" : fileNoExt + "_r" + row + "c" + col + ".png";
                    Render(view, w, h, clear, file);
                }
        }

        static void Render(Rect view, int w, int h, Color clear, string file)
        {
            var go = new GameObject("_BgExportCam");
            RenderTexture rt = null; Texture2D tex = null;
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.orthographic = true; cam.orthographicSize = view.height / 2f; cam.aspect = view.width / view.height;
                cam.transform.position = new Vector3(view.center.x, view.center.y, -50f);
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = clear; cam.nearClipPlane = 0.01f; cam.farClipPlane = 1000f;
                cam.allowMSAA = false; cam.allowHDR = false;
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { filterMode = FilterMode.Point, antiAliasing = 1 };
                cam.targetTexture = rt;
                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(file, tex.EncodeToPNG());
                cam.targetTexture = null;
            }
            finally { if (rt != null) Object.DestroyImmediate(rt); if (tex != null) Object.DestroyImmediate(tex); Object.DestroyImmediate(go); }
        }

        /// <summary>스프라이트 하나를 PNG 로 (읽기 불가 텍스처도 Blit 으로 복사, 아틀라스는 그 영역만). 원본 PNG 파일과 몇 픽셀을 비교해 색이 같은지 기록한다.</summary>
        static void ExportSprite(Sprite s, string file, Result res)
        {
            var src = s.texture; if (src == null) return;
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var r = s.textureRect;
            int x = Mathf.RoundToInt(r.x), y = Mathf.RoundToInt(r.y), w = Mathf.Max(1, Mathf.RoundToInt(r.width)), h = Mathf.Max(1, Mathf.RoundToInt(r.height));
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(x, y, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(file, tex.EncodeToPNG());
            // 색 검사: 원본 파일(디스크의 PNG 를 바이트로 읽음, 임포트 설정과 무관)과 비교 (처음 몇 개만)
            if (res.colorChecks.Count < 6)
            {
                string apath = AssetDatabase.GetAssetPath(src);
                if (!string.IsNullOrEmpty(apath) && apath.EndsWith(".png") && File.Exists(apath))
                {
                    var orig = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                    orig.LoadImage(File.ReadAllBytes(apath));
                    if (orig.width == src.width && orig.height == src.height)
                    {
                        int maxDiff = 0, n = 0;
                        for (int k = 0; k < 9; k++)
                        {
                            int sx = Mathf.Clamp(w * (k % 3 + 1) / 4, 0, w - 1), sy = Mathf.Clamp(h * (k / 3 + 1) / 4, 0, h - 1);
                            Color32 a = tex.GetPixel(sx, sy), o = orig.GetPixel(x + sx, y + sy);
                            if (o.a < 8 && a.a < 8) continue;
                            maxDiff = Mathf.Max(maxDiff, Mathf.Abs(a.r - o.r), Mathf.Abs(a.g - o.g), Mathf.Abs(a.b - o.b), Mathf.Abs(a.a - o.a)); n++;
                        }
                        res.colorChecks.Add(Path.GetFileName(file) + ": 표본 " + n + "개, 원본과 최대 차이 " + maxDiff + "/255 (읽기 " + (src.isReadable ? "가능" : "불가") + ")");
                    }
                    Object.DestroyImmediate(orig);
                }
            }
            Object.DestroyImmediate(tex);
        }

        static void WriteIndex(List<MapInfo> maps, Dictionary<string, int> assetUse, Result res)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# 배경 내보내기 (EW/Export Backgrounds, 2026-11-28 6차 9번)");
            sb.AppendLine();
            sb.AppendLine("읽기 전용 내보내기. 원본 그림, GUID, 임포트 설정은 바꾸지 않았다. 유닛당 " + PPU + " 픽셀, 포인트 샘플, 알파 유지. 가져오기 규칙: ../BACKGROUND_IMPORT_FORMAT.md");
            sb.AppendLine();
            sb.AppendLine("타일: composite 한 변이 " + MaxSide + " 픽셀을 넘으면 composite_r{행}c{열}.png 로 나뉜다. 이어붙이기: 열 c 의 왼쪽 = c x " + MaxSide + " 픽셀, 행 r 의 위 = r x " + MaxSide + " 픽셀 (예: python PIL 로 Image.new 후 paste).");
            sb.AppendLine();
            sb.AppendLine("| 맵 | 이름 | 크기 (유닛) | 그림 (픽셀) | 레이어 | 배경 그림 | 그림 스프라이트 | 색 블록 | 폴더 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (var m in maps) sb.AppendLine("| " + m.map + " | " + m.title + " | " + m.boundsW + " x " + m.boundsH + " | " + m.imageW + " x " + m.imageH + (m.tilesX * m.tilesY > 1 ? " (타일 " + m.tilesX + "x" + m.tilesY + ")" : "") + " | " + string.Join(", ", m.layers.Select(l => l.name)) + " | " + (m.hasArt ? "있음" : "색 블록뿐") + " | " + m.artSprites + " | " + m.colorBlocks + " | [" + m.folder + "](" + m.folder + "/composite.png) |");
            sb.AppendLine();
            sb.AppendLine("배경이 색 블록뿐인 맵: " + (res.colorOnly.Count > 0 ? string.Join(", ", res.colorOnly) : "없음"));
            sb.AppendLine();
            sb.AppendLine("## 에셋 사용 횟수 (assets/)");
            sb.AppendLine();
            sb.AppendLine("| 에셋 | 사용 횟수 |");
            sb.AppendLine("|---|---|");
            foreach (var kv in assetUse.OrderByDescending(k => k.Value).ThenBy(k => k.Key)) sb.AppendLine("| [" + kv.Key + "](assets/" + kv.Key + ".png) | " + kv.Value + " |");
            sb.AppendLine();
            sb.AppendLine("## 색 검사 (내보낸 에셋과 원본 PNG 의 표본 픽셀)");
            sb.AppendLine();
            foreach (var c in res.colorChecks) sb.AppendLine("- " + c);
            File.WriteAllText(Path.Combine(OutDir, "INDEX.md"), sb.ToString());
        }
    }
}
