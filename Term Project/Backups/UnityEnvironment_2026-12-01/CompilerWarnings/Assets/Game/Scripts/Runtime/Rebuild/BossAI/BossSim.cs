using System;
using System.Collections.Generic;
using System.Text;

namespace EW.BossAI
{
    /// <summary>
    /// 2026-11-28 6차 8-2, 7차 개편: 보스와 플레이어의 단순 시뮬레이션 (고정 시간 간격, 순수 계산). Unity 물리, Time, timeScale 을 쓰지 않아
    /// 백그라운드 스레드에서 돌릴 수 있다. 스킬 수치(사거리, 예고, 지속, 쿨다운, 판정 높이)와 템포, 연계, 공정성은 boss_ai.json 의 같은 값을 쓰고,
    /// 행동 마스크와 관측 특징은 게임과 같은 BossAgent 코드로 만든다.
    /// 7차: 공격 판정(기둥, 띠, 충격파, 탄)은 보스 행동과 따로 산다 (보스가 다음 행동을 해도 날아가던 충격파는 계속 간다, 게임과 같음).
    /// 실제 게임과 다르다: 지형, 탄의 정확한 궤적, 보스 그림 크기, 사람의 반응은 단순화했다.
    /// </summary>
    public enum PlayerPolicy { Idle, CrouchSpam, JumpSpam, DashSpam, Random, Skilled, Runner, Corner, Aggressive, BestResponse }

    /// <summary>플레이어 한 명의 설정: 정책, 반응 시간, 실수 비율, 최선 대응 정책 (MLP).</summary>
    public class PlayerProfile
    {
        public PlayerPolicy policy; public float react = 0.3f, error = 0.2f; public Mlp net; public string label;
        public PlayerProfile(PlayerPolicy p, float react = 0.3f, float error = 0.2f, Mlp net = null, string label = null) { policy = p; this.react = react; this.error = error; this.net = net; this.label = label ?? p.ToString(); }
        public PlayerProfile Clone() => new PlayerProfile(policy, react, error, net != null ? new Mlp(net.I, net.H1, net.H2, net.O, net.p) : null, label);
        public override string ToString() => label;
    }

    public class SimResult
    {
        public bool playerWin, bossWin; public float damageToPlayer, damageToBoss, seconds; public int attacks, whiffs, decisions; public float reward;
        public int followUps, followHits, repeats, attackDecisions; public float cornerTime, inRange, inRangeIdle;
        /// <summary>공격 행동(스킬, 연계) 순서에서 가장 많이 나온 연속 3개의 비율 (0 이면 3개 미만). 순서 전체 반복 정도.</summary>
        public float topTrigramShare; public float playerMaxHp;
        public BossTimeline timeline;
        public readonly Dictionary<string, float> damageBySkill = new Dictionary<string, float>();
        public float ComboHitRate => attacks > 0 ? followHits / (float)attacks : 0;
        public float TempoRate => inRange > 0 ? 1f - inRangeIdle / inRange : 0;
    }

    /// <summary>검증용 탐침 플레이어의 대응 (회피 가능 검증).</summary>
    public enum Probe { None, Crouch, JumpNow, JumpLate, DashAway, DashThrough, MoveAway, MoveToward, Strafe }

    public class BossSim
    {
        readonly BossDef def; readonly SimDef S; readonly FairnessDef F; readonly TempoDef T; readonly System.Random rng; readonly PlayerProfile prof;
        public readonly BossAgent agent;
        public float EpisodeSeconds;
        // 플레이어
        float px, py, pvy, pFacing = 1, pHp, pHurt, pDashT, pDashCd, pDashInv, pAtkCd, pLock, pMoveX; bool pCrouch, pGround = true;
        // 보스
        float bx, bHp, stun, rest, waitLeft, t; bool waitIsAction;
        const float BodyHalf = 0.28f;

        class Hz
        {
            public int exec, ev; public bool follow; public SkillDef s; public string kind; public float tele, fire, end, x, dir, speed, w, lo, hi, aimY, arrive; public bool hit, done, ring, lockOnHit, anchored;
        }
        readonly List<Hz> hz = new List<Hz>();

        // 실행 중인 스킬
        class Exec
        {
            public int id, skill, ev; public SkillDef s; public float t0, windup, busyEnd, dir, target; public int subsDone; public bool lunging, followUp; public int combo = -1, step; public float lungeEnd;
        }
        Exec cur; int execSerial;
        readonly Dictionary<int, bool> execHit = new Dictionary<int, bool>();
        readonly HashSet<int> followCounted = new HashSet<int>();
        SimResult res;
        public bool VerifyMode; public float VerifyHits;
        /// <summary>디버그용 기록 (피해 순간).</summary>
        public static Action<string> Trace;

        public BossSim(BossDef def, BossAIConfig cfg, PlayerProfile prof, System.Random rng, bool[] comboValid = null)
        {
            this.def = def; S = cfg.sim; this.prof = prof; this.rng = rng;
            agent = new BossAgent(def, cfg, comboValid);
            F = agent.F; T = agent.T;
            px = def.arena * 0.25f; bx = def.arena * 0.75f; pHp = PlayerMaxHp; bHp = def.hp;
            EpisodeSeconds = S.episodeSeconds;
        }

        /// <summary>6차 호환 생성자.</summary>
        public BossSim(BossDef def, BossAIConfig cfg, PlayerPolicy pol, System.Random rng) : this(def, cfg, new PlayerProfile(pol, cfg.sim.reactSeconds, cfg.sim.skilledErrorRate), rng) { }

        /// <summary>이 전투의 루 최대 체력 (보스별 playerHp, 없으면 sim.playerHp).</summary>
        public float PlayerMaxHp => def.playerHp > 0 ? def.playerHp : S.playerHp;
        readonly List<int> attackSeq = new List<int>();
        float PH => pCrouch && pGround ? S.crouchHeight : S.standHeight;
        bool PInv => pHurt > 0 || pDashInv > 0;
        float Dist => Math.Abs(bx - px);
        public float BossX => bx; public float PlayerX => px;

        PlayerSample Sample() => new PlayerSample { x = px, y = py, vx = pDashT > 0 ? pFacing * S.dashDistance / S.dashTime : pMoveX * S.walk, vy = pvy, facing = pFacing, grounded = pGround, crouch = pCrouch && pGround, dash = pDashT > 0, hurt = pHurt > S.hurtInvuln - 0.5f };

        DecideInput Input() => new DecideInput { p = Sample(), bossX = bx, bossY = 0, hpFrac = bHp / Math.Max(1, def.hp), distance = Dist };

        // ------------------------------------------------------------------ 한 판
        /// <summary>
        /// 한 판. policy 가 행동을 고른다 (6차 두뇌는 V1Policy 로 감싼다). onDecision(입력, 행동, 마스크, 앞 결정 뒤 준 피해) 은 학습기용 (6차 Q 학습).
        /// 템포 v1 (6차 게임과 같은 순서): 결정 실패 대기 -> 쉬는 시간 -> 회복 -> 최소 간격 -> 결정 (실패하면 decisionPeriod 를 기다리고 다시 쉬는 시간).
        /// 템포 v2: 회복 중 후속 스킬 창이 열리면 캔슬 구간부터 결정, 그 밖에는 decisionPeriod 마다 결정 (간격이 남아 있으면 공격만 가린다).
        /// </summary>
        public SimResult Run(IBossPolicy policy, System.Random brainRng, Action<DecideInput, int, bool[], float> onDecision = null)
        {
            res = new SimResult { timeline = agent.timeline };
            float dt = S.dt, start = T.startDelay;
            float decideClock = 0f, lastReward = 0f;
            int lastAction = -2;
            while (t < EpisodeSeconds && pHp > 0 && bHp > 0)
            {
                bool inRange = def.InAttackRange(Dist);
                BossPhaseKind phase;
                if (t < start) phase = BossPhaseKind.Start;
                else if (cur != null) phase = cur.s.IsAttack ? BossPhaseKind.Attack : BossPhaseKind.Move;
                else if (combo != null)
                {
                    phase = stun > 0 ? BossPhaseKind.Stun : BossPhaseKind.Gap;
                    if (t + 1e-4f >= comboNextAt) { NextComboStep(); if (cur != null) phase = BossPhaseKind.Attack; }
                }
                else if (!T.v2)
                {
                    if (waitLeft > 0) phase = BossPhaseKind.Decide;
                    else if (rest > 0) phase = BossPhaseKind.Rest;
                    else if (stun > 0) phase = BossPhaseKind.Stun;
                    else if (agent.guard.GapLeft(agent.now) > 0) phase = BossPhaseKind.Gap;
                    else
                    {
                        int a = DecideOnce(policy, brainRng, onDecision, ref lastReward, ref lastAction);
                        if (a >= 0 && a < agent.N && StartSkill(a, false)) phase = cur.s.IsAttack ? BossPhaseKind.Attack : BossPhaseKind.Move;
                        else if (a >= agent.N && a < agent.WaitAction && StartCombo(a - agent.N)) phase = BossPhaseKind.Attack;
                        else { waitLeft = T.decisionPeriod; rest = RestTime(); phase = BossPhaseKind.Decide; }
                    }
                }
                else
                {
                    bool chainDecide = stun > 0 && agent.ChainOpen && t + 1e-4f >= agent.ChainReadyAt;
                    float gapLeft = Math.Max(0f, F.minGap - (agent.now - agent.lastEnd));
                    if (stun > 0 && !chainDecide) phase = BossPhaseKind.Stun;
                    else if (waitLeft > 0) phase = waitIsAction ? BossPhaseKind.Wait : gapLeft > 0 ? BossPhaseKind.Gap : BossPhaseKind.Decide;
                    else if (rest > 0) phase = BossPhaseKind.Rest;
                    else if (decideClock > 0) phase = stun > 0 ? BossPhaseKind.Stun : gapLeft > 0 ? BossPhaseKind.Gap : BossPhaseKind.Decide;
                    else
                    {
                        decideClock = T.decisionPeriod;
                        int a = DecideOnce(policy, brainRng, onDecision, ref lastReward, ref lastAction);
                        bool follow = agent.ChainOpen;
                        if (a >= 0 && a < agent.N && StartSkill(a, follow && def.skills[a].IsAttack)) { stun = 0; phase = cur.s.IsAttack ? BossPhaseKind.Attack : BossPhaseKind.Move; }
                        else if (stun <= 0 && a >= agent.N && a < agent.WaitAction && StartCombo(a - agent.N)) phase = BossPhaseKind.Attack;
                        else if (stun > 0) phase = BossPhaseKind.Stun;
                        else
                        {
                            bool chose = a == agent.WaitAction || (a == -1 && policy is LearnedV2Policy);
                            waitIsAction = chose; waitLeft = chose ? T.waitAction : T.decisionPeriod; decideClock = 0;
                            phase = chose ? BossPhaseKind.Wait : gapLeft > 0 ? BossPhaseKind.Gap : BossPhaseKind.Decide;
                        }
                    }
                }
                agent.timeline.Tick(phase, dt, inRange);
                if (inRange) { res.inRange += dt; if (BossTimeline.IsIdle(phase)) res.inRangeIdle += dt; }
                if (bx < 1.0f || bx > def.arena - 1.0f) res.cornerTime += dt;
                // ---- 진행
                float bBefore = bHp;
                StepPlayer(dt);
                StepBoss(dt);
                StepHazards(dt);
                res.damageToBoss += bBefore - bHp;
                // ---- 시간
                if (cur == null)
                {
                    if (combo != null) { if (stun > 0) stun -= dt; }
                    else if (!T.v2) { if (waitLeft > 0) waitLeft -= dt; else if (rest > 0) rest -= dt; else if (stun > 0) stun -= dt; }
                    else { if (stun > 0) stun -= dt; if (rest > 0) rest -= dt; if (waitLeft > 0) waitLeft -= dt; }
                }
                if (decideClock > 0) decideClock -= dt;
                agent.Tick(dt, Sample());
                t += dt;
            }
            res.playerWin = bHp <= 0 && pHp > 0; res.bossWin = pHp <= 0; res.seconds = t;
            res.whiffs = 0; foreach (var kv in execHit) if (!kv.Value) res.whiffs++;
            res.playerMaxHp = PlayerMaxHp; res.topTrigramShare = TopTrigram(attackSeq);
            return res;
        }

        float RestTime() => T.restTimeMax > T.restTime ? T.restTime + (float)rng.NextDouble() * (T.restTimeMax - T.restTime) : T.restTime;

        int DecideOnce(IBossPolicy policy, System.Random brainRng, Action<DecideInput, int, bool[], float> onDecision, ref float lastReward, ref int lastAction)
        {
            var mask = agent.Mask(Dist, false);
            var inp = Input();
            int a;
            try { a = policy.Act(agent, inp, mask, brainRng); }
            catch (Exception) { FairnessGuard.CountException(); a = -1; }
            res.decisions++;
            onDecision?.Invoke(inp, a, mask, res.damageToPlayer - lastReward); lastReward = res.damageToPlayer;
            if (a >= 0 && a < agent.WaitAction && !mask[a]) a = -1;
            if (a >= 0 && a < agent.WaitAction && (a >= agent.N || def.skills[a].IsAttack)) { res.attackDecisions++; if (a == lastAction) res.repeats++; lastAction = a; attackSeq.Add(a); }
            return a;
        }

        /// <summary>연속 3개 묶음 중 가장 많은 것의 비율.</summary>
        public static float TopTrigram(List<int> seq)
        {
            if (seq.Count < 3) return 0f;
            var c = new Dictionary<long, int>(); int best = 0;
            for (int i = 2; i < seq.Count; i++) { long k = ((long)seq[i - 2] << 40) | ((long)seq[i - 1] << 20) | (uint)seq[i]; c.TryGetValue(k, out var v); c[k] = ++v; if (v > best) best = v; }
            return best / (float)(seq.Count - 2);
        }

        bool StartSkill(int a, bool followUp)
        {
            var sk = def.skills[a];
            if (!agent.guard.Check(def, a, agent.now, false, "sim", followUp, sk.windup)) return false;
            Begin(a, sk.windup, followUp, -1, 0);
            return true;
        }

        bool StartCombo(int c)
        {
            combo = def.combos[c]; comboId = c; comboStep = 0; comboNextAt = t; stun = 0;
            NextComboStep();
            if (cur == null) { combo = null; return false; }
            return true;
        }

        // ------------------------------------------------------------------ 연계 매크로
        ComboDef combo; int comboId = -1, comboStep; float comboNextAt;
        void NextComboStep()
        {
            var cb = combo;
            if (comboStep >= cb.steps.Count) { combo = null; return; }
            var st = cb.steps[comboStep];
            int si = def.IndexOf(st.skill);
            if (si < 0) { combo = null; return; }
            var s = def.skills[si];
            bool follow = comboStep > 0;
            float w = StepWindup(F, s, st, follow);
            if (s.IsAttack && !agent.guard.Check(def, si, agent.now, false, "sim-combo", follow, w)) { combo = null; return; }
            stun = 0;
            Begin(si, w, follow, comboId, comboStep);
            comboStep++;
        }

        /// <summary>연계 단계의 예고 시간: 후속 단계는 데이터 값 (공정성 followWindup 이상), 없으면 스킬 기본값. 게임도 같은 식을 쓴다.</summary>
        public static float StepWindup(FairnessDef f, SkillDef s, ComboStep st, bool follow) => follow && st.windup > 0 ? Math.Max(st.windup, f.FollowWindup) : s.windup;

        /// <summary>연계 단계가 끝난 뒤 다음 단계를 시작할 때까지 기다리는 시간: link, 연계 안 간격, 캔슬 구간 (캔슬이 없으면 회복을 다 기다린다). 게임도 같은 식.</summary>
        public static float ComboDelay(FairnessDef f, SkillDef s, ComboStep next, float stunTime)
        {
            float link = next != null ? next.link : 0f;
            float cancel = s.cancelFrom >= 0 ? Math.Min(stunTime, s.cancelFrom) : stunTime;
            return Math.Max(Math.Max(link, f.ComboGap), cancel);
        }

        // ------------------------------------------------------------------ 보스 스킬
        void Begin(int a, float windup, bool followUp, int comboIndex, int step)
        {
            var s = def.skills[a];
            var e = new Exec { id = ++execSerial, skill = a, s = s, t0 = t, windup = windup, dir = px >= bx ? 1 : -1, followUp = followUp || step > 0, combo = comboIndex, step = step };
            agent.Started(a, e.followUp);
            agent.timeline.Start(t, a, s, comboIndex, step, followUp, def.InAttackRange(Dist), Dist);
            e.ev = agent.timeline.events.Count - 1;
            if (s.IsAttack) { res.attacks++; execHit[e.id] = false; }
            if (e.followUp && s.IsAttack) res.followUps++;
            int n = Math.Max(1, s.count);
            switch (s.kind)
            {
                case "column": case "floor": case "grab":
                    e.busyEnd = s.stagger > 0 ? t + (n - 1) * s.stagger + windup + s.active + s.Tail : t + (windup + s.active) * (IsSimultaneous(s) ? 1 : n) + s.Tail;
                    break;
                case "dash": e.target = e.dir > 0 ? def.arena - 0.5f : 0.5f; e.busyEnd = t + windup + Math.Abs(e.target - bx) / Math.Max(1, s.speed); break;
                case "feint": e.target = Clamp(px + e.dir * 1.5f); e.busyEnd = t + windup + s.active; break;
                case "move": e.busyEnd = t + s.active; break;
                case "volley": case "ring": e.busyEnd = t + windup + s.active + s.Tail; break;
                case "melee":
                    if (s.lunge > 0 && Dist > 1.6f) { e.lunging = true; e.lungeEnd = t + 0.5f; e.busyEnd = e.lungeEnd + windup + s.active; }
                    else e.busyEnd = t + windup + s.active;
                    break;
                default: e.busyEnd = t + windup + s.active; break;   // beam, wave
            }
            cur = e;
            if (VerifyMode) ProbeStart(e);
        }

        bool IsSimultaneous(SkillDef s) => def.id == "meilin" && s.id == "ceilingNeedles";

        void EndExec()
        {
            var e = cur; var s = e.s;
            agent.timeline.End();
            float st = s.selfStun > 0 && (s.selfStunChance >= 1f || rng.NextDouble() < s.selfStunChance) ? s.selfStun : 0f;
            bool inCombo = combo != null && comboStep < combo.steps.Count;
            agent.Ended(e.skill, st, T.v2 && combo == null);
            cur = null;
            stun = st;
            if (inCombo) { comboNextAt = t + ComboDelay(F, s, combo.steps[comboStep], st); return; }
            combo = null;
            rest = RestTime();
        }

        float Clamp(float x) => Math.Max(0.4f, Math.Min(def.arena - 0.4f, x));

        Hz Add(Exec e, string kind, float tele, float fire, float end)
        {
            var h = new Hz { exec = e.id, ev = e.ev, follow = e.followUp, s = e.s, kind = kind, tele = tele, fire = fire, end = end, lo = e.s.BandLow, hi = e.s.BandHigh, w = e.s.width };
            hz.Add(h);
            return h;
        }

        void StepBoss(float dt)
        {
            if (cur == null) return;
            var e = cur; var s = e.s;
            if (e.lunging)
            {
                // 근접 스킬의 붙기 (피해 없음): 0.5초 안에 루 앞 1.4 까지, 그 뒤 예고
                float nx = Clamp(bx + Math.Sign(px - bx) * s.lunge * dt);
                agent.timeline.moveDistance += Math.Abs(nx - bx); agent.timeline.moveTime += dt; bx = nx;
                if (Dist <= 1.4f || t >= e.lungeEnd) { e.lunging = false; e.t0 = t; e.busyEnd = t + e.windup + s.active; e.dir = px >= bx ? 1 : -1; }
                return;
            }
            float el = t - e.t0; int n = Math.Max(1, s.count);
            switch (s.kind)
            {
                case "move":
                    {
                        float dir = Math.Sign(s.speed) * Math.Sign(px - bx); float nx = Clamp(bx + dir * Math.Abs(s.speed) * dt);
                        agent.timeline.moveDistance += Math.Abs(nx - bx); agent.timeline.moveTime += dt; bx = nx;
                        break;
                    }
                case "feint":
                    if (el > e.windup) { float nx = Clamp(bx + Math.Sign(e.target - bx) * Math.Min(Math.Abs(e.target - bx), s.speed * dt)); agent.timeline.moveDistance += Math.Abs(nx - bx); agent.timeline.moveTime += dt; bx = nx; }
                    break;
                case "dash":
                    if (el > e.windup)
                    {
                        bx = Clamp(bx + e.dir * s.speed * dt);
                        if (Math.Abs(px - bx) < s.width / 2f + BodyHalf && BodyOverlaps(s.BandLow, s.BandHigh)) HurtCore(s.damage, 0, e.id, e.ev, e.followUp, s.id, true);
                    }
                    break;
                case "column": case "floor": case "grab":
                    {
                        bool sim = IsSimultaneous(s);
                        while (e.subsDone < n)
                        {
                            float st = sim ? 0f : s.stagger > 0 ? e.subsDone * s.stagger : e.subsDone * (e.windup + s.active);
                            if (el + 1e-4f < st) break;
                            float x = px + (sim ? (e.subsDone - 1) * 3f : 0f);
                            var h = Add(e, "zone", t, t + e.windup, t + e.windup + Math.Max(S.dt, s.active)); h.x = x; h.lockOnHit = s.kind == "grab";
                            e.subsDone++;
                        }
                        break;
                    }
                case "beam":
                    if (e.subsDone == 0) { var h = Add(e, "band", t, t + e.windup, t + e.windup + s.active); if (s.anchor == "player") { h.lo += py; h.hi += py; h.anchored = true; } e.subsDone = 1; }
                    break;
                case "melee":
                    if (e.subsDone == 0) { var h = Add(e, "melee", t, t + e.windup, t + e.windup + S.dt); h.x = bx; e.subsDone = 1; }
                    break;
                case "wave":
                    while (e.subsDone < n)
                    {
                        float st = e.windup + e.subsDone * 0.3f;
                        var h = Add(e, "wave", t, e.t0 + st, e.t0 + st + 20f / Math.Max(1f, s.speed)); h.x = bx; h.dir = e.dir; h.speed = s.speed;
                        e.subsDone++;
                    }
                    break;
                case "volley": case "ring":
                    while (e.subsDone < n)
                    {
                        // 탄: 예고는 스킬 시작 때, 발사 시각의 루 위치로 날아간다 (발사 때 목표를 정한다)
                        float fire = e.windup + e.subsDone * (s.active / n);
                        var h = Add(e, "shot", e.t0, e.t0 + fire, e.t0 + fire + 6f); h.x = float.NaN; h.ring = s.kind == "ring"; h.speed = s.speed;
                        e.subsDone++;
                    }
                    break;
            }
            if (t + 1e-4f >= e.busyEnd) EndExec();
        }

        void StepHazards(float dt)
        {
            for (int i = hz.Count - 1; i >= 0; i--)
            {
                var h = hz[i];
                if (h.done || t > h.end + dt) { hz.RemoveAt(i); continue; }
                if (t + 1e-4f < h.fire) continue;
                switch (h.kind)
                {
                    case "zone":
                        if (!h.hit && Math.Abs(px - h.x) < h.w / 2f + BodyHalf && BodyOverlaps(h.lo, h.hi)) { if (Hurt(h, h.lockOnHit ? h.s.active : 0)) h.hit = true; }
                        if (t >= h.end) h.done = true;
                        break;
                    case "melee":
                        if (Math.Abs(px - h.x) < h.w && BodyOverlaps(h.lo, h.hi)) Hurt(h);
                        h.done = true;
                        break;
                    case "band":
                        if (!h.hit && t < h.end && BodyOverlaps(h.lo, h.hi) && !(h.anchored && t < vertUntil)) { if (Hurt(h)) h.hit = true; }
                        if (t >= h.end) h.done = true;
                        break;
                    case "wave":
                        {
                            float wx = h.x + h.dir * h.speed * (t - h.fire);
                            if (!h.hit && Math.Abs(px - wx) < h.w / 2f + BodyHalf && BodyOverlaps(h.lo, h.hi)) { if (Hurt(h)) h.hit = true; }
                            if (wx < -1 || wx > def.arena + 1) h.done = true;
                            break;
                        }
                    case "shot":
                        if (float.IsNaN(h.x)) { h.x = px; h.arrive = t + Math.Abs(px - bx) / Math.Max(1f, h.speed); }
                        if (t + 1e-4f >= h.arrive)
                        {
                            h.done = true;
                            if (!h.ring) { float aimY = 0.7f * S.standHeight; if (Math.Abs(px - h.x) < h.w + BodyHalf && py < aimY && py + PH > aimY) Hurt(h); }
                            else
                            {
                                bool still = pGround && Math.Abs(pMoveX) < 0.1f && pDashT <= 0;
                                if (VerifyMode ? still : rng.NextDouble() < (still ? 0.35 : 0.15)) Hurt(h);
                            }
                        }
                        break;
                }
            }
        }

        bool Hurt(Hz h, float lockT = 0) => HurtCore(h.s.damage, lockT, h.exec, h.ev, h.follow, h.s.id, h.s.IsAttack);

        bool HurtCore(float dmg, float lockT, int exec, int ev, bool follow, string sid, bool attack)
        {
            if (PInv || pHp <= 0) return false;
            Trace?.Invoke("t=" + t.ToString("0.00") + " hit " + sid + " px=" + px.ToString("0.00") + " py=" + py.ToString("0.00") + " bx=" + bx.ToString("0.00") + " moveUntil=" + moveUntil.ToString("0.00") + " dir=" + moveDir);
            float d = (float)Math.Max(1, Math.Round(dmg * def.damageScale));
            pHp -= d; pHurt = S.hurtInvuln; pLock = Math.Max(pLock, lockT);
            res.damageToPlayer += d;
            res.damageBySkill.TryGetValue(sid, out var dv); res.damageBySkill[sid] = dv + d;
            if (execHit.ContainsKey(exec)) execHit[exec] = true;
            if (follow && attack && followCounted.Add(exec)) res.followHits++;
            agent.timeline.DamageAt(ev, d);
            if (VerifyMode) VerifyHits += 1;
            return true;
        }

        bool BodyOverlaps(float lo, float hi) => py < hi && py + PH > lo;

        // ------------------------------------------------------------------ 플레이어
        void Jump() { if (pGround && pLock <= 0) { pvy = S.jumpVelocity; pGround = false; pCrouch = false; } }
        void Dash(float dir) { if (pDashCd <= 0 && pLock <= 0) { pDashT = S.dashTime; pDashInv = S.dashInvuln; pDashCd = S.dashCooldown + S.dashTime; pFacing = dir; } }

        void StepPlayer(float dt)
        {
            pHurt = Math.Max(0, pHurt - dt); pDashCd = Math.Max(0, pDashCd - dt); pDashInv = Math.Max(0, pDashInv - dt); pAtkCd = Math.Max(0, pAtkCd - dt); pLock = Math.Max(0, pLock - dt);
            pMoveX = 0;
            bool wantAttack = true;
            if (pLock <= 0) Decide(ref wantAttack);
            else pCrouch = false;
            if (pDashT > 0) { px = Clamp(px + pFacing * S.dashDistance / S.dashTime * dt); pDashT -= dt; }
            else if (pMoveX != 0) { px = Clamp(px + pMoveX * (pCrouch ? 0.425f : 1f) * S.walk * dt); pFacing = Math.Sign(pMoveX); }
            if (!pGround) { pvy -= S.gravity * dt; py += pvy * dt; if (py <= 0) { py = 0; pvy = 0; pGround = true; } }
            if (wantAttack && pAtkCd <= 0 && pLock <= 0 && pDashT <= 0 && pHurt < S.hurtInvuln - 0.25f && !VerifyMode)
            {
                bool melee = Dist < S.playerReach, ranged = !melee && Dist < S.playerRangedReach && pGround;
                if (melee || ranged)
                {
                    pAtkCd = melee ? S.playerHitInterval : S.playerRangedInterval;
                    pFacing = Math.Sign(bx - px);
                    // 빈틈(회복) 중 피해 두 배 (BossBase 와 같음)
                    bHp -= (melee ? S.playerHitDamage : S.playerRangedDamage) * (stun > 0 && cur == null ? 2 : 1);
                }
            }
        }

        // 숙련자 (와 공격적) 의 계획
        float jumpAt = -1, crouchUntil = -1, moveUntil = -1, moveDir, vertUntil = -1;
        readonly HashSet<Hz> seen = new HashSet<Hz>(), seenErr = new HashSet<Hz>();
        readonly HashSet<int> dashSeen = new HashSet<int>(), dashErr = new HashSet<int>();
        float brClock; int brAct;

        void Decide(ref bool wantAttack)
        {
            if (VerifyMode) { ProbeStep(ref wantAttack); return; }
            switch (prof.policy)
            {
                case PlayerPolicy.Idle: pCrouch = false; break;
                case PlayerPolicy.CrouchSpam: pCrouch = true; break;
                case PlayerPolicy.JumpSpam: Jump(); break;
                case PlayerPolicy.DashSpam: if (pDashCd <= 0) Dash(rng.NextDouble() < 0.5 ? 1 : -1); break;
                case PlayerPolicy.Random:
                    if (rng.NextDouble() < S.dt / 0.3)
                    {
                        int r = rng.Next(6);
                        moveDir = r == 0 ? -1 : r == 1 ? 1 : 0; pCrouch = r == 2; if (r == 3) Jump(); if (r == 4) Dash(rng.NextDouble() < 0.5 ? 1 : -1);
                    }
                    pMoveX = moveDir;
                    break;
                case PlayerPolicy.Runner:
                    wantAttack = false;
                    pMoveX = Math.Sign(px - bx); if (pMoveX == 0) pMoveX = 1;
                    if ((px < 1f && pMoveX < 0) || (px > def.arena - 1f && pMoveX > 0)) { if (Dist < 3f) Dash(-pMoveX); pMoveX = 0; }
                    break;
                case PlayerPolicy.Corner:
                    {
                        // 보스에게서 먼 쪽 벽에 붙어 숙이고, 닿으면 때린다
                        float wall = bx > def.arena / 2f ? 0.4f : def.arena - 0.4f;
                        if (Math.Abs(px - wall) > 0.3f) { pMoveX = Math.Sign(wall - px); pCrouch = false; }
                        else pCrouch = true;
                        break;
                    }
                case PlayerPolicy.Skilled: Skilled(ref wantAttack, false); break;
                case PlayerPolicy.Aggressive: Skilled(ref wantAttack, true); break;
                case PlayerPolicy.BestResponse: BestResponse(ref wantAttack); break;
            }
        }

        /// <summary>
        /// 숙련자: 예고가 보이고 반응 시간(react) 뒤 그 공격에 맞는 회피를 한다 (공격마다 error 확률로 실수). 위협이 없거나 보스가 빈틈이면 다가가 때린다.
        /// 공격적인 플레이어: 늘 붙어서 때리며 피할 때 점프만 쓴다 (움직여 피하지 않는다).
        /// </summary>
        void Skilled(ref bool wantAttack, bool aggressive)
        {
            pCrouch = t < crouchUntil;
            // 피하는 중 벽에 닿으면 방향을 바꿔 계속 움직인다
            if (t < moveUntil && ((moveDir > 0 && px > def.arena - 1.0f) || (moveDir < 0 && px < 1.0f))) moveDir = -moveDir;
            if (t < moveUntil) pMoveX = moveDir;
            if (jumpAt >= 0 && t >= jumpAt) { Jump(); jumpAt = -1; }
            bool threat = false;
            foreach (var h in hz)
            {
                if (h.done || t < h.tele + prof.react) continue;
                if (h.kind == "wave" && t >= h.fire && !seenErr.Contains(h) && !h.hit) { float wx = h.x + h.dir * h.speed * (t - h.fire); if (Math.Abs(wx - px) < h.speed * 0.14f + 0.4f && (px - wx) * h.dir > -0.3f) Jump(); }
                if (seen.Contains(h)) { if (t < h.fire + 0.2f && !seenErr.Contains(h)) threat = true; continue; }
                seen.Add(h);
                if (rng.NextDouble() < prof.error) { seenErr.Add(h); continue; }
                threat = true;
                float toFire = Math.Max(0, h.fire - t);
                switch (h.kind)
                {
                    case "band":
                        if (h.anchored) { if (toFire >= 0.3f) vertUntil = h.end; break; }
                        if (h.lo >= S.crouchHeight + 0.01f) crouchUntil = Math.Max(crouchUntil, h.end + 0.1f);
                        else if (h.lo < S.standHeight) jumpAt = Math.Max(t, h.fire - 0.12f);
                        break;
                    case "zone": case "melee":
                        {
                            float c = h.x, half = h.kind == "melee" ? h.w : h.w / 2f + BodyHalf;
                            float need = half + 0.35f - Math.Abs(px - c);
                            if (need > 0)
                            {
                                bool canJump = Array.IndexOf(h.s.dodge, "jump") >= 0 && h.hi < 1.4f;
                                if (canJump) jumpAt = Math.Max(t, h.fire - 0.1f);
                                else if (aggressive) { if (h.kind == "melee" || need > S.walk * toFire * 0.9f) Dash(px >= c ? 1 : -1); }
                                else if (need > S.walk * toFire * 0.9f) Dash(px >= c ? 1 : -1);
                                else MoveAway(c, toFire + 0.1f);
                            }
                            break;
                        }
                    case "shot":
                        if (!aggressive) MoveAway(bx, Math.Max(0.3f, toFire + 0.6f));
                        else if (!h.ring) jumpAt = Math.Max(t, h.fire + Math.Abs(px - bx) / Math.Max(1f, h.speed) - 0.15f);
                        break;
                }
            }
            // 돌진 (보스 몸): 가까워지면 뛰어넘는다
            if (cur != null && cur.s.kind == "dash" && t - cur.t0 >= prof.react && t - cur.t0 >= cur.windup && Math.Abs(bx - px) < 1.6f && (px - bx) * cur.dir > 0)
            {
                if (dashSeen.Add(cur.id) && rng.NextDouble() < prof.error) dashErr.Add(cur.id);
                if (!dashErr.Contains(cur.id)) Jump();
            }
            if (!aggressive && threat) wantAttack = t >= moveUntil && pGround;
            // 다가가기: 회피 중이 아니고, 한 걸음 앞이 보이는 위협(기둥, 근접, 돌진) 안이 아니면 보스 쪽으로 (공격적인 플레이어는 늘)
            bool busy = t < moveUntil || t < crouchUntil || jumpAt >= 0 || !pGround;
            if ((aggressive || (!busy && !StepIntoDanger(Math.Sign(bx - px)))) && t >= moveUntil && Dist > S.playerReach * 0.8f) pMoveX = Math.Sign(bx - px);
        }

        bool StepIntoDanger(float dir)
        {
            float nx = px + dir * 0.6f;
            foreach (var h in hz)
            {
                if (h.done || seenErr.Contains(h) || t < h.tele + prof.react || t > h.fire + 0.15f) continue;
                if (h.kind == "zone" && Math.Abs(nx - h.x) < h.w / 2f + BodyHalf + 0.2f) return true;
                if (h.kind == "melee" && Math.Abs(nx - h.x) < h.w + 0.2f) return true;
            }
            if (cur != null && (cur.s.kind == "dash" || cur.s.kind == "feint") && Math.Abs(nx - bx) < 2.5f) return true;
            return false;
        }

        /// <summary>위협 중심(from)에서 비켜선다. 위협이 루 자리에 떨어지면(가운데가 거의 같으면) 보스 쪽으로 비켜 공격을 이어 간다 (보스에 바짝 붙어 있으면 반대쪽).</summary>
        void MoveAway(float from, float seconds)
        {
            if (Math.Abs(px - from) < 0.5f) moveDir = Dist > 2.2f ? Math.Sign(bx - px) : -Math.Sign(bx - px);
            else moveDir = px >= from ? 1 : -1;
            if (moveDir == 0) moveDir = 1;
            if ((moveDir > 0 && px > def.arena - 1.2f) || (moveDir < 0 && px < 1.2f)) moveDir = -moveDir;
            moveUntil = t + Math.Max(0.15f, seconds);
        }

        // ------------------------------------------------------------------ 최선 대응 플레이어 (MLP)
        public const int BrInputs = 20, BrActions = 8;
        readonly float[] brIn = new float[BrInputs];

        /// <summary>최선 대응 플레이어의 관측 (반응 시간 뒤에야 예고가 보인다): 거리, 위치, 높이, 상태, 가장 가까운 보이는 위협 (종류, 남은 시간, 상대 위치, 띠 높이).</summary>
        float[] BrObs()
        {
            Array.Clear(brIn, 0, BrInputs);
            float dx = bx - px;
            brIn[0] = Math.Max(-1, Math.Min(1, dx / 12f)); brIn[1] = Math.Min(1, Math.Abs(dx) / 12f); brIn[2] = px / def.arena; brIn[3] = bx / def.arena; brIn[4] = py / 3f;
            brIn[5] = pGround ? 1 : 0; brIn[6] = pDashCd <= 0 ? 1 : 0; brIn[7] = pHp / PlayerMaxHp; brIn[8] = bHp / Math.Max(1, def.hp); brIn[9] = stun > 0 && cur == null ? 1 : 0;
            Hz best = null; float bestT = 99;
            foreach (var h in hz) { if (h.done || t < h.tele + prof.react) continue; float tf = h.fire - t; if (h.kind == "wave" || h.kind == "shot") tf = Math.Max(0, tf); if (tf < bestT && tf > -0.3f) { bestT = tf; best = h; } }
            if (best != null)
            {
                int k = best.kind == "zone" ? 0 : best.kind == "band" ? 1 : best.kind == "wave" ? 2 : best.kind == "shot" ? 3 : 4;
                brIn[10 + k] = 1; brIn[15] = Math.Max(-0.2f, Math.Min(1.5f, bestT)) / 1.5f;
                float hx = best.kind == "wave" && t >= best.fire ? best.x + best.dir * best.speed * (t - best.fire) : best.kind == "band" || float.IsNaN(best.x) ? px : best.x;
                brIn[16] = Math.Max(-1, Math.Min(1, (hx - px) / 6f)); brIn[17] = best.lo / 2f; brIn[18] = Math.Min(3, best.hi) / 3f;
            }
            brIn[19] = cur != null && cur.s.kind == "dash" && t - cur.t0 >= prof.react ? 1 : 0;
            return brIn;
        }

        void BestResponse(ref bool wantAttack)
        {
            if (prof.net == null) { Skilled(ref wantAttack, false); return; }
            brClock -= S.dt;
            if (brClock <= 0) { brClock = 0.1f; brAct = prof.net.Argmax(BrObs(), null); }
            pCrouch = false;
            switch (brAct)
            {
                case 1: pMoveX = -1; break;
                case 2: pMoveX = 1; break;
                case 3: pCrouch = true; break;
                case 4: Jump(); break;
                case 5: Dash(-1); break;
                case 6: Dash(1); break;
                case 7: if (Dist > S.playerReach * 0.8f) pMoveX = Math.Sign(bx - px); break;
            }
        }

        // ------------------------------------------------------------------ 회피 가능 검증 (탐침)
        Probe[] probes; int probeK; Exec probeExec; Probe probeNow = Probe.None; float strafeDir;

        /// <summary>
        /// 검증 모드: 보스가 연계 하나를 쓰고, 탐침 플레이어는 단계마다 정해진 대응(probes[k])을 반응 시간 뒤에 한다 (실수 없음).
        /// 플레이어는 공격하지 않는다. 탄막(ring)은 서 있을 때만 맞는다 (무작위 없음). 맞은 횟수는 VerifyHits.
        /// </summary>
        public float RunVerify(ComboDef cb, Probe[] probeSeq, float playerX, float bossX, float react)
        {
            VerifyMode = true; probes = probeSeq; probeK = 0; px = playerX; bx = bossX; prof.react = react;
            res = new SimResult { timeline = agent.timeline };
            combo = cb; comboId = -1; comboStep = 0; comboNextAt = 0f;
            float dt = S.dt, endAt = -1;
            while (t < 30f)
            {
                if (cur == null && combo != null && t + 1e-4f >= comboNextAt) NextComboStep();
                StepPlayer(dt); StepBoss(dt); StepHazards(dt);
                if (cur == null && combo != null && stun > 0) stun -= dt;
                agent.Tick(dt, Sample());
                t += dt;
                if (cur == null && combo == null && endAt < 0) endAt = t + 0.5f;
                if (endAt >= 0 && t >= endAt && hz.Count == 0) break;
                if (endAt >= 0 && t >= endAt + 6f) break;
            }
            return VerifyHits;
        }

        void ProbeStart(Exec e) { probeExec = e; probeNow = probes != null && probeK < probes.Length ? probes[probeK] : Probe.None; probeK++; strafeDir = 0; }

        void ProbeStep(ref bool wantAttack)
        {
            wantAttack = false; pCrouch = false;
            var e = probeExec;
            if (e == null || probeNow == Probe.None) return;
            if (e.lunging) return;
            float reactAt = e.t0 + prof.react, fire = e.t0 + e.windup, until = e.busyEnd + 0.25f;
            // 탄은 날아오는 시간까지 본다
            if (e.s.kind == "volley" || e.s.kind == "ring" || e.s.kind == "wave") until = Math.Max(until, e.busyEnd + 1.2f);
            if (t < reactAt) return;
            // 무중력 공간 (보안 프로그램): 루 높이에 맞춘 띠는 위아래로 움직여 피한다 (숙련자와 같은 규칙: 남은 예고 0.3초 이상)
            if (e.s.kind == "beam" && e.s.anchor == "player" && (probeNow == Probe.MoveAway || probeNow == Probe.MoveToward) && fire - reactAt >= 0.3f) vertUntil = Math.Max(vertUntil, e.busyEnd);
            float away = px >= bx ? 1 : -1;
            if ((away > 0 && px > def.arena - 1.0f) || (away < 0 && px < 1.0f)) away = -away;
            switch (probeNow)
            {
                case Probe.Crouch: if (t < until) pCrouch = true; break;
                case Probe.JumpNow: Jump(); probeNow = Probe.None; break;
                case Probe.JumpLate:
                    {
                        // 근접형 위협(충격파, 돌진)은 닿기 직전, 나머지는 발동 직전에 뛴다
                        float when = fire - 0.12f;
                        if (e.s.kind == "wave") when = fire + Math.Max(0f, Math.Abs(px - bx) - 0.9f) / Math.Max(1f, e.s.speed) - 0.1f;
                        if (e.s.kind == "dash") when = fire + Math.Max(0f, Math.Abs(px - bx) - 1.4f) / Math.Max(1f, e.s.speed);
                        if (t >= when) { Jump(); probeNow = Probe.None; }
                        break;
                    }
                case Probe.DashAway: if (t >= fire - 0.2f) { Dash(away); probeNow = Probe.None; } break;
                case Probe.DashThrough: if (t >= fire - 0.2f) { Dash(-away); probeNow = Probe.None; } break;
                case Probe.MoveAway: if (t < until) pMoveX = away; break;
                case Probe.MoveToward: if (t < until && Dist > 0.6f) pMoveX = -away; break;
                case Probe.Strafe:
                    // 계속 움직인다: 벽 가까이 가면 방향을 바꾼다 (탄은 움직이는 동안 빗나간다)
                    if (t < until) { if (strafeDir == 0) strafeDir = away; if ((strafeDir > 0 && px > def.arena - 1.0f) || (strafeDir < 0 && px < 1.0f)) strafeDir = -strafeDir; pMoveX = strafeDir; }
                    break;
            }
        }
    }

    // ====================================================================== 6차 표 기반 Q 학습 (v1, 폴백과 비교용)
    /// <summary>표 기반 Q 학습기와 평가 (6차). 시드 고정으로 재현된다. 7차 시뮬레이션 위에서 6차 행동 공간(스킬만)으로 돈다.</summary>
    public class QTrainer
    {
        public readonly BossDef def; readonly BossAIConfig cfg;
        public readonly Dictionary<string, float[]> Q = new Dictionary<string, float[]>();
        public readonly StringBuilder Csv = new StringBuilder("episode,policy,reward,epsilon,skilled_win_rolling,damage_to_player\n");
        public float Progress; public string Status = ""; public int BestEpisode = -1; public float BestSkilledWin = -1;
        public static readonly PlayerPolicy[] Policies = { PlayerPolicy.Idle, PlayerPolicy.CrouchSpam, PlayerPolicy.JumpSpam, PlayerPolicy.DashSpam, PlayerPolicy.Random, PlayerPolicy.Skilled, PlayerPolicy.Runner };

        public QTrainer(BossDef def, BossAIConfig cfg) { this.def = def; this.cfg = cfg; }

        float[] Row(string k) { if (!Q.TryGetValue(k, out var r)) Q[k] = r = new float[def.skills.Count]; return r; }

        class QBrain : IBossBrain
        {
            public QTrainer tr; public float eps; public System.Random rng; public float mix;
            public string Name => "Q";
            public int Decide(BossObs o, BossDef def, bool[] allowed, System.Random r)
            {
                if (rng != null && rng.NextDouble() < eps) return RandomAllowed(allowed, rng);
                var q = tr.Row(o.Key); int best = -1, second = -1;
                for (int i = 0; i < q.Length; i++) { if (!allowed[i]) continue; if (best < 0 || q[i] > q[best]) { second = best; best = i; } else if (second < 0 || q[i] > q[second]) second = i; }
                if (best < 0) return -1;
                return second >= 0 && r.NextDouble() < mix ? second : best;
            }
        }

        static int RandomAllowed(bool[] a, System.Random rng) { int n = 0; foreach (var x in a) if (x) n++; if (n == 0) return -1; int k = rng.Next(n); for (int i = 0; i < a.Length; i++) if (a[i] && k-- == 0) return i; return -1; }

        public void Train(Func<bool> cancel = null)
        {
            var T = cfg.train; var rng = new System.Random(T.seed);
            Dictionary<string, float[]> best = null; float bestGap = 9f; float win = 0.65f;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int ep = 0; ep < T.episodes; ep++)
            {
                if (cancel != null && cancel()) break;
                if (sw.Elapsed.TotalSeconds > T.maxSeconds) { Status = "시간 제한으로 " + ep + " 에피소드에서 멈춤"; break; }
                var pol = Policies[ep % Policies.Length];
                if (ep % T.fairEvalEvery == 0 && ep > 0)
                {
                    float wr = (float)SkilledWinRate(), mid = (cfg.sim.skilledWinLow + cfg.sim.skilledWinHigh) / 2f; win = wr;
                    if (ep >= T.epsilonDecayEpisodes / 2 && wr >= cfg.sim.skilledWinLow && wr <= cfg.sim.skilledWinHigh && Math.Abs(wr - mid) < bestGap)
                    {
                        bestGap = Math.Abs(wr - mid); BestEpisode = ep; BestSkilledWin = wr;
                        best = new Dictionary<string, float[]>(); foreach (var kv in Q) best[kv.Key] = (float[])kv.Value.Clone();
                    }
                }
                float eps = T.epsilonEnd + (T.epsilonStart - T.epsilonEnd) * Math.Max(0f, 1f - ep / (float)Math.Max(1, T.epsilonDecayEpisodes));
                float scale = pol == PlayerPolicy.Skilled ? (win < cfg.sim.skilledWinLow ? -T.fairPenalty : win > cfg.sim.skilledWinHigh ? 1.5f : 1f) : 1f;
                var sim = new BossSim(def, cfg, pol, new System.Random(rng.Next()));
                var brain = new QBrain { tr = this, eps = eps, rng = rng, mix = 0 };
                string ps = null; int pa = -1; float total = 0;
                var r = sim.Run(new V1Policy(brain), rng, (inp, a, mask, dmg) =>
                {
                    var o = sim.agent.ObsV1(inp.distance, inp.p, inp.bossX, inp.hpFrac); string k = o.Key;
                    float rew = dmg * (dmg > 0 ? scale : 1f) / 10f;
                    if (pa >= 0) { var q = Row(ps); var q2 = Row(k); float mx = 0; bool any = false; foreach (var v in q2) { if (!any || v > mx) mx = v; any = true; } q[pa] += T.learningRate * (rew + T.discount * mx - q[pa]); total += rew; }
                    if (a >= 0 && a < def.skills.Count) { ps = k; pa = a; }
                });
                Csv.Append(ep).Append(',').Append(pol).Append(',').Append(total.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                   .Append(eps.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(win.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                   .Append(r.damageToPlayer.ToString("0", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
                Progress = (ep + 1) / (float)T.episodes;
            }
            if (best != null) { Q.Clear(); foreach (var kv in best) Q[kv.Key] = kv.Value; }
            if (string.IsNullOrEmpty(Status)) Status = "완료 " + sw.Elapsed.TotalSeconds.ToString("0.0") + "초";
            Status += best != null ? " (구간 안 가치표: " + BestEpisode + " 에피소드, 숙련자 승률 " + BestSkilledWin.ToString("0.00") + ")" : " (구간 안 시점 없음: 마지막 가치표)";
        }

        int EvalPer => Math.Max(10, cfg.train.evalEpisodes / Policies.Length);

        IBossPolicy Greedy() => new V1Policy(new QBrain { tr = this, eps = 0, rng = null, mix = cfg.learnedMix });

        double SkilledWinRate()
        {
            var rl = new System.Random(cfg.train.seed + 7 + (int)PlayerPolicy.Skilled); int w = 0, per = EvalPer;
            for (int i = 0; i < per; i++) { var sb = new BossSim(def, cfg, PlayerPolicy.Skilled, new System.Random(cfg.train.seed * 3 + i)); if (sb.Run(Greedy(), rl).playerWin) w++; }
            return w / (double)per;
        }

        public (double learned, double scripted) HoldoutSkilled(int n = 120)
        {
            var rl = new System.Random(cfg.train.seed + 4242); var rs = new System.Random(cfg.train.seed + 4343); var sc = new V1Policy(new ScriptedBrain()); int wl = 0, ws = 0;
            for (int i = 0; i < n; i++)
            {
                if (new BossSim(def, cfg, PlayerPolicy.Skilled, new System.Random(cfg.train.seed * 7 + 50000 + i)).Run(Greedy(), rl).playerWin) wl++;
                if (new BossSim(def, cfg, PlayerPolicy.Skilled, new System.Random(cfg.train.seed * 7 + 50000 + i)).Run(sc, rs).playerWin) ws++;
            }
            return (wl / (double)n, ws / (double)n);
        }

        public Dictionary<PlayerPolicy, (SimStats scripted, SimStats learned)> Evaluate()
        {
            var outp = new Dictionary<PlayerPolicy, (SimStats, SimStats)>();
            int per = EvalPer;
            var scripted = new V1Policy(new ScriptedBrain());
            foreach (var pol in Policies)
            {
                var a = new SimStats(); var b = new SimStats();
                var rs = new System.Random(cfg.train.seed + 7 + (int)pol); var rl = new System.Random(cfg.train.seed + 7 + (int)pol);
                for (int i = 0; i < per; i++)
                {
                    a.Add(new BossSim(def, cfg, pol, new System.Random(cfg.train.seed * 3 + i)).Run(scripted, rs));
                    b.Add(new BossSim(def, cfg, pol, new System.Random(cfg.train.seed * 3 + i)).Run(Greedy(), rl));
                }
                outp[pol] = (a, b);
            }
            return outp;
        }

        public PolicyFile ToPolicy(string when)
        {
            var p = new PolicyFile { boss = def.id, actions = def.skills.ConvertAll(s => s.id).ToArray(), episodes = cfg.train.episodes, seed = cfg.train.seed, trainedAt = when };
            var keys = new List<string>(Q.Keys); keys.Sort(StringComparer.Ordinal);
            foreach (var k in keys) p.rows.Add(new PolicyRow { state = k, q = Q[k] });
            return p;
        }
    }

    public class SimStats
    {
        public int n, playerWins, bossWins, attacks, whiffs; public double dmgToPlayer, dmgToBoss;
        public readonly Dictionary<string, double> bySkill = new Dictionary<string, double>();
        public readonly BossMetrics metrics = new BossMetrics();
        public void Add(SimResult r) { foreach (var kv in r.damageBySkill) { bySkill.TryGetValue(kv.Key, out var v); bySkill[kv.Key] = v + kv.Value; } n++; if (r.playerWin) playerWins++; if (r.bossWin) bossWins++; dmgToPlayer += r.damageToPlayer; dmgToBoss += r.damageToBoss; attacks += r.attacks; whiffs += r.whiffs; if (r.timeline != null) metrics.Add(r.timeline); }
        public double WinRate => n > 0 ? playerWins / (double)n : 0;
        public double AvgDmg => n > 0 ? dmgToPlayer / n : 0;
        public double WhiffRate => attacks > 0 ? whiffs / (double)attacks : 0;
    }
}
