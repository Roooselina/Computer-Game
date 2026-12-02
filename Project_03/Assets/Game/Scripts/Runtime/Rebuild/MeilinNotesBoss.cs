using System.Collections;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 메이린 (Notes O2): 롤러스케이트 돌진, 거대한 바늘 발사, 가위 찌르기, 바닥에서 솟는 바늘, 위에서 떨어지는 바늘,
    /// 바늘에 꿰어 들어 올려 가위로 자르기 (잡기). 실리콘 스프레이를 뿌린 바닥을 롤러로 지나가면 미끄러져 넘어진다.
    /// 두 번 공격할 때마다 숨을 고르는 빈틈이 있다 (빈틈 중 피해 두 배, BossBase).
    /// </summary>
    public class MeilinNotesBoss : PatternBoss
    {
        public float slickX0 = -999, slickX1 = -999;
        public int Slips { get; private set; }
        public int Skewers { get; private set; }
        [Range(0f, 1f)] public float evadeChance = 0.35f;
        [Min(0f)] public float evadeReaction = 0.16f;
        [Min(0.1f)] public float evadeCooldown = 1.6f;
        [Min(0f)] public float evadeRange = 2.6f;
        [Min(0.1f)] public float evadeSpeed = 7.5f;
        [Range(0f, 1f)] public float attackFrequency = 0.88f;
        public int Evades { get; private set; }
        float nextEvade;
        int step;

        public override string BarName => "메이린";
        public override string BarPhase => stun > 0 ? "빈틈" : "";

        public void SetSlick(float x0, float x1) { slickX0 = Mathf.Min(x0, x1); slickX1 = Mathf.Max(x0, x1); }
        bool OnSlick => transform.position.x > slickX0 && transform.position.x < slickX1;

        protected override string AIId => "meilin";

        public override void Activate()
        {
            var tuning = ActionTuning.I.meilin ?? new ActionTuning.MeilinT();
            attackFrequency = Mathf.Clamp01(tuning.attackFrequency);
            evadeChance = Mathf.Clamp01(tuning.evadeChance);
            evadeReaction = Mathf.Max(0f, tuning.evadeReaction);
            evadeCooldown = Mathf.Max(0.1f, tuning.evadeCooldown);
            evadeRange = Mathf.Max(0f, tuning.evadeRange);
            evadeSpeed = Mathf.Max(0.1f, tuning.evadeSpeed);
            nextEvade = 0f;
            Evades = 0;
            base.Activate();
        }

        protected override int ChooseActionDuringWait(int action, bool[] allowed)
        {
            if (Random.value > attackFrequency) return action;
            int chosen = action;
            float total = 0f;
            float distance = Mathf.Abs(DxToLu);
            for (int i = 0; i < aiDef.skills.Count; i++)
            {
                var skill = aiDef.skills[i];
                if (!allowed[i] || !skill.IsAttack || distance < skill.rangeMin || distance > skill.rangeMax) continue;
                float weight = Mathf.Max(0f, skill.selectionWeight);
                total += weight;
                if (weight > 0f && Random.value * total < weight) chosen = i;
            }
            return chosen;
        }

        protected override IEnumerator ChooseDefensiveMove()
        {
            var player = P;
            if (player == null || Time.time < nextEvade || !string.IsNullOrEmpty(ForceSkill) || !string.IsNullOrEmpty(ForceCombo)) return null;
            float dx = player.transform.position.x - transform.position.x;
            if (Mathf.Abs(dx) > evadeRange) return null;
            bool approaching = Mathf.Abs(player.Velocity.x) >= 1f && dx * player.Velocity.x < 0f;
            bool attacking = player.ActionLock > 0f && player.Skills != null && player.Skills.AnimBusy && dx * player.Facing < 0f;
            if (!approaching && !attacking) return null;
            float room = dx > 0 ? transform.position.x - arenaMin : arenaMax - transform.position.x;
            if (room < 1.2f) return null;
            nextEvade = Time.time + evadeCooldown;
            return Random.value < evadeChance ? ReactToApproach() : null;
        }

        IEnumerator ReactToApproach()
        {
            yield return Wait(evadeReaction);
            if (!Active || P == null || Mathf.Abs(DxToLu) > evadeRange || InCutscene) yield break;
            Evades++;
            yield return MoveSkill(new BossAI.SkillDef { id = "evade", speed = -evadeSpeed, active = 0.24f });
        }

        /// <summary>2026-11-28 6차 8번: AI 가 고른 스킬 실행. 수치(예고, 피해, 속도, 폭)는 boss_ai.json 에서 읽는다.</summary>
        protected override IEnumerator RunSkill(BossAI.SkillDef s)
        {
            float lx = LuX;
            switch (s.id)
            {
                case "roller":
                    {
                        LastAttack = "roller";
                        float target = lx > transform.position.x ? arenaMax - 0.5f : arenaMin + 0.5f;
                        bool slipped = false;
                        yield return Dash(target, s.speed, (int)s.damage, s.windup, View != null && View.HasState("Roll") ? "Roll" : "Dash", () => { if (OnSlick && !slipped) { slipped = true; return true; } return false; });
                        if (slipped) { Slips++; Sfx.Play("sfx_land", 1f, 0.8f); Fx.Spawn("Smoke", (Vector2)transform.position + Vector2.up * 0.3f, false, 31, 1f); Anim(View != null && View.HasState("Down") ? "Down" : "Idle"); Stun(3.2f); }
                        break;
                    }
                case "needles":
                    LastAttack = "needles";
                    yield return Warn(s.windup, new Color(0.9f, 0.9f, 1f));
                    Anim("Attack");
                    for (int i = 0; i < s.count && Active; i++)
                    {
                        Vector2 from = Center + Vector2.up * 0.3f;
                        Vector2 aim = (P != null ? P.Chest : from + Vector2.right) - from;
                        Volley(from, aim, 5, 34f, s.speed, (int)s.damage, new Color(0.85f, 0.85f, 0.95f));
                        yield return Wait(s.active / Mathf.Max(1, s.count));
                    }
                    yield return Wait(TailOf(s));
                    break;
                case "stab":
                    LastAttack = "stab";
                    // 7차: 붙기 속도(lunge)가 있으면 피해 없이 붙은 뒤 예고 한 번 (6차는 붙는 돌진에도 예고와 접촉 피해가 있어 예고가 두 번이었다)
                    if (s.lunge > 0) yield return Lunge(s.lunge);
                    else yield return Dash(lx - Mathf.Sign(lx - transform.position.x) * 1.4f, 7f, 6, s.windup, "Walk");
                    FaceLu();
                    for (float t = 0; t < s.windup && Active; t += Hazard.Dt) { Blink(new Color(1f, 0.8f, 0.8f), 14f); yield return null; }
                    White(); Anim("Attack");
                    Sfx.Play("sfx_baton_hit", 0.8f, 1.2f);
                    HitIf(new Rect(transform.position.x + (facing > 0 ? 0 : -s.width), floorY, s.width, s.BandHigh), (int)s.damage, "physical");
                    SelfStun(s);
                    break;
                case "floorNeedles":
                    LastAttack = "floorNeedles";
                    for (int i = 0; i < s.count && Active; i++) yield return FloorStrike(LuX, s.width, s.windup, s.BandHigh, (int)s.damage, new Color(0.9f, 0.9f, 1f, 0.45f));
                    break;
                case "ceilingNeedles":
                    LastAttack = "ceilingNeedles";
                    StartCoroutine(Column(LuX - 3f, s.width - 0.2f, s.windup, (int)s.damage, new Color(0.9f, 0.9f, 1f, 0.35f)));
                    StartCoroutine(Column(LuX + 3f, s.width - 0.2f, s.windup, (int)s.damage, new Color(0.9f, 0.9f, 1f, 0.35f)));
                    yield return Column(LuX, s.width, s.windup, (int)s.damage, new Color(0.9f, 0.9f, 1f, 0.35f));
                    SelfStun(s);
                    break;
                case "skewer":
                    LastAttack = "skewer";
                    yield return Skewer(s);
                    break;
                case "feint":
                    {
                        // 페인트: 찌르기처럼 깜빡이다가 공격하지 않고 루 뒤쪽으로 빠르게 지나간다
                        LastAttack = "feint";
                        FaceLu();
                        for (float t = 0; t < s.windup && Active; t += Hazard.Dt) { Blink(new Color(1f, 0.8f, 0.8f), 14f); yield return null; }
                        White();
                        float to = Mathf.Clamp(LuX + Mathf.Sign(LuX - transform.position.x) * 1.6f, arenaMin + 0.5f, arenaMax - 0.5f);
                        int dir = to > transform.position.x ? 1 : -1;
                        if (View != null) View.Face(dir);
                        Anim(View != null && View.HasState("Roll") ? "Roll" : "Dash");
                        Sfx.Play("sfx_dash", 0.7f, 1.1f);
                        for (float t = 0; t < s.active + 0.3f && Active && Mathf.Abs(transform.position.x - to) > 0.1f; t += Hazard.Dt) { StepX(dir * s.speed, Hazard.Dt); yield return null; }
                        Anim("Idle"); FaceLu();
                        break;
                    }
                default:
                    yield return MoveSkill(s);
                    break;
            }
        }

        protected override IEnumerator NextAttack()
        {
            int k = step++ % 6;
            float lx = LuX;
            switch (k)
            {
                case 0:
                    LastAttack = "roller";
                    float target = lx > transform.position.x ? arenaMax - 0.5f : arenaMin + 0.5f;
                    bool slipped = false;
                    yield return Dash(target, 13f, 10, 0.7f, View != null && View.HasState("Roll") ? "Roll" : "Dash", () =>
                    {
                        if (OnSlick && !slipped) { slipped = true; return true; }
                        return false;
                    });
                    if (slipped)
                    {
                        Slips++;
                        Sfx.Play("sfx_land", 1f, 0.8f);
                        Fx.Spawn("Smoke", (Vector2)transform.position + Vector2.up * 0.3f, false, 31, 1f);
                        Anim(View != null && View.HasState("Down") ? "Down" : "Idle");
                        Stun(3.2f);
                    }
                    break;
                case 1:
                    LastAttack = "needles";
                    Anim("Attack");
                    for (int i = 0; i < 2 && Active; i++)
                    {
                        Vector2 from = Center + Vector2.up * 0.3f;
                        Vector2 aim = (P != null ? P.Chest : from + Vector2.right) - from;
                        Volley(from, aim, 5, 34f, 9f, 6, new Color(0.85f, 0.85f, 0.95f));
                        yield return Wait(0.45f);
                    }
                    break;
                case 2:
                    LastAttack = "stab";
                    yield return Dash(lx - Mathf.Sign(lx - transform.position.x) * 1.4f, 7f, 6, 0.35f, "Walk");
                    FaceLu();
                    for (float t = 0; t < 0.45f && Active; t += Hazard.Dt) { Blink(new Color(1f, 0.8f, 0.8f), 14f); yield return null; }
                    White(); Anim("Attack");
                    Sfx.Play("sfx_baton_hit", 0.8f, 1.2f);
                    HitIf(new Rect(transform.position.x + (facing > 0 ? 0 : -2f), floorY, 2f, 1.5f), 12, "physical");
                    Stun(1.6f);
                    break;
                case 3:
                    LastAttack = "floorNeedles";
                    for (int i = 0; i < 3 && Active; i++) yield return FloorStrike(LuX, 1.4f, 0.7f, 1.7f, 9, new Color(0.9f, 0.9f, 1f, 0.45f));
                    break;
                case 4:
                    LastAttack = "ceilingNeedles";
                    StartCoroutine(Column(LuX - 3f, 1.2f, 1.0f, 9, new Color(0.9f, 0.9f, 1f, 0.35f)));
                    StartCoroutine(Column(LuX + 3f, 1.2f, 1.0f, 9, new Color(0.9f, 0.9f, 1f, 0.35f)));
                    yield return Column(LuX, 1.4f, 1.0f, 9, new Color(0.9f, 0.9f, 1f, 0.35f));
                    Stun(1.4f);
                    break;
                default:
                    LastAttack = "skewer";
                    yield return Skewer();
                    break;
            }
        }

        /// <summary>바늘에 꿰어 하늘로 끌어올리고 가위로 썬다: 기둥 표시를 피하지 못하면 잠깐 들려 올라가 큰 피해.</summary>
        IEnumerator Skewer() => Skewer(Sk("skewer"));

        IEnumerator Skewer(BossAI.SkillDef s)
        {
            float x = LuX;
            var t = ColumnTele(x, floorY, 5f, s.width, new Color(1f, 0.3f, 0.3f, 0.35f));
            yield return Wait(s.windup);
            if (t != null) Destroy(t);
            if (P == null || !new Rect(x - s.width / 2f, floorY, s.width, 5f).Overlaps(LuBody()) || P.Invulnerable) { SelfStun(s); yield break; }
            Skewers++;
            var p = P;
            p.ScriptControl = true; p.AnimOverride = "Lifted";
            Vector3 from = p.transform.position;
            for (float k = 0; k < 0.5f; k += Hazard.Dt) { p.transform.position = from + Vector3.up * Mathf.Lerp(0, 2f, k / 0.5f); yield return null; }
            Anim("Attack");
            Sfx.Play("sfx_baton_hit", 1f, 0.8f);
            yield return Wait(0.25f);
            p.transform.position = from;
            p.AnimOverride = null; p.ScriptControl = false;
            p.Hurt(Dmg((int)s.damage), Center, "physical");
            SelfStun(s, 0.2f);   // 적중 뒤 회복은 빗나갈 때보다 0.2초 길다 (6차 1.4초 = 데이터 1.2 + 0.2)
        }
    }
}
