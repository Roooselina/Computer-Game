using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-26 플레이 메모 B1: 실험실 탈출 직후 복도의 기능 안내. 루가 이 영역에 처음 들어오면 키 이름과 짧은 설명을
    /// 화면에 한 번만 짧게 띄운다 (flag 로 기억, 다시 들어와도 띄우지 않는다). 기능을 써야 지나갈 수 있는 곳은 지형이 그렇게 되어 있다.
    /// </summary>
    public class TutorialTip : MonoBehaviour
    {
        public string flag;
        [TextArea] public string text;
        public float seconds = 2.6f;
        public Vector2 size = new Vector2(2f, 3f);
        [Tooltip("이 플래그가 있어야 띄운다")] public string requireFlag;

        void Update()
        {
            var g = Game.I;
            if (g == null || g.State == null || g.Player == null || g.UI == null) return;
            if (string.IsNullOrEmpty(flag) || g.State.Has(flag)) { enabled = false; return; }
            if (!string.IsNullOrEmpty(requireFlag) && !g.State.Has(requireFlag)) return;
            if (g.InEvent || !g.FieldInputAllowed) return;
            Vector2 d = (Vector2)g.Player.transform.position - (Vector2)transform.position;
            if (Mathf.Abs(d.x) > size.x / 2f || d.y < -0.5f || d.y > size.y) return;
            g.State.Set(flag);
            g.UI.Toast(text, seconds);
            enabled = false;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.5f);
            Gizmos.DrawWireCube(transform.position + new Vector3(0, size.y / 2f, 0), size);
        }
    }
}
