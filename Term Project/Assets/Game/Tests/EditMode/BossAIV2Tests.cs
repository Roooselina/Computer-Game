using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using EW.BossAI;

namespace EW.Tests
{
    /// <summary>
    /// 2026-11-28 7차 (보스 AI 템포, 연계, 학습) EditMode 시험. 데이터와 순수 C# 시뮬레이션만 쓴다 (Unity 시간, 시간 배율을 쓰지 않는다).
    /// </summary>
    public class BossAIV2Tests
    {
        static BossAIConfig V2 { get { BossAIConfigLoader.Reload(); return BossAIConfigLoader.I; } }
        static BossAIConfig V1 { get { BossAIConfigLoader.Reload(); return BossAIConfigLoader.V1; } }
        static readonly string[] Bosses = { "meilin", "lacrimosa", "aurelius1", "aurelius2", "aurelius3", "security" };

        // ------------------------------------------------------------ 2번 템포
        [Test]
        public void T2_PerBossFairnessAndTempo_Loaded()
        {
            var c = V2;
            Assert.That(c.version, Is.EqualTo(2));
            foreach (var id in Bosses)
            {
                var b = c.Boss(id); Assert.That(b, Is.Not.Null, id);
                Assert.That(b.fairness.defined, Is.True, id + " 보스별 공정성");
                Assert.That(b.fairness.FirstWindup, Is.EqualTo(0.45f).Within(1e-4), id);
                Assert.That(b.fairness.FollowWindup, Is.EqualTo(0.35f).Within(1e-4), id);
                Assert.That(b.fairness.minGap, Is.EqualTo(id == "meilin" ? 0.5f : 0.6f).Within(1e-4), id + " 최소 간격");
                Assert.That(b.fairness.maxSameInRow, Is.EqualTo(2), id + " 같은 스킬 3연속 금지 유지");
                Assert.That(b.tempo.v2, Is.True, id);
                Assert.That(b.tempo.decisionPeriod, Is.EqualTo(0.1f).Within(1e-4), id + " 결정 주기");
                Assert.That(b.tempo.restTime, Is.EqualTo(0f), id + " 고정 쉬는 시간 없음");
                foreach (var s in b.skills.Where(s => s.IsAttack))
                {
                    Assert.That(s.windup, Is.GreaterThanOrEqualTo(b.fairness.FirstWindup - 1e-4f), id + "." + s.id + " 예고");
                    Assert.That(s.dodge.Length, Is.GreaterThan(0), id + "." + s.id + " 회피 방법");
                }
            }
            Assert.That(c.Validate(), Is.Empty, string.Join("; ", c.Validate()));
        }

        [Test]
        public void T2_V1Config_KeepsRound6Tempo()
        {
            var c = V1;
            foreach (var id in Bosses)
            {
                var b = c.Boss(id);
                Assert.That(b.tempo.v2, Is.False, id);
                Assert.That(b.fairness.minGap, Is.EqualTo(0.8f).Within(1e-4), id);
                if (id.StartsWith("aurelius")) Assert.That(b.tempo.restTime, Is.EqualTo(0.15f).Within(1e-4), id + " 6차 아우렐리우스 쉬는 시간 0.15~");
                else Assert.That(b.tempo.restTime, Is.EqualTo(0.8f).Within(1e-4), id + " 6차 쉬는 시간 0.8");
            }
        }

        [Test]
        public void T2_MoveSpeeds_RelativeToPlayer()
        {
            var c = V2; float walk = c.sim.walk;
            Assert.That(walk, Is.EqualTo(ActionTuning.I.player.walk).Within(1e-4), "시뮬레이션 걷기 = 게임 걷기");
            var m = c.Boss("meilin");
            Assert.That(m.skills.Where(s => s.IsMove && s.speed > 0).Max(s => s.speed) / walk, Is.GreaterThanOrEqualTo(1.3f), "메이린 접근 1.3배 이상");
            var l = c.Boss("lacrimosa");
            Assert.That(l.skills.Where(s => s.IsMove).Min(s => Mathf.Abs(s.speed)) / walk, Is.GreaterThanOrEqualTo(1.0f), "라크리모사 재배치 1.0배 이상");
        }

        static SimStats Run(BossAIConfig c, string id, int n)
        {
            var st = new SimStats(); var def = c.Boss(id);
            for (int i = 0; i < n; i++) st.Add(new BossSim(def, c, new PlayerProfile(PlayerPolicy.Skilled, 0.3f, 0.2f), new System.Random(4100 + i)).Run(new V1Policy(new ScriptedBrain()), new System.Random(9 + i)));
            return st;
        }

        /// <summary>같은 규칙 기반 두뇌로 6차 템포와 7차 템포를 비교: 7차가 유휴가 적고 공격 간격이 짧다. 공정성 위반 0.</summary>
        [Test]
        public void T2_Sim_V2TempoIsFaster()
        {
            FairnessGuard.ResetCounters();
            var lines = new List<string>();
            foreach (var id in Bosses)
            {
                var a = Run(V1, id, 30); var b = Run(V2, id, 30);
                lines.Add(id + " 유휴 " + a.metrics.IdleRatio.ToString("0.00") + " -> " + b.metrics.IdleRatio.ToString("0.00") + ", 간격 " + a.metrics.Interval.ToString("0.00") + " -> " + b.metrics.Interval.ToString("0.00"));
                Assert.That(b.metrics.IdleRatio, Is.LessThan(a.metrics.IdleRatio), id + " 유휴");
                Assert.That(b.metrics.Interval, Is.LessThan(a.metrics.Interval), id + " 공격 간격");
            }
            Debug.Log("[EW] 7차 2번 시뮬레이션 템포 (규칙 기반 두뇌, 숙련자 30판): " + string.Join(" | ", lines));
            Assert.That(FairnessGuard.Violations, Is.EqualTo(0), string.Join(";", FairnessGuard.ViolationLog.Take(5)));
            Assert.That(FairnessGuard.Exceptions, Is.EqualTo(0));
        }

        // ------------------------------------------------------------ 3번 연계
        /// <summary>연계 데이터: 보스마다 2~4개, 후속 예고 0.35 이상, 회피 가능 검증이 결정적이고 (두 번 같은 결과), 거부된 연계와 후속 쌍은 마스크로 가려진다. 거부 목록을 남긴다.</summary>
        [Test]
        public void T3_Combos_VerifiedAndMasked()
        {
            var c = V2; var rejected = new List<string>(); var passed = new List<string>();
            foreach (var id in Bosses)
            {
                var b = c.Boss(id);
                Assert.That(b.combos.Count, Is.InRange(2, 4), id + " 연계 매크로 2~4개");
                ComboVerifier.Clear();
                var r1 = ComboVerifier.Get(b, c);
                ComboVerifier.Clear();
                var r2 = ComboVerifier.Get(b, c);
                Assert.That(r2.combos, Is.EqualTo(r1.combos), id + " 검증은 결정적");
                Assert.That(r1.combos.Count(x => x), Is.GreaterThanOrEqualTo(1), id + " 통과한 연계가 하나 이상");
                var agent = new BossAgent(b, c);
                var mask = agent.Mask(3f, false);
                for (int k = 0; k < b.combos.Count; k++)
                {
                    var cb = b.combos[k];
                    for (int st = 1; st < cb.steps.Count; st++) { var sk = b.Skill(cb.steps[st].skill); float w = BossSim.StepWindup(b.fairness, sk, cb.steps[st], true); if (sk.IsAttack) Assert.That(w, Is.GreaterThanOrEqualTo(b.fairness.FollowWindup - 1e-4f), id + "." + cb.id); }
                    if (!r1.combos[k]) { Assert.That(mask[agent.N + k], Is.False, id + "." + cb.id + " 거부된 연계는 가려진다"); rejected.Add(id + "." + cb.id); }
                    else passed.Add(id + "." + cb.id);
                }
                rejected.AddRange(r1.rejected.Where(x => x.Contains("후속 스킬")));
                foreach (var l in r1.log) Debug.Log("[EW] " + l);
            }
            Debug.Log("[EW] 7차 3번 연계 검증: 통과 " + passed.Count + " (" + string.Join(", ", passed) + "), 거부 " + rejected.Count + " (" + string.Join(", ", rejected) + ")");
            Assert.That(passed.Count, Is.GreaterThanOrEqualTo(6));
        }

        /// <summary>회피 불가능한 연계는 거부된다: 숙여야 피하는 띠 뒤에 0.35초 만에 바닥 전체(점프로만 피함)가 오는 연계 (숙인 채로는 뛸 수 없다).</summary>
        [Test]
        public void T3_ImpossibleCombo_Rejected()
        {
            var c = V2;
            var b = new BossDef { id = "probe", hp = 40, arena = 24, fairness = c.Boss("lacrimosa").fairness, tempo = c.Boss("lacrimosa").tempo, skills = new List<EW.BossAI.SkillDef>
            {
                new EW.BossAI.SkillDef { id = "beamLow", kind = "beam", windup = 0.45f, active = 1.2f, cooldown = 3, damage = 5, width = 99, band = new[] { 1.0f, 3f }, dodge = new[] { "crouch" } },
                new EW.BossAI.SkillDef { id = "floorAll", kind = "floor", windup = 0.45f, active = 0.3f, cooldown = 3, damage = 5, width = 60, band = new[] { 0f, 0.6f }, dodge = new[] { "jump" } },
            } };
            b.combos.Add(new ComboDef { id = "trap", steps = new List<ComboStep> { new ComboStep { skill = "beamLow" }, new ComboStep { skill = "floorAll", windup = 0.35f } } });
            var r = ComboVerifier.Verify(b, c);
            Assert.That(r.combos[0], Is.False, "피할 수 없는 연계 거부: " + string.Join(";", r.log));
            Assert.That(r.rejected.Count, Is.GreaterThan(0));
        }

        // ------------------------------------------------------------ 4번 정책, 7번 적용
        /// <summary>v2 정책 파일 6개가 데이터와 맞게 읽히고 (행동 이름, 입력 수), 추론이 결정적이며 1회 0.1ms 이하.</summary>
        [Test]
        public void T4_PolicyV2_LoadsDeterministicAndCheap()
        {
            var c = V2; var lines = new List<string>();
            foreach (var id in Bosses)
            {
                var ta = Resources.Load<TextAsset>("EW/BossAI/" + id + "_policy_v2");
                Assert.That(ta, Is.Not.Null, id + " 정책 파일");
                var f = JsonUtility.FromJson<PolicyV2File>(ta.text);
                var agent = new BossAgent(c.Boss(id), c);
                var pol = LearnedV2Policy.From(f, agent, out var why);
                Assert.That(pol, Is.Not.Null, id + " " + why);
                var rng = new System.Random(5);
                var inp = new DecideInput { p = new PlayerSample { x = 6, grounded = true, facing = 1 }, bossX = 10, hpFrac = 1, distance = 4 };
                var mask = agent.Mask(4f, false);
                int a1 = pol.Act(agent, inp, mask, rng), a2 = pol.Act(agent, inp, mask, new System.Random(99));
                Assert.That(a2, Is.EqualTo(a1), id + " 결정적 (난수와 무관)");
                LearnedV2Policy.Ticks = 0; LearnedV2Policy.Calls = 0;
                for (int i = 0; i < 2000; i++) pol.Act(agent, inp, mask, rng);
                lines.Add(id + " " + LearnedV2Policy.AvgMs.ToString("0.0000") + "ms (" + f.algorithm + ", 시드 " + f.seed + ")");
                Assert.That(LearnedV2Policy.AvgMs, Is.LessThan(0.1), id + " 결정 비용");
            }
            Debug.Log("[EW] 7차 4번 정책 결정 비용: " + string.Join(" | ", lines));
        }

        /// <summary>보스별 모드 (action_tuning.json bossAIModes) 와 대체 순서 v2 -> v1 -> 규칙 기반.</summary>
        [Test]
        public void T7_PerBossModes_AndFallback()
        {
            BossAIConfigLoader.Reload();
            var expect = new Dictionary<string, string> { { "meilin", "Scripted" }, { "lacrimosa", "Learned" }, { "aurelius1", "Scripted" }, { "aurelius2", "Scripted" }, { "aurelius3", "Learned" }, { "security", "Scripted" } };
            foreach (var kv in expect)
            {
                Assert.That(BrainFactory.ModeFor(kv.Key), Is.EqualTo(kv.Value), kv.Key + " 모드");
                var m = BrainFactory.Create(kv.Key, out var note);
                Assert.That(m.policy, Is.Not.Null, kv.Key);
                Assert.That(m.policy.Name, Is.EqualTo(kv.Value), kv.Key + " 두뇌: " + note);
            }
            try
            {
                BrainFactory.ModeOverride = "Learned_v2";
                foreach (var id in Bosses) { var m = BrainFactory.Create(id, out var note); Assert.That(m.policy.Name, Is.EqualTo("Learned_v2"), id + " " + note); Assert.That(m.def.tempo.v2, Is.True); }
                // 정책 형식이 안 맞으면 v1 (6차 데이터) 으로: 입력 수가 다른 가짜 정책
                var agent = new BossAgent(V2.Boss("meilin"), V2);
                Assert.That(LearnedV2Policy.From(new PolicyV2File { actions = new[] { "x" }, inputs = 3, hidden1 = 2, hidden2 = 2, weights = new float[3] }, agent, out var why), Is.Null, "형식이 다르면 거부: " + why);
                BrainFactory.ModeOverride = "Learned_v2_missing";   // 알 수 없는 모드: 규칙 기반 (6차 데이터)
                var s = BrainFactory.Create("meilin", out var n2);
                Assert.That(s.policy.Name, Is.EqualTo("Scripted"), n2);
                Assert.That(s.def.tempo.v2, Is.False, "6차 데이터");
            }
            finally { BrainFactory.ModeOverride = null; }
        }

        /// <summary>공정성 검사기: 보스별 값과 연계 후속 값.</summary>
        [Test]
        public void T2_FairnessGuard_PerBossRules()
        {
            var f = new FairnessDef { defined = true, minWindup = 0.5f, minGap = 0.5f, firstWindup = 0.45f, followWindup = 0.35f, comboGap = 0.15f };
            var def = new BossDef { id = "t", skills = new List<EW.BossAI.SkillDef> { new EW.BossAI.SkillDef { id = "a", kind = "melee", windup = 0.45f, dodge = new[] { "move" } }, new EW.BossAI.SkillDef { id = "b", kind = "melee", windup = 0.35f, dodge = new[] { "move" } } } };
            var g = new FairnessGuard(f);
            FairnessGuard.ResetCounters();
            Assert.That(g.Check(def, 0, 10f, false, "t"), Is.True, "처음 공격 0.45 통과");
            g.Started(0, def); g.Ended(0, def, 10f);
            Assert.That(g.Check(def, 1, 10.2f, false, "t", true, 0.35f), Is.True, "연계 후속 0.35, 간격 0.2 (연계 안 0.15) 통과");
            Assert.That(g.Check(def, 1, 10.2f, false, "t", false, 0.35f), Is.False, "연계 밖 예고 0.35 는 거부");
            Assert.That(g.Check(def, 0, 10.3f, false, "t"), Is.False, "연계 밖 간격 0.3 < 0.5 거부");
            Assert.That(g.Check(def, 0, 10.6f, true, "t"), Is.False, "연출 중 공격 거부");
            Assert.That(FairnessGuard.Violations, Is.EqualTo(3));
            FairnessGuard.ResetCounters();
        }
    }
}
