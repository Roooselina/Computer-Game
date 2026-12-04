using System;
using System.Collections.Generic;

namespace EW.BossAI
{
    /// <summary>보스 두뇌 (6차): 관측값을 보고 다음 행동(스킬 또는 이동) 번호를 고른다. 연출, 단계 전환, 전투 종료는 건드리지 않는다.</summary>
    public interface IBossBrain
    {
        string Name { get; }
        /// <summary>고를 수 있는 행동 (allowed[i]) 중 하나의 번호. 고를 수 없으면 -1.</summary>
        int Decide(BossObs o, BossDef def, bool[] allowed, System.Random rng);
    }

    /// <summary>두뇌에 넘기는 한 순간의 값 (게임과 시뮬레이션 공용).</summary>
    public struct DecideInput { public PlayerSample p; public float bossX, bossY, hpFrac, distance; }

    /// <summary>7차 공용 두뇌: 행동 공간(스킬, 연계, 대기)에서 하나를 고른다. -1 이면 대기.</summary>
    public interface IBossPolicy
    {
        string Name { get; }
        int Act(BossAgent agent, DecideInput inp, bool[] mask, System.Random rng);
    }

    /// <summary>6차 두뇌(규칙 기반, 표 기반 학습)를 7차 행동 공간에 끼운다: 스킬만 고르고 연계와 대기는 쓰지 않는다.</summary>
    public class V1Policy : IBossPolicy
    {
        public readonly IBossBrain brain;
        public V1Policy(IBossBrain b) { brain = b; }
        public string Name => brain.Name;
        public int Act(BossAgent agent, DecideInput inp, bool[] mask, System.Random rng)
        {
            var o = agent.ObsV1(inp.distance, inp.p, inp.bossX, inp.hpFrac);
            int a = brain.Decide(o, agent.def, agent.SkillMask(mask), rng);
            return a >= 0 && a < agent.N && mask[a] ? a : -1;
        }
    }

    /// <summary>
    /// 1단계 규칙 기반 두뇌. 성격(Personality)에 따라:
    /// melee (메이린): 멀면 접근(대시), 가까우면 연속기(찌르기, 꿰기), 가끔 페인트 대시, 맞기 직전이면 이탈.
    /// ranged (라크리모사, 보안 프로그램): 가까우면 거리를 벌리고, 플레이어가 숙이면 점프로만 피하는 기술, 공중이면 착지 지점 기둥처럼 반대 대응 기술을 우선.
    /// pattern (아우렐리우스): 단계별 기술 중 사거리에 맞는 것을 고르되 반대 대응을 조금 섞는다.
    /// </summary>
    public class ScriptedBrain : IBossBrain
    {
        public string Name => "Scripted";
        public int Decide(BossObs o, BossDef def, bool[] allowed, System.Random rng)
        {
            var p = def.personality;
            var w = new float[def.skills.Count];
            for (int i = 0; i < w.Length; i++)
            {
                if (!allowed[i]) continue;
                var s = def.skills[i];
                if (o.distance < s.rangeMin || o.distance > s.rangeMax) continue;
                float v = 1f;
                if (s.IsMove)
                {
                    // 이동: 선호 거리 밖일 때만
                    bool tooFar = o.distance > p.preferMax, tooClose = o.distance < p.preferMin;
                    if (s.speed > 0 && !tooFar) continue;
                    // 근접형은 공격 직후 가까이 있으면 대시로 이탈한다 (치고 빠지기)
                    bool hitAndRun = p.style == "melee" && o.dist == DistBand.Near && o.last >= 0 && def.skills[o.last].IsAttack;
                    if (s.speed < 0 && !tooClose && !hitAndRun) continue;
                    v = p.style == "melee" ? 2.2f : 2.6f;
                }
                else if (s.kind == "feint") v = p.feintChance * 4f;
                else
                {
                    v = 1f + p.aggression;
                    if (s.Counters(o.player)) v *= 1f + 3f * p.counterBias;
                    if (p.style == "melee" && o.dist == DistBand.Near && (s.kind == "melee" || s.kind == "grab")) v *= 2.5f;
                    if (o.hp == HpBand.Low) v *= 1.2f;
                }
                w[i] = v;
            }
            return WeightedPick(w, rng);
        }

        public static int WeightedPick(float[] w, System.Random rng)
        {
            float sum = 0; foreach (var x in w) sum += Math.Max(0, x);
            if (sum <= 0) return -1;
            double r = rng.NextDouble() * sum;
            for (int i = 0; i < w.Length; i++) { r -= Math.Max(0, w[i]); if (r <= 0 && w[i] > 0) return i; }
            for (int i = w.Length - 1; i >= 0; i--) if (w[i] > 0) return i;
            return -1;
        }
    }

    /// <summary>학습 결과 정책 (6차, v1): 상태 열쇠별 행동 가치표.</summary>
    [Serializable] public class PolicyRow { public string state; public float[] q; }
    [Serializable]
    public class PolicyFile
    {
        public string boss; public string[] actions; public List<PolicyRow> rows = new List<PolicyRow>();
        public int episodes; public int seed; public string trainedAt;
        [NonSerialized] Dictionary<string, float[]> map;
        public float[] Row(string key)
        {
            if (map == null) { var m = new Dictionary<string, float[]>(); foreach (var r in rows) m[r.state] = r.q; map = m; }
            return map.TryGetValue(key, out var q) ? q : null;
        }
    }

    /// <summary>
    /// 3단계 학습 두뇌 (6차, v1): 상태별 가치가 가장 높은 행동을 고르되, 예측되지 않게 learnedMix 확률로 2위 행동을 쓴다.
    /// 정책 파일이 없거나, 행동 이름이 데이터와 맞지 않거나, 그 상태를 학습하지 않았으면 규칙 기반 두뇌로 대신한다.
    /// </summary>
    public class LearnedBrain : IBossBrain
    {
        readonly PolicyFile policy; readonly ScriptedBrain fallback = new ScriptedBrain(); readonly float mix;
        readonly int[] map;   // 정책 행동 번호 -> 데이터 스킬 번호
        public int Fallbacks { get; private set; }
        public string Name => "Learned";
        public LearnedBrain(PolicyFile p, BossDef def, float mix)
        {
            policy = p; this.mix = mix;
            map = new int[p.actions != null ? p.actions.Length : 0];
            for (int i = 0; i < map.Length; i++) map[i] = def.IndexOf(p.actions[i]);
        }
        public bool Valid => policy != null && policy.actions != null && map.Length > 0 && Array.TrueForAll(map, m => m >= 0);

        public int Decide(BossObs o, BossDef def, bool[] allowed, System.Random rng)
        {
            var q = policy.Row(o.Key);
            if (q == null || q.Length != map.Length) { Fallbacks++; return fallback.Decide(o, def, allowed, rng); }
            int best = -1, second = -1;
            for (int i = 0; i < q.Length; i++)
            {
                int si = map[i];
                if (si < 0 || !allowed[si]) continue;
                var s = def.skills[si];
                if (o.distance < s.rangeMin || o.distance > s.rangeMax) continue;
                if (best < 0 || q[i] > q[best]) { second = best; best = i; }
                else if (second < 0 || q[i] > q[second]) second = i;
            }
            if (best < 0) { Fallbacks++; return fallback.Decide(o, def, allowed, rng); }
            int pick = second >= 0 && rng.NextDouble() < mix ? second : best;
            return map[pick];
        }
    }

    // ====================================================================== 7차 v2: 작은 MLP 정책
    /// <summary>MLP 정책 파일 (v2): 입력 -> tanh 은닉 2층 -> 행동 로짓. 가중치는 한 줄 배열 (층 순서: W1, b1, W2, b2, W3, b3).</summary>
    [Serializable]
    public class PolicyV2File
    {
        public string boss, format = "ew-boss-mlp-v2", trainedAt, algorithm, note;
        public string[] actions; public int inputs, hidden1, hidden2; public float[] weights;
        public int seed, generations; public float fitness, skilledWin;
    }

    /// <summary>순수 C# MLP. 순전파만, 결정적 (같은 입력이면 같은 출력). 스레드마다 따로 만든다 (작업 버퍼를 갖고 있다).</summary>
    public class Mlp
    {
        public readonly int I, H1, H2, O; public float[] p;
        readonly float[] h1, h2, outv;
        public Mlp(int i, int a, int b, int o, float[] weights = null)
        {
            I = i; H1 = a; H2 = b; O = o; p = weights ?? new float[Count(i, a, b, o)];
            h1 = new float[H1]; h2 = new float[H2]; outv = new float[O];
        }
        public static int Count(int i, int a, int b, int o) => i * a + a + a * b + b + b * o + o;
        public int ParamCount => p.Length;

        public float[] Forward(float[] x)
        {
            int k = 0;
            for (int j = 0; j < H1; j++) { float s = 0; int row = j * I; for (int i = 0; i < I; i++) s += p[row + i] * x[i]; h1[j] = s; }
            k = I * H1; for (int j = 0; j < H1; j++) h1[j] = (float)Math.Tanh(h1[j] + p[k + j]); k += H1;
            for (int j = 0; j < H2; j++) { float s = 0; int row = k + j * H1; for (int i = 0; i < H1; i++) s += p[row + i] * h1[i]; h2[j] = s; }
            k += H1 * H2; for (int j = 0; j < H2; j++) h2[j] = (float)Math.Tanh(h2[j] + p[k + j]); k += H2;
            for (int j = 0; j < O; j++) { float s = 0; int row = k + j * H2; for (int i = 0; i < H2; i++) s += p[row + i] * h2[i]; outv[j] = s; }
            k += H2 * O; for (int j = 0; j < O; j++) outv[j] += p[k + j];
            return outv;
        }

        /// <summary>가려지지 않은 행동 중 로짓이 가장 큰 것 (같으면 번호가 작은 것).</summary>
        public int Argmax(float[] x, bool[] mask)
        {
            var o = Forward(x); int best = -1;
            for (int j = 0; j < O; j++) if ((mask == null || mask[j]) && (best < 0 || o[j] > o[best])) best = j;
            return best;
        }

        /// <summary>He 비슷한 초기화 (시드 고정).</summary>
        public void Init(System.Random r, float scale = 1f)
        {
            int k = 0;
            void Layer(int fanIn, int fanOut) { float sd = scale / (float)Math.Sqrt(fanIn); for (int q = 0; q < fanIn * fanOut; q++) p[k++] = (float)(Gauss(r) * sd); for (int q = 0; q < fanOut; q++) p[k++] = 0; }
            Layer(I, H1); Layer(H1, H2); Layer(H2, O);
            for (int q = p.Length - O - H2 * O; q < p.Length; q++) p[q] *= 0.5f;
        }
        public static double Gauss(System.Random r) { double u1 = 1.0 - r.NextDouble(), u2 = r.NextDouble(); return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2); }
    }

    /// <summary>7차 학습 두뇌 (v2): 관측 특징을 MLP 에 넣고 마스크 안에서 로짓이 가장 큰 행동. 결정적.</summary>
    public class LearnedV2Policy : IBossPolicy
    {
        readonly Mlp net; float[] feat;
        public static long Ticks, Calls;
        public string Name => "Learned_v2";
        public LearnedV2Policy(Mlp m) { net = m; }
        public static LearnedV2Policy From(PolicyV2File f, BossAgent agent, out string why)
        {
            why = null;
            if (f == null || f.weights == null || f.actions == null) { why = "정책 파일 형식이 다름"; return null; }
            if (f.inputs != agent.FeatureCount) { why = "입력 수가 다름 (" + f.inputs + " / " + agent.FeatureCount + ")"; return null; }
            var names = ActionNames(agent.def);
            if (f.actions.Length != names.Length) { why = "행동 수가 다름"; return null; }
            for (int i = 0; i < names.Length; i++) if (f.actions[i] != names[i]) { why = "행동 이름이 다름: " + f.actions[i] + " / " + names[i]; return null; }
            if (f.weights.Length != Mlp.Count(f.inputs, f.hidden1, f.hidden2, names.Length)) { why = "가중치 수가 다름"; return null; }
            return new LearnedV2Policy(new Mlp(f.inputs, f.hidden1, f.hidden2, names.Length, f.weights));
        }
        public static string[] ActionNames(BossDef def)
        {
            var a = new List<string>(); foreach (var s in def.skills) a.Add(s.id); foreach (var c in def.combos) a.Add("combo:" + c.id); a.Add("wait"); return a.ToArray();
        }
        public int Act(BossAgent agent, DecideInput inp, bool[] mask, System.Random rng)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            feat = agent.Features(inp.p, inp.bossX, inp.bossY, inp.hpFrac, mask, feat);
            int a = net.Argmax(feat, mask);
            System.Threading.Interlocked.Add(ref Ticks, System.Diagnostics.Stopwatch.GetTimestamp() - t0); System.Threading.Interlocked.Increment(ref Calls);
            return a == agent.WaitAction ? -1 : a;
        }
        public static double AvgMs => Calls > 0 ? Ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / Calls : 0;
    }

    /// <summary>
    /// 공정성 제한 (보스별 설정): 예고 최소 (처음 공격 firstWindup, 검증된 연계의 후속 공격 followWindup), 공격 사이 최소 minGap (연계 안 comboGap),
    /// 같은 스킬 maxSameInRow 넘게 연속 금지, 연출 중 또는 루가 연출 조종 중이면 공격 금지, 회피 방법이 없는 스킬 금지.
    /// 위반은 Violations 에 센다 (테스트는 0 이어야 한다). 여러 스레드(학습)에서 써도 되게 개수는 Interlocked 로 센다.
    /// </summary>
    public class FairnessGuard
    {
        readonly FairnessDef f;
        readonly List<int> history = new List<int>();
        float lastAttackEnd = -99f;
        static int violations, decisions, exceptions;
        public static int Violations => violations;
        public static int Decisions { get => decisions; set => decisions = value; }
        public static int Exceptions { get => exceptions; set => exceptions = value; }
        public static void CountDecision() => System.Threading.Interlocked.Increment(ref decisions);
        public static void CountException() => System.Threading.Interlocked.Increment(ref exceptions);
        public static readonly List<string> ViolationLog = new List<string>();
        public int LocalViolations;
        public FairnessGuard(FairnessDef f) { this.f = f; }

        /// <summary>사용 가능한 행동 표시 (6차): 쿨다운, 같은 스킬 연속, 회피 불가 스킬을 가린다.</summary>
        public bool[] Allowed(BossDef def, float[] cooldownLeft)
        {
            var a = new bool[def.skills.Count];
            for (int i = 0; i < a.Length; i++)
            {
                var s = def.skills[i];
                a[i] = cooldownLeft[i] <= 0f;
                if (s.IsAttack && (s.dodge == null || s.dodge.Length == 0)) a[i] = false;
                if (s.IsAttack && SameRun(i) >= f.maxSameInRow) a[i] = false;
            }
            return a;
        }

        public int SameRun(int i) { int n = 0; for (int k = history.Count - 1; k >= 0 && history[k] == i; k--) n++; return n; }

        /// <summary>공격까지 더 기다려야 하는 시간 (최소 간격).</summary>
        public float GapLeft(float now) => Math.Max(0f, f.minGap - (now - lastAttackEnd));

        /// <summary>실행 직전 검사. followUp 은 검증된 연계의 후속 공격 (예고 followWindup, 간격 comboGap). 어기면 기록하고 false (실행하지 않는다).</summary>
        public bool Check(BossDef def, int i, float now, bool inCutscene, string where, bool followUp = false, float windup = -1f)
        {
            var s = def.skills[i];
            float w = windup >= 0 ? windup : s.windup;
            string bad = null;
            if (s.IsAttack)
            {
                float minW = followUp ? f.FollowWindup : f.FirstWindup, minG = followUp ? f.ComboGap : f.minGap;
                if (w + 1e-4f < minW) bad = "예고 부족 " + w.ToString("0.00");
                else if (now - lastAttackEnd + 1e-3f < minG) bad = "간격 부족 " + (now - lastAttackEnd).ToString("0.00");
                else if (SameRun(i) >= f.maxSameInRow) bad = "같은 스킬 연속";
                else if (f.noAttackInCutscene && inCutscene) bad = "연출 중 공격";
                else if (s.dodge == null || s.dodge.Length == 0) bad = "회피 방법 없음";
            }
            if (bad != null)
            {
                LocalViolations++; System.Threading.Interlocked.Increment(ref violations);
                lock (ViolationLog) { if (ViolationLog.Count < 200) ViolationLog.Add(where + " " + def.id + "." + s.id + " " + bad); }
                return false;
            }
            return true;
        }

        public void Started(int i, BossDef def) { if (def.skills[i].IsAttack) { history.Add(i); if (history.Count > 8) history.RemoveAt(0); } }
        public void Ended(int i, BossDef def, float now) { if (def.skills[i].IsAttack) lastAttackEnd = now; }
        public static void ResetCounters() { violations = 0; lock (ViolationLog) ViolationLog.Clear(); decisions = 0; exceptions = 0; }
    }
}
