using UnityEngine;

namespace EW
{
    /// <summary>복도 스피커: 두드리거나 전기로 부술 수 있다. 부서지면 라크리모사 공격이 약해진다.</summary>
    public class SpeakerTarget : MonoBehaviour, IDamageable
    {
        public int hp = 4;
        public bool Alive => hp > 0;
        public Vector2 Center => (Vector2)transform.position + new Vector2(0, 0.6f);
        SpriteRenderer sr;

        void OnEnable() { Damageables.Add(this); sr = GetComponent<SpriteRenderer>(); }
        void OnDisable() { Damageables.Remove(this); }

        public void TakeHit(int damage, float stagger, Vector2 from, string kind)
        {
            if (!Alive) return;
            hp -= Mathf.Max(1, damage);
            Sfx.Play("sfx_robot_hit", 0.7f, 1.3f);
            if (sr != null) sr.color = Color.Lerp(new Color(0.3f, 0.3f, 0.3f), Color.white, hp / 4f);
            if (hp <= 0)
            {
                Fx.Spawn("Explosion", Center, false, 31, 0.8f);
                Sfx.Play("sfx_glass_break", 0.8f);
                if (sr != null) sr.color = new Color(0.2f, 0.2f, 0.2f);
                if (Game.I != null) Game.I.UI.Toast("스피커를 부쉈다", 1.2f);
            }
        }

        public static SpeakerTarget Spawn(Vector2 at, Sprite s)
        {
            var go = new GameObject("Speaker");
            go.transform.position = at;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.sortingOrder = 2;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(0.9f, 1.3f); col.offset = new Vector2(0, 0.65f);
            return go.AddComponent<SpeakerTarget>();
        }
    }
}
