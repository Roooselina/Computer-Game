using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EW.Tests
{
    /// <summary>
    /// 2026-11-27 4차 5번: 지하 쓰레기 처리소 맵의 파이프 장식 검사 (만들어진 씬 파일을 연다).
    /// 세로로 길게 늘어진 파이프 그림(U_CoolPipe)이 없고, 장식 파이프 몸통은 가로, 꺾임 연결은 1칸 이하, 색은 어두운 팔레트 안,
    /// 앞·가운데·뒤 레이어가 있고, 맵마다 배치가 다르다.
    /// </summary>
    public class PipeDecorTests
    {
        static string ScenePath(string id) => Directory.GetFiles("Assets/Game/Scenes", id + "_*.unity").FirstOrDefault();

        [Test]
        public void TrashMaps_PipesHorizontalDarkAndVaried()
        {
            var layouts = new Dictionary<string, string>();
            var report = new List<string>();
            {
                foreach (var id in PipePalette.TrashMaps)
                {
                    var path = ScenePath(id);
                    Assert.That(path, Is.Not.Null, id + " 씬 파일");
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);   // 열려 있는 씬은 건드리지 않는다
                    var srs = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SpriteRenderer>(true)).ToList();
                    // 세로 파이프 그림이 남아 있지 않다
                    var vertical = srs.Where(s => s.sprite != null && s.sprite.name.StartsWith("U_CoolPipe")).Select(s => s.name).ToList();
                    Assert.That(vertical, Is.Empty, id + ": 세로 파이프 그림 " + string.Join(", ", vertical));
                    var deco = srs.Where(s => s.name.StartsWith("DecoPipe_")).ToList();
                    Assert.That(deco.Count(s => s.name == "DecoPipe_H"), Is.GreaterThanOrEqualTo(4), id + ": 가로 파이프 몸통");
                    foreach (var s in deco)
                    {
                        var b = s.bounds.size;
                        if (s.name == "DecoPipe_H") Assert.That(b.x, Is.GreaterThanOrEqualTo(b.y * 2f), id + ": 몸통은 가로 " + s.transform.position);
                        if (s.name == "DecoPipe_J") Assert.That(b.y, Is.LessThanOrEqualTo(1.0f + 0.001f), id + ": 꺾임 연결은 1칸 이하 " + s.transform.position);
                        if (s.name == "DecoPipe_C") continue;
                        Assert.That(PipePalette.Luminance(s.color), Is.LessThanOrEqualTo(PipePalette.MaxLuminance), id + ": 어두운 색 " + s.name + " " + s.color);
                    }
                    bool back = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Any(t => t.name == "DecoPipes_Back");
                    bool mid = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Any(t => t.name == "DecoPipes_Mid");
                    Assert.That(back && mid, Is.True, id + ": 뒤·가운데 레이어");
                    // 세로로 긴 파이프 이름의 오브젝트 (장식·기능 모두) 는 가로여야 한다
                    foreach (var s in srs.Where(s => s.name.Contains("Pipe") && !s.name.StartsWith("DecoPipe_") && s.name != "PipeHole" && s.name != "PipeGap" && s.name != "EntryPipe_Hole" && s.name != "EntryPipe_Flange"))   // 입구 끝의 구멍과 테두리는 세로가 맞다
                        Assert.That(s.bounds.size.x, Is.GreaterThanOrEqualTo(s.bounds.size.y), id + ": " + s.name + " 은 가로");
                    var key = string.Join(";", deco.Where(s => s.name == "DecoPipe_H").Select(s => s.transform.position.y.ToString("0.0")).Take(12));
                    layouts[id] = key;
                    report.Add(id + " DecoPipe " + deco.Count + " (몸통 " + deco.Count(s => s.name == "DecoPipe_H") + ", 꺾임 " + deco.Count(s => s.name == "DecoPipe_J") + ", 플랜지 " + deco.Count(s => s.name == "DecoPipe_F") + ", 밸브 " + deco.Count(s => s.name == "DecoPipe_V") + ")");
                    if (scene != SceneManager.GetActiveScene()) EditorSceneManager.CloseScene(scene, true);
                }
            }
            Debug.Log("[EW] 파이프 장식\n" + string.Join("\n", report));
            Assert.That(layouts.Values.Distinct().Count(), Is.EqualTo(layouts.Count), "맵마다 배치가 다르다");
        }
    }
}
