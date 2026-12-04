using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-30 맵 수정본 PPT: 물이 똑똑 떨어지는 배수 파이프 (M17). 파이프 끝에서 물방울이 떨어져 바닥에서 튄다. 판정 없음.
    /// </summary>
    public class Drip : MonoBehaviour
    {
        public float floorY;
        public float minGap = 0.7f, maxGap = 1.6f;
        public Sprite pixel;
        float t;
        void Update()
        {
            float dt = Hazard.Dt; if (dt <= 0) return;
            t -= dt;
            if (t > 0) return;
            t = Random.Range(minGap, maxGap);
            var go = new GameObject("Drop"); go.transform.SetParent(transform, false); go.transform.position = transform.position;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = pixel; sr.sortingOrder = 5; sr.color = new Color(0.55f, 0.75f, 0.95f, 0.85f);
            float s = pixel != null ? pixel.bounds.size.x : 0.125f;
            go.transform.localScale = new Vector3(0.07f / s, 0.14f / s, 1);
            go.AddComponent<DropFall>().Init(floorY, pixel);
        }
    }

    class DropFall : MonoBehaviour
    {
        float floorY, vy; Sprite px;
        public void Init(float floor, Sprite p) { floorY = floor; px = p; }
        void Update()
        {
            float dt = Hazard.Dt; if (dt <= 0) return;
            vy -= 14f * dt;
            transform.position += new Vector3(0, vy * dt, 0);
            if (transform.position.y > floorY) return;
            // 튐: 작은 방울 둘
            for (int i = -1; i <= 1; i += 2)
            {
                var go = new GameObject("Splash"); go.transform.position = new Vector3(transform.position.x, floorY + 0.05f, 0);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = px; sr.sortingOrder = 5; sr.color = new Color(0.6f, 0.8f, 1f, 0.7f);
                float s = px != null ? px.bounds.size.x : 0.125f; go.transform.localScale = new Vector3(0.05f / s, 0.05f / s, 1);
                go.AddComponent<SplashBit>().v = new Vector2(i * 0.9f, 1.6f);
            }
            Destroy(gameObject);
        }
    }

    class SplashBit : MonoBehaviour
    {
        public Vector2 v; float life = 0.35f;
        void Update() { float dt = Hazard.Dt; if (dt <= 0) return; v.y -= 12f * dt; transform.position += (Vector3)(v * dt); life -= dt; if (life <= 0) Destroy(gameObject); }
    }
}
