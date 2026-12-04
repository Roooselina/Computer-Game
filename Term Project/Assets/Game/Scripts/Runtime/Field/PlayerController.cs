using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>Native pixel side-view movement: Space interact/jump, W/S ladder, A/D exit, AA/DD dash.
    /// Dash distance, collision, invulnerability and cooldown use action_tuning.json.</summary>
    public class PlayerController : MonoBehaviour
    {
        public const float Width = 0.56f, Height = 1.3f, CrouchHeight = 0.95f;
        public float maxFall = 18f;

        public Vector2 Velocity;
        public bool Grounded { get; private set; }
        /// <summary>이 아래로 HP 가 줄지 않는다 (Notes Q: 라비엘 전투는 루의 HP 가 1 만 남도록). 0 이 기본.</summary>
        public static int MinHp;
        /// <summary>최종전 UI 간섭 단계: 이동 좌우 반전.</summary>
        public static bool InvertX;
        public bool Climbing { get; private set; }
        public bool Crouching { get; private set; }
        public bool Dodging => dodgeTimer > 0;
        public bool Invulnerable => invulnTimer > 0 || dodgeInvuln > 0 || ScriptControl;
        public bool Carrying;            // 베넬 부축: 느리게, 점프·회피 없음
        public bool Hidden;              // 전선 이동 중 (보이지 않음)
        /// <summary>연출이 위치를 직접 정하는 동안 (잡혀 들어 올려짐 등): 중력·충돌 없이 그 자리에 둔다.</summary>
        [System.NonSerialized] public bool Frozen;
        public int Facing { get; private set; } = 1;
        public CharacterView View;
        public Actor Actor;
        public PlayerSkills Skills { get; private set; }
        /// <summary>스킬 사용 중 이동을 잠깐 멈출 때.</summary>
        [System.NonSerialized] public float ActionLock;

        Game game;
        Ladder ladder;
        float coyote, jumpBuffer;
        Vector2 lastSafe;
        float safeTimer;
        Interactable focus;
        float dodgeTimer, dodgeCd, dodgeInvuln, invulnTimer, stunTimer, stepTimer, ladderLeave;
        int dodgeDir = 1;
        float lastDashInvuln = -99f;
        /// <summary>외부에서 미는 속도 (컨베이어 등). 매 프레임 다시 정해 준다.</summary>
        float pushX; int pushFrame = -10;
        /// <summary>컨베이어처럼 발밑에서 미는 속도. 매 프레임 불러야 유지된다 (이번 또는 직전 프레임 값만 쓴다).</summary>
        public void Push(float vx) { if (pushFrame < Time.frameCount - 1) pushX = 0; if (pushFrame != Time.frameCount) { pushX = 0; pushFrame = Time.frameCount; } pushX += vx; }
        public float PushX => pushFrame >= Time.frameCount - 1 ? pushX : 0f;
        readonly DoubleTapDash dashTap = new DoubleTapDash();
        int dashContextEpoch = -1;
        void OnApplicationFocus(bool focused) { dashTap.Reset(); if (focused) GameInput.LatchAll(); }
        void OnApplicationPause(bool paused) { dashTap.Reset(); }
        void OnDisable() { dashTap.Reset(); StopFootsteps(); }
        bool wasGrounded = true;
        readonly RaycastHit2D[] hits = new RaycastHit2D[8];
        readonly Collider2D[] overlaps = new Collider2D[16];
        ContactFilter2D solidFilter, triggerFilter;
        ActionTuning.PlayerT T => ActionTuning.I.player;

        // 동료가 따라오는 발자취
        public struct Step { public Vector2 pos; public bool climbing; public bool wire; public int facing; }
        public readonly List<Step> Trail = new List<Step>();
        public float TrailLength { get; private set; }
        public System.Action<PowerLine> OnWireTravel;

        // 조종을 스크립트가 맡는 동안 (연출)
        public bool ScriptControl;
        /// <summary>2026-11-28 6차 1번: 연출 이동 중 방향을 바꾸지 않는다 (뒷걸음질, 지문 back).</summary>
        [System.NonSerialized] public bool KeepFacing;
        public float ScriptMoveX;
        /// <summary>연출용 이동 속도 (0 이면 걷기 속도).</summary>
        [System.NonSerialized] public float ScriptSpeed;
        /// <summary>연출이 애니메이션을 직접 정하는 동안 (null 이면 자동).</summary>
        [System.NonSerialized] public string AnimOverride;
        float stillOverride;
        /// <summary>연출 이동 중 한 번 뛰어오르기 (낮은 턱을 넘는다).</summary>
        [System.NonSerialized] public bool ScriptJump;
        [System.NonSerialized] public float ScriptJumpVelocity;

        public static PlayerController Spawn(Game g, Vector2 pos, int facing)
        {
            var go = new GameObject("Lu");
            go.transform.position = pos;
            var p = go.AddComponent<PlayerController>();
            p.game = g;
            p.Actor = go.AddComponent<Actor>();
            p.Actor.actorId = "lu";
            p.View = CharacterView.Create(go.transform, g.Config.GetArt("lu"), 12);
            p.Actor.view = p.View;
            p.Facing = facing; p.View.Face(facing);
            p.lastSafe = pos;
            p.Skills = go.AddComponent<PlayerSkills>();
            p.Skills.Init(g, p);
            go.AddComponent<LuDarkGlow>();   // 어두운 장면에서 루만 빛난다 (플레이 메모 A3)
            return p;
        }

        void Awake()
        {
            solidFilter = new ContactFilter2D { useTriggers = false };
            solidFilter.SetLayerMask(Physics2D.AllLayers);
            triggerFilter = new ContactFilter2D { useTriggers = true };
            triggerFilter.SetLayerMask(Physics2D.AllLayers);
        }

        public void SetFacing(int f) { if (f != 0) { Facing = f > 0 ? 1 : -1; View.Face(Facing); } }

        /// <summary>감지용 몸 세 점 (발목·가슴·머리). 웅크리면 머리·가슴이 낮아진다.</summary>
        public IEnumerable<Vector2> SightPoints()
        {
            Vector2 p = transform.position;
            float h = Crouching ? CrouchHeight : Height;
            yield return p + new Vector2(0, 0.18f);
            yield return p + new Vector2(0, h * 0.55f);
            yield return p + new Vector2(0, h - 0.08f);
        }

        public bool ScriptObstacleAhead(float direction, float distance)
        {
            Vector2 pos = transform.position;
            Vector2 size = new Vector2(Width - 0.04f, Height - 0.34f);
            int count = Physics2D.BoxCast(pos + Vector2.up * (0.32f + size.y * 0.5f),
                size, 0f, Vector2.right * direction, solidFilter, hits, distance);
            for (int i = 0; i < count; i++)
                if (hits[i].collider.GetComponent<OneWayPlatform>() == null && hits[i].normal.x * direction < -0.65f)
                    return true;
            return false;
        }

        public Vector2 Chest => (Vector2)transform.position + new Vector2(0, (Crouching ? CrouchHeight : Height) * 0.55f);
        public float CurrentHeight => Crouching ? CrouchHeight : Height;

        bool Control => game.FieldInputAllowed && !Hidden && !ScriptControl && stunTimer <= 0;

        // 2026-11-30 사운드 설정: 걸을 때 루 걷는소리 (반복), 숨기(웅크림, 엄폐) 중에는 30%. 실제로 움직인 거리로 판단해 연출 중 걷기에도 난다.
        // 소리 이름과 음량은 SoundBank 의 신호 code:lu_walk (채널 lu_walk) 에서 바꾼다. 신호가 없으면 아무 소리도 내지 않는다.
        Vector2 stepLastPos; bool stepOn;
        /// <summary>연출이 발소리를 잠깐 끌 때 (예: 다른 인물의 발소리를 낼 때).</summary>
        public static bool FootstepsMuted;
        void StopFootsteps()
        {
            stepLastPos = transform.position;
            if (stepOn && SoundDirector.I != null) SoundDirector.I.StopChannel("lu_walk", 0f);
            stepOn = false;
        }

        void Footsteps(float dt)
        {
            var d = SoundDirector.I;
            Vector2 pos = transform.position;
            float vx = dt > 0 ? Mathf.Abs(pos.x - stepLastPos.x) / dt : 0f;
            stepLastPos = pos;
            bool walking = Grounded && !Climbing && vx > 0.6f && dodgeTimer <= 0 && !Hidden && !FootstepsMuted && Time.timeScale > 0f;
            bool on = walking && (Control || AnimOverride == "Walk" || AnimOverride == "BackAway");
            if (!on) { StopFootsteps(); return; }
            if (d == null || !SoundDirector.Active) return;
            if (!stepOn || !d.IsPlaying("lu_walk"))
            {
                if (SoundDirector.IsJunkyard(game.CurrentMapId) || game.CurrentMapId == "M49" || game.CurrentMapId == "M50")
                    d.PlayChannel("lu_walk", "lu_junk_walk", true, fadeIn: 0.04f);
                else SoundDirector.Fire("code:lu_walk");
            }
            stepOn = on;
            if (on) d.SetChannelScale("lu_walk", Crouching || HiddenInCover ? (SoundDirector.Bank != null ? SoundDirector.Bank.crouchStepScale : 0.3f) : 1f);
        }

        void Update()
        {
            if (game == null) game = Game.I;
            if (game == null || game.State == null) return;
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            if (dashContextEpoch != GameInput.ContextEpoch) { dashTap.Reset(); dashContextEpoch = GameInput.ContextEpoch; }
            if (Hidden) { StopFootsteps(); dashTap.Reset(); Velocity = Vector2.zero; UpdateInteract(false); return; }
            if (Frozen)
            {
                StopFootsteps();
                dashTap.Reset();
                Velocity = Vector2.zero; Grounded = false;
                if (AnimOverride != null) { View.Play(AnimOverride); View.SetSpeed(1f); }
                UpdateInteract(false);
                return;
            }
            if (invulnTimer > 0) invulnTimer -= dt;
            if (dodgeInvuln > 0) dodgeInvuln -= dt;
            if (dodgeCd > 0) dodgeCd -= dt;
            if (stunTimer > 0) stunTimer -= dt;
            if (ActionLock > 0) ActionLock -= dt;

            bool control = Control;
            float mx = ScriptControl ? ScriptMoveX : control && ActionLock <= 0 ? GameInput.MoveX : 0;
            if (InvertX && !ScriptControl) mx = -mx;   // 최종전 UI 간섭: 이동키 좌우가 바뀐다
            bool upHeld = control && GameInput.Held(Act.MenuUp, InputCtx.Gameplay);
            bool downHeld = control && GameInput.Held(Act.Down, InputCtx.Gameplay);
            UpdateInteract(control && !game.PredatorLureInput);
            bool jump = control && !Carrying && !game.PredatorLureReady && GameInput.Down(Act.Jump, InputCtx.Gameplay);
            if (game.Map != null && (game.Map.zeroG || game.CurrentMapId == "P03"))
            {
                dashTap.Reset();
                Crouching = Climbing = false; Grounded = false;
                Vector2 axis = new Vector2(mx, (upHeld ? 1 : 0) - (downHeld ? 1 : 0));
                Velocity = Vector2.MoveTowards(Velocity, axis.normalized * 4.4f, 28f * dt);
                var pos = (Vector2)transform.position + Velocity * dt;
                var b = game.Map.bounds;
                pos.x = Mathf.Clamp(pos.x, b.xMin + 0.8f, b.xMax - 0.8f);
                pos.y = Mathf.Clamp(pos.y, b.yMin + 1.1f, b.yMax - Height - 0.6f);
                transform.position = pos;
                if (mx != 0 && !(ScriptControl && KeepFacing)) SetFacing((int)Mathf.Sign(mx));
                View.Play(AnimOverride ?? (Velocity.sqrMagnitude > 0.1f ? "Jump" : "Idle"));
                return;
            }
            bool wasClimbing = Climbing;

            // ---- 사다리: J 로 붙고 떼며, 붙은 동안 Space 위 / S 아래 (W 는 스킬 키라 쓰지 않는다)
            ladder = FindLadder();
            if (ladderLeave > 0) ladderLeave -= dt;
            if (!Climbing && ladder != null && !Carrying && ladderLeave <= 0)
            {
                // 꼭대기에 서서 S: 내려가려고 붙는다
                bool topGrab = Grounded && downHeld && GameInput.Down(Act.Down, InputCtx.Gameplay) && transform.position.y >= ladder.Top - 0.15f && Mathf.Abs(transform.position.x - ladder.CenterX) < 0.45f;
                if (control && (topGrab || (upHeld && transform.position.y < ladder.Top - 0.1f) || (downHeld && transform.position.y > ladder.Bottom + 0.2f))) AttachLadder();
            }
            if (Climbing)
            {
                if (ladder == null) Climbing = false;
                else
                {
                    var p = transform.position;
                    p.x = Mathf.MoveTowards(p.x, ladder.CenterX, 8f * dt);
                    float my = (upHeld ? 1 : 0) - (downHeld ? 1 : 0);
                    float ny = p.y + my * T.climb * dt;
                    if (ny >= ladder.Top) { ny = ladder.Top; Climbing = false; ladderLeave = 0.35f; }
                    if (ny <= ladder.Bottom) { ny = ladder.Bottom; Climbing = false; ladderLeave = 0.35f; }
                    transform.position = new Vector3(p.x, ny, 0);
                    if (my < 0 && CastGround(0.05f)) { Climbing = false; ladderLeave = 0.35f; }
                    // J: 손을 놓는다 (사다리에서 떼기)
                    if (Climbing && control && Mathf.Abs(mx) > 0.1f) { Climbing = false; ladderLeave = 0.35f; Velocity = new Vector2(mx * 2f, 0); }
                    if (Climbing)
                    {
                        StopFootsteps();
                        Crouching = false;
                        View.Play("Climb");
                        if (View.animator != null) View.animator.speed = my == 0 ? 0f : 1f;
                        Velocity = Vector2.zero;
                        dashTap.Reset();
                        RecordTrail(true, false); UpdateInteract(control && !game.PredatorLureInput); UpdateCover();
                        return;
                    }
                }
            }

            // ---- 웅크리기 (지상에서 S 를 누르고 있는 동안). 일어설 자리가 없으면 웅크린 채 유지.
            bool wantCrouch = (downHeld && Grounded && !Carrying) || (Crouching && !CanStand());
            if (AnimOverride != null) wantCrouch = false;
            Crouching = wantCrouch;

            // ---- 회피
            // 기록 가능(조작 중, 사다리·부축 아님)과 발동 가능(대시 중 아님, 종료 뒤 짧은 대기 끝)을 나눈다.
            bool dashRecord = control && !Carrying && !Climbing && !wasClimbing && ladderLeave <= 0;
            bool dashEligible = dashRecord && ActionLock <= 0 && dodgeCd <= 0 && dodgeTimer <= 0;
            int tapDir = dashTap.Poll(Time.unscaledTime,
                GameInput.Down(Act.Left, InputCtx.Gameplay), GameInput.Down(Act.Right, InputCtx.Gameplay),
                GameInput.Up(Act.Left, InputCtx.Gameplay), GameInput.Up(Act.Right, InputCtx.Gameplay),
                dashRecord, dashEligible, Mathf.Clamp(T.doubleTapWindow, 0.1f, 0.5f));
            // Optional gamepad trigger / virtual testing action; no keyboard Shift binding.
            if (InvertX) tapDir = -tapDir;
            bool dodge = dashEligible && (tapDir != 0 || GameInput.Down(Act.Dodge, InputCtx.Gameplay));
            if (dodge)
            {
                dodgeDir = tapDir != 0 ? tapDir : Mathf.Abs(mx) > 0.1f ? (int)Mathf.Sign(mx) : Facing;
                dashTap.Reset();
                SetFacing(dodgeDir);
                dodgeTimer = T.dodgeTime; dodgeCd = 0;
                // 무적은 대시 이동과 따로: 지속은 대시 시간 이하, 연속 대시로 끝없이 이어지지 않게 재부여 간격을 둔다.
                if (Time.time - lastDashInvuln >= T.dashInvulnRearm)
                { dodgeInvuln = Mathf.Min(T.dodgeInvuln, T.dodgeTime); lastDashInvuln = Time.time; }
                if (!SoundDirector.FireIf("code:lu_dash")) Sfx.Play("sfx_dodge", 0.7f);   // 2026-11-30 사운드 설정: 루 대쉬 소리
                Noise.Emit(transform.position, 1.2f, "dodge");
                if (Skills != null) Skills.CancelTargeting();
            }

            bool limp = game.Map != null && game.Map.limp && !ScriptControl;
            float speed = ScriptControl && ScriptSpeed > 0 ? ScriptSpeed * SceneWalk.Multiplier : Carrying ? T.carry : Crouching ? T.crouchWalk : limp ? T.walk * 0.7f : T.walk;
            // 2026-11-26 맵 경계: 조작이 사건(막힌 출구 안내, 연출)으로 넘어가면 진행 중인 대시를 끊는다.
            // 예전에는 대시가 사건 중에도 끝까지 밀어 막힌 출구 밖으로 나갔다 (C02, M48, M22 재현).
            if (dodgeTimer > 0 && !control) { dodgeTimer = 0; dodgeCd = T.dashCooldownFromEnd; Velocity.x = 0; }
            if (dodgeTimer > 0)
            {
                dodgeTimer -= dt;
                Velocity.x = dodgeDir * T.dodgeDistance / Mathf.Max(0.05f, T.dodgeTime);
                // 재사용 대기는 끝난 시점부터 한 번만 센다 (시작 시점 쿨다운과 겹치는 이중 대기 없음)
                if (dodgeTimer <= 0) dodgeCd = T.dashCooldownFromEnd;
            }
            else if (stunTimer > 0) Velocity.x = Mathf.MoveTowards(Velocity.x, 0, 20f * dt);
            else
            {
                Velocity.x = mx * speed;
                if (mx != 0 && !(ScriptControl && KeepFacing)) SetFacing((int)Mathf.Sign(mx));
            }

            if (ScriptJump && ScriptControl) { jump = true; ScriptJump = false; }   // 연출 이동이 낮은 턱에 막혔을 때 (Cutscene.LuMove)
            if (jump && !Crouching) jumpBuffer = 0.12f; else jumpBuffer -= dt;
            Velocity.y = Mathf.Max(Velocity.y - T.gravity * dt, -maxFall);
            if (Grounded) coyote = 0.1f; else coyote -= dt;
            if (jumpBuffer > 0 && coyote > 0 && dodgeTimer <= 0)
            {
                Velocity.y = ScriptControl && ScriptJumpVelocity > 0f ? ScriptJumpVelocity : T.jumpVelocity;
                jumpBuffer = 0; coyote = 0;
                SoundDirector.Fire("code:lu_jump");   // 2026-11-30 사운드 설정: 루 점프
            }

            Vector2 beforeMove = transform.position;
            Move((Velocity + new Vector2(Grounded && !Climbing ? PushX : 0f, 0)) * dt);
            CheckStuck(mx, beforeMove, dt);

            // 소리: 걷는 발소리(웅크리면 없음), 착지
            if (Grounded && Mathf.Abs(Velocity.x) > 0.5f && !Crouching && !ScriptControl)
            {
                stepTimer -= dt;
                if (stepTimer <= 0) { stepTimer = 0.42f; Noise.Emit(transform.position, T.footstepNoise, "step"); }
            }
            if (Grounded && !wasGrounded && !ScriptControl) Noise.Emit(transform.position, T.landNoise, "land");
            Footsteps(dt);
            wasGrounded = Grounded;

            // 안전한 발판 기록 / 낙하 복귀
            // 안전 위치는 맵 경계 안에서만 기록한다 (예전에는 출구 칸 바깥 바닥 끝에 선 위치도 기록돼, 떨어진 뒤 다시 바깥으로 돌아왔다).
            if (Grounded && InsideMap(0.3f))
            {
                safeTimer += dt;
                if (safeTimer > 0.25f) lastSafe = transform.position;
            }
            else safeTimer = 0;
            // 보험: 위의 처리가 새더라도 경계 밖이면 마지막 안전 위치로 되돌린다
            if (game.Map != null && (transform.position.y < game.Map.KillY || !InsideMap(-0.6f))) { OutOfBoundsRecoveries++; StartCoroutine(RecoverFall()); }

            // 애니메이션
            // 2026-11-26 플레이 메모 A2: 연출이 걷기 그림을 걸어 둔 채 이동이 끝나면 (멈췄는데 걷는 그림이 도는 문제) 서 있는 그림으로
            if (AnimOverride != null && Mathf.Abs(Velocity.x) < 0.05f && (AnimOverride == "Walk" || AnimOverride == "Run" || AnimOverride == "Limp")) stillOverride += dt; else stillOverride = 0;
            if (AnimOverride != null && stillOverride > 0.15f) { View.Play(AnimOverride == "Limp" && View.HasState("LimpIdle") ? "LimpIdle" : "Idle"); }
            else if (AnimOverride != null) { View.Play(AnimOverride); View.SetSpeed(SceneWalk.Multiplier); }   // 6차 2번: 걸음 속도 배율만큼 그림도
            else if (Skills != null && Skills.AnimBusy) { }
            else if (stunTimer > 0) View.Play("Hurt");
            else if (dodgeTimer > 0) View.Play(View.HasState("Dodge") ? "Dodge" : "Jump");
            else if (!Grounded) View.Play(Velocity.y > 0 ? "Jump" : "Fall");
            else if (Crouching) View.Play(Mathf.Abs(Velocity.x) > 0.05f && View.HasState("CrouchWalk") ? "CrouchWalk" : View.HasState("Crouch") ? "Crouch" : "Idle");
            else if (Mathf.Abs(Velocity.x) > 0.05f) View.Play(Carrying ? "Carry" : limp && View.HasState("Limp") ? "Limp" : "Walk");
            else View.Play(Carrying ? "Carry" : "Idle");
            if (AnimOverride == null) View.SetSpeed(Carrying && Mathf.Abs(Velocity.x) < 0.05f ? 0f : 1f);
            // 무적 깜빡임
            if (View.sr != null && AnimOverride == null)
            {
                var c = View.sr.color;
                c.a = invulnTimer > 0 && (Time.time * 14f % 1f) < 0.4f ? 0.35f : 1f;
                View.sr.color = c;
            }

            RecordTrail(false, false);
            UpdateCover();
        }

        // ------------------------------------------------------------ 엄폐 (B형: 뒤에 숨는 전경 물체)
        HideSpot hideSpot, occupied;
        float coverBreak;
        SpriteRenderer silhouette;
        /// <summary>전경 엄폐물 영역 안 (아직 숨지 않았어도).</summary>
        public HideSpot InHideZone => hideSpot;
        /// <summary>숨음: 영역 안에서 웅크린 상태. CCTV·경비의 시야 판정에서 빠진다.</summary>
        public bool HiddenInCover => hideSpot != null && Crouching && !Climbing && coverBreak <= 0 && !Hidden;
        /// <summary>공격 등으로 잠깐 노출 (숨음이 풀린다).</summary>
        public void BreakCover(float seconds) { coverBreak = Mathf.Max(coverBreak, seconds); }

        void UpdateCover()
        {
            if (coverBreak > 0) coverBreak -= Time.deltaTime;
            hideSpot = Climbing || Hidden ? null : HideSpot.At(transform.position);
            var now = HiddenInCover ? hideSpot : null;
            if (now != occupied)
            {
                if (occupied != null) occupied.SetOccupied(false);
                if (now != null) { now.SetOccupied(true); Sfx.Play("sfx_cloth", 0.35f); }
                occupied = now;
            }
            // 숨은 동안: 엄폐물 앞에 옅은 윤곽 (같은 프레임 그림을 앞쪽 순서에 반투명 청색으로)
            if (now != null && View != null && View.sr != null)
            {
                if (silhouette == null)
                {
                    var go = new GameObject("CoverSilhouette");
                    go.transform.SetParent(View.sr.transform, false);
                    silhouette = go.AddComponent<SpriteRenderer>();
                }
                silhouette.enabled = true;
                silhouette.sprite = View.sr.sprite; silhouette.flipX = View.sr.flipX;
                silhouette.sortingOrder = 23;
                silhouette.color = new Color(0.55f, 0.85f, 1f, 0.38f);
            }
            else if (silhouette != null) silhouette.enabled = false;
        }

        void AttachLadder()
        {
            dashTap.Reset();
            Climbing = true; Velocity = Vector2.zero; Crouching = false;
            if (Skills != null) Skills.CancelTargeting();
        }

        /// <summary>
        /// 2026-11-27 4차 3번: 일어설 자리 검사. 예전 검사 상자는 몸보다 좁고(0.46) 머리 쪽 일부만 봐서, 낮은 천장 가장자리에서
        /// 일어서면 몸이 천장에 겹쳤고, 겹친 채 시작한 이동 검사가 양쪽 모두 거리 0 으로 막혀 움직일 수 없었다.
        /// 이제 서 있을 때 이동 검사가 쓰는 몸 전체(발 위치 고정, 폭 Width)와 같은 범위를 본다.
        /// </summary>
        bool CanStand() => !BodyOverlapsSolid((Vector2)transform.position, Height);

        /// <summary>발 위치 pos 에서 높이 h 의 몸이 지형(단방향 발판 제외)과 겹치는가. 바닥은 보지 않는다 (발 위 0.05 부터).</summary>
        public bool BodyOverlapsSolid(Vector2 pos, float h)
        {
            int n = Physics2D.OverlapBox(pos + new Vector2(0, (h + 0.05f) / 2f + 0.01f), new Vector2(Width - 0.01f, h - 0.05f), 0, solidFilter, overlaps);
            for (int i = 0; i < n; i++) if (overlaps[i].GetComponent<OneWayPlatform>() == null && !overlaps[i].isTrigger) return true;
            return false;
        }
        public bool BodyOverlapsSolid() => BodyOverlapsSolid((Vector2)transform.position, CurrentHeight);

        /// <summary>끼임 빼내기가 일어난 횟수 (테스트용).</summary>
        public static int UnstickCount;
        float stuckTimer;

        /// <summary>
        /// 안전장치: 몸이 지형과 겹친 채 0.5초 동안 이동 입력에도 움직이지 못하면 가장 가까운 빈 자리로 밀어낸다.
        /// 서 있을 자리가 없으면 웅크린 몸으로 들어가는 자리도 찾는다.
        /// </summary>
        void CheckStuck(float mx, Vector2 before, float dt)
        {
            bool tryingToMove = Mathf.Abs(mx) > 0.1f;
            bool moved = Mathf.Abs(transform.position.x - before.x) > 0.0005f;
            if (tryingToMove && !moved && BodyOverlapsSolid()) stuckTimer += dt; else stuckTimer = 0;
            if (stuckTimer < 0.5f) return;
            stuckTimer = 0;
            Vector2 p0 = transform.position;
            for (float r = 0.05f; r <= 3f; r += 0.05f)
                foreach (var d in new[] { new Vector2(0, r), new Vector2(r, 0), new Vector2(-r, 0), new Vector2(0, -r), new Vector2(r, r), new Vector2(-r, r) })
                {
                    foreach (bool crouch in new[] { false, true })
                    {
                        float h = crouch ? CrouchHeight : Height;
                        if (BodyOverlapsSolid(p0 + d, h)) continue;
                        transform.position = p0 + d; Crouching = crouch; Velocity = Vector2.zero;
                        UnstickCount++;
                        string what = "";
                        int n0 = Physics2D.OverlapBox(p0 + new Vector2(0, (CurrentHeight + 0.05f) / 2f + 0.01f), new Vector2(Width - 0.01f, CurrentHeight - 0.05f), 0, solidFilter, overlaps);
                        for (int i = 0; i < n0; i++) if (overlaps[i] != null) what += overlaps[i].name + "(" + overlaps[i].bounds.min.ToString("0.00") + "~" + overlaps[i].bounds.max.ToString("0.00") + ") ";
                        Debug.Log("[EW] 끼임 빼내기 " + (game != null ? game.CurrentMapId : "") + " " + p0 + " -> " + (p0 + d) + (crouch ? " (웅크림)" : "") + " 겹친 것: " + what + " 웅크림=" + Crouching + " 연출그림=" + AnimOverride);
                        return;
                    }
                }
        }

        // ------------------------------------------------------------ 피격
        /// <summary>피해를 받는다. 무적·회피 중이면 무시하고 false.</summary>
        public const float HurtSoundGap = 0.35f;
        static float lastHurtSound = -10f;
        public static int HurtSounds;

        public bool Hurt(int damage, Vector2 from, string kind = "physical")
        {
            if (Invulnerable || game == null || game.State == null || Hidden) return false;
            var diff = ActionTuning.CurrentDifficulty;
            int dmg = Mathf.Max(1, Mathf.RoundToInt(damage * diff.enemyDamage));
            var lu = game.State.D.lu;
            lu.hp = Mathf.Max(MinHp, lu.hp - dmg);
            dashTap.Reset();
            invulnTimer = T.hurtInvuln; stunTimer = T.hurtStun;
            float dir = Mathf.Sign(transform.position.x - from.x); if (dir == 0) dir = -Facing;
            Velocity = new Vector2(dir * T.hurtKnockback, 4f);
            Climbing = false; Crouching = false;
            if (Skills != null) Skills.CancelTargeting();
            View.Flash(kind == "electric" ? new Color(1f, 1f, 0.5f) : new Color(1f, 0.5f, 0.5f), 0.15f);
            if (Time.unscaledTime - lastHurtSound >= HurtSoundGap)
            {
                lastHurtSound = Time.unscaledTime; HurtSounds++;
                if (!SoundDirector.FireIf("code:lu_hurt")) Sfx.Play(kind == "acid" ? "sfx_acid" : "sfx_hurt", 0.9f);   // 2026-11-30 사운드 추가 지시: 루 다쳤을 때
            }
            var rig = CameraRig.Main; if (rig != null) rig.Shake(0.08f, 0.2f);
            game.UI.hud.Refresh(game.State);
            if (lu.hp <= 0) game.OnPlayerDown();
            return true;
        }

        /// <summary>맵 경계 안인가 (margin 만큼 안쪽, 음수면 바깥 여유).</summary>
        bool InsideMap(float margin)
        {
            if (game == null || game.Map == null) return true;
            var b = game.Map.bounds; var p = transform.position;
            return p.x >= b.xMin + margin && p.x <= b.xMax - margin && p.y >= b.yMin + Mathf.Min(margin, 0f);
        }

        /// <summary>경계 밖 복귀(보험)가 일어난 횟수. 테스트가 0 인지 본다.</summary>
        public static int OutOfBoundsRecoveries;

        bool recovering;
        IEnumerator RecoverFall()
        {
            if (recovering) yield break;
            recovering = true;
            dashTap.Reset();
            game.Block("fall");
            yield return game.UI.Fade(1f, 0.2f);
            transform.position = lastSafe;
            Velocity = Vector2.zero;
            Trail.Clear(); TrailLength = 0;
            if (game.Companion != null) game.Companion.Regroup();
            yield return game.UI.Fade(0f, 0.2f);
            game.Unblock("fall");
            recovering = false;
        }

        // ------------------------------------------------------------ 충돌
        bool IsOneWayBlocking(RaycastHit2D h, float dy, float footY)
        {
            var ow = h.collider.GetComponent<OneWayPlatform>();
            if (ow == null) return true;
            if (Climbing || dy > 0) return false;
            if (Crouching && GameInput.Held(Act.Down, InputCtx.Gameplay) && GameInput.Held(Act.Jump, InputCtx.Gameplay)) return false;
            return footY >= h.collider.bounds.max.y - 0.06f;
        }

        void Move(Vector2 delta)
        {
            Vector2 pos = transform.position;
            float h = CurrentHeight;
            var map = game != null ? game.Map : null;
            bool followHeap = Grounded && delta.y <= 0f && map != null &&
                map.TryGetJunkyardHeapHeight(pos.x + delta.x, out float nextHeap) &&
                Mathf.Abs(nextHeap - pos.y) < 0.17f;
            if (followHeap && map.TryGetJunkyardHeapHeight(pos.x + delta.x, out var surfaceY))
                pos.y = Mathf.Max(pos.y, surfaceY + 0.04f);
            // 수평
            if (Mathf.Abs(delta.x) > 0)
            {
                Vector2 center = pos + new Vector2(0, h / 2f + 0.02f);
                int n = Physics2D.BoxCast(center, new Vector2(Width, h - 0.2f), 0, new Vector2(Mathf.Sign(delta.x), 0), solidFilter, hits, Mathf.Abs(delta.x) + 0.02f);
                float allowed = Mathf.Abs(delta.x);
                for (int i = 0; i < n; i++)
                {
                    if (hits[i].collider.GetComponent<OneWayPlatform>() != null) continue;
                    allowed = Mathf.Min(allowed, Mathf.Max(0, hits[i].distance - 0.02f));
                }
                pos.x += Mathf.Sign(delta.x) * allowed;
            }
            if (followHeap && map.TryGetJunkyardHeapHeight(pos.x, out var groundY))
            {
                transform.position = new Vector2(pos.x, groundY + 0.025f);
                Grounded = true;
                Velocity.y = 0f;
                return;
            }
            // 수직
            Grounded = false;
            if (Mathf.Abs(delta.y) > 0)
            {
                Vector2 center = pos + new Vector2(0, h / 2f);
                int n = Physics2D.BoxCast(center, new Vector2(Width - 0.06f, h - 0.04f), 0, new Vector2(0, Mathf.Sign(delta.y)), solidFilter, hits, Mathf.Abs(delta.y) + 0.02f);
                float allowed = Mathf.Abs(delta.y);
                bool hit = false;
                for (int i = 0; i < n; i++)
                {
                    if (!IsOneWayBlocking(hits[i], delta.y, pos.y)) continue;
                    if (hits[i].distance <= 0f && hits[i].collider.GetComponent<OneWayPlatform>() != null) continue;
                    // 발밑 턱에 살짝 겹친 경우: 위로는 막지 않고(점프 가능), 아래로는 턱 위로 올려 세운다
                    float top = hits[i].collider.bounds.max.y;
                    if (hits[i].distance <= 0f && top > pos.y - 0.001f && top - pos.y < 0.2f)
                    {
                        if (delta.y > 0) continue;
                        pos.y = top + 0.005f; allowed = 0; hit = true;
                        break;
                    }
                    float d = Mathf.Max(0, hits[i].distance - 0.02f);
                    if (d < allowed) { allowed = d; hit = true; }
                }
                pos.y += Mathf.Sign(delta.y) * allowed;
                if (hit)
                {
                    if (delta.y < 0) Grounded = true;
                    Velocity.y = 0;
                }
            }
            if(game!=null && game.CurrentMapId=="C06" && game.State.Has("c3_boss_intro") && !game.State.Has("c3_boss_done"))
            {
                var b=Object.FindAnyObjectByType<VenelleBoss>();if(b!=null)pos.x=Mathf.Clamp(pos.x,b.corridorMin,b.corridorMax);
            }
            transform.position = pos;
        }

        bool CastGround(float dist)
        {
            Vector2 pos = transform.position;
            int n = Physics2D.BoxCast(pos + new Vector2(0, Height / 2f), new Vector2(Width - 0.06f, Height - 0.04f), 0, Vector2.down, solidFilter, hits, dist + 0.02f);
            for (int i = 0; i < n; i++) if (IsOneWayBlocking(hits[i], -1, pos.y + 0.001f) && hits[i].collider.GetComponent<OneWayPlatform>() == null) return true;
            return false;
        }

        Ladder FindLadder()
        {
            Vector2 c = (Vector2)transform.position + new Vector2(0, 0.5f);
            int n = Physics2D.OverlapBox(c, new Vector2(0.3f, 1.0f), 0, triggerFilter, overlaps);
            for (int i = 0; i < n; i++)
            {
                var l = overlaps[i].GetComponent<Ladder>();
                if (l != null) return l;
            }
            return null;
        }

        // ------------------------------------------------------------ 조사 (Enter)
        public Interactable Focus => focus;

        void UpdateInteract(bool control)
        {
            if (!control || (Skills != null && Skills.Targeting)) { focus = null; game.UI.HidePrompt(); return; }
            Interactable best = null; float bestD = 99;
            foreach (var it in Interactable.All)
            {
                if (it == null || !it.isActiveAndEnabled || !it.CanInteract(game)) continue;
                Vector2 d = (Vector2)it.transform.position - (Vector2)transform.position;
                float rx = Mathf.Max(it.range, 1.45f), ry = Mathf.Max(it.rangeY, 0.75f);
                if (Mathf.Abs(d.x) > rx || d.y < -Mathf.Min(ry,1f) || d.y > Mathf.Min(ry+0.35f,1.15f)) continue;
                if (!(game.Map != null && (game.Map.zeroG || game.CurrentMapId == "P03")) && !Sight.Clear(Chest, (Vector2)it.transform.position + Vector2.up * 0.55f)) continue;
                float score = Mathf.Abs(d.x) + Mathf.Abs(d.y) * 0.75f;
                if (it is PowerLine && (ladder != null || !Grounded)) score += 2f;
                if (score < bestD) { bestD = score; best = it; }
            }
            focus = best;
            string key = GameInput.Label(Act.Interact);
            if (best != null)
            {
                if (best.key != Act.Interact)
                {
                    // 2026-11-26 플레이 메모 B3: 점프(Space)와 겹치지 않는 따로 정한 키. 가까이 있을 때만 키 이름을 함께 보여 준다
                    game.UI.ShowPrompt(best.PromptWorldPos, GameInput.Label(best.key) + "  " + best.Prompt(game));
                    if (GameInput.Down(best.key, InputCtx.Gameplay)) { GameInput.Consume(best.key); game.RunEvent(best.Interact(game)); }
                }
                else
                {
                    game.UI.ShowPrompt(best.PromptWorldPos, best.Prompt(game));   // 2026-11-26: 키 이름 없이 대상 이름만
                    if (GameInput.Down(Act.Interact, InputCtx.Gameplay)) { GameInput.Consume(Act.Interact); game.RunEvent(best.Interact(game)); }
                }
            }
            else if (hideSpot != null && !HiddenInCover && !Carrying && !Climbing)
                game.UI.ShowPrompt(new Vector3(transform.position.x, transform.position.y + 1.7f), "숨기");
            else game.UI.HidePrompt();   // 사다리: 머리 위 조작 설명을 쓰지 않는다 (플레이 메모 M50)
        }

        // ------------------------------------------------------------ 발자취
        public void RecordTrail(bool climbing, bool wire)
        {
            Vector2 p = transform.position;
            if (Trail.Count > 0 && !wire)
            {
                var last = Trail[Trail.Count - 1];
                float d = Vector2.Distance(last.pos, p);
                if (d < 0.06f) return;
                TrailLength += d;
            }
            Trail.Add(new Step { pos = p, climbing = climbing, wire = wire, facing = Facing });
            if (Trail.Count > 900) { Trail.RemoveRange(0, 300); TrailBase += 300; }
        }

        /// <summary>발자취 목록 앞부분이 잘릴 때마다 늘어나는 절대 인덱스 기준.</summary>
        public int TrailBase { get; private set; }

        public void ClearTrail() { TrailBase += Trail.Count; Trail.Clear(); TrailLength = 0; }

        /// <summary>스크립트로 지정 위치까지 걷기 (연출용).</summary>
        public IEnumerator WalkTo(float x, float speedMul = 1f)
        {
            ScriptControl = true;
            float guard = 6f;
            while (Mathf.Abs(transform.position.x - x) > 0.08f && guard > 0)
            {
                ScriptMoveX = Mathf.Sign(x - transform.position.x) * speedMul;
                guard -= Time.deltaTime;
                yield return null;
            }
            ScriptMoveX = 0; ScriptControl = false;
        }

        public void Teleport(Vector2 p)
        {
            dashTap.Reset();
            CancelDash();
            Climbing = false;
            ladder = null;
            jumpBuffer = coyote = 0f;
            pushX = 0f;
            pushFrame = -10;
            transform.position = p;
            Velocity = Vector2.zero;
            StopFootsteps();
            lastSafe = p;
        }

        /// <summary>테스트·연출용: 회피 재사용·무적 상태를 비운다.</summary>
        public void ResetCombatTimers() { dashTap.Reset(); dodgeTimer = dodgeCd = dodgeInvuln = invulnTimer = stunTimer = 0; lastDashInvuln = -99f; }
        public float DodgeCooldownLeft => dodgeCd;
        /// <summary>던져진 뒤 등: 짧은 보호 시간 (깜빡임).</summary>
        public void GrantInvuln(float s) { invulnTimer = Mathf.Max(invulnTimer, s); }
        /// <summary>진행 중인 대시를 멈춘다 (울퉁불퉁한 바닥 등).</summary>
        public void CancelDash() { if (dodgeTimer > 0) { dodgeTimer = 0; dodgeCd = T.dashCooldownFromEnd; Velocity.x = 0; } dodgeInvuln = 0; }
        public float InvulnLeft => Mathf.Max(invulnTimer, dodgeInvuln);
    }
}
