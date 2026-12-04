using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace EW.Tests
{
    /// <summary>
    /// 2026-11-30 사운드 설정 (Docs/설정/사운드 설정.md): SoundBank 신호가 실제로 존재하는 대사 줄, 맵, 진행 플래그, 코드 신호를 가리키는지 검사한다.
    /// 신호 이름을 잘못 적으면 소리가 조용히 안 나기 때문에 데이터 단계에서 잡는다.
    /// </summary>
    public class SoundBankDataTests
    {
        static SoundBank Bank()
        {
            var b = UnityEditor.AssetDatabase.LoadAssetAtPath<SoundBank>("Assets/Game/Resources/EW/Audio/SoundBank.asset");
            Assert.That(b, Is.Not.Null, "SoundBank.asset 없음 (EW/Sound/Build Sound Bank)");
            return b;
        }

        static string scripts;
        static string Scripts()
        {
            if (scripts == null)
                scripts = string.Join("\n", Directory.GetFiles("Assets/Game/Scripts/Runtime", "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText));
            return scripts;
        }

        [Test]
        public void Sounds_AllHaveClipsAndValidLoops()
        {
            var b = Bank();
            Assert.That(b.sounds.Count, Is.EqualTo(94), "기존 92개와 쓰레기장 발소리, 바이너리 분석기 전투 OST");
            foreach (var s in b.sounds)
            {
                Assert.That(s.clip, Is.Not.Null, "음원 없음 " + s.id);
                Assert.That(s.clip.length, Is.GreaterThan(0.05f), "길이 0 " + s.id);
                if (s.loopEnd > 0) Assert.That(s.loopEnd, Is.LessThanOrEqualTo(s.clip.length + 0.01f), "반복 끝이 음원 밖 " + s.id);
                if (s.loopStart > 0) Assert.That(s.loopStart, Is.LessThan(s.clip.length), "반복 시작이 음원 밖 " + s.id);
            }
            Assert.That(b.sounds.Select(s => s.id).Distinct().Count(), Is.EqualTo(b.sounds.Count), "id 중복");
        }

        [Test]
        public void Round2Cues_UseClipOffsetsAndCombatStart()
        {
            var b = Bank();
            var transfer = b.cues.Single(c => c.id == "pc_send").actions.Single();
            Assert.That(transfer.delay, Is.Zero);
            Assert.That(transfer.offset, Is.EqualTo(2f));
            Assert.That(transfer.fadeIn, Is.GreaterThan(0f));

            var landing = b.cues.Single(c => c.id == "c02_v_land").actions.Single();
            Assert.That(landing.sound, Is.EqualTo("predator_slam"));
            Assert.That(landing.op, Is.EqualTo(CueOp.PlayOnce));

            var battle = b.cues.Single(c => c.id == "lac_fight");
            Assert.That(battle.trigger, Is.EqualTo("code:boss_start:lacrimosa"));
            Assert.That(battle.actions.Single().sound, Is.EqualTo("bgm_analyzer_ost"));
        }

        [Test]
        public void Cues_PointAtExistingLinesMapsFlagsAndHooks()
        {
            var b = Bank();
            var db = DialogueDB.Parse(File.ReadAllText("Assets/Game/Data/Dialogue/dialogue_ko.json"));
            var maps = new HashSet<string>(Regex.Matches(File.ReadAllText("Assets/Game/Resources/EW/world_layout.json"), "\"id\"\\s*:\\s*\"([PCM][0-9]+)\"").Cast<Match>().Select(m => m.Groups[1].Value));
            var ai = File.ReadAllText("Assets/Game/Resources/EW/boss_ai.json");
            string src = Scripts();
            var problems = new List<string>();
            foreach (var c in b.cues)
            {
                string t = c.trigger ?? "";
                int colon = t.IndexOf(':');
                string kind = colon > 0 ? t.Substring(0, colon) : "", arg = colon > 0 ? t.Substring(colon + 1) : "";
                switch (kind)
                {
                    case "line":
                    case "choice":
                        {
                            var parts = arg.Split('#');
                            if (parts.Length != 2 || !int.TryParse(parts[1], out int n)) { problems.Add(c.id + ": 형식 " + t); break; }
                            if (!db.entries.TryGetValue(parts[0], out var e)) { problems.Add(c.id + ": 없는 대사 " + parts[0]); break; }
                            int max = kind == "line" ? e.lines.Length : (e.choices != null ? e.choices.Length : 0);
                            if (n < 0 || n >= max) problems.Add(c.id + ": 범위 밖 " + t + " (" + max + ")");
                            break;
                        }
                    case "map":
                    case "leave":
                        if (!maps.Contains(arg)) problems.Add(c.id + ": 없는 맵 " + arg);
                        break;
                    case "cut":
                    case "cutend":
                        if (!src.Contains("\"" + arg + "\"")) problems.Add(c.id + ": 코드에 없는 연출 id " + arg);
                        break;
                    case "code":
                    case "act":
                        if (src.Contains("\"" + t + "\"")) break;
                        if (src.Contains("\"" + t.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9') + "\" + ")) break;   // "code:predator_shot_" + 번호
                        {
                            // 동적 신호: 앞부분 + 이름 (code:boss:보스.스킬, code:chase_shot:이름, act:reveal:이름, code:limit:대사)
                            int last = t.LastIndexOf(':');
                            string head = t.Substring(0, last + 1), tail = t.Substring(last + 1);
                            if (!src.Contains("\"" + head + "\"")) { problems.Add(c.id + ": 코드에 없는 신호 " + t); break; }
                            if (head.StartsWith("code:boss"))
                            {
                                var bs = tail.Split('.');
                                if (!ai.Contains("\"" + bs[0] + "\"")) problems.Add(c.id + ": 없는 보스 " + bs[0]);
                                if (bs.Length > 1 && !ai.Contains("\"" + bs[1] + "\"")) problems.Add(c.id + ": 없는 스킬 " + bs[1]);
                            }
                            else if (head == "code:limit:") { if (!db.entries.ContainsKey(tail)) problems.Add(c.id + ": 없는 대사 " + tail); }
                            else if (!src.Contains("\"" + tail + "\"")) problems.Add(c.id + ": 코드에 없는 이름 " + tail);
                        }
                        break;
                    default:
                        problems.Add(c.id + ": 알 수 없는 신호 종류 " + t);
                        break;
                }
                foreach (var f in (c.ifFlags ?? "").Split(',').Concat((c.unlessFlags ?? "").Split(',')).Select(x => x.Trim()).Where(x => x.Length > 0))
                    if (!src.Contains("\"" + f + "\"")) problems.Add(c.id + ": 코드에 없는 플래그 " + f);
                foreach (var a in c.actions)
                    if (!string.IsNullOrEmpty(a.sound) && b.Get(a.sound) == null) problems.Add(c.id + ": 없는 소리 " + a.sound);
            }
            foreach (var r in b.replace) if (!string.IsNullOrEmpty(r.sound) && b.Get(r.sound) == null) problems.Add("바꾸기 " + r.legacy + ": 없는 소리 " + r.sound);
            Debug.Log("[EW] 사운드 신호 " + b.cues.Count + "개 검사, 문제 " + problems.Count);
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void Cues_MissingSourceFilesAreRecordedNotSubstituted()
        {
            // 사운드 설정 문서에는 있지만 SourceAssets/Sound 에 음원이 없는 두 지시: 신호는 남기되 소리는 비운다 (임의의 소리로 대체하지 않는다)
            var b = Bank();
            foreach (var id in new[] { "c01_discharge", "analyzer_arrive" })
            {
                var c = b.cues.FirstOrDefault(x => x.id == id);
                Assert.That(c, Is.Not.Null, id);
                Assert.That(c.actions.Count(a => a.op == CueOp.PlayOnce || a.op == CueOp.Loop || a.op == CueOp.PlayChannel), Is.EqualTo(0), id + " 는 음원이 없어 소리를 넣지 않는다");
                Assert.That(c.spec, Does.Contain("음원 없음"), id);
            }
        }
    }
}
