using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-26 플레이 메모 A3: 어두운 장면에서는 화면을 어둡게 두고 루만 몸에서 빛을 낸다.
    /// 맵의 어둠 막(이름이 Darkness 로 시작하는 화면 막, 알파 0.15 이상)이 켜져 있으면
    /// 루 그림을 어둠 막 위로 올리고 (어둠에 덮이지 않음) 머리장식 빛(LuLight)을 붙인다. 막이 꺼지면 되돌린다.
    /// 동료와 다른 인물은 그대로 어둠 아래에 있다.
    /// </summary>
    public class LuDarkGlow : MonoBehaviour
    {
        public const int LitOrder = 42;   // 어둠 막(40), 빛(41) 위
        PlayerController p;
        int baseOrder = -1;
        float next;
        readonly List<SpriteRenderer> darks = new List<SpriteRenderer>();
        MapController scannedFor;
        SpriteRenderer glow;
        int scans;
        public bool Lit { get; private set; }

        void Awake() { p = GetComponent<PlayerController>(); }

        void Rescan()
        {
            darks.Clear();
            var g = Game.I;
            scannedFor = g != null ? g.Map : null;
            if (scannedFor == null) return;
            foreach (var sr in scannedFor.GetComponentsInChildren<SpriteRenderer>(true))
                if (sr.name.StartsWith("Darkness")) darks.Add(sr);
            foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (sr.name.StartsWith("Darkness") && !darks.Contains(sr)) darks.Add(sr);
        }

        public static bool AnyDark(IEnumerable<SpriteRenderer> list)
        {
            foreach (var d in list)
                if (d != null && d.enabled && d.gameObject.activeInHierarchy && d.color.a >= 0.15f) return true;
            return false;
        }

        void LateUpdate()
        {
            if (p == null || p.View == null || p.View.sr == null) return;
            if (flickering) return;
            var g = Game.I;
            if (g != null && g.Map != scannedFor) next = 0;
            if (Time.unscaledTime >= next)
            {
                next = Time.unscaledTime + 0.5f;
                if (g != null && g.Map != scannedFor || ++scans % 4 == 0) Rescan();   // 맵이 바뀌거나 2초마다 (연출이 만든 어둠 막)
                darks.RemoveAll(x => x == null);
                Set(ShouldGlow(g));
            }
            if (g != null && g.Map != null && g.Map.dimGlow && Lit) DimFlicker();
            else if (dimApplied) { dimApplied = false; if (p.View.sr != null) p.View.sr.color = Color.white; DimLevel = 1f; }
        }

        // ------------------------------------------------------------ 2026-11-27 5차 6번: 흐릿하게 깜빡이는 발광 (LuGlowSettings)
        float dimTimer, flickTimer; bool dimOn = true, dimApplied; float glowBaseAlpha = -1;
        /// <summary>지금 발광 밝기 (0~1, 보통 발광 = 1). 테스트용.</summary>
        public float DimLevel { get; private set; } = 1f;
        /// <summary>켜짐/꺼짐이 바뀐 기록 (테스트용): (켜짐 여부, 그 상태가 이어진 시간).</summary>
        public readonly System.Collections.Generic.List<(bool on, float secs)> DimLog = new System.Collections.Generic.List<(bool, float)>();
        public int DimFlickers;
        float dimStateStart;

        void DimFlicker()
        {
            var s = LuGlowSettings.OnSeconds; var o = LuGlowSettings.OffSeconds;
            if (!dimApplied) { dimApplied = true; dimOn = true; dimTimer = Random.Range(s.x, s.y); dimStateStart = Time.time; }
            dimTimer -= Time.deltaTime;
            if (dimTimer <= 0)
            {
                DimLog.Add((dimOn, Time.time - dimStateStart));
                dimOn = !dimOn; dimStateStart = Time.time;
                dimTimer = dimOn ? Random.Range(s.x, s.y) : Random.Range(o.x, o.y);
                if (dimOn) Sfx.Play("sfx_gen_flicker", 0.25f);
            }
            float level = dimOn ? LuGlowSettings.MaxBrightness : 0f;
            if (dimOn)
            {
                if (flickTimer <= 0 && Random.value < LuGlowSettings.FlickerPerSecond * Time.deltaTime) { flickTimer = LuGlowSettings.FlickerSeconds; DimFlickers++; }
                if (flickTimer > 0) { flickTimer -= Time.deltaTime; level = LuGlowSettings.MaxBrightness * LuGlowSettings.FlickerLevel; }
            }
            DimLevel = level;
            if (glow == null) { var old = transform.Find("LuLight"); glow = old != null ? old.GetComponent<SpriteRenderer>() : null; }
            if (glow != null)
            {
                if (glowBaseAlpha < 0) glowBaseAlpha = glow.color.a;
                var c = glow.color; c.a = glowBaseAlpha * level; glow.color = c;
            }
            float sl = Mathf.Max(LuGlowSettings.OffSpriteLevel, level);
            if (p.View.sr != null) p.View.sr.color = new Color(sl, sl, sl, 1f);
        }

        /// <summary>
        /// 2026-11-27 4차 2번: 기본은 꺼짐. 어두운 장면으로 지정한 맵(MapController.darkScene)에서만
        /// 어둠 막이 켜져 있거나 이야기로 빛을 켠 경우(keepGlow, 그 맵 안에서만) 빛난다. 밝은 맵에서는 절대 켜지 않는다.
        /// </summary>
        public static bool DarkSceneHere(Game g) => g != null && g.Map != null && g.Map.darkScene;
        bool ShouldGlow(Game g) => DarkSceneHere(g) && (AnyDark(darks) || keepGlow);
        /// <summary>지금 루가 빛나는가 (빛 그림이 켜져 있거나 어둠 위로 올라와 있음). 맵 순회 테스트용.</summary>
        public bool GlowVisible
        {
            get
            {
                var l = transform.Find("LuLight");
                bool light = l != null && l.gameObject.activeInHierarchy && l.GetComponent<SpriteRenderer>() != null && l.GetComponent<SpriteRenderer>().enabled;
                return light || Lit;
            }
        }

        void Set(bool on)
        {
            var sr = p.View.sr;
            if (baseOrder < 0) baseOrder = sr.sortingOrder;
            Lit = on;
            sr.sortingOrder = on ? Mathf.Max(baseOrder, LitOrder) : baseOrder;
            if (on && glow == null)
            {
                var old = transform.Find("LuLight");
                glow = old != null ? old.GetComponent<SpriteRenderer>() : null;
                if (glow == null)
                {
                    glow = Cutscene.Glow(transform.position + Vector3.up * 1.1f, 3.6f, new Color(1f, 0.95f, 0.65f, 0.35f), 41);
                    if (glow != null) { glow.name = "LuLight"; glow.transform.SetParent(transform, true); }
                }
            }
            if (glow == null) { var old = transform.Find("LuLight"); glow = old != null ? old.GetComponent<SpriteRenderer>() : null; }
            if (glow != null) glow.enabled = on && !suppressed;
            if (suppressed) { Lit = false; sr.sortingOrder = baseOrder; }
        }

        /// <summary>
        /// 2026-11-27 플레이 메모 3차 4: 이야기에서 빛을 켜기 전 (지하 처리소 입구, 파이프 틈 통로). 어둠 막이 있어도 루를 빛내지 않고
        /// 어둠 아래에 둔다. 연출이 깜빡이며 켤 때는 Flicker 가 직접 빛을 켜고 끈다.
        /// </summary>
        [System.NonSerialized] public bool suppressed;
        public void Suppress(bool on) { suppressed = on; next = 0; if (p != null && p.View != null && p.View.sr != null) Set(AnyDark(darks)); }
        /// <summary>깜빡임 한 단계: 빛과 루를 켜거나 끈다 (어둠 막 위로 올리는 것까지).</summary>
        public void ForceLit(bool on)
        {
            if (p == null || p.View == null || p.View.sr == null) return;
            var sr = p.View.sr; if (baseOrder < 0) baseOrder = sr.sortingOrder;
            if (glow == null) { var old = transform.Find("LuLight"); glow = old != null ? old.GetComponent<SpriteRenderer>() : null; }
            if (glow == null) { glow = Cutscene.Glow(transform.position + Vector3.up * 1.1f, 3.6f, new Color(1f, 0.95f, 0.65f, 0.35f), 41); if (glow != null) { glow.name = "LuLight"; glow.transform.SetParent(transform, true); } }
            if (glow != null) glow.enabled = on;
            sr.sortingOrder = on ? Mathf.Max(baseOrder, LitOrder) : baseOrder;
            Lit = on;
        }

        /// <summary>어둠 막이 없어도 빛을 켜 둔다 (지하 처리소처럼 이야기로 켠 빛). 켠 맵 안에서만 유효하고, 다른 맵으로 가면 저절로 꺼진다.</summary>
        public bool keepGlow
        {
            get => keepGlowRaw && Game.I != null && Game.I.CurrentMapId == keepGlowMap;
            set { keepGlowRaw = value; keepGlowMap = Game.I != null ? Game.I.CurrentMapId : null; next = 0; }
        }
        bool keepGlowRaw; string keepGlowMap;
        [System.NonSerialized] public bool flickering;
    }
}
