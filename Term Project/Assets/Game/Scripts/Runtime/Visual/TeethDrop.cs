using UnityEngine;

namespace EW
{
    /// <summary>2026-11-30 맵 수정본 PPT (M50): 분쇄기 작동에 성공하면(flag) 분쇄기 이빨이 천천히 아래로 내려온다. 판정 없음.</summary>
    public class TeethDrop : MonoBehaviour
    {
        public string flag;
        public float drop = 3f;
        Vector3 basePos; bool init;
        void Update()
        {
            var g = Game.I; if (g == null || g.State == null) return;
            if (!init) { init = true; basePos = transform.localPosition; }
            var target = basePos + (g.State.Has(flag) ? Vector3.down * drop : Vector3.zero);
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, target, 4f * Time.deltaTime);
        }
    }
}
