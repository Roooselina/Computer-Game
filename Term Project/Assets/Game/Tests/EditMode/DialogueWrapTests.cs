using System.Linq;
using NUnit.Framework;

namespace EW.Tests
{
    /// <summary>2026-11-26 플레이 메모 A1: 대사는 문장 끝에서 줄을 바꾸고, 긴 문장은 단어 경계에서만 자른다.</summary>
    public class DialogueWrapTests
    {
        [Test]
        public void SplitsAtSentenceEnds()
        {
            var s = DialogueBox.SplitSentences("여기가 어디지? 아무도 없어... 빨리 가자! 응.");
            Assert.That(s, Is.EqualTo(new[] { "여기가 어디지?", "아무도 없어...", "빨리 가자!", "응." }));
        }

        [Test]
        public void EllipsisInsideWordIsNotSplit()
        {
            var s = DialogueBox.SplitSentences("그건...그러니까 말이야");
            Assert.That(s.Count, Is.EqualTo(1));
        }

        [Test]
        public void LongSentenceWrapsAtSpaces()
        {
            // 글자 하나 폭 1, 폭 10
            var lines = DialogueBox.WrapLines("가나다 라마바사 아자차카 타파하 끝. 둘째 문장", 10f, x => x.Length);
            Assert.That(lines.All(l => l.Length <= 10), "폭을 넘는 줄 없음");
            // 단어가 잘리지 않았다: 줄을 공백으로 다시 이으면 원래 단어들이 그대로
            var words = string.Join(" ", lines).Split(' ');
            Assert.That(words, Is.EqualTo("가나다 라마바사 아자차카 타파하 끝. 둘째 문장".Split(' ')));
            Assert.That(lines.Last(), Is.EqualTo("둘째 문장"), "문장 끝에서 줄이 바뀐다");
        }
    }
}
