using System;
using System.Collections.Generic;

namespace EW.BossAI
{
    /// <summary>
    /// 7차 3번: 연계 회피 가능 검증. 연계(매크로와 후속 스킬 쌍)마다 시작 거리 여러 개에서, 반응 시간(sim.reactSeconds, 0.3초) 뒤에 움직이는
    /// 실수 없는 탐침 플레이어가 단계마다 대응(숙임, 바로 점프, 늦게 점프, 멀어지는 대시, 지나치는 대시, 멀어지기, 다가가기, 가만히) 중 하나를 골라
    /// 한 번도 맞지 않는 순서가 하나라도 있는지 찾는다. 시작 거리 중 하나라도 그런 순서가 없으면 그 연계는 거부한다 (게임과 학습 모두 마스크로 가린다).
    /// 첫 공격만으로도 피할 수 없는 시작 거리(벽에 몰린 경우 등)는 연계 탓이 아니므로 뺀다.
    /// 결과는 데이터(BossDef)마다 한 번 계산해 둔다. 게임과 시뮬레이션이 같은 데이터에서 같은 결과를 얻는다 (결정적).
    /// </summary>
    public static class ComboVerifier
    {
        public class Result
        {
            public bool[] combos; public Dictionary<long, bool> pairs = new Dictionary<long, bool>();
            public readonly List<string> log = new List<string>();
            public readonly List<string> rejected = new List<string>();
            public double millis;
        }

        static readonly Dictionary<BossDef, Result> cache = new Dictionary<BossDef, Result>();
        static readonly object gate = new object();
        static readonly Probe[] Options = (Probe[])Enum.GetValues(typeof(Probe));

        public static bool[] Cached(BossDef def, BossAIConfig cfg) => Get(def, cfg).combos;

        public static Result Get(BossDef def, BossAIConfig cfg)
        {
            lock (gate)
            {
                if (cache.TryGetValue(def, out var r)) return r;
                r = Verify(def, cfg);
                cache[def] = r;
                return r;
            }
        }

        static long Key(int a, int b) => ((long)a << 32) | (uint)b;

        /// <summary>후속 스킬 쌍 (a 다음 b) 이 검증을 통과했는가. 검증 결과가 아직 없으면 (데이터만 있는 경우) 통과하지 않은 것으로 본다.</summary>
        public static bool PairOk(BossDef def, int a, int b)
        {
            Result r;
            lock (gate) { if (!cache.TryGetValue(def, out r)) return false; }
            return r.pairs.TryGetValue(Key(a, b), out var ok) && ok;
        }

        public static void Clear() { lock (gate) cache.Clear(); }

        public static Result Verify(BossDef def, BossAIConfig cfg)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = new Result { combos = new bool[def.combos.Count] };
            for (int c = 0; c < def.combos.Count; c++)
            {
                var cb = def.combos[c];
                r.combos[c] = Check(def, cfg, cb, out string why);
                r.log.Add("연계 " + def.id + "." + cb.id + " [" + string.Join(" > ", cb.steps.ConvertAll(s => s.skill + (s.windup > 0 ? "(" + s.windup.ToString("0.00") + ")" : ""))) + "]: " + (r.combos[c] ? "통과" : "거부 - " + why));
                if (!r.combos[c]) r.rejected.Add(def.id + "." + cb.id + ": " + why);
            }
            for (int a = 0; a < def.skills.Count; a++)
            {
                var sa = def.skills[a];
                if (sa.followUps == null) continue;
                foreach (var f in sa.followUps)
                {
                    int b = def.IndexOf(f);
                    if (b < 0) continue;
                    var pair = new ComboDef { id = sa.id + "_" + f, steps = new List<ComboStep> { new ComboStep { skill = sa.id }, new ComboStep { skill = f } } };
                    bool ok = Check(def, cfg, pair, out string why);
                    r.pairs[Key(a, b)] = ok;
                    r.log.Add("후속 " + def.id + "." + sa.id + " > " + f + ": " + (ok ? "통과" : "거부 - " + why));
                    if (!ok) r.rejected.Add(def.id + "." + sa.id + " > " + f + " (후속 스킬): " + why);
                }
            }
            r.millis = sw.Elapsed.TotalMilliseconds;
            return r;
        }

        /// <summary>시작 거리들. 첫 스킬 사거리 안, 경기장 안 (보스는 가운데보다 조금 오른쪽, 플레이어는 왼쪽).</summary>
        static List<(float px, float bx)> Starts(BossDef def, SkillDef first)
        {
            var l = new List<(float, float)>();
            float bx = def.arena * 0.6f;
            foreach (var d in new[] { 1.2f, 2.5f, 4f, 7f, 11f })
            {
                if (d < first.rangeMin || d > first.rangeMax) continue;
                float px = bx - d;
                if (px < 0.8f) continue;
                l.Add((px, bx));
            }
            if (l.Count == 0) l.Add((Math.Max(0.8f, bx - Math.Max(first.rangeMin, 1.2f)), bx));
            return l;
        }

        static bool Check(BossDef def, BossAIConfig cfg, ComboDef cb, out string why)
        {
            why = "";
            var first = def.Skill(cb.steps[0].skill);
            if (first == null) { why = "없는 스킬"; return false; }
            int k = cb.steps.Count;
            var single = new ComboDef { id = "single", steps = new List<ComboStep> { cb.steps[0] } };
            var f = def.fairness ?? cfg.fairness;
            // 후속 단계 예고가 공정성 최소값보다 짧으면 바로 거부
            for (int i = 1; i < k; i++)
            {
                var s = def.Skill(cb.steps[i].skill);
                if (s == null) { why = "없는 스킬 " + cb.steps[i].skill; return false; }
                float w = BossSim.StepWindup(f, s, cb.steps[i], true);
                if (s.IsAttack && w + 1e-4f < f.FollowWindup) { why = cb.steps[i].skill + " 예고 " + w.ToString("0.00") + " < " + f.FollowWindup; return false; }
            }
            int tested = 0;
            foreach (var st in Starts(def, first))
            {
                // 첫 공격만으로 피할 수 없는 자리는 뺀다
                bool firstOk = false;
                foreach (var o in Options) if (Hits(def, cfg, single, new[] { o }, st) == 0) { firstOk = true; break; }
                if (!firstOk) continue;
                tested++;
                if (!Search(def, cfg, cb, new Probe[k], 0, st)) { why = "시작 거리 " + (st.bx - st.px).ToString("0.0") + " 에서 한 번도 안 맞는 대응 순서가 없음"; return false; }
            }
            if (tested == 0) { why = "첫 공격을 피할 수 있는 시작 거리가 없음"; return false; }
            return true;
        }

        static bool Search(BossDef def, BossAIConfig cfg, ComboDef cb, Probe[] seq, int depth, (float px, float bx) st)
        {
            if (depth == seq.Length) return Hits(def, cfg, cb, seq, st) == 0;
            foreach (var o in Options)
            {
                seq[depth] = o;
                // 앞 단계까지만 쓴 연계로 먼저 걸러낸다 (앞에서 맞으면 뒤는 볼 필요가 없다)
                if (depth + 1 < seq.Length)
                {
                    var part = new ComboDef { id = cb.id, steps = cb.steps.GetRange(0, depth + 1) };
                    var pseq = new Probe[depth + 1]; Array.Copy(seq, pseq, depth + 1);
                    if (Hits(def, cfg, part, pseq, st) > 0) continue;
                }
                if (Search(def, cfg, cb, seq, depth + 1, st)) return true;
            }
            return false;
        }

        static float Hits(BossDef def, BossAIConfig cfg, ComboDef cb, Probe[] seq, (float px, float bx) st)
        {
            var sim = new BossSim(def, cfg, new PlayerProfile(PlayerPolicy.Idle, cfg.sim.reactSeconds, 0f), new System.Random(1), new bool[def.combos.Count]);
            return sim.RunVerify(cb, seq, st.px, st.bx, cfg.sim.reactSeconds);
        }
    }
}
