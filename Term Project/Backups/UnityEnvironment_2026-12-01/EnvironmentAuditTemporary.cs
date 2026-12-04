using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace EW.EditorTools
{
    public static class EnvironmentAuditTemporary
    {
        const string Report = "Docs/FinalPolish/QA/UnityEnvironment_2026-12-01/scene-audit.txt";
        const string Title = "Assets/Game/Scenes/Title.unity";
        static string[] paths;
        static int index;
        static double sampleAt;
        static void Log(string text) => File.AppendAllText(Report, text + Environment.NewLine);

        public static void Run()
        {
            File.WriteAllText(Report, "");
            var builds = EditorBuildSettings.scenes.ToDictionary(s => s.path, s => s.enabled);
            var config = GameConfig.Load();
            paths = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(x => x).ToArray();
            Log($"Startup: scene={SceneManager.GetActiveScene().path}; playing={EditorApplication.isPlaying}; startOverride={EditorSceneManager.playModeStartScene}");
            Log($"Pipeline: {GraphicsSettings.currentRenderPipeline}; quality={QualitySettings.names[QualitySettings.GetQualityLevel()]}; sceneAssets={paths.Length}; enabled={builds.Count(x => x.Value)}; disabled={builds.Count(x => !x.Value)}");
            foreach (var item in builds.Where(x => !paths.Contains(x.Key))) Log("Missing build scene " + item.Key);
            foreach (var p in paths)
            {
                var scene = EditorSceneManager.OpenScene(p);
                var roots = scene.GetRootGameObjects();
                var objects = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
                var cameras = objects.SelectMany(o => o.GetComponents<Camera>()).ToArray();
                var lights = objects.SelectMany(o => o.GetComponents<Light>()).ToArray();
                var canvases = objects.SelectMany(o => o.GetComponents<Canvas>()).ToArray();
                var systems = objects.SelectMany(o => o.GetComponents<EventSystem>()).ToArray();
                var renderers = objects.SelectMany(o => o.GetComponents<Renderer>()).ToArray();
                var map = objects.Select(o => o.GetComponent<MapController>()).FirstOrDefault(m => m != null);
                var cams = string.Join(" | ", cameras.Select(c => $"{c.name}/{c.tag}, active={c.isActiveAndEnabled}, mask=0x{c.cullingMask:X8}, display={c.targetDisplay}, depth={c.depth}, position={c.transform.position.ToString("F2")}, target={c.targetTexture?.name ?? "Display"}, ortho={c.orthographic}, visibleRenderers={renderers.Count(r => r.enabled && r.gameObject.activeInHierarchy && (c.cullingMask & (1 << r.gameObject.layer)) != 0 && GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(c), r.bounds))}"));
                Log($"EDIT {p}; build={(builds.TryGetValue(p, out var enabled) ? (enabled ? "enabled" : "disabled") : "unlisted")}; objects={objects.Length}; inactive={objects.Count(o => !o.activeInHierarchy)}; missingScripts={objects.Sum(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount)}; lights={lights.Count(l => l.isActiveAndEnabled)}/{lights.Length}; canvases={canvases.Count(c => c.isActiveAndEnabled)}/{canvases.Length}; eventSystems={systems.Count(e => e.isActiveAndEnabled)}/{systems.Length}; map={map?.mapId}; configScene={(map == null ? "" : config.GetMap(map.mapId)?.scene)}; camera={cams}");
            }

            EditorApplication.playModeStateChanged += StateChanged;
            EditorApplication.update += Tick;
            Next();
        }

        static void Next()
        {
            if (index == paths.Length)
            {
                EditorSceneManager.OpenScene(Title);
                Log("COMPLETE");
                EditorApplication.Exit(0);
                return;
            }

            EditorSceneManager.OpenScene(paths[index]);
            EditorApplication.isPlaying = true;
        }

        static void StateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode) sampleAt = EditorApplication.timeSinceStartup + 0.45;
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                index++;
                EditorApplication.delayCall += Next;
            }
        }

        static void Tick()
        {
            if (sampleAt == 0 || EditorApplication.timeSinceStartup < sampleAt || !EditorApplication.isPlaying) return;
            sampleAt = 0;
            try
            {
                var camera = Camera.main;
                string pixels = "none";
                if (camera != null)
                {
                    var original = camera.targetTexture;
                    var previous = RenderTexture.active;
                    var target = original != null ? original : RenderTexture.GetTemporary(320, 180, 16);
                    var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                    try
                    {
                        camera.targetTexture = target;
                        camera.Render();
                        RenderTexture.active = target;
                        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                        var colors = image.GetPixels32();
                        pixels = $"nonBlack={colors.Count(c => c.r != 0 || c.g != 0 || c.b != 0)}/{colors.Length}, unique={colors.Distinct().Count()}";
                    }
                    finally
                    {
                        RenderTexture.active = previous;
                        camera.targetTexture = original;
                        if (original == null) RenderTexture.ReleaseTemporary(target);
                        UnityEngine.Object.DestroyImmediate(image);
                    }
                }
                var game = Game.I;
                var display = Camera.allCameras.Count(c => c.targetDisplay == 0 && c.targetTexture == null);
                Log($"PLAY {paths[index]}; actual={SceneManager.GetActiveScene().path}; state={game?.State != null}; map={game?.CurrentMapId}; players={UnityEngine.Object.FindObjectsByType<PlayerController>().Length}; camera={camera?.name}; displayCameras={display}; canvases={UnityEngine.Object.FindObjectsByType<Canvas>().Length}; fade={game?.UI.FadeAlpha}; pixels={pixels}");
            }
            catch (Exception ex) { Log("PLAY ERROR " + paths[index] + " " + ex); }
            EditorApplication.isPlaying = false;
        }
    }
}
