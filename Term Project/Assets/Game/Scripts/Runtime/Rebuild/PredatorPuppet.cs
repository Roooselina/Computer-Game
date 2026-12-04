using System.Collections;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-27 5차 2-3 ~ 2-6: 분쇄기 작전의 시체 포식자 (색 블록 임시 그림, 그림 목록: 시체 포식자 서기/걷기/감전/쓰러짐/시체).
    /// 서 있는 모습은 ㄴ 을 좌우로 뒤집은 모양 (오른쪽에 세로 몸통, 아래 왼쪽으로 뻗은 발판). 루트의 위치가 앞발 끝(바닥 접점)이고 회전 중심이다.
    /// - 대기 중에도 숨쉬기(몸통 늘었다 줄었다)와 발 구르기를 한다. 접근 중에는 몸이 위아래로 크게 흔들린다.
    /// - Shock: 감전되면 온몸이 떨리고 색이 깜빡이며 울부짖는다 (코드로 만든 임시 소리, 글자 없음). 강도 k 가 클수록 길고 세다.
    /// - Knockback: 뒤로 밀려나며 잠깐 굳는다.
    /// - Collapse: 앞발을 중심으로 앞으로 쓰러지며 세로 몸통이 바닥에 가로로 눕는다 (ㅡ). 매 프레임 그림의 가장 낮은 점이 바닥 윗면보다 아래로 가지 않게 위치를 올린다.
    /// 쓰러진 뒤에는 시체로 남는다 (Cutscene.Temp 에 넣지 않는다: 예전에는 연출이 끝날 때 함께 지워져 대화 중 사라졌다). 윗면에 올라설 수 있는 충돌체가 생긴다.
    /// </summary>
    public class PredatorPuppet : MonoBehaviour
    {
        public const float TorsoW = 1.6f, TorsoH = 4.2f, BaseW = 2.4f, BaseH = 0.9f;
        public static readonly Color BodyColor = new Color(0.24f, 0.12f, 0.12f);
        // Idle opaque heights at 32 PPU: Raviel 86 px at 1.6x, Predator 89 px.
        public const float VisualScale = 86f * 1.6f * 1.1f / 89f;
        public static PredatorPuppet Current { get; private set; }

        public float floorY;
        public bool approaching; public float approachTargetX, approachSpeed;
        public bool collapsed { get; private set; }
        public bool shocking { get; private set; }
        public int shockCount;
        SpriteRenderer characterSprite;
        public float ImpactHeight => characterSprite != null && characterSprite.sprite != null ? characterSprite.bounds.max.y : TopY;
        static readonly System.Collections.Generic.Dictionary<string, Sprite> Art =
            new System.Collections.Generic.Dictionary<string, Sprite>();

        public static Sprite SpriteFor(string state)
        {
            if (!Art.TryGetValue(state, out var sprite))
            {
                sprite = Resources.Load<Sprite>("EW/Predator/" + state);
                Art.Add(state, sprite);
            }
            return sprite;
        }
        Transform torso, foot, eye, visRoot;
        SpriteRenderer[] srs;
        float t0;

        public static PredatorPuppet Create(Game g, float x, float floor)
        {
            var old = GameObject.Find("PredatorCorpse"); if (old != null) Destroy(old);
            var go = new GameObject("PredatorCorpse");
            go.transform.position = new Vector3(x, floor, 0);
            var p = go.AddComponent<PredatorPuppet>();
            p.floorY = floor;
            p.Build(g);
            Current = p;
            return p;
        }

        void Build(Game g)
        {
            Sprite px = g != null && g.Config != null ? g.Config.pixel : null;
            visRoot = new GameObject("Vis").transform; visRoot.SetParent(transform, false);
            torso = Part(px, "Torso", new Vector2(-TorsoW / 2f, TorsoH / 2f), new Vector2(TorsoW, TorsoH), BodyColor, 6);
            foot = Part(px, "Foot", new Vector2(-TorsoW - BaseW / 2f, BaseH / 2f), new Vector2(BaseW, BaseH), BodyColor * 0.85f + new Color(0, 0, 0, 0.15f), 6);
            eye = Part(px, "Eye", new Vector2(-0.35f, TorsoH - 0.55f), new Vector2(0.35f, 0.25f), new Color(1f, 0.2f, 0.15f), 7);
            Part(px, "Jaw", new Vector2(-0.25f, TorsoH - 1.25f), new Vector2(0.5f, 0.18f), new Color(0.08f, 0.03f, 0.03f), 7);
            srs = GetComponentsInChildren<SpriteRenderer>();
            if (SpriteFor("Idle") != null)
            {
                foreach (var renderer in srs) renderer.enabled = false;
                characterSprite = new GameObject("PredatorSprite").AddComponent<SpriteRenderer>();
                characterSprite.transform.SetParent(transform, false);
                characterSprite.sortingOrder = 6;
            }
        }

        void LateUpdate()
        {
            if (characterSprite == null) return;
            string state = collapsed ? "Down" : shocking ? "Shock" : approaching && Mathf.Repeat(Time.time * 6f, 2f) >= 1f ? "Chase" : "Idle";
            characterSprite.sprite = SpriteFor(state);
            characterSprite.flipX = collapsed || approachTargetX >= transform.position.x;
            characterSprite.transform.rotation = Quaternion.identity;
            characterSprite.transform.position = new Vector3(transform.position.x + (collapsed ? TorsoH * 0.5f : -0.9f), floorY, 0f);
            characterSprite.transform.localScale = Vector3.one * VisualScale;
        }

        Transform Part(Sprite px, string name, Vector2 center, Vector2 size, Color c, int order)
        {
            var go = new GameObject(name); go.transform.SetParent(visRoot, false);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = px; sr.color = c; sr.sortingOrder = order;
            float s = px != null ? px.bounds.size.x : 0.125f;
            go.transform.localPosition = center; go.transform.localScale = new Vector3(size.x / s, size.y / s, 1);
            return go.transform;
        }

        /// <summary>그림 전체의 가장 낮은 점 (테스트: 바닥 윗면 이상이어야 한다).</summary>
        public float LowestY
        {
            get { float m = float.MaxValue; if (srs != null) foreach (var s in srs) if (s != null) m = Mathf.Min(m, s.bounds.min.y); return m; }
        }
        public Bounds VisualBounds
        {
            get { var b = new Bounds(transform.position, Vector3.zero); bool any = false; if (srs != null) foreach (var s in srs) if (s != null) { if (!any) { b = s.bounds; any = true; } else b.Encapsulate(s.bounds); } return b; }
        }

        void Update()
        {
            if (collapsed) return;
            float t = Time.time - t0;
            if (approaching)
            {
                var p = transform.position;
                p.x = Mathf.MoveTowards(p.x, approachTargetX, approachSpeed * Time.deltaTime);
                transform.position = p;
                if (Mathf.Abs(p.x - approachTargetX) < 0.01f) approaching = false;
                // 걷기: 몸이 크게 위아래로, 발판이 앞뒤로
                if (!shocking) { visRoot.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(t * 9f)) * 0.18f, 0); foot.localPosition = new Vector3(-TorsoW - BaseW / 2f + Mathf.Sin(t * 9f) * 0.15f, BaseH / 2f, 0); }
            }
            else if (!shocking)
            {
                // 대기: 숨쉬기와 발 구르기
                float breathe = 1f + Mathf.Sin(t * 3.2f) * 0.035f;
                torso.localScale = new Vector3(torso.localScale.x, TorsoH * breathe / PxSize, 1);
                torso.localPosition = new Vector3(-TorsoW / 2f, TorsoH * breathe / 2f, 0);
                float stomp = Mathf.Repeat(t, 1.3f);
                visRoot.localPosition = new Vector3(0, stomp < 0.15f ? Mathf.Sin(stomp / 0.15f * Mathf.PI) * 0.12f : 0, 0);
                if (stomp < 0.02f && Time.frameCount % 2 == 0) Cutscene.Shake(0.02f, 0.1f);
            }
            KeepAboveFloor();
        }

        float PxSize => torso != null && torso.GetComponent<SpriteRenderer>().sprite != null ? torso.GetComponent<SpriteRenderer>().sprite.bounds.size.x : 0.125f;

        /// <summary>그림의 가장 낮은 점이 바닥 윗면 아래면 그만큼 올린다.</summary>
        public void KeepAboveFloor()
        {
            float low = LowestY;
            if (low < floorY - 0.001f) transform.position += Vector3.up * (floorY - low);
        }

        /// <summary>그림의 가장 낮은 점이 바닥 윗면에 딱 닿게 (위로 떠 있으면 내린다). 비틀거림 뒤, 다 누운 뒤에 쓴다.</summary>
        public void SettleOnFloor()
        {
            float low = LowestY;
            if (low < float.MaxValue) transform.position += Vector3.up * (floorY - low);
        }

        /// <summary>누운 몸통 윗면 높이 (충돌체가 없으면 바닥 + 몸통 두께).</summary>
        public float TopY
        {
            get { var t = transform.Find("CorpseTop"); var c = t != null ? t.GetComponent<BoxCollider2D>() : null; return c != null ? c.bounds.max.y : floorY + TorsoW; }
        }

        /// <summary>이 위치(앞발)까지 접근을 시작한다 (Update 가 매 프레임 움직인다. 입력 사이에도 계속 다가온다).</summary>
        public void Approach(float x, float speed) { approachTargetX = x; approachSpeed = speed; approaching = true; }

        /// <summary>감전: 몸 떨림, 색 깜빡임, 울부짖음 (k = 1, 2, 3 으로 점점 세게).</summary>
        public IEnumerator Shock(int k)
        {
            shocking = true; shockCount++;
            float dur = 0.45f + 0.25f * k, amp = 0.05f + 0.05f * k;
            Sfx.Play("sfx_gen_howl", 0.6f + 0.15f * k, 1.15f - 0.1f * k);
            var cols = new Color[srs.Length]; for (int i = 0; i < srs.Length; i++) cols[i] = srs[i].color;
            Color flash = new Color(0.75f, 0.9f, 1f);
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                visRoot.localPosition = new Vector3(Random.Range(-amp, amp), Random.Range(0, amp), 0);
                bool on = Mathf.Repeat(t * (14f + 4f * k), 1f) < 0.5f;
                for (int i = 0; i < srs.Length; i++) if (srs[i] != null) srs[i].color = on ? Color.Lerp(cols[i], flash, 0.55f + 0.12f * k) : cols[i];
                // 울부짖기: 몸통이 위로 늘어난다
                float howl = Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI) * (0.06f + 0.03f * k);
                torso.localScale = new Vector3(torso.localScale.x, TorsoH * (1f + howl) / PxSize, 1);
                torso.localPosition = new Vector3(-TorsoW / 2f, TorsoH * (1f + howl) / 2f, 0);
                KeepAboveFloor();
                yield return null;
            }
            for (int i = 0; i < srs.Length; i++) if (srs[i] != null) srs[i].color = cols[i];
            visRoot.localPosition = Vector3.zero;
            shocking = false;
        }

        /// <summary>뒤로(왼쪽) dist 만큼 밀려나고 stun 초 동안 굳는다.</summary>
        public IEnumerator Knockback(float dist, float time, float stun)
        {
            approaching = false;
            float x0 = transform.position.x;
            for (float t = 0; t < time; t += Time.deltaTime)
            {
                float k = 1f - (1f - t / time) * (1f - t / time);
                var p = transform.position; p.x = x0 - dist * k; transform.position = p;
                yield return null;
            }
            for (float t = 0; t < stun; t += Time.deltaTime) yield return null;
        }

        /// <summary>
        /// 앞발을 중심으로 앞(오른쪽)으로 쓰러져 눕는다. 세로 몸통이 가로로 펴지고 뒤로 뻗은 발판은 몸 밑으로 접혀 들어간다.
        /// 다 누우면 몸통이 앞발 x 에서 오른쪽으로 TorsoH 만큼 바닥 위에 눕는다. 그 위를 밟을 수 있는 충돌체를 만든다.
        /// </summary>
        public IEnumerator Collapse(float time)
        {
            approaching = false; collapsed = true;
            float footW0 = foot.localScale.x;
            for (float t = 0; t < time; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / time); k = k * k;   // 처음에는 천천히, 갈수록 빠르게
                transform.rotation = Quaternion.Euler(0, 0, -90f * k);
                foot.localScale = new Vector3(footW0 * (1f - 0.85f * k), foot.localScale.y, 1);
                foot.localPosition = new Vector3(-TorsoW - BaseW * (1f - 0.85f * k) / 2f, BaseH / 2f, 0);
                visRoot.localPosition = Vector3.zero;
                KeepAboveFloor();
                yield return null;
            }
            transform.rotation = Quaternion.Euler(0, 0, -90f);
            foot.localScale = new Vector3(footW0 * 0.15f, foot.localScale.y, 1);
            foot.localPosition = new Vector3(-TorsoW - BaseW * 0.15f / 2f, BaseH / 2f, 0);
            SettleOnFloor();
            Sfx.Play("sfx_debris", 1f, 0.5f); Cutscene.Shake(0.35f, 0.7f);
            Fx.Spawn("Smoke", new Vector2(transform.position.x + TorsoH / 2f, floorY + 0.5f), false, 31, 1.4f);
            MakeTop();
        }

        /// <summary>쓰러진 상태로 바로 놓는다 (다시 들어왔을 때).</summary>
        public void SetCollapsed()
        {
            collapsed = true; approaching = false;
            transform.rotation = Quaternion.Euler(0, 0, -90f);
            foot.localScale = new Vector3(foot.localScale.x * 0.15f, foot.localScale.y, 1);
            foot.localPosition = new Vector3(-TorsoW - BaseW * 0.15f / 2f, BaseH / 2f, 0);
            SettleOnFloor();
            MakeTop();
        }

        void MakeTop()
        {
            if (transform.Find("CorpseTop") != null) return;
            // 누운 몸통만 (앞발 x 에서 오른쪽으로 TorsoH, 높이 TorsoW). 그림 경계(접힌 발판 포함)로 잡으면 윗면에 선 사람이 충돌체 안에 들어가 밀려났다
            var top = new GameObject("CorpseTop");
            top.transform.SetParent(transform, true);
            float lowY = LowestY;
            top.transform.position = new Vector3(transform.position.x + TorsoH / 2f, lowY + TorsoW / 2f, 0);
            top.transform.rotation = Quaternion.identity;
            var col = top.AddComponent<BoxCollider2D>();
            col.size = new Vector2(TorsoH, TorsoW);
            if (top.GetComponent<OneWayPlatform>() == null) top.AddComponent<OneWayPlatform>();
        }

        void OnDestroy() { if (Current == this) Current = null; }
    }
}
