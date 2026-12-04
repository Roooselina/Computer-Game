using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace EW.BossAI
{
    /// <summary>
    /// 7차 4번: 진화 전략 학습 (OpenAI-ES 방식). 순수 C#, Unity API 와 timeScale 을 쓰지 않는다.
    /// 대칭 샘플링 (+e, -e), 순위 정규화 적합도 (가운데 0, -0.5 ~ 0.5), 파라미터 가우시안 노이즈, Adam 갱신, 가중치 감쇠.
    /// 한 세대의 개체들은 같은 판 시드(공통 난수)로 평가하고 개체마다 결과를 번호 자리에 넣으므로 스레드 수나 순서와 관계없이 같은 결과가 나온다.
    /// 플레이어 풀: 가만히, 숙임 연타, 점프 연타, 대시 연타, 무작위, 도망, 구석, 공격적, 숙련자 여러 명 (반응 0.2~0.5초 무작위),
    /// 그리고 일정 세대마다 지금의 보스를 상대로 짧게 학습한 최선 대응 플레이어 (같은 방식의 ES, 가벼운 공진화).
    /// 적합도 = 0.5 x 유형 평균 + 0.5 x 유형 최악 - 숙련자 승률이 목표 구간 밖이면 큰 벌점.
    /// </summary>
    public class EsTrainer
    {
        public readonly BossDef def; readonly BossAIConfig cfg; readonly TrainV2Def T; public readonly int seed;
        public readonly int inputs, outputs; public float[] theta; float[] am, av; int adamT;
        public int generation;
        public readonly List<Mlp> brPool = new List<Mlp>();
        public readonly StringBuilder Csv = new StringBuilder("generation,elapsed_s,pop_fitness_mean,pop_fitness_best,val_fitness,val_type_mean,val_type_worst,skilled_win,combo_ratio,idle_ratio,interval,pool_size,br_win,in_band,top_trigram,entropy\n");
        public float[] best; public float bestScore = float.NegativeInfinity; public int bestGen = -1; public ValStats bestStats;
        public ValStats last; public string Status = "";
        public int threads;
        public Func<bool> cancel;
        public Action<EsTrainer> onCheckpoint;
        readonly bool[] comboValid;

        public static readonly PlayerPolicy[] FixedTypes = { PlayerPolicy.Idle, PlayerPolicy.CrouchSpam, PlayerPolicy.JumpSpam, PlayerPolicy.DashSpam, PlayerPolicy.Random, PlayerPolicy.Runner, PlayerPolicy.Corner, PlayerPolicy.Aggressive };

        public EsTrainer(BossDef def, BossAIConfig cfg, int seed)
        {
            this.def = def; this.cfg = cfg; T = cfg.trainV2 ?? new TrainV2Def(); this.seed = seed;
            comboValid = ComboVerifier.Cached(def, cfg);
            var probe = new BossAgent(def, cfg, comboValid);
            inputs = probe.FeatureCount; outputs = probe.ActionCount;
            var m = new Mlp(inputs, T.hidden1, T.hidden2, outputs);
            m.Init(new Random(seed));
            // 처음에는 대기보다 행동을 고르게 (대기 로짓 바이어스 -1): 모든 개체가 대기만 고르면 적합도가 같아 배울 신호가 없다
            m.p[m.p.Length - 1] = -1f;
            theta = m.p; am = new float[theta.Length]; av = new float[theta.Length];
            threads = T.threads > 0 ? T.threads : Math.Max(1, Environment.ProcessorCount - 2);
        }

        public Mlp Net(float[] w) => new Mlp(inputs, T.hidden1, T.hidden2, outputs, w);
        public int Hidden1 => T.hidden1; public int Hidden2 => T.hidden2;

        // ------------------------------------------------------------------ 평가
        public class EpScore { public float score, win; public SimResult r; }

        /// <summary>한 판의 점수: 준 피해 + 연계 적중 + 템포 - 헛스윙 - 반복 - 구석.</summary>
        public float Score(SimResult r)
        {
            float dmg = Math.Min(1f, r.damageToPlayer / Math.Max(1f, r.playerMaxHp > 0 ? r.playerMaxHp : cfg.sim.playerHp));
            float combo = r.attacks > 0 ? r.followHits / (float)r.attacks : 0f;
            float tempo = r.TempoRate;
            float whiff = r.attacks > 0 ? r.whiffs / (float)r.attacks : 0f;
            float rep = r.attackDecisions > 0 ? r.repeats / (float)r.attackDecisions : 0f;
            float corner = r.seconds > 0 ? r.cornerTime / r.seconds : 0f;
            float seq = Math.Max(0f, r.topTrigramShare - T.sequenceFree);
            return T.damageWeight * dmg + T.comboBonus * combo + T.tempoBonus * tempo - T.whiffPenalty * whiff - T.repeatPenalty * rep - T.cornerPenalty * corner - T.sequencePenalty * seq;
        }

        public SimResult Play(Mlp net, PlayerProfile prof, int s, float seconds)
        {
            var sim = new BossSim(def, cfg, prof, new Random(s), comboValid) { EpisodeSeconds = seconds };
            return sim.Run(new LearnedV2Policy(net), new Random(s ^ 0x5bd1e995));
        }

        /// <summary>개체 하나의 적합도 (공통 시드 gs). 숙련자는 반응 0.2~0.5초 무작위 (시드에서), 실수 0.2.</summary>
        public float Fitness(float[] w, int gs, out float skilledWin)
        {
            var net = Net(w);
            var typeScores = new List<float>();
            int k = 0;
            foreach (var p in FixedTypes)
            {
                float s = 0; for (int e = 0; e < T.episodesPerType; e++) s += Score(Play(net, Profile(p, gs + k * 7919 + e), gs + (k++) * 104729 + e, T.episodeSeconds));
                typeScores.Add(s / T.episodesPerType);
            }
            int wins = 0; float ss = 0;
            for (int e = 0; e < T.skilledEpisodes; e++)
            {
                int s = gs + 900001 + e * 7907;
                var r = Play(net, Profile(PlayerPolicy.Skilled, s), s, T.episodeSeconds);
                ss += Score(r); if (r.playerWin) wins++;
            }
            typeScores.Add(ss / Math.Max(1, T.skilledEpisodes));
            for (int b = 0; b < brPool.Count; b++)
            {
                int s = gs + 500009 + b * 31;
                typeScores.Add(Score(Play(net, new PlayerProfile(PlayerPolicy.BestResponse, 0.2f, 0f, new Mlp(brPool[b].I, brPool[b].H1, brPool[b].H2, brPool[b].O, brPool[b].p)), s, T.episodeSeconds)));
            }
            skilledWin = wins / (float)Math.Max(1, T.skilledEpisodes);
            return Combine(typeScores, skilledWin);
        }

        float Combine(List<float> typeScores, float skilledWin)
        {
            float mean = 0, worst = float.PositiveInfinity; foreach (var v in typeScores) { mean += v; worst = Math.Min(worst, v); }
            mean /= Math.Max(1, typeScores.Count);
            float pen = T.bandPenalty * (Math.Max(0f, T.winLow - skilledWin) + Math.Max(0f, skilledWin - T.winHigh));
            return 0.5f * mean + 0.5f * worst - pen;
        }

        public PlayerProfile Profile(PlayerPolicy p, int s)
        {
            var r = new Random(s * 31 + 17);
            switch (p)
            {
                case PlayerPolicy.Skilled: return new PlayerProfile(p, T.reactMin + (float)r.NextDouble() * (T.reactMax - T.reactMin), cfg.sim.skilledErrorRate, null, "Skilled");
                case PlayerPolicy.Aggressive: return new PlayerProfile(p, 0.25f, 0.45f, null, "Aggressive");
                default: return new PlayerProfile(p, cfg.sim.reactSeconds, cfg.sim.skilledErrorRate);
            }
        }

        // ------------------------------------------------------------------ 검증
        public class ValStats
        {
            public float fitness, typeMean, typeWorst, skilledWin, comboRatio, idleRatio, interval, brWin, topTrigram, entropy; public bool inBand; public int gen;
            public override string ToString() => "gen " + gen + " fit " + fitness.ToString("0.000") + " skilled " + skilledWin.ToString("0.00") + " combo " + comboRatio.ToString("0.00") + " idle " + idleRatio.ToString("0.00") + " interval " + interval.ToString("0.00") + " top3 " + topTrigram.ToString("0.00") + " entropy " + entropy.ToString("0.00");
        }

        /// <summary>검증 (학습 판과 다른 고정 시드): 숙련자 validateEpisodes 판의 승률, 연계 비율, 유휴 비율, 공격 간격과 유형별 점수.</summary>
        public ValStats Validate(float[] w, int n = -1)
        {
            n = n > 0 ? n : T.validateEpisodes;
            var net = Net(w);
            var st = new ValStats { gen = generation };
            var types = new List<float>();
            int k = 0;
            foreach (var p in FixedTypes) { float s = 0; for (int e = 0; e < 3; e++) { int sd = 77000000 + seed + k * 1000 + e; s += Score(Play(net, Profile(p, sd), sd, T.episodeSeconds)); } types.Add(s / 3f); k++; }
            var met = new BossMetrics(); int wins = 0; float ss = 0;
            var results = new SimResult[n];
            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = threads }, i => { int sd = 88000000 + seed * 3 + i * 7; results[i] = Play(new Mlp(inputs, T.hidden1, T.hidden2, outputs, w), Profile(PlayerPolicy.Skilled, sd), sd, cfg.sim.episodeSeconds); });
            float tri = 0;
            foreach (var r in results) { met.Add(r.timeline); if (r.playerWin) wins++; ss += Score(r); tri += r.topTrigramShare; }
            st.topTrigram = tri / n; st.entropy = (float)met.TransitionEntropy;
            types.Add(ss / n);
            foreach (var b in brPool) { int sd = 99000000 + seed; types.Add(Score(Play(net, new PlayerProfile(PlayerPolicy.BestResponse, 0.2f, 0f, b), sd, T.episodeSeconds))); }
            st.skilledWin = wins / (float)n; st.comboRatio = (float)met.ComboRatio; st.idleRatio = (float)met.IdleRatio; st.interval = (float)met.Interval;
            float mean = 0, worst = float.PositiveInfinity; foreach (var v in types) { mean += v; worst = Math.Min(worst, v); } mean /= types.Count;
            st.typeMean = mean; st.typeWorst = worst;
            st.fitness = Combine(types, st.skilledWin);
            st.inBand = st.skilledWin >= T.winLow && st.skilledWin <= T.winHigh;
            return st;
        }

        // ------------------------------------------------------------------ 학습
        public void Train(double seconds)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int half = Math.Max(2, T.population / 2);
            int n = theta.Length;
            var noise = new float[half][];
            for (int i = 0; i < half; i++) noise[i] = new float[n];
            var fit = new float[half * 2];
            int sinceBest = 0;
            if (brPool.Count == 0 && generation == 0) { }
            while (sw.Elapsed.TotalSeconds < seconds && generation < T.maxGenerations)
            {
                if (cancel != null && cancel()) { Status = "취소됨"; break; }
                // 최선 대응 플레이어 (공진화)
                if (generation > 0 && T.bestResponseEvery > 0 && generation % T.bestResponseEvery == 0)
                {
                    var br = TrainBestResponse(theta, T.bestResponseGenerations, T.bestResponsePopulation, 4, seed * 7 + generation, out _);
                    brPool.Add(br); while (brPool.Count > T.bestResponseKeep) brPool.RemoveAt(0);
                }
                var rng = new Random(seed * 1000003 + generation);
                for (int i = 0; i < half; i++) for (int j = 0; j < n; j++) noise[i][j] = (float)Mlp.Gauss(rng);
                int gs = seed * 7777 + generation * 131;
                Parallel.For(0, half * 2, new ParallelOptions { MaxDegreeOfParallelism = threads }, c =>
                {
                    var w = new float[n]; float sgn = c % 2 == 0 ? 1f : -1f; var e = noise[c / 2];
                    for (int j = 0; j < n; j++) w[j] = theta[j] + sgn * T.sigma * e[j];
                    fit[c] = Fitness(w, gs, out _);
                });
                // 순위 정규화
                var rank = Ranks(fit);
                var grad = new float[n];
                for (int i = 0; i < half; i++) { float d = rank[2 * i] - rank[2 * i + 1]; if (d == 0) continue; var e = noise[i]; for (int j = 0; j < n; j++) grad[j] += d * e[j]; }
                float scale = 1f / (half * 2 * T.sigma);
                adamT++;
                const float b1 = 0.9f, b2 = 0.999f;
                float c1 = 1f - (float)Math.Pow(b1, adamT), c2 = 1f - (float)Math.Pow(b2, adamT);
                for (int j = 0; j < n; j++)
                {
                    float g = grad[j] * scale - T.weightDecay * theta[j];
                    am[j] = b1 * am[j] + (1 - b1) * g; av[j] = b2 * av[j] + (1 - b2) * g * g;
                    theta[j] += T.learningRate * (am[j] / c1) / ((float)Math.Sqrt(av[j] / c2) + 1e-8f);
                }
                float fm = 0, fb = float.NegativeInfinity; foreach (var f in fit) { fm += f; fb = Math.Max(fb, f); } fm /= fit.Length;
                generation++;
                bool val = generation % T.validateEvery == 0;
                if (val)
                {
                    last = Validate(theta);
                    // 목표 구간 안에서 검증 적합도가 가장 높은 시점을 남긴다
                    float sc = last.fitness + (last.inBand ? 10f : 0f);
                    if (sc > bestScore + 1e-4f) { bestScore = sc; best = (float[])theta.Clone(); bestGen = generation; bestStats = last; sinceBest = 0; }
                    else sinceBest += T.validateEvery;
                    float brw = brPool.Count > 0 ? BrWin(theta, brPool[brPool.Count - 1], 12, seed + generation) : -1;
                    Csv.Append(generation).Append(',').Append(F(sw.Elapsed.TotalSeconds)).Append(',').Append(F(fm)).Append(',').Append(F(fb)).Append(',').Append(F(last.fitness)).Append(',').Append(F(last.typeMean)).Append(',').Append(F(last.typeWorst)).Append(',')
                       .Append(F(last.skilledWin)).Append(',').Append(F(last.comboRatio)).Append(',').Append(F(last.idleRatio)).Append(',').Append(F(last.interval)).Append(',').Append(brPool.Count).Append(',').Append(F(brw)).Append(',').Append(last.inBand ? 1 : 0).Append(',').Append(F(last.topTrigram)).Append(',').Append(F(last.entropy)).Append('\n');
                    if (T.earlyStopGenerations > 0 && sinceBest >= T.earlyStopGenerations && best != null && bestStats != null && bestStats.inBand) { Status = "조기 종료 (" + sinceBest + " 세대 동안 검증 개선 없음)"; break; }
                }
                if (T.checkpointEvery > 0 && generation % T.checkpointEvery == 0) onCheckpoint?.Invoke(this);
            }
            if (string.IsNullOrEmpty(Status)) Status = generation >= T.maxGenerations ? "최대 세대" : "시간 예산 끝";
            Status += " (" + generation + " 세대, " + sw.Elapsed.TotalSeconds.ToString("0") + "초)";
            onCheckpoint?.Invoke(this);
        }

        static string F(double v) => v.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>순위 정규화 (가운데 0, -0.5 ~ 0.5). 같은 적합도는 같은 순위 (평균 순위).</summary>
        public static float[] Ranks(float[] fit)
        {
            int n = fit.Length; var idx = new int[n]; for (int i = 0; i < n; i++) idx[i] = i;
            Array.Sort(idx, (a, b) => fit[a] != fit[b] ? fit[a].CompareTo(fit[b]) : a.CompareTo(b));
            var rank = new float[n];
            for (int r = 0; r < n;)
            {
                int q = r; while (q + 1 < n && fit[idx[q + 1]] == fit[idx[r]]) q++;
                float v = ((r + q) / 2f) / Math.Max(1, n - 1) - 0.5f;
                for (int k = r; k <= q; k++) rank[idx[k]] = v;
                r = q + 1;
            }
            return rank;
        }

        // ------------------------------------------------------------------ 최선 대응 플레이어
        public const int BrH = 24;

        /// <summary>보스 정책(w)을 고정하고, 그것을 상대로 이기는 플레이어 MLP 를 같은 방식의 ES 로 짧게 학습한다. 적합도 = 승 + 보스에게 준 피해 - 받은 피해.</summary>
        public Mlp TrainBestResponse(float[] w, int gens, int pop, int eps, int s, out float winRate)
        {
            var pl = new Mlp(BossSim.BrInputs, BrH, BrH, BossSim.BrActions); pl.Init(new Random(s));
            float[] th = pl.p; int n = th.Length; var m = new float[n]; var v = new float[n]; int at = 0;
            int half = Math.Max(2, pop / 2);
            var noise = new float[half][]; for (int i = 0; i < half; i++) noise[i] = new float[n];
            var fit = new float[half * 2];
            for (int g = 0; g < gens; g++)
            {
                var rng = new Random(s * 31 + g);
                for (int i = 0; i < half; i++) for (int j = 0; j < n; j++) noise[i][j] = (float)Mlp.Gauss(rng);
                Parallel.For(0, half * 2, new ParallelOptions { MaxDegreeOfParallelism = threads }, c =>
                {
                    var cw = new float[n]; float sgn = c % 2 == 0 ? 1 : -1; var e = noise[c / 2];
                    for (int j = 0; j < n; j++) cw[j] = th[j] + sgn * 0.1f * e[j];
                    fit[c] = BrFitness(w, cw, eps, s + g * 97);
                });
                var rank = Ranks(fit);
                var grad = new float[n];
                for (int i = 0; i < half; i++) { float d = rank[2 * i] - rank[2 * i + 1]; var e = noise[i]; for (int j = 0; j < n; j++) grad[j] += d * e[j]; }
                at++; float c1 = 1f - (float)Math.Pow(0.9, at), c2 = 1f - (float)Math.Pow(0.999, at);
                for (int j = 0; j < n; j++) { float gj = grad[j] / (half * 2 * 0.1f); m[j] = 0.9f * m[j] + 0.1f * gj; v[j] = 0.999f * v[j] + 0.001f * gj * gj; th[j] += 0.05f * (m[j] / c1) / ((float)Math.Sqrt(v[j] / c2) + 1e-8f); }
            }
            winRate = BrWin(w, pl, 24, s + 999);
            return pl;
        }

        float BrFitness(float[] bossW, float[] plW, int eps, int s)
        {
            float f = 0;
            for (int e = 0; e < eps; e++)
            {
                var r = Play(Net(bossW), new PlayerProfile(PlayerPolicy.BestResponse, 0.2f, 0f, new Mlp(BossSim.BrInputs, BrH, BrH, BossSim.BrActions, plW)), s + e * 13, T.episodeSeconds);
                f += (r.playerWin ? 1f : 0f) + 0.5f * r.damageToBoss / Math.Max(1, def.hp) - 0.5f * r.damageToPlayer / Math.Max(1f, r.playerMaxHp);
            }
            return f / eps;
        }

        public float BrWin(float[] bossW, Mlp pl, int n, int s)
        {
            int w = 0;
            var res = new bool[n];
            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = threads }, i => { res[i] = Play(Net(bossW), new PlayerProfile(PlayerPolicy.BestResponse, 0.2f, 0f, new Mlp(pl.I, pl.H1, pl.H2, pl.O, pl.p)), s + i * 7, cfg.sim.episodeSeconds).playerWin; });
            foreach (var x in res) if (x) w++;
            return w / (float)n;
        }

        // ------------------------------------------------------------------ 체크포인트
        public EsCheckpoint ToCheckpoint()
        {
            var c = new EsCheckpoint { boss = def.id, seed = seed, generation = generation, theta = theta, adamM = am, adamV = av, adamT = adamT, best = best, bestGen = bestGen, bestScore = bestScore, inputs = inputs, outputs = outputs, hidden1 = T.hidden1, hidden2 = T.hidden2, csv = Csv.ToString() };
            foreach (var b in brPool) c.bestResponses.Add(new EsNet { w = b.p });
            return c;
        }

        public void FromCheckpoint(EsCheckpoint c)
        {
            if (c.theta == null || c.theta.Length != theta.Length) throw new Exception("체크포인트 크기가 다름");
            theta = c.theta; am = c.adamM ?? new float[theta.Length]; av = c.adamV ?? new float[theta.Length]; adamT = c.adamT; generation = c.generation;
            best = c.best; bestGen = c.bestGen; bestScore = c.bestScore;
            brPool.Clear(); foreach (var b in c.bestResponses) brPool.Add(new Mlp(BossSim.BrInputs, BrH, BrH, BossSim.BrActions, b.w));
            Csv.Clear(); Csv.Append(c.csv);
        }

        public PolicyV2File ToPolicy(float[] w, string when, string algorithm, ValStats st)
        {
            return new PolicyV2File { boss = def.id, trainedAt = when, algorithm = algorithm, actions = LearnedV2Policy.ActionNames(def), inputs = inputs, hidden1 = T.hidden1, hidden2 = T.hidden2, weights = w, seed = seed, generations = generation, fitness = st != null ? st.fitness : 0, skilledWin = st != null ? st.skilledWin : 0, note = st != null ? st.ToString() : "" };
        }
    }

    [Serializable] public class EsNet { public float[] w; }
    [Serializable]
    public class EsCheckpoint
    {
        public string boss; public int seed, generation, adamT, bestGen, inputs, outputs, hidden1, hidden2; public float bestScore;
        public float[] theta, adamM, adamV, best; public List<EsNet> bestResponses = new List<EsNet>(); public string csv;
    }
}
