using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EW.BossAI;

/// <summary>
/// 7차 6번: 처음 보는 판으로 v1 과 v2 를 비교한다. 학습에 쓰지 않은 시드(60000000 부터), 학습에 쓰지 않은 반응 시간과 실수 비율, 새 플레이어 변형, 각 300판.
/// 착취 시험: v2 (와 v1) 를 상대로 최선 대응 플레이어를 새로 (더 길게) 학습시켜 300판.
/// </summary>
static class Ev
{
    static string F(double v, string f = "0.000") => v.ToString(f, System.Globalization.CultureInfo.InvariantCulture);

    public class Variant { public string name; public Func<int, PlayerProfile> prof; }

    public static readonly float[] NewReacts = { 0.22f, 0.28f, 0.33f, 0.38f, 0.44f };
    public static List<Variant> Variants(BossAIConfig cfg) => new List<Variant>
    {
        new Variant { name = "숙련자(새 반응 0.22~0.44)", prof = i => new PlayerProfile(PlayerPolicy.Skilled, NewReacts[i % NewReacts.Length], 0.2f, null, "SkilledNew") },
        new Variant { name = "숙련자 신중(실수 0.1)", prof = i => new PlayerProfile(PlayerPolicy.Skilled, 0.31f, 0.1f, null, "SkilledCareful") },
        new Variant { name = "숙련자 서투름(실수 0.3, 반응 0.42)", prof = i => new PlayerProfile(PlayerPolicy.Skilled, 0.42f, 0.3f, null, "SkilledSloppy") },
        new Variant { name = "공격적(실수 0.35)", prof = i => new PlayerProfile(PlayerPolicy.Aggressive, 0.3f, 0.35f, null, "AggressiveNew") },
        new Variant { name = "가만히", prof = i => new PlayerProfile(PlayerPolicy.Idle) },
        new Variant { name = "숙임 연타", prof = i => new PlayerProfile(PlayerPolicy.CrouchSpam) },
        new Variant { name = "점프 연타", prof = i => new PlayerProfile(PlayerPolicy.JumpSpam) },
        new Variant { name = "대시 연타", prof = i => new PlayerProfile(PlayerPolicy.DashSpam) },
        new Variant { name = "무작위", prof = i => new PlayerProfile(PlayerPolicy.Random) },
        new Variant { name = "도망", prof = i => new PlayerProfile(PlayerPolicy.Runner) },
        new Variant { name = "구석", prof = i => new PlayerProfile(PlayerPolicy.Corner) },
    };

    public class Res { public SimStats st = new SimStats(); public int violations, exceptions, badCombo; }

    static Res Run(BossDef def, BossAIConfig cfg, Func<IBossPolicy> pol, Func<int, PlayerProfile> prof, int n, int seed, bool[] comboValid)
    {
        var results = new SimResult[n];
        int v0 = FairnessGuard.Violations, e0 = FairnessGuard.Exceptions;
        Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var sim = new BossSim(def, cfg, prof(i), new Random(seed + i * 7919), comboValid);
            results[i] = sim.Run(pol(), new Random(seed * 31 + i));
        });
        var r = new Res();
        foreach (var x in results)
        {
            r.st.Add(x);
            foreach (var e in x.timeline.events) if (e.combo >= 0 && (comboValid == null || e.combo >= comboValid.Length || !comboValid[e.combo])) r.badCombo++;
        }
        r.violations = FairnessGuard.Violations - v0; r.exceptions = FairnessGuard.Exceptions - e0;
        return r;
    }

    public static int Eval(string[] a)
    {
        var cfg2 = P.Load(a[1]); var cfg1 = P.Load(a[2]); string polDir = a[3]; string outDir = a[4]; int n = a.Length > 5 ? int.Parse(a[5]) : 300;
        string only = a.Length > 6 ? a[6] : null;
        // 두 설정은 같은 시뮬레이션 값(플레이어 능력)을 쓴다
        cfg1.sim = cfg2.sim;
        Directory.CreateDirectory(outDir);
        var md = new StringBuilder(); var csv = new StringBuilder("boss,brain,variant,n,player_win,dmg_to_player,idle,in_range_idle,interval,combo_ratio,entropy,attacks,violations,exceptions,bad_combo\n");
        var verdict = new StringBuilder("boss,idle_v1,idle_v2,idle_drop,idle_ok,interval_v1,interval_v2,interval_drop,interval_ok,combo_v2,combo_ok,skilled_win_v1,skilled_win_v2,skilled_ok,br_win_v2,br_win_v1,br_ok,violations,exceptions,bad_combo,rejected_combos,decide_ms,cost_ok,all_ok\n");
        foreach (var def2 in cfg2.bosses)
        {
            if (only != null && def2.id != only) continue;
            var def1 = cfg1.Boss(def2.id);
            var cv = ComboVerifier.Get(def2, cfg2);
            var pf = P.LoadJson<PolicyV2File>(Path.Combine(polDir, def2.id + "_policy_v2.json"));
            var probeAgent = new BossAgent(def2, cfg2, cv.combos);
            string why; var test = LearnedV2Policy.From(pf, probeAgent, out why);
            if (test == null) { md.AppendLine("## " + def2.id + ": 정책을 읽지 못함 (" + why + ")"); continue; }
            Func<IBossPolicy> v2 = () => LearnedV2Policy.From(pf, probeAgent, out _);
            var pv1 = P.LoadJson<PolicyFile>(P.Root + "Assets/Game/Resources/EW/BossAI/" + def1.id + "_policy_v1.json");
            Func<IBossPolicy> v1 = () => new V1Policy(new LearnedBrain(pv1, def1, cfg1.learnedMix));
            md.AppendLine("## " + def2.name + " (" + def2.id + ")");
            md.AppendLine();
            md.AppendLine("| 플레이어 (처음 보는 판 " + n + "판씩) | v1 플레이어 승률 | v2 플레이어 승률 | v1 준 피해/판 | v2 준 피해/판 | v1 유휴 | v2 유휴 | v1 공격 간격 | v2 공격 간격 | v1 연계 비율 | v2 연계 비율 |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            Res k1 = null, k2 = null; int viol = 0, exc = 0, bad = 0;
            LearnedV2Policy.Ticks = 0; LearnedV2Policy.Calls = 0;
            int vi = 0;
            foreach (var v in Variants(cfg2))
            {
                int seed = 60000000 + vi * 100003 + def2.id.Length * 17;
                var r1 = Run(def1, cfg1, v1, v.prof, n, seed, null);
                var r2 = Run(def2, cfg2, v2, v.prof, n, seed, cv.combos);
                if (vi == 0) { k1 = r1; k2 = r2; }
                viol += r2.violations + r1.violations; exc += r2.exceptions + r1.exceptions; bad += r2.badCombo;
                md.AppendLine("| " + v.name + " | " + F(r1.st.WinRate, "0.00") + " | " + F(r2.st.WinRate, "0.00") + " | " + F(r1.st.AvgDmg, "0.0") + " | " + F(r2.st.AvgDmg, "0.0") + " | " + F(r1.st.metrics.IdleRatio, "0.00") + " | " + F(r2.st.metrics.IdleRatio, "0.00") + " | " + F(r1.st.metrics.Interval, "0.00") + " | " + F(r2.st.metrics.Interval, "0.00") + " | " + F(r1.st.metrics.ComboRatio, "0.00") + " | " + F(r2.st.metrics.ComboRatio, "0.00") + " |");
                foreach (var (brain, r) in new[] { ("v1", r1), ("v2", r2) })
                    csv.AppendLine(string.Join(",", def2.id, brain, v.name, n, F(r.st.WinRate), F(r.st.AvgDmg), F(r.st.metrics.IdleRatio), F(r.st.metrics.InRangeIdleRatio), F(r.st.metrics.Interval), F(r.st.metrics.ComboRatio), F(r.st.metrics.TransitionEntropy), r.st.attacks, r.violations, r.exceptions, r.badCombo));
                vi++;
            }
            double ms = LearnedV2Policy.AvgMs;
            // 착취 시험: 새 최선 대응 플레이어 (60 세대, 개체 48, 판 6) 를 v2 와 v1 상대로 각각 학습
            var tr2 = new EsTrainer(def2, cfg2, 424242) { threads = 4 };
            float brTrain2; var br2 = tr2.TrainBestResponse(pf.weights, 60, 48, 6, 31337, out brTrain2);
            float brWin2 = BrWin(def2, cfg2, () => LearnedV2Policy.From(pf, probeAgent, out _), br2, n, 61000000, cv.combos);
            float brWin1 = BrWinV1(def1, cfg1, v1, cfg2, n);
            md.AppendLine("| 최선 대응 플레이어 (v2 상대로 새로 학습, 착취 시험) | " + F(brWin1, "0.00") + " (v1 상대로 학습) | " + F(brWin2, "0.00") + " | | | | | | | | |");
            md.AppendLine();
            float idle1 = (float)k1.st.metrics.IdleRatio, idle2 = (float)k2.st.metrics.IdleRatio, iv1 = (float)k1.st.metrics.Interval, iv2 = (float)k2.st.metrics.Interval, combo2 = (float)k2.st.metrics.ComboRatio;
            float w1 = (float)k1.st.WinRate, w2 = (float)k2.st.WinRate;
            bool idleOk = idle2 <= 0.25f && idle2 <= idle1 * 0.6f, ivOk = iv2 <= iv1 * 0.75f, comboOk = combo2 >= 0.3f, winOk = w2 >= cfg2.trainV2.winLow && w2 <= cfg2.trainV2.winHigh, brOk = brWin2 <= 0.9f, costOk = ms <= 0.1;
            bool all = idleOk && ivOk && comboOk && winOk && brOk && viol == 0 && exc == 0 && bad == 0 && costOk;
            md.AppendLine("합격 기준 (숙련자 새 반응 " + n + "판 기준): 유휴 " + F(idle1, "0.00") + " -> " + F(idle2, "0.00") + " (" + F(1 - idle2 / Math.Max(1e-3, idle1), "0%") + " 감소, " + (idleOk ? "통과" : "미달") + "), 공격 간격 " + F(iv1, "0.00") + " -> " + F(iv2, "0.00") + "초 (" + F(1 - iv2 / Math.Max(1e-3, iv1), "0%") + " 단축, " + (ivOk ? "통과" : "미달") + "), 연계 비율 " + F(combo2, "0.00") + " (" + (comboOk ? "통과" : "미달") + "), 숙련자 승률 " + F(w2, "0.00") + " (" + (winOk ? "통과" : "미달") + "), 착취 시험 " + F(brWin2, "0.00") + " (" + (brOk ? "통과" : "미달") + "), 공정성 위반 " + viol + ", 예외 " + exc + ", 거부된 연계 사용 " + bad + ", 결정 비용 " + F(ms, "0.0000") + "ms (" + (costOk ? "통과" : "미달") + "). 전체: " + (all ? "합격" : "불합격"));
            md.AppendLine();
            md.AppendLine("거부된 연계: " + (cv.rejected.Count == 0 ? "없음" : string.Join("; ", cv.rejected)));
            md.AppendLine();
            var ids = def2.skills.Where(s => s.IsAttack).Select(s => s.id).ToList();
            md.AppendLine("전이표 v1 (숙련자 새 반응):"); md.AppendLine(); md.Append(k1.st.metrics.TransitionTable(ids)); md.AppendLine();
            md.AppendLine("전이표 v2 (숙련자 새 반응):"); md.AppendLine(); md.Append(k2.st.metrics.TransitionTable(ids)); md.AppendLine();
            md.AppendLine("전이 엔트로피: v1 " + F(k1.st.metrics.TransitionEntropy, "0.00") + ", v2 " + F(k2.st.metrics.TransitionEntropy, "0.00") + " 비트");
            md.AppendLine();
            verdict.AppendLine(string.Join(",", def2.id, F(idle1), F(idle2), F(1 - idle2 / Math.Max(1e-3, idle1)), idleOk, F(iv1), F(iv2), F(1 - iv2 / Math.Max(1e-3, iv1)), ivOk, F(combo2), comboOk, F(w1), F(w2), winOk, F(brWin2), F(brWin1), brOk, viol, exc, bad, cv.rejected.Count, F(ms, "0.00000"), costOk, all));
            Console.WriteLine(def2.id + " all_ok=" + all + " idle " + F(idle1) + "->" + F(idle2) + " iv " + F(iv1) + "->" + F(iv2) + " combo " + F(combo2) + " win " + F(w1) + "->" + F(w2) + " br " + F(brWin2) + " viol " + viol + " exc " + exc + " bad " + bad + " ms " + F(ms, "0.00000"));
        }
        string tag = only ?? "all";
        File.WriteAllText(Path.Combine(outDir, "eval_" + tag + ".md"), md.ToString());
        File.WriteAllText(Path.Combine(outDir, "eval_" + tag + ".csv"), csv.ToString());
        File.WriteAllText(Path.Combine(outDir, "verdict_" + tag + ".csv"), verdict.ToString());
        return 0;
    }

    static float BrWin(BossDef def, BossAIConfig cfg, Func<IBossPolicy> pol, Mlp br, int n, int seed, bool[] cv)
    {
        int w = 0; var res = new bool[n];
        Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var sim = new BossSim(def, cfg, new PlayerProfile(PlayerPolicy.BestResponse, 0.2f, 0f, new Mlp(br.I, br.H1, br.H2, br.O, br.p)), new Random(seed + i * 7), cv);
            res[i] = sim.Run(pol(), new Random(seed + i)).playerWin;
        });
        foreach (var x in res) if (x) w++;
        return w / (float)n;
    }

    /// <summary>v1 상대 최선 대응: 같은 ES 로 플레이어를 학습 (보스는 v1 두뇌). EsTrainer 의 플레이어 학습은 MLP 보스용이라 여기서 간단히 다시 쓴다.</summary>
    static float BrWinV1(BossDef def1, BossAIConfig cfg1, Func<IBossPolicy> v1, BossAIConfig cfg2, int n)
    {
        var pl = new Mlp(BossSim.BrInputs, EsTrainer.BrH, EsTrainer.BrH, BossSim.BrActions); pl.Init(new Random(31337));
        float[] th = pl.p; int np = th.Length; var m = new float[np]; var vv = new float[np]; int at = 0; int half = 24;
        var noise = new float[half][]; for (int i = 0; i < half; i++) noise[i] = new float[np];
        var fit = new float[half * 2];
        for (int g = 0; g < 60; g++)
        {
            var rng = new Random(777 + g);
            for (int i = 0; i < half; i++) for (int j = 0; j < np; j++) noise[i][j] = (float)Mlp.Gauss(rng);
            Parallel.For(0, half * 2, new ParallelOptions { MaxDegreeOfParallelism = 4 }, c =>
            {
                var cw = new float[np]; float sgn = c % 2 == 0 ? 1 : -1; var e = noise[c / 2];
                for (int j = 0; j < np; j++) cw[j] = th[j] + sgn * 0.1f * e[j];
                float f = 0;
                for (int ep = 0; ep < 6; ep++)
                {
                    var r = new BossSim(def1, cfg1, new PlayerProfile(PlayerPolicy.BestResponse, 0.2f, 0f, new Mlp(BossSim.BrInputs, EsTrainer.BrH, EsTrainer.BrH, BossSim.BrActions, cw)), new Random(31337 + g * 97 + ep * 13)) { EpisodeSeconds = cfg2.trainV2.episodeSeconds }.Run(v1(), new Random(ep));
                    f += (r.playerWin ? 1f : 0f) + 0.5f * r.damageToBoss / Math.Max(1, def1.hp) - 0.5f * r.damageToPlayer / Math.Max(1f, r.playerMaxHp);
                }
                fit[c] = f / 6;
            });
            var rank = EsTrainer.Ranks(fit);
            var grad = new float[np];
            for (int i = 0; i < half; i++) { float d = rank[2 * i] - rank[2 * i + 1]; var e = noise[i]; for (int j = 0; j < np; j++) grad[j] += d * e[j]; }
            at++; float c1 = 1f - (float)Math.Pow(0.9, at), c2 = 1f - (float)Math.Pow(0.999, at);
            for (int j = 0; j < np; j++) { float gj = grad[j] / (half * 2 * 0.1f); m[j] = 0.9f * m[j] + 0.1f * gj; vv[j] = 0.999f * vv[j] + 0.001f * gj * gj; th[j] += 0.05f * (m[j] / c1) / ((float)Math.Sqrt(vv[j] / c2) + 1e-8f); }
        }
        return BrWin(def1, cfg1, v1, pl, n, 62000000, null);
    }
}
