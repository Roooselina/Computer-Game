using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using EW.BossAI;

/// <summary>7차 5번: 보스별 ES 학습 실행 (시드 3개, 시간 예산, 체크포인트, 이어서 학습). 에디터 메뉴(EW/Train Boss AI v2)와 같은 EsTrainer 를 쓴다.</summary>
static class Tr
{
    static string F(double v, string f = "0.000") => v.ToString(f, System.Globalization.CultureInfo.InvariantCulture);

    public static int Train(string[] a)
    {
        var cfgPath = a[1]; var cfg = P.Load(cfgPath);
        string which = a.Length > 2 ? a[2] : "all";
        double minutes = a.Length > 3 && a[3] != "-" ? double.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) : cfg.trainV2.minutesPerBoss;
        string outDir = a.Length > 4 ? a[4] : "train_out";
        bool resume = a.Length > 5 && a[5] == "resume";
        Directory.CreateDirectory(outDir); Directory.CreateDirectory(Path.Combine(outDir, "checkpoints")); Directory.CreateDirectory(Path.Combine(outDir, "policies"));
        var T = cfg.trainV2;
        var total = System.Diagnostics.Stopwatch.StartNew();
        var settings = new StringBuilder();
        settings.AppendLine("{");
        settings.AppendLine("  \"config\": \"" + cfgPath.Replace("\\", "/") + "\", \"started\": \"" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\", \"minutesPerBoss\": " + F(minutes, "0.0") + ", \"threads\": " + (T.threads > 0 ? T.threads : Math.Max(1, Environment.ProcessorCount - 2)) + ", \"cores\": " + Environment.ProcessorCount + ",");
        settings.AppendLine("  \"seeds\": [" + string.Join(", ", T.seeds) + "], \"trainV2\": " + P.ToJson(T));
        settings.AppendLine("}");
        File.WriteAllText(Path.Combine(outDir, "settings" + (which == "all" ? "" : "_" + which) + ".json"), settings.ToString());
        foreach (var def in cfg.bosses)
        {
            if (which != "all" && which != def.id) continue;
            ComboVerifier.Get(def, cfg);
            var perSeed = new List<(int seed, EsTrainer tr, float[] w, EsTrainer.ValStats hold, double secs)>();
            double budget = minutes * 60.0 / Math.Max(1, T.seeds.Length);
            foreach (var seed in T.seeds)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var tr = new EsTrainer(def, cfg, seed);
                string ck = Path.Combine(outDir, "checkpoints", def.id + "_s" + seed + ".json");
                if (resume && File.Exists(ck)) { tr.FromCheckpoint(P.LoadJson<EsCheckpoint>(ck)); Console.WriteLine(def.id + " s" + seed + " resume from gen " + tr.generation); }
                tr.onCheckpoint = t =>
                {
                    File.WriteAllText(ck, P.ToJson(t.ToCheckpoint()));
                    File.WriteAllText(Path.Combine(outDir, def.id + "_s" + seed + ".csv"), t.Csv.ToString());
                    if (t.last != null) Console.WriteLine("  " + def.id + " s" + seed + " " + t.last + " pool=" + t.brPool.Count + " t=" + F(sw.Elapsed.TotalSeconds, "0"));
                };
                tr.Train(budget);
                var w = tr.best ?? tr.theta;
                var hold = tr.Validate(w, 120);
                Console.WriteLine("== " + def.id + " seed " + seed + " " + tr.Status + " best gen " + tr.bestGen + " holdout " + hold);
                perSeed.Add((seed, tr, w, hold, sw.Elapsed.TotalSeconds));
            }
            // 채택: 목표 구간 안인 시드 중 검증 적합도가 가장 높은 것 (없으면 구간 가운데에 가장 가까운 것)
            float mid = (T.winLow + T.winHigh) / 2f;
            var pick = perSeed.Where(p => p.hold.inBand).OrderByDescending(p => p.hold.fitness).FirstOrDefault();
            if (pick.tr == null) pick = perSeed.OrderBy(p => Math.Abs(p.hold.skilledWin - mid)).First();
            var pol = pick.tr.ToPolicy(pick.w, DateTime.Now.ToString("yyyy-MM-dd HH:mm"), "OpenAI-ES (대칭 샘플링, 순위 정규화, Adam), MLP " + pick.tr.inputs + "-" + T.hidden1 + "-" + T.hidden2 + "-" + pick.tr.outputs, pick.hold);
            File.WriteAllText(Path.Combine(outDir, "policies", def.id + "_policy_v2.json"), P.ToJson(pol));
            var sum = new StringBuilder();
            sum.AppendLine("boss=" + def.id + " picked_seed=" + pick.seed + " inputs=" + pick.tr.inputs + " outputs=" + pick.tr.outputs + " params=" + pick.w.Length);
            foreach (var p in perSeed)
                sum.AppendLine("seed=" + p.seed + " gens=" + p.tr.generation + " best_gen=" + p.tr.bestGen + " secs=" + F(p.secs, "0") + " status=" + p.tr.Status + " holdout_fitness=" + F(p.hold.fitness) + " skilled_win=" + F(p.hold.skilledWin) + " combo=" + F(p.hold.comboRatio) + " idle=" + F(p.hold.idleRatio) + " interval=" + F(p.hold.interval) + " in_band=" + p.hold.inBand);
            var fits = perSeed.Select(p => (double)p.hold.fitness).ToArray(); var wins = perSeed.Select(p => (double)p.hold.skilledWin).ToArray();
            sum.AppendLine("seed_spread fitness_sd=" + F(Sd(fits)) + " skilled_win_sd=" + F(Sd(wins)) + " fitness_range=" + F(fits.Max() - fits.Min()) + " win_range=" + F(wins.Max() - wins.Min()));
            File.WriteAllText(Path.Combine(outDir, def.id + "_summary.txt"), sum.ToString());
            Console.Write(sum);
        }
        File.AppendAllText(Path.Combine(outDir, "total_time.txt"), which + " " + F(total.Elapsed.TotalMinutes, "0.0") + " min " + DateTime.Now.ToString("HH:mm:ss") + Environment.NewLine);
        Console.WriteLine("total " + F(total.Elapsed.TotalMinutes, "0.0") + " min");
        return 0;
    }

    static double Sd(double[] x) { if (x.Length < 2) return 0; double m = x.Average(); return Math.Sqrt(x.Sum(v => (v - m) * (v - m)) / (x.Length - 1)); }
}
