using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using EW.BossAI;

static class P
{
    public const string Root = "../../";   // Tools/boss_ai_runner 에서 실행
    static readonly JsonSerializerOptions Opt = new JsonSerializerOptions { IncludeFields = true, PropertyNameCaseInsensitive = false, WriteIndented = false };
    public static BossAIConfig Load(string path) { var c = JsonSerializer.Deserialize<BossAIConfig>(File.ReadAllText(path), Opt); c.Clamp(); return c; }
    public static T LoadJson<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path), Opt);
    public static string ToJson<T>(T v) => JsonSerializer.Serialize(v, Opt);
    static string F(double v, string f = "0.00") => v.ToString(f, System.Globalization.CultureInfo.InvariantCulture);

    static int Main(string[] a)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        string cmd = a.Length > 0 ? a[0] : "diag";
        if (cmd == "diag") return Diag(a);
        if (cmd == "verify") return VerifyCmd(a);
        if (cmd == "train") return Tr.Train(a);
        if (cmd == "eval") return Ev.Eval(a);
        if (cmd == "simgame") return Sg.Run(a);
        if (cmd == "scripted") return Sc.Run(a);
        if (cmd == "trace") { var cfg = Load(a[1]); var def = cfg.Boss(a[2]); BossSim.Trace = Console.WriteLine; var sim = new BossSim(def, cfg, new PlayerProfile(PlayerPolicy.Skilled, 0.3f, 0.2f), new Random(5)); var r = sim.Run(new V1Policy(new ScriptedBrain()), new Random(1)); Console.WriteLine("win=" + r.playerWin); return 0; }
        if (cmd == "vtrace")
        {
            // vtrace cfg boss combo dist probe1,probe2
            var cfg = Load(a[1]); var def = cfg.Boss(a[2]); var cb = def.combos.First(c => c.id == a[3]); float d = float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture);
            var seq = a[5].Split(',').Select(x => (Probe)Enum.Parse(typeof(Probe), x)).ToArray();
            BossSim.Trace = Console.WriteLine;
            var sim = new BossSim(def, cfg, new PlayerProfile(PlayerPolicy.Idle, 0.3f, 0f), new Random(1), new bool[def.combos.Count]);
            Console.WriteLine("hits=" + sim.RunVerify(cb, seq, def.arena * 0.6f - d, def.arena * 0.6f, 0.3f));
            return 0;
        }
        if (cmd == "probe") { var cfg = Load(a[1]); var def = cfg.Boss(a[2]); foreach (var pol in new[]{PlayerPolicy.Skilled, PlayerPolicy.Idle, PlayerPolicy.Aggressive}) { var st = Eval(def, cfg, () => new V1Policy(new ScriptedBrain()), i => new PlayerProfile(pol, 0.3f, 0.2f), 60, 9100); Console.WriteLine(pol + " win=" + F(st.WinRate) + " dmgP=" + F(st.AvgDmg,"0.0") + " dmgB=" + F(st.dmgToBoss/st.n,"0.0") + " secs=" + F(st.metrics.total/st.n,"0.0") + " " + string.Join(" ", st.bySkill.Select(kv => kv.Key + "=" + F(kv.Value/st.n,"0.0")))); } return 0; }
        Console.WriteLine("unknown " + cmd); return 1;
    }

    public static IBossPolicy V1Learned(BossDef def, BossAIConfig cfg)
    {
        var p = Root + "Assets/Game/Resources/EW/BossAI/" + def.id + "_policy.json";
        if (!File.Exists(p)) p = Root + "Assets/Game/Resources/EW/BossAI/" + def.id + "_policy_v1.json";
        var pf = LoadJson<PolicyFile>(p);
        return new V1Policy(new LearnedBrain(pf, def, cfg.learnedMix));
    }

    public static SimStats Eval(BossDef def, BossAIConfig cfg, Func<IBossPolicy> pol, Func<int, PlayerProfile> prof, int n, int seed, float seconds = -1)
    {
        var st = new SimStats();
        for (int i = 0; i < n; i++)
        {
            var sim = new BossSim(def, cfg, prof(i), new Random(seed + i * 7919));
            if (seconds > 0) sim.EpisodeSeconds = seconds;
            st.Add(sim.Run(pol(), new Random(seed * 31 + i)));
        }
        return st;
    }

    static string Row(string label, SimStats s)
    {
        var m = s.metrics;
        return "| " + label + " | " + F(m.IdleRatio) + " | " + F(m.PhaseShare(BossPhaseKind.Stun)) + " | " + F(m.PhaseShare(BossPhaseKind.Rest)) + " | " + F(m.PhaseShare(BossPhaseKind.Gap)) + " | " + F(m.PhaseShare(BossPhaseKind.Decide) + m.PhaseShare(BossPhaseKind.Wait)) + " | " + F(m.PhaseShare(BossPhaseKind.Start))
            + " | " + F(m.Interval) + " | " + F(m.FirstAttack) + " | " + F(m.ComboRatio) + " | " + F(m.TransitionEntropy) + " | " + F(s.WinRate) + " |";
    }

    /// <summary>1번 진단: v1 (6차 데이터) 을 6차 시뮬레이션 템포와 게임 템포로, 가설별 반사실 실험 (공정성 완화, 쉬는 시간 제거, 회복 병렬, 이동 속도).</summary>
    static int Diag(string[] a)
    {
        var cfgPath = a.Length > 1 ? a[1] : Root + "Assets/Game/Resources/EW/boss_ai_v1.json";
        int n = a.Length > 2 ? int.Parse(a[2]) : 100;
        var outp = new StringBuilder();
        var csv = new StringBuilder("boss,variant,brain,player,idle,stun,rest,gap,decide,start,interval,first_attack,combo_ratio,entropy,skilled_win,dps_idle,move_speed,approach\n");
        foreach (var id in new[] { "meilin", "lacrimosa", "aurelius1", "aurelius2", "aurelius3", "security" })
        {
            var variants = new List<(string name, BossAIConfig cfg)>();
            variants.Add(("game_v1", Load(cfgPath)));
            { var c = Load(cfgPath); foreach (var b in c.bosses) { b.tempo.restTime = 0; b.tempo.restTimeMax = 0; b.tempo.decisionPeriod = 0.2f; b.tempo.startDelay = 0; } variants.Add(("sim6_tempo", c)); }
            { var c = Load(cfgPath); c.fairness.minGap = 0f; foreach (var b in c.bosses) b.fairness = c.fairness; variants.Add(("a_gap0", c)); }
            { var c = Load(cfgPath); foreach (var b in c.bosses) { b.tempo.restTime = 0; b.tempo.restTimeMax = 0; } variants.Add(("b_rest0", c)); }
            { var c = Load(cfgPath); foreach (var b in c.bosses) { b.tempo.restTime = 0; b.tempo.restTimeMax = 0; b.tempo.decisionPeriod = 0.1f; foreach (var s in b.skills) s.selfStun = 0; } variants.Add(("b_rest0_stun0_dp01", c)); }
            { var c = Load(cfgPath); c.fairness.minGap = 0f; foreach (var b in c.bosses) { b.fairness = c.fairness; b.tempo.restTime = 0; b.tempo.restTimeMax = 0; b.tempo.decisionPeriod = 0.1f; foreach (var s in b.skills) s.selfStun = 0; } variants.Add(("ab_all", c)); }
            outp.AppendLine("### " + id);
            outp.AppendLine("| 조건 / 두뇌 / 상대 | 유휴 | 회복 | 쉬는 | 간격 | 결정 | 시작 | 공격 간격 | 첫 공격 | 연계 | 전이 엔트로피 | 숙련자 승률 |");
            outp.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var (vn, cfg) in variants)
            {
                var def = cfg.Boss(id);
                foreach (var brain in new[] { "scripted", "learned_v1" })
                {
                    Func<IBossPolicy> pol = brain == "scripted" ? () => new V1Policy(new ScriptedBrain()) : () => V1Learned(def, cfg);
                    var sk = Eval(def, cfg, pol, i => new PlayerProfile(PlayerPolicy.Skilled, 0.3f, 0.2f), n, 9100);
                    var idle = Eval(def, cfg, pol, i => new PlayerProfile(PlayerPolicy.Idle), Math.Max(10, n / 5), 9200, 30f);
                    outp.AppendLine(Row(vn + " / " + brain + " / 숙련자", sk));
                    double dps = idle.metrics.Dps;
                    var m = sk.metrics;
                    csv.AppendLine(string.Join(",", id, vn, brain, "skilled", F(m.IdleRatio, "0.000"), F(m.PhaseShare(BossPhaseKind.Stun), "0.000"), F(m.PhaseShare(BossPhaseKind.Rest), "0.000"), F(m.PhaseShare(BossPhaseKind.Gap), "0.000"), F(m.PhaseShare(BossPhaseKind.Decide) + m.PhaseShare(BossPhaseKind.Wait), "0.000"), F(m.PhaseShare(BossPhaseKind.Start), "0.000"), F(m.Interval, "0.000"), F(m.FirstAttack, "0.000"), F(m.ComboRatio, "0.000"), F(m.TransitionEntropy, "0.000"), F(sk.WinRate, "0.000"), F(dps, "0.000"), F(m.MoveSpeed, "0.00"), F(m.Approach, "0.00")));
                    if (vn == "game_v1") outp.AppendLine("|  정지 플레이어 초당 피해 " + F(dps) + ", 이동 평균 속도 " + F(m.MoveSpeed) + " (플레이어 4.0 의 " + F(m.MoveSpeed / 4.0) + "배), 최대 이동 스킬 속도 " + F(def.MaxMoveSpeed) + " |||||||||||");
                    if (vn == "game_v1" && brain == "learned_v1") { var ids = def.skills.Where(s => s.IsAttack).Select(s => s.id).ToList(); outp.AppendLine(); outp.AppendLine("전이표 (learned_v1, 숙련자 " + n + "판):"); outp.AppendLine(); outp.Append(m.TransitionTable(ids)); outp.AppendLine(); }
                }
            }
            outp.AppendLine();
        }
        File.WriteAllText("diag_out.md", outp.ToString());
        File.WriteAllText("diag_out.csv", csv.ToString());
        Console.WriteLine(outp.ToString());
        return 0;
    }

    static int VerifyCmd(string[] a)
    {
        var cfg = Load(a.Length > 1 ? a[1] : Root + "Assets/Game/Resources/EW/boss_ai.json");
        foreach (var b in cfg.bosses)
        {
            var r = ComboVerifier.Get(b, cfg);
            foreach (var l in r.log) Console.WriteLine(l);
            Console.WriteLine("  " + b.id + " " + F(r.millis, "0") + " ms");
        }
        return 0;
    }
}
