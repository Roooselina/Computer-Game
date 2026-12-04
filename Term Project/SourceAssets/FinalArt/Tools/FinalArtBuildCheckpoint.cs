#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EW.EditorTools
{
    public static class FinalArtBuildCheckpoint
    {
        public static void AuditAndBuild()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string qa = Path.Combine(root, "Docs", "FinalArt", "QA");
            var imported = new List<string> { "path\tname\tguid\tlocal-id\trect\tpivot\tppu" };
            foreach (string path in File.ReadLines(Path.Combine(qa, "FinalArtAuditInput.txt")))
            {
                if (string.IsNullOrWhiteSpace(path)) continue;
                var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                if (sprites.Length == 0) throw new InvalidOperationException("Missing Sprite: " + path);
                foreach (Sprite sprite in sprites)
                {
                    if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long id))
                        throw new InvalidOperationException("Missing local ID: " + path);
                    imported.Add(string.Join("\t", path, sprite.name, guid, id, sprite.rect, sprite.pivot, sprite.pixelsPerUnit));
                }
            }
            var clips = new List<string> { "path\tsprite-keys\tfps\tduration" };
            foreach (string guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/Game/Art/Generated/Anim" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                var keys = AnimationUtility.GetObjectReferenceCurveBindings(clip)
                    .Where(x => x.type == typeof(SpriteRenderer) && x.propertyName == "m_Sprite")
                    .SelectMany(x => AnimationUtility.GetObjectReferenceCurve(clip, x)).ToArray();
                if (keys.Length == 0) continue;
                if (keys.Any(key => !(key.value is Sprite)))
                    throw new InvalidOperationException("Broken Sprite key: " + path);
                clips.Add(string.Join("\t", path, keys.Length, clip.frameRate, clip.length));
            }
            File.WriteAllLines(Path.Combine(qa, "Checkpoint_Imported_Sprites.tsv"), imported);
            File.WriteAllLines(Path.Combine(qa, "Checkpoint_Animation_Refs.tsv"), clips);
            string output = Path.Combine(root, "Builds", "FinalArtCheckpoint", "Windows");
            Directory.CreateDirectory(output);
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = Path.Combine(output, "ElectricWorld_LastLight.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build: " + report.summary.result);
            Debug.Log($"Final Art checkpoint: {imported.Count - 1} sprites; {clips.Count - 1} clips; Windows build succeeded.");
        }
    }
}
#endif
