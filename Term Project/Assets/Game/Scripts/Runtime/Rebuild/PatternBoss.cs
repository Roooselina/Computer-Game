using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-25 스토리 재구성 단계 3: Notes 패턴 보스의 공용 바탕.
    /// 공격은 코루틴 하나씩 (돌진, 바닥에서 솟음, 위에서 떨어짐, 탄 발사, 수평 빔, 바닥 충격파). 모두 준비 표시(색 띠) 뒤에 판정한다.
    /// 시간은 Hazard.Dt 를 써서 대화, 메뉴, 컷신 중에는 멈춘다. 판정은 루의 몸 상자(발에서 키 높이까지)와 겹치는지로 본다.
    /// 2026-11-28 7차: AI 는 BossAI.BossAgent (시뮬레이션과 같은 마스크, 관측, 공정성 코드) 와 두뇌(IBossPolicy) 로 돈다.
    /// 템포 v1 (6차 데이터): 6차와 같은 순서 (쉬는 시간, 회복, 간격, 결정). 템포 v2: 결정 주기마다 고르고, 회복 중 캔슬 구간에서 후속 스킬이나 이동으로 넘어가며, 연계 매크로를 쓴다.
    /// </summary>
    public abstract class PatternBoss : BossBase
    {
        public float floorY;
        /// <summary>공격 피해 배율 (라크리모사 스피커 등).</summary>
        public float damageScale = 1f;
        Coroutine loop;
        public string LastAttack { get; protected set; }
        public int AttacksDone { get; protected set; }

        // ------------------------------------------------------------ 보스 AI (2026-11-28 6차 8번, 7차)
        /// <summary>boss_ai.json 의 보스 id. 비어 있으면 AI 없이 NextAttack (예전 순서) 을 쓴다.</summary>
        protected virtual string AIId => null;
        protected BossAI.BossDef aiDef;
        BossAI.IBossPolicy brain; BossAI.BossAgent agent; System.Random aiRng;
        public string BrainName => brain != null ? brain.Name : "없음";
        public string BrainNote { get; private set; } = "";
        public BossAI.BossTimeline Timeline { get; private set; } = new BossAI.BossTimeline();
        public BossAI.BossPhaseKind PhaseNow { get; private set; } = BossAI.BossPhaseKind.Start;
        /// <summary>지금 실행 중인 스킬 (없으면 null) 과 시작 시각 (보스 시계), 검수 봇과 기록용.</summary>
        public BossAI.SkillDef CurrentSkill { get; private set; }
        public float SkillStartedAt { get; private set; }
        public float AIClock => agent != null ? agent.now : 0f;
        public BossAI.BossDef AIDef => aiDef;
        public BossAI.BossAgent Agent => agent;
        public IReadOnlyList<GameObject> Telegraphs => tele;
        public void ResetTimeline() { Timeline = new BossAI.BossTimeline(); }
        /// <summary>연계 후속 공격 신호(번쩍임) 횟수 (테스트용).</summary>
        public int FollowCues { get; private set; }
        BossAI.TempoDef Tempo => agent != null ? agent.T : null;
        /// <summary>스킬 사용 기록 (테스트, 보고용): 보스 id, 스킬, 예고 시간, 시각, 연계 정보.</summary>
        public static readonly List<string> SkillLog = new List<string>();
        public static int SkillsUsed;
        /// <summary>테스트용: 다음 공격을 이 스킬로 강제한다 (빔 판정 시험 등).</summary>
        public string ForceSkill;
        /// <summary>테스트용: true 면 공격 순환을 멈춘다 (직접 부른 공격만).</summary>
        public bool HoldLoop;
        /// <summary>테스트용: 다음 결정을 이 연계 매크로로 (마스크가 허락할 때, 즉 검증 통과와 쿨다운 끝).</summary>
        public string ForceCombo;

        protected BossAI.SkillDef Sk(string id) { var s = aiDef != null ? aiDef.Skill(id) : null; return s ?? new BossAI.SkillDef { id = id, windup = 0.8f, active = 0.5f, damage = 8, count = 1, width = 1.4f }; }

        /// <summary>단계가 바뀌면 (아우렐리우스) 그 단계의 데이터와 두뇌로 다시 만든다. 모드에 따라 데이터(v1, v2)와 두뇌가 정해진다 (BrainFactory).</summary>
        protected void SetupAI(string id)
        {
            if (string.IsNullOrEmpty(id)) { aiDef = null; brain = null; agent = null; return; }
            var made = BossAI.BrainFactory.Create(id, out var note);
            BrainNote = note;
            if (made.def == null) { aiDef = null; brain = null; agent = null; return; }
            aiDef = made.def; brain = made.policy; agent = made.agent;
            aiRng = new System.Random(id.GetHashCode() ^ (int)(Time.realtimeSinceStartup * 1000));
            Timeline = new BossAI.BossTimeline();
        }

        float LuDistance => P != null ? Mathf.Abs(P.transform.position.x - transform.position.x) : 99f;
        protected bool InCutscene => Cutscene.Running || (P != null && P.ScriptControl) || Hazard.Paused;

        BossAI.PlayerSample LuSample()
        {
            var p = P; var s = new BossAI.PlayerSample();
            if (p == null) return s;
            s.x = p.transform.position.x; s.y = p.transform.position.y; s.vx = p.Velocity.x; s.vy = p.Velocity.y; s.facing = p.Facing;
            s.grounded = p.Grounded; s.crouch = p.Crouching; s.dash = p.Dodging; s.hurt = p.Invulnerable && !p.Dodging && !p.ScriptControl;
            return s;
        }

        BossAI.DecideInput Input() => new BossAI.DecideInput { p = LuSample(), bossX = transform.position.x, bossY = floorY, hpFrac = hp / (float)Mathf.Max(1, BarMax), distance = LuDistance };

        /// <summary>두뇌에게 한 번 묻는다 (마스크는 시뮬레이션과 같은 BossAgent.Mask). -1 이면 대기.</summary>
        int Decide(out bool[] mask)
        {
            mask = agent.Mask(LuDistance, InCutscene);
            int a = -1;
            try
            {
                BossAI.FairnessGuard.CountDecision();
                if (!string.IsNullOrEmpty(ForceSkill)) { a = aiDef.IndexOf(ForceSkill); ForceSkill = null; if (a >= 0) mask[a] = true; }
                else
                {
                    // 강제 연계: 마스크가 허락하면 그것을, 아니면 평소 두뇌 (다가가기 같은 행동으로 조건을 만든다)
                    int ci = string.IsNullOrEmpty(ForceCombo) ? -1 : aiDef.combos.FindIndex(c => c.id == ForceCombo);
                    if (ci >= 0 && mask[agent.N + ci]) { a = agent.N + ci; ForceCombo = null; }
                    else
                    {
                        // 기다리는 동안은 이동만 (공격으로 연계 스킬의 쿨다운을 다시 쓰지 않게)
                        if (ci >= 0) for (int i = 0; i < agent.WaitAction; i++) if (i >= agent.N || aiDef.skills[i].IsAttack) mask[i] = false;
                        a = brain.Act(agent, Input(), mask, aiRng);
                        if (ci < 0 && (a < 0 || a == agent.WaitAction) && stun <= 0f)
                            a = ChooseActionDuringWait(a, mask);
                    }
                }
            }
            catch (System.Exception e) { BossAI.FairnessGuard.CountException(); Debug.LogException(e); a = -1; }
            if (a >= 0 && a < agent.WaitAction && !mask[a]) a = -1;
            return a;
        }

        /// <summary>6차(v1) 한 번: 공정성 간격을 기다린 뒤 두뇌가 고른 스킬을 실행한다 (고를 것이 없으면 decisionPeriod 대기).</summary>
        IEnumerator AIStepV1()
        {
            PhaseNow = BossAI.BossPhaseKind.Gap;
            while (Active && agent.guard.GapLeft(agent.now) > 0) yield return null;
            PhaseNow = BossAI.BossPhaseKind.Cutscene;
            while (Active && InCutscene) yield return null;
            if (!Active) yield break;
            PhaseNow = BossAI.BossPhaseKind.Decide;
            int a = Decide(out _);
            if (a >= 0 && a < agent.N) { yield return ExecSkill(a, false, aiDef.skills[a].windup, -1, 0); yield break; }
            if (a >= agent.N && a < agent.WaitAction) { yield return ExecCombo(a - agent.N); yield break; }
            yield return Wait(Tempo.decisionPeriod);
        }

        /// <summary>
        /// 7차(v2) 한 번. 회복 중이고 후속 스킬 창이 열려 있으면 캔슬 구간부터 결정 주기마다 후속 스킬이나 이동을 고를 수 있다 (고르면 회복을 끊는다).
        /// 그 밖에는 결정 주기마다 고른다: 스킬, 연계 매크로, 대기. 최소 간격이 남아 있으면 마스크가 공격만 가린다 (이동, 대기는 된다).
        /// </summary>
        IEnumerator AIStepV2()
        {
            if (stun > 0)
            {
                PhaseNow = BossAI.BossPhaseKind.Stun;
                Anim(View != null && View.HasState("Dizzy") ? "Dizzy" : "Idle");
                while (stun > 0 && Active)
                {
                    if (!InCutscene && agent.ChainOpen && agent.now >= agent.ChainReadyAt)
                    {
                        int c = Decide(out _);
                        if (c >= 0 && c < agent.N)
                        {
                            stun = 0;
                            bool follow = aiDef.skills[c].IsAttack;
                            yield return ExecSkill(c, follow, aiDef.skills[c].windup, -1, 0);
                            yield break;
                        }
                        yield return Wait(Tempo.decisionPeriod, true);
                        continue;
                    }
                    stun -= Hazard.Dt; yield return null;
                }
                stun = 0;
                yield break;
            }
            if (InCutscene) { PhaseNow = BossAI.BossPhaseKind.Cutscene; yield return null; yield break; }
            var defensiveMove = ChooseDefensiveMove();
            if (defensiveMove != null)
            {
                PhaseNow = BossAI.BossPhaseKind.Move;
                yield return defensiveMove;
                yield break;
            }
            int a = Decide(out _);
            // 회복이 없는 스킬 뒤에도 후속 스킬 창이 열린다: 그 창에서 고른 공격은 후속 공격 (연계 안 간격). 시뮬레이션과 같은 규칙 (BossSim.Run v2)
            if (a >= 0 && a < agent.N) { bool follow = agent.ChainOpen && aiDef.skills[a].IsAttack; yield return ExecSkill(a, follow, aiDef.skills[a].windup, -1, 0); yield break; }
            if (a >= agent.N && a < agent.WaitAction) { yield return ExecCombo(a - agent.N); yield break; }
            bool chose = a == agent.WaitAction || (a < 0 && brain is BossAI.LearnedV2Policy);
            float gapLeft = Mathf.Max(0f, agent.F.minGap - (agent.now - agent.lastEnd));
            PhaseNow = chose ? BossAI.BossPhaseKind.Wait : gapLeft > 0 ? BossAI.BossPhaseKind.Gap : BossAI.BossPhaseKind.Decide;
            yield return Wait(chose ? Tempo.waitAction : Tempo.decisionPeriod);
        }

        protected virtual IEnumerator ChooseDefensiveMove() => null;
        protected virtual int ChooseActionDuringWait(int action, bool[] allowed) => action;

        /// <summary>스킬 하나 실행 (공정성 검사, 쿨다운, 기록, 후속 공격 신호). windup 이 데이터 값과 다르면 그 예고 시간으로 실행한다 (연계 후속 단계).</summary>
        IEnumerator ExecSkill(int i, bool followUp, float windup, int combo, int step)
        {
            var sk = aiDef.skills[i];
            if (!agent.guard.Check(aiDef, i, agent.now, InCutscene, "game", followUp, windup)) { yield return Wait(Tempo.decisionPeriod); yield break; }
            var run = Mathf.Abs(windup - sk.windup) > 1e-4f ? sk.WithWindup(windup) : sk;
            agent.Started(i, followUp);
            SkillsUsed++;
            SkillLog.Add(aiDef.id + " " + sk.id + " windup=" + windup.ToString("0.00") + " t=" + agent.now.ToString("0.00") + (followUp ? " follow" : "") + (combo >= 0 ? " combo=" + aiDef.combos[combo].id + ":" + step : ""));
            if (followUp && sk.IsAttack) FollowCue();
            PhaseNow = sk.IsAttack ? BossAI.BossPhaseKind.Attack : BossAI.BossPhaseKind.Move;
            CurrentSkill = run; SkillStartedAt = agent.now;
            SoundDirector.Fire("code:boss:" + aiDef.id + "." + sk.id);   // 2026-11-30 사운드 설정: 스킬 시작 (예고 표시 시작)
            Timeline.Start(agent.now, i, sk, combo, step, followUp, aiDef.InAttackRange(LuDistance), LuDistance);
            stun = 0;
            yield return RunSkill(run);
            Timeline.End(); CurrentSkill = null;
            PhaseNow = BossAI.BossPhaseKind.Decide;
            agent.Ended(i, stun, Tempo.v2 && combo < 0);
        }

        /// <summary>연계 매크로: 단계마다 (link, 연계 안 간격, 캔슬 구간 중 긴 것) 을 기다리고 다음 스킬을 후속 예고 시간으로 쓴다. 시뮬레이션과 같은 식 (BossSim.StepWindup, ComboDelay).</summary>
        IEnumerator ExecCombo(int c)
        {
            var cb = aiDef.combos[c];
            BossAI.SkillDef prev = null;
            for (int k = 0; k < cb.steps.Count && Active; k++)
            {
                var st = cb.steps[k];
                int si = aiDef.IndexOf(st.skill); if (si < 0) yield break;
                var s = aiDef.skills[si];
                if (prev != null)
                {
                    float delay = BossAI.BossSim.ComboDelay(agent.F, prev, st, stun);
                    PhaseNow = stun > 0 ? BossAI.BossPhaseKind.Stun : BossAI.BossPhaseKind.Gap;
                    for (float t = 0; t < delay && Active; t += Hazard.Dt) { if (stun > 0) stun -= Hazard.Dt; yield return null; }
                    stun = 0;
                    while (Active && InCutscene) { PhaseNow = BossAI.BossPhaseKind.Cutscene; yield return null; }
                }
                float w = BossAI.BossSim.StepWindup(agent.F, s, st, k > 0);
                yield return ExecSkill(si, k > 0, w, c, k);
                prev = s;
            }
        }

        /// <summary>연계 후속 공격 신호: 짧은 번쩍임과 불꽃 (플레이어가 다음 공격이 이어진다는 것을 읽을 수 있게). 그림이 없어 기존 효과를 쓴다.</summary>
        protected virtual void FollowCue()
        {
            FollowCues++;
            if (View != null) View.Flash(new Color(1f, 1f, 0.55f), 0.15f);
            Fx.Spawn("Spark", Center + Vector2.up * (bodyHeight * 0.5f), false, 32, 0.45f);
            Sfx.Play("sfx_spark_small", 0.45f, 1.7f);
        }

        /// <summary>스킬 실행 (보스별). 기본은 이동 스킬만 처리한다.</summary>
        protected virtual IEnumerator RunSkill(BossAI.SkillDef s)
        {
            if (s.IsMove) yield return MoveSkill(s);
        }

        /// <summary>스킬 뒤 회복 (데이터 selfStun, selfStunChance).</summary>
        protected void SelfStun(BossAI.SkillDef s, float extra = 0f)
        {
            if (s.selfStun <= 0) return;
            if (s.selfStunChance < 1f && Random.value >= s.selfStunChance) return;
            Stun(s.selfStun + extra);
        }

        /// <summary>7차 v2 데이터에서 쓰는 공격 뒤 묶임 시간 (탄 0.2초 등). v1 은 0 (6차 게임과 같음).</summary>
        protected float TailOf(BossAI.SkillDef s) => Tempo != null && Tempo.v2 ? Mathf.Max(0f, s.Tail) : 0f;
        protected bool V2 => Tempo != null && Tempo.v2;

        /// <summary>이동 스킬: speed 가 양수면 루 쪽으로, 음수면 멀어지게 active 초 동안.</summary>
        protected IEnumerator MoveSkill(BossAI.SkillDef s)
        {
            LastAttack = s.id;
            int dir = (int)Mathf.Sign(s.speed) * (DxToLu >= 0 ? 1 : -1);
            if (View != null) View.Face(dir);
            Anim(Mathf.Abs(s.speed) > 6f && View != null && View.HasState("Dash") ? "Dash" : "Walk");
            for (float k = 0; k < s.active && Active; k += Hazard.Dt)
            {
                StepX(dir * Mathf.Abs(s.speed), Hazard.Dt);
                if (transform.position.x <= arenaMin + 0.05f || transform.position.x >= arenaMax - 0.05f) break;
                yield return null;
            }
            Anim("Idle");
            FaceLu();
        }

        /// <summary>근접 스킬 전에 루 앞까지 붙는다 (피해 없음, 최대 0.5초). 7차 v2 의 붙기 속도(lunge).</summary>
        protected IEnumerator Lunge(float speed, float stopAt = 1.4f)
        {
            int dir = DxToLu >= 0 ? 1 : -1;
            if (View != null) View.Face(dir);
            Anim(View != null && View.HasState("Dash") ? "Dash" : "Walk");
            for (float k = 0; k < 0.5f && Active && Mathf.Abs(DxToLu) > stopAt; k += Hazard.Dt) { StepX(dir * speed, Hazard.Dt); yield return null; }
            Anim("Idle"); FaceLu();
        }

        /// <summary>예고 없이 쏘던 공격(탄)을 위한 짧은 예고: 깜빡임 (공정성 최소 예고).</summary>
        protected IEnumerator Warn(float t, Color c)
        {
            for (float k = 0; k < t && Active; k += Hazard.Dt) { Blink(c, 12f); yield return null; }
            White();
        }

        public override void Activate()
        {
            base.Activate();
            if (!string.IsNullOrEmpty(AIId)) SoundDirector.Fire("code:boss_start:" + AIId);   // 2026-11-30 사운드 설정: 전투 시작
            if (loop != null) StopCoroutine(loop);
            loop = StartCoroutine(Loop());
        }

        public override void Stop()
        {
            base.Stop();
            if (loop != null) StopCoroutine(loop);
            loop = null;
            StopAllCoroutines();
        }

        IEnumerator Loop()
        {
            PhaseNow = BossAI.BossPhaseKind.Start;
            if (aiDef == null && !string.IsNullOrEmpty(AIId)) SetupAI(AIId);
            yield return Wait(Tempo != null ? Tempo.startDelay : 1.0f);
            while (Active && !Defeated)
            {
                if (HoldLoop && string.IsNullOrEmpty(ForceSkill)) { yield return null; continue; }
                if (aiDef == null)
                {
                    if (stun > 0) { yield return Stunned(); continue; }
                    FaceLu();
                    yield return NextAttack();
                    AttacksDone++;
                    ClearTele();
                    if (!Active) yield break;
                    yield return Wait(RestTime());
                    continue;
                }
                if (Tempo.v2)
                {
                    FaceLu();
                    yield return AIStepV2();
                    AttacksDone++;
                    if (!Active) yield break;
                    if (Tempo.restTime > 0) { PhaseNow = BossAI.BossPhaseKind.Rest; yield return Wait(RestFromData()); }
                    continue;
                }
                // 6차 순서: 회복 -> 간격 -> 결정 -> 실행 -> 쉬는 시간
                if (stun > 0) { PhaseNow = BossAI.BossPhaseKind.Stun; yield return Stunned(); continue; }
                FaceLu();
                yield return AIStepV1();
                AttacksDone++;
                ClearTele();
                if (!Active) yield break;
                PhaseNow = BossAI.BossPhaseKind.Rest;
                yield return Wait(RestFromData());
            }
        }

        float RestFromData() { var t = Tempo; return t.restTimeMax > t.restTime ? Random.Range(t.restTime, t.restTimeMax) : t.restTime; }

        protected abstract IEnumerator NextAttack();
        protected virtual float RestTime() => 0.8f;

        float lastX;
        protected override void Update()
        {
            base.Update();
            if (stun > 0 && !Active) stun = 0;
            if (Active && agent != null)
            {
                float dt = Hazard.Dt;
                agent.Tick(dt, LuSample());
                if (dt > 0)
                {
                    Timeline.Tick(InCutscene ? BossAI.BossPhaseKind.Cutscene : PhaseNow, dt, aiDef.InAttackRange(LuDistance));
                    if (PhaseNow == BossAI.BossPhaseKind.Move) { Timeline.moveDistance += Mathf.Abs(transform.position.x - lastX); Timeline.moveTime += dt; }
                }
            }
            lastX = transform.position.x;
        }

        // ------------------------------------------------------------ 시간, 상태
        protected IEnumerator Wait(float t, bool tickStun = false)
        {
            for (float k = 0; k < t;)
            {
                if (!Active) yield break;
                k += Hazard.Dt;
                if (tickStun && stun > 0) stun -= Hazard.Dt;
                yield return null;
            }
        }

        protected IEnumerator Stunned()
        {
            Anim(View != null && View.HasState("Dizzy") ? "Dizzy" : "Idle");
            while (stun > 0 && Active) { stun -= Hazard.Dt; yield return null; }
            stun = 0;
        }

        public void Stun(float t) { stun = Mathf.Max(stun, t); }

        /// <summary>테스트, 검수용: 바로 쓰러뜨린다.</summary>
        public void DebugKill() { if (!Active) return; hp = 0; ClearTele(); BossEndCue(); OnZero(); }
        /// <summary>2026-11-30 사운드 설정: 전투(단계) 끝 신호 code:boss_end:&lt;보스&gt;.</summary>
        protected override void BossEndCue() { if (!string.IsNullOrEmpty(AIId)) SoundDirector.Fire("code:boss_end:" + AIId); }

        protected int Dmg(int d) => Mathf.Max(1, Mathf.RoundToInt(d * damageScale));

        // ------------------------------------------------------------ 판정
        protected Rect LuBody()
        {
            if (P == null) return new Rect(-999, -999, 0, 0);
            Vector2 f = P.transform.position;
            return new Rect(f.x - 0.28f, f.y, 0.56f, P.CurrentHeight);
        }

        /// <summary>2026-11-30 사운드 설정: 공격이 실제로 들어가는 순간 신호 (맞든 안 맞든). code:bosshit:&lt;보스&gt;.&lt;스킬&gt;</summary>
        protected void HitCue() { if (aiDef != null && CurrentSkill != null) SoundDirector.Fire("code:bosshit:" + aiDef.id + "." + CurrentSkill.id); }

        protected bool HitIf(Rect r, int dmg, string kind)
        {
            if (P == null || !r.Overlaps(LuBody())) return false;
            bool hit = P.Hurt(Dmg(dmg), r.center, kind);
            if (hit) Timeline.Damage(Dmg(dmg));
            return hit;
        }

        // ------------------------------------------------------------ 공격 조각
        /// <summary>바닥에서 솟는 공격 (바늘, 전기). 준비 시간 동안 띠를 보여 준 뒤 높이 h 만큼 판정.</summary>
        protected IEnumerator FloorStrike(float x, float w, float windup, float h, int dmg, Color c, string kind = "physical")
        {
            var t = FloorTele(x - w / 2f, x + w / 2f, floorY, c, null, 0.2f);
            yield return Wait(windup);
            if (t != null) Destroy(t);
            Fx.Spawn(kind == "electric" ? "Arc" : "Spark", new Vector2(x, floorY + 0.4f), false, 31, 0.6f);
            if (!SoundDirector.HasCue(aiDef != null && CurrentSkill != null ? "code:bosshit:" + aiDef.id + "." + CurrentSkill.id : "")) Sfx.Play(kind == "electric" ? "sfx_hit_elec" : "sfx_debris", 0.6f, 1.2f);
            HitCue();
            HitIf(new Rect(x - w / 2f, floorY, w, h), dmg, kind);
            yield return Wait(0.15f);
        }

        /// <summary>위에서 떨어지는 공격 (천장 바늘, 검은 손). 기둥 표시 뒤 바닥까지 판정.</summary>
        protected IEnumerator Column(float x, float w, float windup, int dmg, Color c, string kind = "physical", float height = 6f)
        {
            var t = ColumnTele(x, floorY, height, w, c);
            yield return Wait(windup);
            if (t != null) Destroy(t);
            Fx.Spawn("Smoke", new Vector2(x, floorY + 0.3f), false, 31, 0.8f);
            if (!SoundDirector.HasCue(aiDef != null && CurrentSkill != null ? "code:bosshit:" + aiDef.id + "." + CurrentSkill.id : "")) Sfx.Play("sfx_debris", 0.7f, 0.9f);
            HitCue();
            var rig = CameraRig.Main; if (rig != null) rig.Shake(0.08f, 0.15f);
            HitIf(new Rect(x - w / 2f, floorY, w, height), dmg, kind);
            yield return Wait(0.1f);
        }

        /// <summary>부채꼴 탄. dir 은 가운데 방향.</summary>
        protected void Volley(Vector2 from, Vector2 dir, int count, float spreadDeg, float speed, int dmg, Color c, string kind = "physical")
        {
            float baseA = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            for (int i = 0; i < count; i++)
            {
                float a = baseA + (count == 1 ? 0 : Mathf.Lerp(-spreadDeg / 2f, spreadDeg / 2f, i / (float)(count - 1)));
                var v = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * speed;
                EnemyShot.Fire(from, v, Dmg(dmg), kind, 4f, c);
            }
            if (!SoundDirector.HasCue(aiDef != null && CurrentSkill != null ? "code:bosshit:" + aiDef.id + "." + CurrentSkill.id : "")) Sfx.Play("sfx_spark_small", 0.6f, 1.3f);
            HitCue();
        }

        /// <summary>둥근 탄막 한 바퀴.</summary>
        protected void Ring(Vector2 from, int count, float speed, int dmg, Color c, float rotDeg = 0, string kind = "electric")
        {
            for (int i = 0; i < count; i++)
            {
                float a = (rotDeg + 360f * i / count) * Mathf.Deg2Rad;
                EnemyShot.Fire(from, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed, Dmg(dmg), kind, 5f, c);
            }
            if (!SoundDirector.HasCue(aiDef != null && CurrentSkill != null ? "code:bosshit:" + aiDef.id + "." + CurrentSkill.id : "")) Sfx.Play("sfx_spark_small", 0.5f, 1.1f);
            HitCue();
        }

        /// <summary>마지막 빔의 판정 상자와 그림 상자 (테스트용: 둘이 같아야 한다), 예고선 시간, 빔 시간.</summary>
        public static Rect LastBeamHit, LastBeamVisual; public static float LastBeamWarn, LastBeamActive;
        public static int BeamHits;

        /// <summary>
        /// 수평 빔 (높이 y0~y0+h). 2026-11-28 6차 5번: 그림과 판정을 같은 상자(Rect)에서 만든다 (예전 FloorTele 는 위 테두리가 띠 밖으로 0.125h 삐져나왔다).
        /// 예고: 띠 가운데의 얇은 선 (windup 초, 최소 0.6), 그 뒤 dur 초 동안 띠 전체가 빛나며 판정. 판정은 루의 몸 상자(발에서 키 높이)와 띠가 겹치는지.
        /// </summary>
        protected IEnumerator Beam(float y0, float h, float x0, float x1, float windup, float dur, int dmg, Color c, string kind = "electric")
        {
            var rect = new Rect(Mathf.Min(x0, x1), y0, Mathf.Abs(x1 - x0), h);
            LastBeamWarn = windup; LastBeamActive = dur; LastBeamHit = rect;
            var warn = RectTele(new Rect(rect.x, rect.center.y - 0.02f, rect.width, 0.04f), new Color(c.r, c.g, c.b, 0.9f));
            var ghost = RectTele(rect, new Color(c.r, c.g, c.b, 0.12f));
            yield return Wait(windup);
            if (warn != null) Destroy(warn);
            if (ghost != null) Destroy(ghost);
            var beam = RectTele(rect, new Color(c.r, c.g, c.b, 0.85f));
            if (beam != null) { var b = beam.GetComponent<SpriteRenderer>().bounds; LastBeamVisual = new Rect(b.min.x, b.min.y, b.size.x, b.size.y); }
            if (!SoundDirector.HasCue(aiDef != null && CurrentSkill != null ? "code:bosshit:" + aiDef.id + "." + CurrentSkill.id : "")) Sfx.Play("sfx_discharge_big", 0.5f, 1.6f);
            HitCue();
            bool hit = false;
            for (float k = 0; k < dur && Active; k += Hazard.Dt)
            {
                if (!hit) { hit = HitIf(rect, dmg, kind); if (hit) BeamHits++; }
                yield return null;
            }
            if (beam != null) Destroy(beam);
        }

        /// <summary>테두리 없이 정확히 r 만큼만 그리는 표시 상자.</summary>
        protected GameObject RectTele(Rect r, Color c)
        {
            if (g == null || g.Config == null || g.Config.pixel == null) return null;
            var go = new GameObject("BeamRect");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = g.Config.pixel; sr.sortingOrder = 30; sr.color = c;
            float s = g.Config.pixel.bounds.size.x;
            go.transform.position = new Vector3(r.center.x, r.center.y, 0);
            go.transform.localScale = new Vector3(r.width / s, r.height / s, 1);
            tele.Add(go);
            return go;
        }

        /// <summary>바닥을 따라 퍼지는 충격파 (점프로 넘는다).</summary>
        protected IEnumerator GroundWave(float x, int dir, float speed, float dist, int dmg, Color c, string kind = "sonic")
        {
            float travelled = 0;
            var t = FloorTele(x - 0.4f, x + 0.4f, floorY, c, null, 0.7f);
            HitCue();
            bool hit = false;
            while (travelled < dist && Active)
            {
                float step = speed * Hazard.Dt;
                travelled += step; x += dir * step;
                if (t != null) t.transform.position = new Vector3(x, floorY + 0.35f, 0);
                if (!hit) hit = HitIf(new Rect(x - 0.4f, floorY, 0.8f, 0.7f), dmg, kind);
                if (x < arenaMin - 1 || x > arenaMax + 1) break;
                yield return null;
            }
            if (t != null) Destroy(t);
        }

        /// <summary>목표 x 까지 돌진 (부딪히면 피해). 준비 동작 동안 깜빡인다.</summary>
        protected IEnumerator Dash(float targetX, float speed, int dmg, float windup, string anim = "Dash", System.Func<bool> stop = null)
        {
            FaceLu();
            var t = FloorTele(Mathf.Min(transform.position.x, targetX), Mathf.Max(transform.position.x, targetX), floorY, new Color(1f, 0.4f, 0.3f, 0.3f), null, 0.12f);
            for (float k = 0; k < windup && Active; k += Hazard.Dt) { Blink(new Color(1f, 0.7f, 0.5f), 10f); yield return null; }
            White();
            if (t != null) Destroy(t);
            int dir = targetX > transform.position.x ? 1 : -1;
            if (View != null) View.Face(dir);
            Anim(anim);
            if (!SoundDirector.HasCue(aiDef != null && CurrentSkill != null ? "code:bosshit:" + aiDef.id + "." + CurrentSkill.id : "")) Sfx.Play("sfx_dash", 0.8f, 0.9f);
            HitCue();
            bool hit = false;
            while (Active && (dir > 0 ? transform.position.x < targetX : transform.position.x > targetX))
            {
                if (stop != null && stop()) yield break;
                StepX(dir * speed, Hazard.Dt);
                if (!hit) hit = HitIf(new Rect(transform.position.x - BodyWidth / 2f, transform.position.y, BodyWidth, bodyHeight), dmg, "physical");
                if (transform.position.x <= arenaMin + 0.01f || transform.position.x >= arenaMax - 0.01f) break;
                yield return null;
            }
            Anim("Idle");
        }

        protected float ArenaMid => (arenaMin + arenaMax) / 2f;
        protected float LuX => P != null ? P.transform.position.x : ArenaMid;
    }
}
