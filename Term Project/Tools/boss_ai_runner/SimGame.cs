using System;
using System.IO;
using System.Text;
using EW.BossAI;

/// <summary>7차 6번: 게임 측정과 같은 조건(숙련자 반응 0.3, 실수 0.2, 90초)의 시뮬레이션 값. 출력 boss,brain,idle,interval,combo,win.</summary>
static class Sg
{
    static string F(double v) => v.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
    public static int Run(string[] a)
    {
        var cfg2 = P.Load(a[1]); string polDir = a[2]; int n = a.Length > 3 ? int.Parse(a[3]) : 200;
        var sb = new StringBuilder("boss,idle,interval,combo,win,stun,gap,wait\n");
        foreach (var def in cfg2.bosses)
        {
            var pf = P.LoadJson<PolicyV2File>(Path.Combine(polDir, def.id + "_policy_v2.json"));
            var ag = new BossAgent(def, cfg2);
            var st = P.Eval(def, cfg2, () => LearnedV2Policy.From(pf, ag, out _), i => new PlayerProfile(PlayerPolicy.Skilled, 0.3f, 0.2f), n, 77000);
            var m = st.metrics;
            sb.AppendLine(string.Join(",", def.id, F(m.IdleRatio), F(m.Interval), F(m.ComboRatio), F(st.WinRate), F(m.PhaseShare(BossPhaseKind.Stun)), F(m.PhaseShare(BossPhaseKind.Gap)), F(m.PhaseShare(BossPhaseKind.Wait))));
        }
        Console.Write(sb); return 0;
    }
}
