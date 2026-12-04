using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-30 맵 수정본 PPT: 불타는 마을(P01)에 대포알 / 유성 같은 불덩이가 이따금 떨어지고 화면이 흔들린다.
    /// 먼 배경(마을 뒤)에 떨어진다: 판정 없음. 흔들림은 설정의 화면 흔들림 세기를 따른다 (Cutscene.Shake).
    /// </summary>
    public class MeteorShower : MonoBehaviour
    {
        public float x0, x1, skyY, groundY;
        public float minGap = 2.8f, maxGap = 5.5f;
        public float tracerMinGap = 0.8f, tracerMaxGap = 2.1f;
        public float impactScale = 1.6f, impactShake = 0.12f;
        [Min(0f)] public float trailHold = 1f;
        [Min(0.01f)] public float trailFade = 0.3f;
        public Sprite pixel, glow;

        internal static void EmitTrail(Transform owner, Sprite sprite, Vector3 position, Vector3 scale,
            Color color, int order, float hold, float fade, Quaternion? orientation = null)
        {
            var segment = new GameObject("IntroTrail");
            segment.transform.SetParent(owner, false);
            segment.transform.SetPositionAndRotation(position, orientation ?? Quaternion.identity);
            segment.transform.localScale = scale;
            var renderer = segment.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            segment.AddComponent<IntroTrail>().Init(renderer, hold, fade);
        }
        float t = 1.5f, tracer = 0.8f;
        readonly System.Collections.Generic.List<SpriteRenderer> targets = new();

        internal static void SpawnEffect(Transform owner, string effect, Vector3 position, int order, float scale)
        {
            var instance = Fx.Spawn(effect, position, false, order, scale);
            if (instance != null) instance.transform.SetParent(owner, true);
        }

        void Start()
        {
            var houses = FindObjectsByType<SpriteRenderer>();
            var templates = new System.Collections.Generic.List<SpriteRenderer>();
            foreach (var house in houses)
            {
                if (house.name == "MidHouse") templates.Add(house);
                if (house.name == "MidHouse" || house.name == "NearHouse") targets.Add(house);
            }

            foreach (var house in targets)
            {
                float correction = groundY - house.bounds.min.y - 0.16f;
                house.transform.position += Vector3.up * correction;
                foreach (var parallax in house.GetComponents<Parallax>())
                {
                    parallax.vertical = 0f;
                    parallax.Rebase();
                }
            }

            templates.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            for (int i = 0; i < templates.Count; i++)
            {
                var source = templates[i];
                var far = Instantiate(source.gameObject, transform);
                far.name = "FarVillageHouse";
                far.transform.position = source.transform.position + Vector3.right * (i % 2 == 0 ? 3.6f : -2.2f);
                far.transform.localScale = source.transform.localScale * (0.58f + i % 4 * 0.10f);
                var view = far.GetComponent<SpriteRenderer>();
                far.transform.position += Vector3.up * (groundY - 0.12f - view.bounds.min.y);
                foreach (var sprite in far.GetComponentsInChildren<SpriteRenderer>())
                {
                    sprite.sortingOrder -= 7;
                    sprite.color = Color.Lerp(sprite.color, new Color(0.24f, 0.14f, 0.17f), 0.42f);
                }
                targets.Add(view);
            }

            var fire = GameConfig.Load()?.GetSet("FX_FireBig");
            if (fire == null || fire.frames == null || fire.frames.Length == 0) return;
            targets.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            for (int i = 0; i < targets.Count; i++)
            {
                var house = targets[i];
                foreach (var oldFire in house.GetComponentsInChildren<Flipbook>())
                    if (oldFire.name == "RoofFire" || oldFire.name == "NearFire") oldFire.gameObject.SetActive(false);
                if (house.name == "FarVillageHouse" && i % 3 != 1) continue;

                var bounds = house.bounds;
                bool roof = i % 3 != 0;
                float x = bounds.center.x + ((i % 4) - 1.5f) * bounds.extents.x * 0.27f;
                AddFire(house, fire.frames, new Vector2(x,
                    roof ? bounds.max.y - bounds.size.y * 0.2f : bounds.min.y + bounds.size.y * 0.16f),
                    roof ? 0.72f + i % 4 * 0.16f : 0.45f, 7 + i % 5);
                if (i % 5 == 1)
                    AddFire(house, fire.frames, new Vector2(bounds.min.x + 0.25f, bounds.min.y + 0.1f), 0.36f, 9);
            }
            for (int i = 0; i < 2; i++)
                AddFire(GetComponent<SpriteRenderer>(), fire.frames,
                    new Vector2(Mathf.Lerp(x0, x1, i == 0 ? 0.36f : 0.72f), groundY - 0.03f), 0.52f, 10 - i);
        }

        void AddFire(SpriteRenderer house, Sprite[] frames, Vector2 feet, float scale, float fps)
        {
            var fire = new GameObject("AttachedVillageFire");
            fire.transform.SetParent(house != null ? house.transform : transform, true);
            fire.transform.localScale = Vector3.one * scale / (house != null ? house.transform.lossyScale.x : 1f);
            fire.transform.position = feet - Vector2.up * (frames[0].bounds.min.y * scale);
            var sprite = fire.AddComponent<SpriteRenderer>();
            sprite.sortingOrder = house != null ? house.sortingOrder + 1 : -5;
            sprite.color = new Color(1f, 0.77f + 0.17f * scale, 0.68f, 0.9f);
            fire.AddComponent<Flipbook>().SetFrames(frames, fps, true);
        }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0) return;
            var cam = Camera.main;
            float cx = cam != null ? cam.transform.position.x : (x0 + x1) / 2f;
            tracer -= dt;
            if (tracer <= 0f)
            {
                tracer = Random.Range(tracerMinGap, tracerMaxGap);
                StartCoroutine(Tracer(cx));
            }
            t -= dt;
            if (t > 0) return;
            t = Random.Range(minGap, maxGap);
            float tx = Mathf.Clamp(cx + Random.Range(-9f, 9f), x0, x1);
            var go = new GameObject("Meteor"); go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(tx - Random.Range(4f, 8f), skyY, 0);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = glow != null ? glow : pixel; sr.sortingOrder = -37; sr.color = new Color(1f, 0.6f, 0.25f, 0.95f);
            go.transform.localScale = Vector3.one * (glow != null ? 0.9f : 3f);
            var core = new GameObject("Core"); core.transform.SetParent(go.transform, false);
            var cr = core.AddComponent<SpriteRenderer>(); cr.sprite = pixel; cr.sortingOrder = -36; cr.color = new Color(1f, 0.92f, 0.7f);
            float s = pixel != null ? pixel.bounds.size.x : 0.125f; core.transform.localScale = new Vector3(0.3f / s, 0.3f / s, 1) / go.transform.localScale.x;
            go.AddComponent<MeteorFall>().Init(new Vector2(tx, groundY + Random.Range(0.5f, 2.5f)), pixel, impactScale, impactShake, trailHold, trailFade);
        }

        System.Collections.IEnumerator Tracer(float cx)
        {
            SpriteRenderer target = null;
            float best = float.PositiveInfinity;
            float desiredX = cx + Random.Range(-8f, 8f);
            foreach (var house in targets)
            {
                if (house == null || !house.enabled) continue;
                float score = Mathf.Abs(desiredX - house.bounds.center.x) + Random.value;
                if (score < best) { best = score; target = house; }
            }
            if (target == null) yield break;

            float dir = Random.value > 0.5f ? 1f : -1f;
            var go = new GameObject("DistantTracer");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = pixel; sr.sortingOrder = target.sortingOrder + 1;
            sr.color = new Color(1f, 0.72f, 0.33f, 0.85f);
            go.transform.localScale = new Vector3(4.5f, 0.45f, 1f);
            var bounds = target.bounds;
            bool roof = Random.value < 0.38f;
            var surface = new Vector2(bounds.center.x - dir * bounds.extents.x * (roof ? 0.28f : 0.64f),
                bounds.min.y + bounds.size.y * (roof ? 0.73f : Random.Range(0.28f, 0.47f)));
            Vector3 localSurface = target.transform.InverseTransformPoint(surface);
            Vector3 from = (Vector3)surface + new Vector3(-dir * Random.Range(8f, 13f), Random.Range(0.2f, 1.6f));
            go.transform.right = (Vector3)surface - from;
            if (Random.value < 0.4f) Sfx.Play("sfx_bot_shot", 0.22f, 0.8f);
            for (float k = 0; k < 0.26f && target != null; k += Time.deltaTime)
            {
                Vector3 to = target.transform.TransformPoint(localSurface);
                go.transform.position = Vector3.Lerp(from, to, k / 0.26f);
                EmitTrail(transform, pixel, go.transform.position, new Vector3(1.5f, 0.25f, 1f),
                    new Color(1f, 0.72f, 0.33f, 0.24f), sr.sortingOrder, trailHold, trailFade, go.transform.rotation);
                yield return null;
            }
            if (target != null)
            {
                Vector3 impact = target.transform.TransformPoint(localSurface);
                SpawnEffect(target.transform, "Spark", impact, target.sortingOrder + 2, roof ? 0.72f : 0.52f);
                if (Random.value < 0.48f)
                    SpawnEffect(target.transform, "Smoke", impact + Vector3.up * 0.15f, target.sortingOrder + 2, 0.42f);
            }
            Destroy(go);
        }
    }

    class IntroTrail : MonoBehaviour
    {
        SpriteRenderer view;
        Color color;
        float hold, fade, age;

        public void Init(SpriteRenderer renderer, float holdTime, float fadeTime)
        {
            view = renderer;
            color = renderer.color;
            hold = holdTime;
            fade = Mathf.Max(0.01f, fadeTime);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= hold + fade) { Destroy(gameObject); return; }
            var tint = color;
            tint.a *= 1f - Mathf.Clamp01((age - hold) / fade);
            view.color = tint;
        }
    }

    class MeteorFall : MonoBehaviour
    {
        Vector2 target, start; float k, dur; Sprite px;
        float impactScale, impactShake, hold, fade;
        public void Init(Vector2 to, Sprite p, float scale, float shake, float holdTime, float fadeTime)
        {
            target = to; start = transform.position; dur = Random.Range(0.7f, 1.1f);
            px = p; impactScale = scale; impactShake = shake; hold = holdTime; fade = fadeTime;
        }
        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0) return;
            k += dt / dur;
            transform.position = Vector2.Lerp(start, target, k * k);
            // 꼬리
            if (Random.value < 0.6f)
            {
                float size = px != null ? px.bounds.size.x : 0.125f;
                MeteorShower.EmitTrail(transform.parent, px, transform.position,
                    new Vector3(0.18f / size, 0.18f / size, 1), new Color(1f, 0.45f, 0.15f, 0.7f),
                    -38, hold, fade);
            }
            if (k < 1f) return;
            MeteorShower.SpawnEffect(transform.parent, "Explosion", target, -35, impactScale);
            MeteorShower.SpawnEffect(transform.parent, "Smoke", target, -36, impactScale * 0.8f);
            Cutscene.Shake(impactShake, 0.35f);
            Sfx.Play("sfx_debris", 0.35f, 0.7f);
            Destroy(gameObject);
        }
    }
}
