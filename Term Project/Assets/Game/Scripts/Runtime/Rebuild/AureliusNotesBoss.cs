using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 아우렐리우스 최종전 (Notes W). 2026-11-26 플레이 메모 M44: 3단계로 되돌림.
    /// 1단계 (HP 40): 검은 손 압사, 바닥 전기, 탄막.
    /// 1단계 체력이 다하면 OnPhaseOne (한계 방출 3, 세 아이들 연출) -> 2단계.
    /// 2단계 세 아이들 (HP 30): 아우렐리우스가 베넬 (약품 웅덩이, 분사), 메이린 (바늘 부채, 천장 바늘), 라크리모사 (음파, 고주파 레이저)의 능력을 쓴다.
    ///   기술을 쓸 때마다 그 사람의 실루엣이 뒤에 비친다.
    /// 2단계 체력이 다하면 OnPhaseTwo -> 3단계 UI 간섭 (HP 30): 이동키 좌우 바뀜, 스킬창 숨김, 화면 좁아짐 + 1단계 공격을 더 빠르게.
    /// 3단계 체력이 다하면 간섭을 모두 되돌리고 OnDefeated.
    /// 공격은 순서대로 돌지 않는다: 쓸 수 있는 기술 중 무작위, 기술마다 짧은 재사용 대기, 쉬는 시간도 짧고 들쭉날쭉.
    /// </summary>
    public class AureliusNotesBoss : PatternBoss
    {
        public int Phase { get; private set; } = 1;
        public System.Action OnPhaseOne, OnPhaseTwo;
        public const int Phase1Hp = 40, Phase2Hp = 30, Phase3Hp = 30;
        readonly Dictionary<string, float> cd = new Dictionary<string, float>();
        readonly Dictionary<string, CharacterView> silhouettes = new Dictionary<string, CharacterView>();
        string lastPick;

        public override string BarName => "아우렐리우스";
        public override string BarPhase => Phase == 1 ? "1단계" : Phase == 2 ? "세 아이들" : "간섭";
        public override int BarMax => Phase == 1 ? Phase1Hp : Phase == 2 ? Phase2Hp : Phase3Hp;

        public void StartPhase(int phase)
        {
            Phase = phase;
            maxHp = phase == 1 ? Phase1Hp : phase == 2 ? Phase2Hp : Phase3Hp;
            cd.Clear();
            SetupAI("aurelius" + phase);   // 2026-11-28 6차 8번: 단계마다 그 단계의 기술표와 두뇌 (단계 전환 자체는 이야기 코드가 정한다)
            Activate();
            if (phase == 3) UiInterference.Apply(g);
        }

        public override void Stop()
        {
            base.Stop();
            UiInterference.Clear(g);
            HideSilhouettes();
        }

        protected override void OnDisable() { base.OnDisable(); UiInterference.Clear(g); }

        protected override void OnZero()
        {
            if (Phase == 1 || Phase == 2)
            {
                Active = false; ClearTele(); StopAllCoroutines(); HideSilhouettes();
                if (Phase == 1) OnPhaseOne?.Invoke(); else OnPhaseTwo?.Invoke();
                return;
            }
            UiInterference.Clear(g);
            HideSilhouettes();
            base.OnZero();
        }

        // 쉬는 시간: 짧고 들쭉날쭉 (규칙적으로 셋을 번갈아 쓰지 않는다)
        protected override float RestTime() => Random.Range(0.15f, Phase == 3 ? 0.4f : 0.55f);   // 공정성 최소 간격(0.8초)은 AI 가 따로 지킨다

        protected override void Update()
        {
            base.Update();
            if (cd.Count == 0) return;
            var keys = new List<string>(cd.Keys);
            foreach (var k in keys) cd[k] = Mathf.Max(0, cd[k] - Hazard.Dt);
        }

        string Pick(params (string id, float cool)[] skills)
        {
            var ready = new List<(string, float)>();
            foreach (var s in skills) if (!cd.TryGetValue(s.id, out var c) || c <= 0) ready.Add(s);
            if (ready.Count == 0) ready.AddRange(skills);
            // 같은 기술을 연달아 고르는 일은 줄인다
            if (ready.Count > 1) ready.RemoveAll(r => r.Item1 == lastPick);
            var pick = ready[Random.Range(0, ready.Count)];
            cd[pick.Item1] = pick.Item2 * Random.Range(0.8f, 1.2f);
            lastPick = pick.Item1;
            return pick.Item1;
        }

        protected override string AIId => "aurelius" + Phase;

        /// <summary>2026-11-28 6차 8번: AI 가 고른 스킬 실행. 3단계의 빠른 예고는 데이터에 이미 들어 있다 (0.8배).</summary>
        protected override IEnumerator RunSkill(BossAI.SkillDef s)
        {
            switch (s.id)
            {
                case "blackHand":
                    LastAttack = "blackHand";
                    for (int i = 0; i < s.count && Active; i++) yield return Column(LuX, s.width, s.windup, (int)s.damage, new Color(0.05f, 0.05f, 0.08f, 0.6f));
                    break;
                case "floorElectric":
                    {
                        LastAttack = "floorElectric";
                        bool left = LuX < ArenaMid;
                        yield return FloorStrike(left ? (arenaMin + ArenaMid) / 2f : (ArenaMid + arenaMax) / 2f, (arenaMax - arenaMin) / 2f, s.windup, s.BandHigh, (int)s.damage, new Color(0.5f, 0.85f, 1f, 0.4f), "electric");
                        break;
                    }
                case "barrage":
                    LastAttack = "barrage";
                    yield return Warn(s.windup, new Color(1f, 0.6f, 0.6f));
                    for (int i = 0; i < s.count && Active; i++)
                    {
                        Vector2 from = Center + Vector2.up * 1.5f + new Vector2(Random.Range(-3f, 3f), 0);
                        Ring(from, 10, s.speed, (int)s.damage, new Color(1f, 0.3f, 0.3f), i * 17f + Random.Range(0f, 30f));
                        yield return Wait(s.active / Mathf.Max(1, s.count));
                    }
                    yield return Wait(TailOf(s));
                    SelfStun(s);   // 7차: 예전 코드의 40% 확률 빈틈 0.9초를 데이터(selfStun, selfStunChance)로 옮겼다
                    break;
                case "acid":
                    LastAttack = "venelleAcid"; ShowSilhouette("venelle");
                    yield return FloorStrike(LuX, s.width, s.windup, s.BandHigh, (int)s.damage, new Color(0.45f, 0.95f, 0.35f, 0.45f), "acid");
                    break;
                case "spray":
                    LastAttack = "venelleSpray"; ShowSilhouette("venelle");
                    yield return Warn(s.windup, new Color(0.6f, 1f, 0.5f));
                    Volley(Center + Vector2.up * 0.8f, new Vector2(Mathf.Sign(LuX - Center.x), 0), 5, 30f, s.speed, (int)s.damage, new Color(0.5f, 1f, 0.4f), "acid");
                    yield return Wait(s.active + TailOf(s));
                    break;
                case "needles":
                    LastAttack = "meilinNeedles"; ShowSilhouette("meilin");
                    yield return Warn(s.windup, new Color(0.9f, 0.9f, 1f));
                    for (int i = 0; i < s.count && Active && P != null; i++)
                    {
                        Volley(Center + Vector2.up * 1.4f, ((Vector2)P.transform.position + Vector2.up * 0.6f - (Center + Vector2.up * 1.4f)).normalized, 7, 40f, s.speed, (int)s.damage, new Color(0.85f, 0.85f, 0.95f));
                        yield return Wait(s.active / Mathf.Max(1, s.count));
                    }
                    yield return Wait(TailOf(s));
                    break;
                case "ceiling":
                    LastAttack = "meilinCeiling"; ShowSilhouette("meilin");
                    if (V2)
                    {
                        // 7차: 기둥을 stagger 초 간격으로 겹쳐 내고, 마지막 기둥이 떨어질 때까지만 묶인다 (시뮬레이션과 같은 식)
                        float gap = s.stagger > 0 ? s.stagger : 0.25f;
                        for (int i = 0; i < s.count && Active; i++) { StartCoroutine(Column(LuX + Random.Range(-2.5f, 2.5f), s.width, s.windup, (int)s.damage, new Color(0.8f, 0.8f, 0.9f, 0.5f))); if (i < s.count - 1) yield return Wait(gap); }
                        yield return Wait(s.windup + s.active + TailOf(s));
                        break;
                    }
                    for (int i = 0; i < s.count && Active; i++) { StartCoroutine(Column(LuX + Random.Range(-2.5f, 2.5f), s.width, s.windup, (int)s.damage, new Color(0.8f, 0.8f, 0.9f, 0.5f))); yield return Wait(0.25f); }
                    yield return Wait(0.6f);
                    break;
                case "shockwave":
                    LastAttack = "lacrimosaWave"; ShowSilhouette("lacrimosa");
                    yield return Warn(s.windup, new Color(0.85f, 0.7f, 1f));
                    if (V2) { StartCoroutine(GroundWave(Center.x, LuX < Center.x ? -1 : 1, s.speed, 18f, (int)s.damage, new Color(0.7f, 0.5f, 1f, 0.6f))); yield return Wait(s.active); break; }
                    yield return GroundWave(Center.x, LuX < Center.x ? -1 : 1, s.speed, 18f, (int)s.damage, new Color(0.7f, 0.5f, 1f, 0.6f));
                    break;
                case "laser":
                    LastAttack = "lacrimosaLaser"; ShowSilhouette("lacrimosa");
                    // 2026-11-28 6차 5번: 라크리모사 레이저와 같은 띠 (예전 0.55~1.05 는 숙여도 맞고 뛰어도 맞았다)
                    yield return Beam(floorY + s.BandLow, s.BandHigh - s.BandLow, arenaMin, arenaMax, Mathf.Max(0.6f, s.windup), s.active, (int)s.damage, new Color(1f, 0.4f, 0.9f, 0.55f));
                    break;
                default:
                    yield return MoveSkill(s);
                    break;
            }
        }

        protected override IEnumerator NextAttack()
        {
            float sp = Phase == 3 ? 0.8f : 1f;
            string k = Phase == 2
                ? Pick(("acid", 2.2f), ("spray", 2.0f), ("needles", 2.4f), ("ceiling", 3.0f), ("shockwave", 2.2f), ("laser", 3.2f))
                : Pick(("blackHand", 2.6f), ("floorElectric", 2.2f), ("barrage", 3.4f));
            switch (k)
            {
                case "blackHand":
                    LastAttack = "blackHand";
                    for (int i = 0; i < 2 && Active; i++) yield return Column(LuX, 2.0f, 0.8f * sp, 14, new Color(0.05f, 0.05f, 0.08f, 0.6f));
                    break;
                case "floorElectric":
                    LastAttack = "floorElectric";
                    bool left = LuX < ArenaMid;
                    yield return FloorStrike(left ? (arenaMin + ArenaMid) / 2f : (ArenaMid + arenaMax) / 2f, (arenaMax - arenaMin) / 2f, 1.0f * sp, 0.6f, 10, new Color(0.5f, 0.85f, 1f, 0.4f), "electric");
                    break;
                case "barrage":
                    LastAttack = "barrage";
                    for (int i = 0; i < 3 && Active; i++)
                    {
                        Vector2 from = Center + Vector2.up * 1.5f + new Vector2(Random.Range(-3f, 3f), 0);
                        Ring(from, 10, 3.8f, 6, new Color(1f, 0.3f, 0.3f), i * 17f + Random.Range(0f, 30f));
                        yield return Wait(Random.Range(0.35f, 0.6f) * sp);
                    }
                    if (Random.value < 0.4f) Stun(0.9f);
                    break;
                // ---- 2단계: 세 아이들의 능력 (실루엣이 뒤에 비친다)
                case "acid":
                    LastAttack = "venelleAcid"; ShowSilhouette("venelle");
                    yield return FloorStrike(LuX, 2.4f, 0.8f, 0.4f, 8, new Color(0.45f, 0.95f, 0.35f, 0.45f), "acid");
                    break;
                case "spray":
                    LastAttack = "venelleSpray"; ShowSilhouette("venelle");
                    Volley(Center + Vector2.up * 0.8f, new Vector2(Mathf.Sign(LuX - Center.x), 0), 5, 30f, 7.5f, 6, new Color(0.5f, 1f, 0.4f), "acid");
                    yield return Wait(0.5f);
                    break;
                case "needles":
                    LastAttack = "meilinNeedles"; ShowSilhouette("meilin");
                    for (int i = 0; i < 2 && Active; i++)
                    {
                        Volley(Center + Vector2.up * 1.4f, ((Vector2)P.transform.position + Vector2.up * 0.6f - (Center + Vector2.up * 1.4f)).normalized, 7, 40f, 9.5f, 6, new Color(0.85f, 0.85f, 0.95f));
                        yield return Wait(0.4f);
                    }
                    break;
                case "ceiling":
                    LastAttack = "meilinCeiling"; ShowSilhouette("meilin");
                    for (int i = 0; i < 3 && Active; i++) { StartCoroutine(Column(LuX + Random.Range(-2.5f, 2.5f), 0.9f, 0.7f, 9, new Color(0.8f, 0.8f, 0.9f, 0.5f))); yield return Wait(0.25f); }
                    yield return Wait(0.6f);
                    break;
                case "shockwave":
                    LastAttack = "lacrimosaWave"; ShowSilhouette("lacrimosa");
                    yield return GroundWave(Center.x, LuX < Center.x ? -1 : 1, 9f, 18f, 8, new Color(0.7f, 0.5f, 1f, 0.6f));
                    break;
                default:
                    LastAttack = "lacrimosaLaser"; ShowSilhouette("lacrimosa");
                    yield return Beam(floorY + 0.55f, 0.5f, arenaMin, arenaMax, 0.9f, 0.6f, 10, new Color(1f, 0.4f, 0.9f, 0.55f));
                    break;
            }
        }

        /// <summary>기술 주인의 실루엣이 아우렐리우스 뒤에 잠깐 비친다 (어두운 반투명 그림).</summary>
        public void ShowSilhouette(string who)
        {
            if (!silhouettes.TryGetValue(who, out var v) || v == null)
            {
                var art = g != null ? g.Config.GetArt(who) : null;
                if (art == null) return;
                var go = new GameObject("Silhouette_" + who);
                v = CharacterView.Create(go.transform, art, 2);
                silhouettes[who] = v;
            }
            var t = v.transform.parent != null ? v.transform.parent : v.transform;
            int idx = who == "venelle" ? -1 : who == "meilin" ? 0 : 1;
            t.position = new Vector3(Center.x + idx * 1.6f, floorY, 0);
            t.localScale = new Vector3(1.6f, 1.6f, 1);
            v.Face(-1);
            v.gameObject.SetActive(true);
            StartCoroutine(FadeSilhouette(v));
        }

        IEnumerator FadeSilhouette(CharacterView v)
        {
            for (float k = 0; k < 1.4f && v != null; k += Time.deltaTime)
            {
                if (v.sr != null) v.sr.color = new Color(0.05f, 0.02f, 0.1f, Mathf.Sin(Mathf.Clamp01(k / 1.4f) * Mathf.PI) * 0.7f);
                yield return null;
            }
            if (v != null && v.sr != null) v.sr.color = new Color(0, 0, 0, 0);
        }

        void HideSilhouettes() { foreach (var v in silhouettes.Values) if (v != null && v.sr != null) v.sr.color = new Color(0, 0, 0, 0); }
    }
}
