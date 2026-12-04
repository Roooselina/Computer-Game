using UnityEngine;

namespace EW
{
    /// <summary>
    /// 승강장 복도의 격벽 (Notes E): 열렸다 닫혔다를 되풀이한다. 닫히기 전에 깜빡이고, 닫힌 동안은 지나갈 수 없다.
    /// 닫히는 순간 아래에 있으면 뒤로 밀려난다 (즉사 없음).
    /// </summary>
    public class TimedGate : MonoBehaviour
    {
        public float openTime = 2.2f, closedTime = 1.4f, warnTime = 0.6f, offset;
        public bool Closed { get; private set; }
        BoxCollider2D col;
        SpriteRenderer sr;
        float t;

        public static TimedGate Spawn(Vector2 bottom, float height, float offset)
        {
            var go = new GameObject("TimedGate");
            go.transform.position = bottom + Vector2.up * height / 2f;
            var g = Game.I;
            var gate = go.AddComponent<TimedGate>();
            gate.sr = go.AddComponent<SpriteRenderer>();
            if (g != null) gate.sr.sprite = g.Config.pixel;
            gate.sr.sortingOrder = 4;
            float s = gate.sr.sprite != null ? gate.sr.sprite.bounds.size.x : 0.125f;
            go.transform.localScale = new Vector3(0.7f / s, height / s, 1);
            gate.col = go.AddComponent<BoxCollider2D>();
            gate.col.size = new Vector2(s, s);
            gate.offset = offset; gate.t = offset;
            gate.Apply(false);
            return gate;
        }

        void Apply(bool closed)
        {
            Closed = closed;
            if (col != null) col.enabled = closed;
            if (sr != null) sr.color = closed ? new Color(0.45f, 0.42f, 0.38f, 1f) : new Color(0.45f, 0.42f, 0.38f, 0.12f);
        }

        void Update()
        {
            float dt = Hazard.Dt;
            if (dt <= 0) return;
            t += dt;
            float cycle = openTime + closedTime;
            float ph = t % cycle;
            bool shouldClose = ph >= openTime;
            if (!Closed && !shouldClose && ph > openTime - warnTime && sr != null)
                sr.color = (Time.time * 10f % 1f) < 0.5f ? new Color(1f, 0.3f, 0.2f, 0.6f) : new Color(0.45f, 0.42f, 0.38f, 0.12f);
            if (shouldClose != Closed)
            {
                Apply(shouldClose);
                Sfx.Play(shouldClose ? "sfx_door_bang" : "sfx_door_slide", 0.5f, 1.2f);
                var p = Game.I != null ? Game.I.Player : null;
                if (shouldClose && p != null && Mathf.Abs(p.transform.position.x - transform.position.x) < 0.6f)
                    p.Teleport(new Vector2(transform.position.x - 1.0f, p.transform.position.y));
            }
        }
    }
}
