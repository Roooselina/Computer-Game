using System;
using System.Collections.Generic;

namespace EW.BossAI
{
    /// <summary>
    /// 2026-11-28 6차 8번: 보스 AI 공용 데이터 (Resources/EW/boss_ai.json). 실제 전투 코드와 순수 계산 시뮬레이션이 같은 값을 읽는다
    /// (사거리, 예고 시간, 지속, 쿨다운, 피해, 판정 높이, 회피 방법). 보스 성격(파라미터 세트)도 여기서 조정한다.
    /// 2026-11-28 7차: 연계(캔슬 구간, 후속 스킬, 연계 매크로), 템포(결정 주기, 쉬는 시간), 보스별 공정성 제한을 더했다.
    /// 새 필드의 기본값은 6차(v1) 동작과 같다. 그래서 6차 설정 파일(boss_ai_v1.json)을 그대로 읽으면 6차와 같이 움직인다.
    /// </summary>
    [Serializable]
    public class SkillDef
    {
        public string id, name, kind;
        public float rangeMin, rangeMax = 99f, windup, active, cooldown, damage, speed, width;
        public float selectionWeight = 1f;
        public int count = 1;
        public float[] band = { 0f, 1.3f };
        public string anchor = "floor";
        public string[] dodge = new string[0];
        public string[] counters = new string[0];
        public float selfStun;
        /// <summary>7차: 스킬 뒤 회복(selfStun) 이 생기는 확률 (1 = 항상). 예전 아우렐리우스 탄막의 무작위 40% 빈틈을 데이터로 옮겼다.</summary>
        public float selfStunChance = 1f;
        /// <summary>7차: 회복 중 이 시간(초)이 지나면 후속 스킬(followUps)이나 이동으로 넘어갈 수 있다. 음수면 캔슬 없음 (회복을 다 기다린다).</summary>
        public float cancelFrom = -1f;
        /// <summary>7차: 이 스킬 다음에 연계로 이어 쓸 수 있는 스킬 id.</summary>
        public string[] followUps = new string[0];
        /// <summary>7차: 공격이 끝난 뒤 보스가 더 묶여 있는 시간. 음수면 6차 식 (탄 0.6초, 기둥과 바닥 0.1초).</summary>
        public float tail = -1f;
        /// <summary>7차: 근접 스킬의 붙기 속도 (예고 전에 이 속도로 루 앞까지 다가간다, 피해 없음). 0 이면 6차처럼 예고와 함께 다가간다.</summary>
        public float lunge;
        /// <summary>7차: 기둥, 바닥 공격 여러 개를 이 간격(초)으로 겹쳐 낸다 (0 이면 하나씩 차례로). 아우렐리우스 2단계 천장 바늘 (게임 0.25초).</summary>
        public float stagger;
        public bool IsMove => kind == "move";
        public bool IsAttack => kind != "move" && kind != "feint";
        public float BandLow => band != null && band.Length > 0 ? band[0] : 0f;
        public float BandHigh => band != null && band.Length > 1 ? band[1] : 1.3f;
        public bool Counters(PlayerState s) { if (counters == null) return false; string n = BossObs.StateName(s); foreach (var c in counters) if (c == n) return true; return false; }
        public bool CanFollowWith(string next) { if (followUps == null) return false; foreach (var f in followUps) if (f == next) return true; return false; }
        public float Tail => tail >= 0 ? tail : (kind == "volley" || kind == "ring") ? 0.6f : (kind == "column" || kind == "floor" || kind == "grab") ? 0.1f : 0f;
        /// <summary>예고 시간만 바꾼 사본 (연계 후속 공격).</summary>
        public SkillDef WithWindup(float w) { var c = (SkillDef)MemberwiseClone(); c.windup = w; return c; }
    }

    [Serializable]
    public class Personality
    {
        public string style = "pattern";
        public float preferMin, preferMax = 99f, aggression = 0.8f, feintChance, counterBias, moveSpeed, speedMul = 1f;
        public bool dashMove;
    }

    /// <summary>7차: 연계 한 단계. windup 이 0 보다 크면 이 단계의 예고 시간 (공정성 후속 공격 최소값 이상), link 는 앞 단계가 끝난 뒤 기다리는 시간.</summary>
    [Serializable] public class ComboStep { public string skill; public float windup = -1f; public float link; }

    /// <summary>7차: 연계 매크로. 두뇌는 연계 전체를 행동 하나로 고른다. 시작할 때 모든 단계의 쿨다운이 끝나 있어야 한다.</summary>
    [Serializable]
    public class ComboDef
    {
        public string id, name, note;
        public List<ComboStep> steps = new List<ComboStep>();
    }

    /// <summary>
    /// 7차: 템포. v2 가 false 면 6차 동작 (게임: 공격 뒤 쉬는 시간 restTime 을 회복과 차례로 기다림, 결정 실패 뒤 0.3초).
    /// v2 가 true 면 결정 주기 decisionPeriod 마다 다시 고르고, 쉬는 시간과 회복을 겹치지 않게 한 번만 기다린다.
    /// </summary>
    [Serializable]
    public class TempoDef
    {
        public bool v2;
        public float decisionPeriod = 0.3f, restTime = 0.8f, startDelay = 1.0f, waitAction = 0.25f;
        /// <summary>6차 아우렐리우스처럼 쉬는 시간을 무작위로 (restTime ~ restTimeMax). 0 이면 고정.</summary>
        public float restTimeMax;
    }

    [Serializable]
    public class BossDef
    {
        public string id, name;
        public int hp = 40, phase;
        public float arena = 24f, bodyHeight = 1.6f;
        /// <summary>시뮬레이션 피해 배율 (라크리모사: 살아 있는 스피커 셋이면 1 + 0.25 x 3 = 1.75, 게임의 damageScale 과 같은 식).</summary>
        public float damageScale = 1f;
        /// <summary>7차: 이 전투에서 루의 최대 체력 (게임 측정: 한계 방출로 후반에 줄어든다). 0 이면 sim.playerHp.</summary>
        public int playerHp;
        public Personality personality = new Personality();
        public List<SkillDef> skills = new List<SkillDef>();
        /// <summary>7차: 보스별 공정성 제한. defined 가 false 면 전역 값을 쓴다.</summary>
        public FairnessDef fairness;
        public TempoDef tempo;
        public List<ComboDef> combos = new List<ComboDef>();
        public SkillDef Skill(string sid) { foreach (var s in skills) if (s.id == sid) return s; return null; }
        public int IndexOf(string sid) { for (int i = 0; i < skills.Count; i++) if (skills[i].id == sid) return i; return -1; }
        public bool InAttackRange(float d) { foreach (var s in skills) if (s.IsAttack && d >= s.rangeMin && d <= s.rangeMax) return true; return false; }
        public float MaxMoveSpeed { get { float m = 0; foreach (var s in skills) if (s.IsMove || s.kind == "feint") m = Math.Max(m, Math.Abs(s.speed)); return m; } }
    }

    /// <summary>
    /// 공정성 제한. 6차: 예고 최소 minWindup, 공격 사이 최소 minGap, 같은 스킬 maxSameInRow 넘게 연속 금지.
    /// 7차: 연계 첫 공격 예고 firstWindup, 연계 후속 공격 예고 followWindup (회피 가능 검증을 통과한 연계만), 연계 안 간격 comboGap.
    /// 음수인 7차 값은 6차 값(minWindup, minGap)을 그대로 쓴다.
    /// </summary>
    [Serializable]
    public class FairnessDef
    {
        public bool defined;
        public float minWindup = 0.5f, minGap = 0.8f; public int maxSameInRow = 2; public bool noAttackInCutscene = true;
        public float firstWindup = -1f, followWindup = -1f, comboGap = -1f;
        public float FirstWindup => firstWindup >= 0 ? firstWindup : minWindup;
        public float FollowWindup => followWindup >= 0 ? followWindup : FirstWindup;
        public float ComboGap => comboGap >= 0 ? comboGap : minGap;
    }

    [Serializable]
    public class SimDef
    {
        public float dt = 0.05f, episodeSeconds = 90f, playerHitInterval = 0.5f, playerReach = 1.7f;
        /// <summary>원거리 전기 공격 (루의 투사체 스킬 단순화): 피해, 간격, 사거리.</summary>
        public float playerRangedDamage = 1f, playerRangedInterval = 0.8f, playerRangedReach = 8f;
        public int playerHp = 52; public float playerHitDamage = 2f;
        public float jumpVelocity = 12.6f, gravity = 38f, walk = 4f, dashDistance = 2.4f, dashTime = 0.15f, dashInvuln = 0.15f, dashCooldown = 0.55f;
        public float standHeight = 1.3f, crouchHeight = 0.95f, hurtInvuln = 1.1f, reactSeconds = 0.3f;
        /// <summary>숙련자 정책이 예고를 보고도 반응하지 못하는 비율 (사람의 실수).</summary>
        public float skilledErrorRate = 0.2f;
        public float skilledWinLow = 0.5f, skilledWinHigh = 0.85f;
    }

    [Serializable]
    public class TrainDef
    {
        public int episodes = 6000, seed = 20261128, evalEpisodes = 300, epsilonDecayEpisodes = 4500, fairEvalEvery = 300, fairEvalEpisodes = 30;
        public float learningRate = 0.12f, discount = 0.6f, epsilonStart = 1f, epsilonEnd = 0.05f, whiffPenalty = 0.1f, maxSeconds = 180f, fairPenalty = 1.5f;
    }

    /// <summary>7차: 진화 전략(OpenAI-ES) 학습 설정.</summary>
    [Serializable]
    public class TrainV2Def
    {
        public int population = 96, hidden1 = 48, hidden2 = 48, threads = -1, maxGenerations = 4000, earlyStopGenerations = 300;
        public float minutesPerBoss = 20f, sigma = 0.05f, learningRate = 0.03f, weightDecay = 0.002f;
        public int[] seeds = { 7101, 7202, 7303 };
        /// <summary>개체 하나를 평가할 때 플레이어 풀 판 수 (유형마다).</summary>
        public int episodesPerType = 1, skilledEpisodes = 6;
        public float episodeSeconds = 60f;
        public float winLow = 0.45f, winHigh = 0.75f;
        public float comboBonus = 0.3f, tempoBonus = 0.3f, whiffPenalty = 0.05f, repeatPenalty = 0.3f, cornerPenalty = 0.3f, bandPenalty = 3f, damageWeight = 1f;
        /// <summary>7차 재학습: 공격 순서 전체를 되풀이하는 벌점. 한 판에서 가장 많이 나온 연속 공격 3개(행동 단위)의 비율이 sequenceFree 를 넘는 만큼 x sequencePenalty.</summary>
        public float sequencePenalty = 0.6f, sequenceFree = 0.25f;
        /// <summary>몇 세대마다 최선 대응 플레이어를 다시 학습해 풀에 넣는가, 그 학습 세대 수, 풀에 남기는 수.</summary>
        public int bestResponseEvery = 60, bestResponseGenerations = 25, bestResponseKeep = 2, bestResponsePopulation = 32;
        public int checkpointEvery = 20, validateEvery = 20, validateEpisodes = 60;
        public float reactMin = 0.2f, reactMax = 0.5f;
    }

    [Serializable]
    public class BossAIConfig
    {
        public int version = 1;
        public FairnessDef fairness = new FairnessDef();
        public float learnedMix = 0.1f;
        public SimDef sim = new SimDef();
        public TrainDef train = new TrainDef();
        public TrainV2Def trainV2 = new TrainV2Def();
        public List<BossDef> bosses = new List<BossDef>();
        public BossDef Boss(string id) { foreach (var b in bosses) if (b.id == id) return b; return null; }

        /// <summary>보스별 공정성, 템포가 없으면 전역 값과 6차 기본값을 채우고, 공정성 하한을 데이터에 적용한다 (공격 스킬 예고 시간은 최소 firstWindup).</summary>
        public void Clamp()
        {
            if (fairness == null) fairness = new FairnessDef();
            foreach (var b in bosses)
            {
                if (b.fairness == null || !b.fairness.defined) b.fairness = fairness;
                if (b.tempo == null) b.tempo = new TempoDef();
                if (b.combos == null) b.combos = new List<ComboDef>();
                foreach (var s in b.skills)
                {
                    if (s.followUps == null) s.followUps = new string[0];
                    if (s.IsAttack && s.windup < b.fairness.FirstWindup) s.windup = b.fairness.FirstWindup;
                }
            }
        }

        /// <summary>검증: 공격 스킬마다 회피 방법이 하나 이상, 예고 시간이 하한 이상, 연계 단계의 스킬이 있음. 문제 목록 (비어 있으면 통과).</summary>
        public List<string> Validate()
        {
            var bad = new List<string>();
            foreach (var b in bosses)
            {
                var f = b.fairness ?? fairness;
                foreach (var s in b.skills)
                {
                    if (!s.IsAttack) continue;
                    if (s.dodge == null || s.dodge.Length == 0) bad.Add(b.id + "." + s.id + " 회피 방법 없음");
                    if (s.windup + 1e-4f < f.FirstWindup) bad.Add(b.id + "." + s.id + " 예고 " + s.windup + " < " + f.FirstWindup);
                }
                if (b.combos != null)
                    foreach (var c in b.combos)
                    {
                        if (c.steps == null || c.steps.Count < 2) { bad.Add(b.id + "." + c.id + " 연계 단계가 2개 미만"); continue; }
                        foreach (var st in c.steps) if (b.Skill(st.skill) == null) bad.Add(b.id + "." + c.id + " 없는 스킬 " + st.skill);
                    }
            }
            return bad;
        }
    }

    public enum DistBand { Near, Mid, Far }
    public enum PlayerState { Idle, Move, Crouch, Air, Dash, Hurt }
    public enum HpBand { High, Mid, Low }

    /// <summary>관측값 (6차 표 기반 두뇌): 거리 구간, 플레이어 상태, 플레이어가 보스를 보는가, 보스 체력 구간, 단계, 스킬별 사용 가능, 직전 스킬.</summary>
    public struct BossObs
    {
        public DistBand dist; public PlayerState player; public bool playerFacingBoss; public HpBand hp; public int phase;
        public bool[] ready; public int last; public float distance;
        public static DistBand BandOf(float d) => d < 2.6f ? DistBand.Near : d < 7f ? DistBand.Mid : DistBand.Far;
        public static HpBand HpOf(float frac) => frac > 0.66f ? HpBand.High : frac > 0.33f ? HpBand.Mid : HpBand.Low;
        public static string StateName(PlayerState s) => s == PlayerState.Idle ? "idle" : s == PlayerState.Move ? "move" : s == PlayerState.Crouch ? "crouch" : s == PlayerState.Air ? "air" : s == PlayerState.Dash ? "dash" : "hurt";
        /// <summary>학습 표의 상태 열쇠 (스킬 사용 가능 여부는 행동 고를 때 가린다).</summary>
        public string Key => "d" + (int)dist + "p" + (int)player + "f" + (playerFacingBoss ? 1 : 0) + "h" + (int)hp + "l" + (last + 1);
    }
}
