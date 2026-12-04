using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace EW.Tests
{
    /// <summary>
    /// 2026-11-28 6차 6번: 검수(Esc) 프리셋 누락 검사. 이야기 코드의 모든 연출(Cutscene.Play / Play 의 id)과 보스전의 단계 시작, 단계 전환, 전투 직후 지점이
    /// 프리셋(world_layout.json 의 events, covers)에 등록되어 있는지 본다. 누락이 있으면 실패하고, 표를 Output/PRESET_COVERAGE.md 에 쓴다.
    /// covers 는 Tools/rebuild_layout.py 의 COVERS 에서 만든다 (각 프리셋에서 시작하면 재생되는 연출, PlayMode 스윕으로 확인한 값).
    /// </summary>
    public class PresetCoverageTests
    {
        /// <summary>프리셋이 필요 없는 연출과 이유.</summary>
        public static readonly Dictionary<string, string> Exempt = new Dictionary<string, string>
        {
            { "k_wire_ride", "옛 분쇄기 전선 자동 이동 (3차 9번에서 플레이어가 직접 타게 바뀐 뒤 부르는 곳 없음)" },
        };

        /// <summary>보스전 지점 -> 프리셋 id.</summary>
        public static readonly (string point, string preset)[] BossPoints =
        {
            ("베넬 전투 시작", "ch1_venelle"), ("베넬 전투 직후 (처치 / 살림 선택)", "ch1_kill_choice"),
            ("메이린 전투 시작", "ch7_meilin"), ("메이린 전투 시작 (베넬 없음)", "ch7_meilin_solo"), ("메이린 전투 직후", "ch7_meilin_after"), ("메이린 전투 직후 죽인다 / 데려간다", "ch7_meilin_kill"),
            ("라비엘 조우 시작", "ch8_raviel"), ("라비엘 조우 직후", "ch8_raviel_after"),
            ("라크리모사 전투 시작", "ch9_lacrimosa"), ("라크리모사 전투 직후", "ch9_lacrimosa_after"),
            ("보안 프로그램 전투 시작", "ch10_analyzer"), ("보안 프로그램 전투 직후", "ch10_security_after"),
            ("아우렐리우스 1단계 시작", "ch10_final"), ("1단계 -> 2단계 전환 연출 (한계 방출 3, 세 아이들)", "ch10_final_after1"), ("2단계 시작", "ch10_final_ui"),
            ("2단계 -> 3단계 전환 연출 (UI 간섭)", "ch10_final_uichange"), ("3단계 (UI 간섭) 시작", "ch10_final_p3"), ("최종전 직후 (폭발)", "ch10_final_after3"), ("크레딧", "ch10_credits"),
        };

        static HashSet<string> SourceCutscenes()
        {
            var ids = new HashSet<string>();
            var re = new Regex(@"(?:Cutscene\.Play|[^.\w]Play)\(g, ""([A-Za-z0-9_]+)""");
            foreach (var dir in new[] { "Assets/Game/Scripts/Runtime/Story", "Assets/Game/Scripts/Runtime/Rebuild" })
                foreach (var f in Directory.GetFiles(dir, "*.cs"))
                    foreach (Match m in re.Matches(File.ReadAllText(f))) ids.Add(m.Groups[1].Value);
            return ids;
        }

        [Test]
        public void AllCutscenesAndBossPoints_HavePresets()
        {
            var layout = File.ReadAllText("Assets/Game/Resources/EW/world_layout.json");
            var data = JsonUtility.FromJson<LayoutCovers>(layout);
            var presets = data.events.ToDictionary(e => e.id, e => e);
            var covered = new Dictionary<string, List<string>>();
            foreach (var e in data.events) if (e.covers != null) foreach (var c in e.covers) { if (!covered.TryGetValue(c, out var l)) covered[c] = l = new List<string>(); l.Add(e.id); }
            var ids = SourceCutscenes().OrderBy(x => x).ToList();
            var missing = new List<string>();
            var sb = new StringBuilder();
            sb.AppendLine("# 검수 프리셋 표 (6차 6번, PresetCoverageTests 가 만든다)");
            sb.AppendLine();
            sb.AppendLine("## 보스전 지점");
            sb.AppendLine();
            sb.AppendLine("| 지점 | 프리셋 | 있음 |");
            sb.AppendLine("|---|---|---|");
            foreach (var bp in BossPoints)
            {
                bool has = presets.ContainsKey(bp.preset);
                if (!has) missing.Add("보스 지점 " + bp.point + " (" + bp.preset + ")");
                sb.AppendLine("| " + bp.point + " | " + bp.preset + (has ? " (" + presets[bp.preset].label + ")" : "") + " | " + (has ? "있음" : "없음") + " |");
            }
            sb.AppendLine();
            sb.AppendLine("## 연출 시작점 (이야기 코드의 연출 id " + ids.Count + "개)");
            sb.AppendLine();
            sb.AppendLine("| 연출 | 프리셋 | 있음 |");
            sb.AppendLine("|---|---|---|");
            foreach (var id in ids)
            {
                // 접두어 id (q_retch_said_ + 번호) 는 그 접두어로 시작하는 연출을 덮는 프리셋
                var ps = covered.Where(k => k.Key == id || (id.EndsWith("_") && k.Key.StartsWith(id))).SelectMany(k => k.Value).ToList();
                bool has = ps.Count > 0;
                bool ex = Exempt.TryGetValue(id, out var why);
                if (!has && !ex) missing.Add("연출 " + id);
                sb.AppendLine("| " + id + " | " + (has ? string.Join(", ", ps.Distinct()) : ex ? "(필요 없음: " + why + ")" : "") + " | " + (has ? "있음" : ex ? "제외" : "없음") + " |");
            }
            Directory.CreateDirectory("Output");
            File.WriteAllText("Output/PRESET_COVERAGE.md", sb.ToString());
            Assert.That(missing, Is.Empty, "프리셋 누락: " + string.Join(", ", missing));
        }

        [System.Serializable] class LayoutCovers { public List<Ev> events = new List<Ev>(); }
        [System.Serializable] class Ev { public string id, label; public string[] covers; }
    }
}
