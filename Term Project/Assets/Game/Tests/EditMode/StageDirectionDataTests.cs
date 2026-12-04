using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace EW.Tests
{
    /// <summary>2026-11-26 플레이 메모 1-B: 대사 데이터의 지문 박자 검사 (Tools/stage_directions.py 결과).</summary>
    public class StageDirectionDataTests
    {
        static DialogueDB Db()
        {
            var ta = File.ReadAllText("Assets/Game/Data/Dialogue/dialogue_ko.json");
            return DialogueDB.Parse(ta);
        }

        [Test]
        public void BeatLines_UseKnownActionsAndExistingSounds()
        {
            var db = Db();
            var known = new[] { "anim", "move", "hop", "face", "fx", "flash", "alarm", "fade", "reveal", "moveto", "throwto", "lower", "scan", "grab", "accuse", "murmur", "shyin", "meilindrop", "struggle", "wallthrow", "lacenter", "pinraviel", "hurl", "camto", "drop", "sticks", "leave", "grabthrow", "pipe" };
            int beats = 0;
            foreach (var e in db.entries.Values)
                foreach (var l in e.lines)
                {
                    if (!l.beat) continue;
                    beats++;
                    if (!string.IsNullOrEmpty(l.act))
                        foreach (var a in l.act.Split('|'))
                            Assert.That(known, Does.Contain(a.Split(':')[0]), e.id + " 의 연출 " + a);
                    if (!string.IsNullOrEmpty(l.sfx))
                        foreach (var part in l.sfx.Split(','))
                        {
                            var n = part.Trim(); int x = n.LastIndexOf(" x"); if (x > 0) n = n.Substring(0, x);
                            Assert.That(File.Exists("Assets/Game/Audio/Generated/" + n + ".wav") || System.Array.IndexOf(ProcSfx.Names, n) >= 0, e.id + " 의 효과음 없음: " + n);   // sfx_gen_ 은 코드로 만든 임시 소리
                        }
                }
            Assert.That(beats, Is.GreaterThan(150), "지문 박자가 데이터에 들어 있다");
        }

        [Test]
        public void DialogueBox_ShowsOnlySpeech_NoBracketDirections()
        {
            int shownNarration = 0;
            foreach (var e in Db().entries.Values)
                foreach (var l in e.lines)
                {
                    if (l.beat || l.goal || l.toast) continue;
                    if (l.s == "narr") { shownNarration++; continue; }   // 남긴 설명 줄: 조사 결과, 문서, 단말 화면 (Tools/stage_directions.py INFO)
                    if (l.s == "sys") continue;
                    Assert.That(l.t.Contains("(") && l.t.Contains(")"), Is.False, e.id + " 대사에 괄호 지문: " + l.t);
                }
            // 대화창에 남는 설명 줄은 조사 결과 목록뿐이다 (2026-11-26 기준 40줄 남짓)
            Assert.That(shownNarration, Is.LessThanOrEqualTo(45), "대화창에 남은 설명 줄이 늘었다. 지문이면 stage_directions.py 에 박자로 넣는다");
        }
    }
}
