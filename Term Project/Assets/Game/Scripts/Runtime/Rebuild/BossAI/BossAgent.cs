using System;
using System.Collections.Generic;
using System.Text;

namespace EW.BossAI
{
    /// <summary>7차 관측용 플레이어 상태 (지상 정지, 이동, 숙임, 상승, 하강, 대시, 피격 회복).</summary>
    public enum PlayerStateV2 { GroundIdle, GroundMove, Crouch, Rising, Falling, Dash, Hurt }

    /// <summary>한 순간의 플레이어 값 (게임과 시뮬레이션이 같은 형식으로 채운다).</summary>
    public struct PlayerSample
    {
        public float x, y, vx, vy, facing; public bool grounded, crouch, dash, hurt;
        public PlayerStateV2 State => hurt ? PlayerStateV2.Hurt : dash ? PlayerStateV2.Dash : !grounded ? (vy > 0 ? PlayerStateV2.Rising : PlayerStateV2.Falling) : crouch ? PlayerStateV2.Crouch : Math.Abs(vx) > 0.2f ? PlayerStateV2.GroundMove : PlayerStateV2.GroundIdle;
        public PlayerState V1State => hurt ? PlayerState.Hurt : dash ? PlayerState.Dash : !grounded ? PlayerState.Air : crouch ? PlayerState.Crouch : Math.Abs(vx) > 0.2f ? PlayerState.Move : PlayerState.Idle;
    }

    /// <summary>
    /// 7차: 보스 두뇌의 공용 상태와 규칙 (게임 PatternBoss 와 시뮬레이션 BossSim 이 같은 코드를 쓴다).
    /// 행동 공간: [0, N) 스킬 하나, [N, N+M) 연계 매크로, N+M 짧은 대기. 행동 마스크(쿨다운, 사거리, 공정성, 회피 불가 연계)와 관측 특징을 만든다.
    /// </summary>
    public class BossAgent
    {
        public readonly BossDef def; public readonly FairnessDef F; public readonly TempoDef T;
        public readonly float[] cd; public readonly FairnessGuard guard;
        public readonly bool[] comboValid;
        public readonly float arena;
        public int N => def.skills.Count; public int M => def.combos.Count; public int ActionCount => N + M + 1; public int WaitAction => N + M;
        public float now; public int last = -1; public float lastEnd = -99f;
        /// <summary>연계 진행: 지금 연계(매크로 또는 후속 스킬) 몇 번째 공격까지 왔는가, 후속 스킬을 고를 수 있는 창이 언제 닫히는가.</summary>
        public int chainDepth; public float chainUntil = -1f; public int chainFrom = -1;
        readonly PlayerStateV2[] hist = new PlayerStateV2[50]; int histN, histI; float histClock;
        public readonly BossTimeline timeline = new BossTimeline();

        public BossAgent(BossDef def, BossAIConfig cfg, bool[] comboValid = null)
        {
            this.def = def; F = def.fairness ?? cfg.fairness; T = def.tempo ?? new TempoDef();
            cd = new float[def.skills.Count]; guard = new FairnessGuard(F);
            this.comboValid = comboValid ?? ComboVerifier.Cached(def, cfg);
            arena = Math.Max(1f, def.arena);
        }

        public bool ChainOpen => chainFrom >= 0 && now < chainUntil;

        /// <summary>시간 진행: 쿨다운, 최근 5초 플레이어 상태 기록 (0.1초마다).</summary>
        public void Tick(float dt, PlayerSample p)
        {
            now += dt;
            for (int i = 0; i < cd.Length; i++) cd[i] = Math.Max(0, cd[i] - dt);
            histClock += dt;
            while (histClock >= 0.1f) { histClock -= 0.1f; hist[histI] = p.State; histI = (histI + 1) % hist.Length; if (histN < hist.Length) histN++; }
            if (chainFrom >= 0 && now >= chainUntil) { chainFrom = -1; chainDepth = 0; }
        }

        float Ratio(Func<PlayerStateV2, bool> f) { if (histN == 0) return 0; int n = 0; for (int i = 0; i < histN; i++) if (f(hist[i])) n++; return n / (float)histN; }

        int SameRunWith(int i) => guard.SameRun(i);

        /// <summary>행동 마스크. distance 는 보스와 플레이어 x 거리.</summary>
        public bool[] Mask(float distance, bool inCutscene)
        {
            var a = new bool[ActionCount];
            bool chain = ChainOpen;
            float gapLeft = Math.Max(0f, F.minGap - (now - lastEnd));
            for (int i = 0; i < N; i++)
            {
                var s = def.skills[i];
                bool ok = cd[i] <= 0f && distance >= s.rangeMin && distance <= s.rangeMax;
                if (s.IsAttack)
                {
                    if (s.dodge == null || s.dodge.Length == 0) ok = false;
                    if (SameRunWith(i) >= F.maxSameInRow) ok = false;
                    if (inCutscene && F.noAttackInCutscene) ok = false;
                    if (chain)
                    {
                        // 후속 스킬 창: 앞 스킬이 이 스킬로 이어질 수 있고, 둘의 회피 가능 검증을 통과했으며, 연계 안 간격이 지났을 때만
                        var from = def.skills[chainFrom];
                        if (!from.CanFollowWith(s.id) || !ComboVerifier.PairOk(def, chainFrom, i) || now - lastEnd + 1e-4f < F.ComboGap) ok = false;
                    }
                    else if (gapLeft > 1e-4f) ok = false;
                }
                a[i] = ok;
            }
            for (int c = 0; c < M; c++)
            {
                var cb = def.combos[c];
                bool ok = !chain && comboValid != null && c < comboValid.Length && comboValid[c] && !(inCutscene && F.noAttackInCutscene) && gapLeft <= 1e-4f;
                if (ok)
                {
                    int prev = -1, run = 0;
                    for (int k = 0; k < cb.steps.Count && ok; k++)
                    {
                        int si = def.IndexOf(cb.steps[k].skill);
                        if (si < 0 || cd[si] > 0f) { ok = false; break; }
                        var s = def.skills[si];
                        if (k == 0 && (distance < s.rangeMin || distance > s.rangeMax)) ok = false;
                        if (s.IsAttack)
                        {
                            // 같은 스킬 3연속 금지: 이력의 끝과 연계 안의 순서를 합쳐서 본다
                            run = si == prev ? run + 1 : (k == 0 ? SameRunWith(si) + 1 : 1);
                            if (run > F.maxSameInRow) ok = false;
                            prev = si;
                        }
                    }
                }
                a[N + c] = ok;
            }
            a[WaitAction] = true;
            return a;
        }

        /// <summary>6차 두뇌에 넘기는 스킬 마스크 (연계, 대기 없음).</summary>
        public bool[] SkillMask(bool[] full) { var a = new bool[N]; Array.Copy(full, a, N); return a; }

        public BossObs ObsV1(float distance, PlayerSample p, float bossX, float hpFrac)
        {
            var o = new BossObs();
            o.distance = distance; o.dist = BossObs.BandOf(distance); o.player = p.V1State;
            o.playerFacingBoss = Math.Sign(bossX - p.x) == Math.Sign(p.facing);
            o.hp = BossObs.HpOf(hpFrac); o.phase = def.phase; o.last = last;
            return o;
        }

        public int FeatureCount => 23 + 3 * N;

        /// <summary>
        /// 관측 특징 (정규화): dx, dy, 플레이어 속도 x/y, 상태 원-핫 7, 보스를 보는가, 보스 체력 비율, 단계, 스킬별 사용 가능(마스크)과 쿨다운 비율,
        /// 직전 스킬 원-핫 (없음 포함), 직전 스킬 후 경과 시간, 연계 단계, 남은 연계 창, 최근 5초 숙임/점프/대시 비율, 보스와 플레이어의 경기장 위치.
        /// </summary>
        public float[] Features(PlayerSample p, float bossX, float bossY, float hpFrac, bool[] mask, float[] buf = null)
        {
            int n = FeatureCount; var f = buf != null && buf.Length == n ? buf : new float[n]; Array.Clear(f, 0, n);
            int k = 0;
            float dx = p.x - bossX;
            f[k++] = Clamp1(dx / 12f); f[k++] = Clamp1((p.y - bossY) / 4f);
            f[k++] = Clamp1(p.vx / 6f); f[k++] = Clamp1(p.vy / 12f);
            f[k + (int)p.State] = 1f; k += 7;
            f[k++] = Math.Sign(bossX - p.x) == Math.Sign(p.facing) ? 1f : 0f;
            f[k++] = hpFrac; f[k++] = def.phase / 3f;
            for (int i = 0; i < N; i++) { f[k++] = mask != null && mask[i] ? 1f : 0f; f[k++] = def.skills[i].cooldown > 0 ? cd[i] / def.skills[i].cooldown : 0f; }
            f[k + (last >= 0 ? last : N)] = 1f; k += N + 1;
            f[k++] = Math.Min(3f, now - lastEnd) / 3f;
            f[k++] = Math.Min(3, chainDepth) / 3f;
            f[k++] = ChainOpen ? Math.Min(1f, chainUntil - now) : 0f;
            f[k++] = Ratio(s => s == PlayerStateV2.Crouch); f[k++] = Ratio(s => s == PlayerStateV2.Rising || s == PlayerStateV2.Falling); f[k++] = Ratio(s => s == PlayerStateV2.Dash);
            f[k++] = bossX / arena; f[k++] = p.x / arena;
            return f;
        }

        static float Clamp1(float v) => v < -1f ? -1f : v > 1f ? 1f : v;

        /// <summary>스킬 시작 기록 (쿨다운, 공정성 이력, 연계 단계).</summary>
        public void Started(int i, bool followUp)
        {
            var s = def.skills[i];
            cd[i] = s.cooldown; last = i;
            guard.Started(i, def);
            if (s.IsAttack) chainDepth = followUp ? chainDepth + 1 : 1;
            chainFrom = -1;
        }

        /// <summary>스킬 끝 기록. 후속 스킬이 있고 캔슬 구간이 있으면 후속 스킬 창을 연다 (회복 시간 동안, 회복이 없으면 0.5초).</summary>
        public void Ended(int i, float stun, bool allowChain)
        {
            var s = def.skills[i];
            guard.Ended(i, def, now);
            if (s.IsAttack) lastEnd = now;
            if (allowChain && s.IsAttack && s.cancelFrom >= 0 && s.followUps != null && s.followUps.Length > 0) { chainFrom = i; chainUntil = now + Math.Max(stun, 0.5f); }
            else if (s.IsAttack) { chainFrom = -1; }
        }

        /// <summary>후속 스킬 창에서 실제로 다음 행동을 시작할 수 있는 시각 (캔슬 구간 시작).</summary>
        public float ChainReadyAt => chainFrom >= 0 ? lastEnd + Math.Max(def.skills[chainFrom].cancelFrom, F.ComboGap) : 0f;
    }

    // ====================================================================== 기록과 측정
    public enum BossPhaseKind { Start, Attack, Move, Stun, Rest, Gap, Wait, Decide, Cutscene }

    public struct SkillEvent
    {
        public float t, end; public int skill; public string id; public bool attack; public int combo, step; public bool followUp, inRange, hit; public float dist;
    }

    /// <summary>
    /// 전투 기록 (게임과 시뮬레이션 공용): 상태별 시간, 스킬 시작과 끝, 피해. 측정값(유휴 비율, 공격 간격, 전이표, 연계 비율)을 계산한다.
    /// 유휴 = 공격이나 이동 스킬을 실행하지 않은 시간 (회복, 쉬는 시간, 간격 대기, 대기 행동, 결정 대기, 전투 시작 대기). 연출 중 시간은 빼고 잰다.
    /// </summary>
    public class BossTimeline
    {
        public readonly double[] time = new double[9];
        public double total, inRange, inRangeIdle;
        public readonly List<SkillEvent> events = new List<SkillEvent>();
        public float firstAttack = -1f, damageToPlayer, approachTime = -1f, moveDistance, moveTime;
        public int open = -1;

        public void Tick(BossPhaseKind k, float dt, bool playerInRange)
        {
            if (k == BossPhaseKind.Cutscene) { time[(int)k] += dt; return; }
            time[(int)k] += dt; total += dt;
            if (playerInRange) { inRange += dt; if (IsIdle(k)) inRangeIdle += dt; }
        }
        public static bool IsIdle(BossPhaseKind k) => k != BossPhaseKind.Attack && k != BossPhaseKind.Move && k != BossPhaseKind.Cutscene;

        public void Start(float t, int skill, SkillDef s, int combo, int step, bool followUp, bool inRange, float dist)
        {
            if (s.IsAttack && firstAttack < 0) firstAttack = (float)total;
            events.Add(new SkillEvent { t = (float)total, end = -1, skill = skill, id = s.id, attack = s.IsAttack, combo = combo, step = step, followUp = followUp, inRange = inRange, dist = dist });
            open = events.Count - 1;
        }
        public void End() { if (open >= 0 && open < events.Count) { var e = events[open]; e.end = (float)total; events[open] = e; } open = -1; }
        public void Damage(float dmg) => DamageAt(open, dmg);
        /// <summary>피해 기록: ev 는 그 피해를 낸 스킬 기록 번호 (스킬이 끝난 뒤 날아간 충격파, 탄도 그 스킬로 센다).</summary>
        public void DamageAt(int ev, float dmg) { damageToPlayer += dmg; if (ev >= 0 && ev < events.Count) { var e = events[ev]; e.hit = true; events[ev] = e; } }

        public double IdleRatio => total > 0 ? (total - time[(int)BossPhaseKind.Attack] - time[(int)BossPhaseKind.Move]) / total : 0;
        public double InRangeIdleRatio => inRange > 0 ? inRangeIdle / inRange : 0;

        /// <summary>연계로 본 공격: 연계 매크로 안이거나 후속 스킬이거나, 앞 공격이 끝나고 linkSeconds 안에 시작한 공격. 이런 공격이 둘 이상 이어진 줄에 속한 공격의 비율 (사거리 안 공격 중).</summary>
        public double ComboRatio(float linkSeconds = 0.4f)
        {
            var atk = events.FindAll(e => e.attack);
            if (atk.Count == 0) return 0;
            var inChain = new bool[atk.Count];
            for (int i = 1; i < atk.Count; i++)
            {
                var a = atk[i - 1]; var b = atk[i];
                bool linked = (b.combo >= 0 && b.step > 0 && a.combo == b.combo) || b.followUp || (a.end >= 0 && b.t - a.end <= linkSeconds + 1e-3f);
                if (linked) { inChain[i] = true; inChain[i - 1] = true; }
            }
            int n = 0, c = 0;
            for (int i = 0; i < atk.Count; i++) if (atk[i].inRange) { n++; if (inChain[i]) c++; }
            return n > 0 ? c / (double)n : 0;
        }

        /// <summary>사거리 안 평균 공격 간격 (앞 공격 시작에서 다음 공격 시작까지, 둘 다 사거리 안).</summary>
        public double InRangeAttackInterval(out int n)
        {
            var atk = events.FindAll(e => e.attack); double s = 0; n = 0;
            for (int i = 1; i < atk.Count; i++) if (atk[i].inRange && atk[i - 1].inRange) { s += atk[i].t - atk[i - 1].t; n++; }
            return n > 0 ? s / n : 0;
        }

        public int AttackCount => events.FindAll(e => e.attack).Count;
    }

    /// <summary>여러 판의 기록을 모은 측정값.</summary>
    public class BossMetrics
    {
        public int fights; public double total, idle, inRange, inRangeIdle, intervalSum, firstAttackSum, comboAttacks, rangeAttacks, dmg, approachSum; public int intervalN, firstAttackN, approachN, attacks, followHits, follows;
        public readonly double[] phase = new double[9];
        public readonly Dictionary<string, Dictionary<string, int>> trans = new Dictionary<string, Dictionary<string, int>>();
        public readonly Dictionary<string, int> use = new Dictionary<string, int>();
        public double moveDist, moveTime;

        public void Add(BossTimeline tl, float linkSeconds = 0.4f)
        {
            fights++; total += tl.total; idle += tl.total * tl.IdleRatio; inRange += tl.inRange; inRangeIdle += tl.inRangeIdle; dmg += tl.damageToPlayer;
            for (int i = 0; i < 9; i++) phase[i] += tl.time[i];
            double iv = tl.InRangeAttackInterval(out int n); intervalSum += iv * n; intervalN += n;
            if (tl.firstAttack >= 0) { firstAttackSum += tl.firstAttack; firstAttackN++; }
            if (tl.approachTime >= 0) { approachSum += tl.approachTime; approachN++; }
            moveDist += tl.moveDistance; moveTime += tl.moveTime;
            var atk = tl.events.FindAll(e => e.attack);
            int ra = 0; foreach (var e in atk) if (e.inRange) ra++;
            rangeAttacks += ra; comboAttacks += tl.ComboRatio(linkSeconds) * ra; attacks += atk.Count;
            for (int i = 0; i < atk.Count; i++)
            {
                use.TryGetValue(atk[i].id, out var u); use[atk[i].id] = u + 1;
                if (i > 0) { if (!trans.TryGetValue(atk[i - 1].id, out var row)) trans[atk[i - 1].id] = row = new Dictionary<string, int>(); row.TryGetValue(atk[i].id, out var c); row[atk[i].id] = c + 1; }
                if (atk[i].followUp || atk[i].step > 0) { follows++; if (atk[i].hit) followHits++; }
            }
        }

        public double IdleRatio => total > 0 ? idle / total : 0;
        public double InRangeIdleRatio => inRange > 0 ? inRangeIdle / inRange : 0;
        public double Interval => intervalN > 0 ? intervalSum / intervalN : 0;
        public double FirstAttack => firstAttackN > 0 ? firstAttackSum / firstAttackN : -1;
        public double Approach => approachN > 0 ? approachSum / approachN : -1;
        public double ComboRatio => rangeAttacks > 0 ? comboAttacks / rangeAttacks : 0;
        public double Dps => total > 0 ? dmg / total : 0;
        public double PhaseShare(BossPhaseKind k) => total > 0 ? phase[(int)k] / total : 0;
        public double MoveSpeed => moveTime > 0 ? moveDist / moveTime : 0;

        /// <summary>전이 엔트로피 (비트): 앞 공격이 주어졌을 때 다음 공격 분포의 엔트로피를 앞 공격 빈도로 가중 평균.</summary>
        public double TransitionEntropy
        {
            get
            {
                double tot = 0, h = 0;
                foreach (var row in trans.Values) { double rs = 0; foreach (var v in row.Values) rs += v; double hr = 0; foreach (var v in row.Values) { double p = v / rs; hr -= p * Math.Log(p, 2); } h += hr * rs; tot += rs; }
                return tot > 0 ? h / tot : 0;
            }
        }

        public string TransitionTable(IList<string> ids)
        {
            var sb = new StringBuilder("| 앞 \\ 다음 |"); foreach (var b in ids) sb.Append(' ').Append(b).Append(" |"); sb.Append('\n').Append("|---|"); foreach (var _ in ids) sb.Append("---|"); sb.Append('\n');
            foreach (var a in ids)
            {
                sb.Append("| ").Append(a).Append(" |");
                foreach (var b in ids) { int c = trans.TryGetValue(a, out var r) && r.TryGetValue(b, out var v) ? v : 0; sb.Append(' ').Append(c).Append(" |"); }
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
