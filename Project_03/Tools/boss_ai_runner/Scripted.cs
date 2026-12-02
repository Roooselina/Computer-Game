using System;
using System.Text;
using System.Threading.Tasks;
using EW.BossAI;

/// <summary>7차 7번: 규칙 기반(6차 데이터) 의 처음 보는 판 성적 (평가와 같은 숙련자 새 반응, 같은 시드 규칙, 300판). v1 과 고를 때 쓴다.</summary>
static class Sc
{
    static string F(double v) => v.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
    public static int Run(string[] a)
    {
        var cfg2 = P.Load(a[1]); var cfg1 = P.Load(a[2]); cfg1.sim = cfg2.sim; int n = int.Parse(a[3]);
        var sb = new StringBuilder("boss,brain,skilled_win,idle,interval,combo,dmg\n");
        foreach (var def in cfg1.bosses)
        {
            int seed = 60000000 + def.id.Length * 17;
            var res = new SimResult[n];
            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => { res[i] = new BossSim(def, cfg1, new PlayerProfile(PlayerPolicy.Skilled, Ev.NewReacts[i % Ev.NewReacts.Length], 0.2f), new Random(seed + i * 7919)).Run(new V1Policy(new ScriptedBrain()), new Random(seed * 31 + i)); });
            var st = new SimStats(); foreach (var r in res) st.Add(r);
            sb.AppendLine(string.Join(",", def.id, "scripted_v1", F(st.WinRate), F(st.metrics.IdleRatio), F(st.metrics.Interval), F(st.metrics.ComboRatio), F(st.AvgDmg)));
        }
        Console.Write(sb); return 0;
    }
}
