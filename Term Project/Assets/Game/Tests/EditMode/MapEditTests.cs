using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using EW.EditorTools;

namespace EW.Tests
{
    /// <summary>
    /// 2026-11-27 5차 8번: 맵 구조 편집 데이터 (Assets/Game/Data/MapEdits/*.json) 가 만들어진 씬에 맞게 들어갔는지 (씬 파일을 연다).
    /// 추가한 것이 있고 맵 경계 안, 이동한 대상이 그 자리, 지운 대상이 없음, 추가한 장식에 충돌체가 없음 (낙하 방지, 길 막힘에 영향 없음),
    /// 파이프는 가로이고 어두운 색.
    /// </summary>
    public class MapEditTests
    {
        [Test]
        public void MapEdits_AppliedInsideBoundsNoColliders()
        {
            if (!Directory.Exists(EWMapEdits.Dir)) { Assert.Pass("편집 데이터 없음"); return; }
            var report = new System.Collections.Generic.List<string>();
            foreach (var file in Directory.GetFiles(EWMapEdits.Dir, "*.json"))
            {
                var mapId = Path.GetFileNameWithoutExtension(file);
                var data = EWMapEdits.Load(mapId);
                Assert.That(data, Is.Not.Null, file);
                var scenePath = Directory.GetFiles("Assets/Game/Scenes", mapId + "_*.unity").FirstOrDefault();
                Assert.That(scenePath, Is.Not.Null, mapId + " 씬");
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                try
                {
                    var map = scene.GetRootGameObjects().Select(g => g.GetComponent<MapController>()).First(m => m != null);
                    var gen = map.transform.Find(EW.EditorTools.EWSceneBuilder.GeneratedRoot);
                    var addRoot = gen.Find(EWMapEdits.AddRoot);
                    var b = map.bounds;
                    int adds = 0, moves = 0, dels = 0, mods = 0;
                    foreach (var e in data.edits)
                    {
                        Assert.That(new[] { "add", "move", "delete", "modify" }, Does.Contain(e.op), mapId + " op");
                        if (e.op == "add") adds++;
                        if (e.op == "move")
                        {
                            moves++;
                            var t = EWMapEdits.Resolve(gen, e.target);
                            Assert.That(t, Is.Not.Null, mapId + " 이동 대상 " + e.target);
                            Assert.That(Vector2.Distance(t.position, new Vector2(e.x, e.y)), Is.LessThan(0.01f), mapId + " 이동 위치 " + e.target);
                            Assert.That(b.Contains(new Vector2(e.x, e.y)), Is.True, mapId + " 이동이 맵 경계 안");
                        }
                        if (e.op == "delete")
                        {
                            dels++;
                            var t = EWMapEdits.Resolve(gen, e.target);   // 지운 것은 경로가 밀리지 않게 꺼 둔다 (게임에 안 보이고 충돌도 없다)
                            Assert.That(t == null || !t.gameObject.activeSelf, Is.True, mapId + " 지운 대상이 보인다 " + e.target);
                        }
                        if (e.op == "modify") { mods++; Assert.That(EWMapEdits.Resolve(gen, e.target), Is.Not.Null, mapId + " 변경 대상 " + e.target); }
                    }
                    if (adds > 0)
                    {
                        Assert.That(addRoot, Is.Not.Null, mapId + " 추가 묶음");
                        Assert.That(addRoot.childCount, Is.EqualTo(adds), mapId + " 추가한 개수");
                        foreach (Transform ch in addRoot)
                        {
                            Assert.That(b.Contains((Vector2)ch.position), Is.True, mapId + " 추가가 맵 경계 안 " + ch.name);
                            Assert.That(ch.GetComponentsInChildren<Collider2D>(true), Is.Empty, mapId + " 추가 장식에 충돌체 없음 " + ch.name);
                            foreach (var sr in ch.GetComponentsInChildren<SpriteRenderer>(true).Where(s => s.name == "DecoPipe_H"))
                            {
                                Assert.That(sr.bounds.size.x, Is.GreaterThanOrEqualTo(sr.bounds.size.y), mapId + " 추가 파이프는 가로");
                                Assert.That(PipePalette.Luminance(sr.color), Is.LessThanOrEqualTo(PipePalette.MaxLuminance), mapId + " 추가 파이프는 어두운 색");
                            }
                        }
                    }
                    report.Add(mapId + ": 추가 " + adds + ", 이동 " + moves + ", 삭제 " + dels + ", 변경 " + mods);
                }
                finally { EditorSceneManager.CloseScene(scene, true); }
            }
            Debug.Log("[EW] 맵 편집 검사\n" + string.Join("\n", report));
        }
    }
}
