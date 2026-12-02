using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace EW.EditorTools
{
    public static class FinalArtResumeImportAudit
    {
        public static string Run()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string audit = Path.Combine(root, "Docs", "FinalArt", "QA");
            string listing = Path.Combine(audit, "Resume_Asset_Diff_Verified.txt");
            var changed = File.ReadLines(listing)
                .Where(line => line.StartsWith("Assets/", StringComparison.Ordinal)).ToArray();
            var ids = new List<string> { "path\tname\tguid\tlocal-id\trect\tpivot\tppu" };
            var clips = new List<string>();
            foreach (string path in changed)
            {
                Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                if (sprites.Length == 0) throw new InvalidOperationException("Missing imported Sprite: " + path);
                foreach (Sprite sprite in sprites)
                {
                    if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long id))
                        throw new InvalidOperationException("Missing imported ID: " + path + " " + sprite.name);
                    ids.Add(string.Join("\t", path, sprite.name, guid, id, sprite.rect,
                        sprite.pivot, sprite.pixelsPerUnit));
                }
            }
            foreach (string character in new[] { "meilin", "edward", "edwardKid" })
            {
                string directory = "Assets/Game/Art/Generated/Anim/" + character;
                string[] paths = AssetDatabase.FindAssets("t:AnimationClip", new[] { directory })
                    .Select(AssetDatabase.GUIDToAssetPath).ToArray();
                if (paths.Length == 0) throw new InvalidOperationException("No clips: " + directory);
                foreach (string path in paths)
                {
                    AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                    var sprites = AnimationUtility.GetObjectReferenceCurveBindings(clip)
                        .Where(binding => binding.type == typeof(SpriteRenderer) && binding.propertyName == "m_Sprite")
                        .SelectMany(binding => AnimationUtility.GetObjectReferenceCurve(clip, binding)).ToArray();
                    if (sprites.Length == 0 || sprites.Any(key => !(key.value is Sprite)))
                        throw new InvalidOperationException("Missing Sprite key: " + path);
                    clips.Add(path + "\t" + sprites.Length + "\t" + clip.frameRate + "\t" + clip.length);
                }
            }
            File.WriteAllLines(Path.Combine(audit, "Resume_Unity_Imported_Sprite_IDs.tsv"), ids);
            File.WriteAllLines(Path.Combine(audit, "Resume_Unity_Animation_References.tsv"),
                new[] { "path\tkey-count\tfps\tduration" }.Concat(clips));
            return $"{ids.Count - 1} imported Sprites, {clips.Count} AnimationClips";
        }
    }
}
