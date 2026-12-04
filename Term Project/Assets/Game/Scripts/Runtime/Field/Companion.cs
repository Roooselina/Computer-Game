using System.Collections;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 동료 추종 (GDD 4.1, 10.2). 루가 지나간 발자취를 순서대로 따라간다.
    /// 그래서 사다리·좁은 통로를 같은 경로로 통과하고, 전원선은 같은 선을 타고 따라온다.
    /// 너무 멀어지거나 움직이지 못하는 상태가 이어지면 루 뒤의 안전한 위치에서 합류한다.
    /// </summary>
    public class Companion : MonoBehaviour
    {
        public string actorId = "venelle";
        public float followDistance = 1.15f;
        public CharacterView View;
        public Actor Actor;
        Game game;
        int cursorAbs;         // 다음에 향할 발자취 절대 인덱스
        float stuckTimer;
        bool wiring;
        PowerLine pendingLine;
        Vector2 lastPos;
        static ContactFilter2D solid;

        public static Companion Spawn(Game g, string id, Vector2 pos, int facing)
        {
            var go = new GameObject("Companion_" + id);
            go.transform.position = pos;
            var c = go.AddComponent<Companion>();
            c.game = g; c.actorId = id;
            c.Actor = go.AddComponent<Actor>(); c.Actor.actorId = id;
            c.View = CharacterView.Create(go.transform, g.Config.GetArt(id), 11);
            c.Actor.view = c.View;
            c.View.Face(facing);
            g.Player.OnWireTravel = c.OnPlayerWire;
            c.ResetCursor();
            c.lastPos = pos;
            solid = new ContactFilter2D { useTriggers = false };
            solid.SetLayerMask(Physics2D.AllLayers);
            return c;
        }

        void ResetCursor()
        {
            var p = game.Player;
            cursorAbs = p.TrailBase + Mathf.Max(0, p.Trail.Count - 1);
        }

        void OnPlayerWire(PowerLine line) { pendingLine = line; }
        bool following;
        float movingHold;
        bool hidingWithLu;
        /// <summary>연출이 정한 자세 (null 이면 평소처럼 따라간다). 이 동안 위치, 방향, 그림을 건드리지 않는다.</summary>
        [System.NonSerialized] public string HoldPose;
        /// <summary>루와 함께 숨어 있는 중 (테스트, 감지 판정용).</summary>
        public bool HidingWithLu => hidingWithLu;
        /// <summary>2026-11-27 5차 3: 연출이 공중에 띄워 두는 동안 (뛰어오르기, 던져짐 등) 바닥으로 내리지 않는다.</summary>
        [System.NonSerialized] public bool ScriptAir;
        /// <summary>2026-11-27 5차 3: 방향을 바꾼 횟수 (테스트: 루와 겹쳐 서 있을 때 떨지 않는지).</summary>
        [System.NonSerialized] public int FacingFlips;
        /// <summary>방향 전환 기준 거리: 이만큼 반대쪽으로 움직였거나 루가 이만큼 떨어져 있어야 돌아선다.</summary>
        public const float TurnDeadzone = 0.3f;
        /// <summary>루와 겹쳤을 때 비켜서는 거리.</summary>
        public const float SidestepGap = 0.65f;
        int faceDir; float faceAnchorX; float overlapTimer; bool sidestepping; bool fastFollow;
        /// <summary>지금 발이 땅에 닿아 있는가 (발 아래 0.06 안에 지형).</summary>
        public bool OnGround { get { float? fy = GroundBelow(transform.position); return fy.HasValue && Mathf.Abs(transform.position.y - fy.Value) <= 0.06f; } }

        /// <summary>방향을 정한다 (같은 방향이면 아무것도 안 한다. 바뀔 때만 세어 둔다).</summary>
        public void SetFace(int dir)
        {
            if (dir == 0) return;
            if (faceDir == 0) faceDir = View.Facing != 0 ? View.Facing : dir;
            if (dir != faceDir) { faceDir = dir; FacingFlips++; }
            View.Face(faceDir);
            faceAnchorX = transform.position.x;
        }

        /// <summary>공중이면 아래 지형으로 떨어진다 (중력처럼 점점 빠르게). 땅에 닿았으면 true.</summary>
        float fallV;
        bool SettleDown(ref Vector2 pos)
        {
            float? fy = GroundBelow(pos);
            if (!fy.HasValue || pos.y - fy.Value <= 0.05f) { fallV = 0; if (fy.HasValue && pos.y - fy.Value > -0.3f && pos.y < fy.Value) pos.y = fy.Value; return true; }
            fallV = Mathf.Min(fallV + 30f * Time.deltaTime, 14f);
            pos.y = Mathf.Max(fy.Value, pos.y - Mathf.Max(fallV, 3f) * Time.deltaTime);
            return pos.y - fy.Value <= 0.05f;
        }
        static readonly RaycastHit2D[] downHits = new RaycastHit2D[8];

        /// <summary>발 아래 가장 가까운 지형 윗면 (루, 동료, 트리거는 무시). 3 안에 없으면 null.</summary>
        static float? GroundBelow(Vector2 pos)
        {
            var groundFilter = new ContactFilter2D { useTriggers = Physics2D.queriesHitTriggers };
            groundFilter.SetLayerMask(Physics2D.DefaultRaycastLayers);
            int n = Physics2D.Raycast(pos + Vector2.up * 0.2f, Vector2.down, groundFilter, downHits, 3.2f);
            float best = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                var c = downHits[i].collider;
                if (c == null || c.isTrigger || c.GetComponentInParent<PlayerController>() != null || c.GetComponentInParent<Companion>() != null || c.GetComponent<OneWayPlatform>() != null && downHits[i].point.y > pos.y + 0.05f) continue;
                if (downHits[i].point.y > best) best = downHits[i].point.y;
            }
            return best > float.NegativeInfinity ? best : (float?)null;
        }

        void Update()
        {
            if (game == null) game = Game.I;
            var p = game != null ? game.Player : null;
            if (p == null || wiring || pulling) return;
            // 2026-11-26 플레이 메모 B7: 연출이 자세를 잡아 두면 (앉아서 대화 등) 따라가기와 그림 바꾸기를 멈춘다 (예전에는 매 프레임 서 있는 그림으로 되돌렸다)
            if (!string.IsNullOrEmpty(HoldPose))
            {
                View.Play(View.HasState(HoldPose) ? HoldPose : "Idle");
                // 2026-11-27 5차 3: 연출이 자세를 잡아 둬도 공중에 멈춰 있지 않게 바닥으로 내린다 (연출이 일부러 띄운 동안은 제외)
                if (!ScriptAir) { Vector2 hp0 = transform.position; SettleDown(ref hp0); transform.position = hp0; }
                return;
            }
            var trail = p.Trail;
            if (trail.Count == 0) { View.Play("Idle"); return; }

            // 2026-11-26 플레이 메모 B5: 루가 엄폐물 뒤에 숨으면 베넬도 바로 옆에 붙어 함께 웅크린다
            // 2026-11-27 5차 3: 숨기 중에도 중력/접지를 적용한다. 공중이면 먼저 바닥으로 떨어지고, 땅에 닿은 뒤에만 웅크린 자세가 된다
            // (예전에는 x 만 옮기고 y 는 그대로 두어 루의 점프 경로 위에서 숨기 자세로 공중에 멈춰 있었다).
            if (p.HiddenInCover)
            {
                Vector2 hp = transform.position;
                float hx = p.transform.position.x - p.Facing * 0.55f;
                hp.x = Mathf.MoveTowards(hp.x, hx, 5f * Time.deltaTime);
                bool grounded = SettleDown(ref hp);
                transform.position = hp;
                SetFace(p.Facing);
                if (grounded) View.Play(View.HasState("SitQuiet") ? "SitQuiet" : View.HasState("Sit") ? "Sit" : "Idle");
                else View.Play(View.HasState("Fall") ? "Fall" : View.HasState("Jump") ? "Jump" : "Idle");
                if (View.sr != null) View.sr.color = new Color(1f, 1f, 1f, 0.6f);
                hidingWithLu = true;
                return;
            }
            if (hidingWithLu) { hidingWithLu = false; if (View.sr != null) View.sr.color = Color.white; ResetCursor(); }
            int local = Mathf.Clamp(cursorAbs - p.TrailBase, 0, trail.Count - 1);
            Vector2 pos = transform.position;

            // 남은 경로 길이 (전선 구간 포함: 전선 너머에 루가 있으면 계속 따라간다)
            float remain = Vector2.Distance(pos, trail[local].pos);
            for (int i = local; i < trail.Count - 1; i++) remain += Vector2.Distance(trail[i].pos, trail[i + 1].pos);

            Vector2 start = pos;
            bool climbing = trail[local].climbing && Mathf.Abs(pos.x - trail[local].pos.x) < 0.08f;
            // 2026-11-26 플레이 메모 A2: 서 있을 때 베넬이 발발 떠는 문제. 따라가기 거리 언저리에서 매 프레임 조금 움직였다 멈췄다 하며
            // 걷기/서기 그림과 좌우 방향(왼쪽 전용 그림 교체로 처음부터 다시 재생)이 바뀌었다. 멈춘 뒤에는 0.5 이상 벌어져야 다시 걷는다.
            float startGap = following ? followDistance + 0.05f : followDistance + 0.5f;
            following = remain > startGap;
            if (following)
            {
                var pt = ActionTuning.I.player; float speed = (p.Carrying ? pt.carry : (remain > 3f ? pt.walk + 2.5f : pt.walk + 0.3f)) * SceneWalk.Multiplier;   // 6차 2번
                fastFollow = !p.Carrying && remain > 3f;
                float step = speed * Time.deltaTime;
                while (step > 0 && local < trail.Count && remain > followDistance)
                {
                    var s = trail[local];
                    bool entrance = s.wire && local + 1 < trail.Count && trail[local + 1].wire;
                    bool orphanExit = s.wire && !entrance && (local == 0 || !trail[local - 1].wire);
                    // 전원선 입구 표시 + 다음 칸이 출구 표시면 같은 선을 탄다
                    if (entrance && Vector2.Distance(pos, s.pos) < 0.05f)
                    {
                        int exitAbs = p.TrailBase + local + 1;
                        StartCoroutine(Wire(pendingLine, trail[local + 1].pos, exitAbs));
                        pendingLine = null;
                        return;
                    }
                    // 입구 표시가 사라진 출구(합류 직후 등): 걸어서 허공을 건너지 않고 전선으로 이동
                    if (orphanExit)
                    {
                        StartCoroutine(Wire(pendingLine, s.pos, p.TrailBase + local));
                        pendingLine = null;
                        return;
                    }
                    float d = Vector2.Distance(pos, s.pos);
                    if (d <= step) { pos = s.pos; step -= d; remain -= d; local++; }
                    else { pos = Vector2.MoveTowards(pos, s.pos, step); remain -= step; step = 0; }
                    climbing = s.climbing && Mathf.Abs(pos.x - s.pos.x) < 0.08f;
                }
                cursorAbs = p.TrailBase + Mathf.Min(local, trail.Count - 1);
                transform.position = pos;
            }

            // 2026-11-27 5차 3: 루와 겹치면 좌우로 마구 돌던 문제. 원인: 루가 베넬 위를 지나가면 발자취가 앞뒤로 접혀 한 프레임씩 반대로 움직였고,
            // 움직인 방향(0.01 이상)과 루 쪽(0.3 이상)으로 매 프레임 방향을 다시 정했다. 이제 기준점에서 TurnDeadzone 이상 반대로 움직였을 때만 돌아서고,
            // 서 있을 때는 루가 TurnDeadzone 이상 떨어져 있을 때만 루 쪽을 본다. 겹쳐 서 있으면 루 뒤쪽으로 조금 비켜선다 (Sidestep).
            float dx = pos.x - start.x;
            bool moved = (pos - start).sqrMagnitude > 0.00001f;
            movingHold = moved ? 0.15f : Mathf.Max(0, movingHold - Time.deltaTime);
            if (faceDir == 0) { faceDir = View.Facing != 0 ? View.Facing : 1; faceAnchorX = pos.x; }
            if (moved && !sidestepping && !climbing)
            {
                float fromAnchor = pos.x - faceAnchorX;
                if (Mathf.Sign(fromAnchor) == faceDir) faceAnchorX = pos.x;   // 같은 쪽으로 가는 중이면 기준점을 따라 옮긴다
                else if (Mathf.Abs(fromAnchor) >= TurnDeadzone) SetFace(fromAnchor > 0 ? 1 : -1);
            }
            else if (!climbing && movingHold <= 0 && !sidestepping && Mathf.Abs(p.transform.position.x - pos.x) > TurnDeadzone)
            {
                int toLu = p.transform.position.x > pos.x ? 1 : -1;
                if (toLu != faceDir) SetFace(toLu);
            }
            View.Face(faceDir);
            // 겹쳐 서 있으면 비켜선다: 루가 멈춰 있고 0.35 안에 0.4초 넘게 겹치면 루 등 뒤쪽 SidestepGap 자리로 천천히 옮긴다 (방향은 그대로)
            bool luStill = p.Grounded && Mathf.Abs(p.Velocity.x) < 0.05f;
            if (!following && !climbing && luStill && Mathf.Abs(p.transform.position.x - pos.x) < 0.35f) overlapTimer += Time.deltaTime; else if (!sidestepping) overlapTimer = 0;
            if (overlapTimer > 0.4f && !sidestepping) sidestepping = true;
            if (climbing) { sidestepping = false; overlapTimer = 0; }
            if (sidestepping)
            {
                // 지금 보는 방향의 반대쪽으로 비켜선다: 비켜선 뒤에도 루가 앞에 있어 돌아설 필요가 없다 (방향 전환 0회)
                float side = -faceDir;
                float tx = p.transform.position.x + side * SidestepGap;
                pos.x = Mathf.MoveTowards(pos.x, tx, 1.6f * Time.deltaTime);
                transform.position = pos; moved = true;
                if (Mathf.Abs(pos.x - tx) < 0.01f || following || !luStill) { sidestepping = false; overlapTimer = 0; ResetCursor(); }
            }
            // 2026-11-26: 루의 점프 경로 중간(공중)에서 멈추면 바닥으로 내려선다 (루 머리 위에 떠 있던 문제)
            if (!moved && movingHold <= 0 && !climbing)
            {
                SettleDown(ref pos); transform.position = pos;
            }
            // 2026-11-27 5차 3: 루의 점프 경로를 따라 공중을 지날 때는 걷기 그림 대신 점프/낙하 그림, 멀리 떨어져 빨리 따라갈 때는 달리기 그림 (있으면)
            float? under = moved && !climbing ? GroundBelow(pos) : null;
            bool airborne = moved && !climbing && (!under.HasValue || pos.y - under.Value > 0.25f);
            if (climbing) { View.Play("Climb"); View.SetSpeed(moved ? 1f : 0f); }
            else if (airborne) View.Play(pos.y > start.y && View.HasState("Jump") ? "Jump" : View.HasState("Fall") ? "Fall" : View.HasState("Jump") ? "Jump" : "Walk");
            else if (movingHold > 0) View.Play(game.State != null && game.State.Has("venelle_carried") ? "Supported" : (fastFollow && View.HasState("Run") ? "Run" : "Walk"));
            else View.Play("Idle");

            // 끼임·이탈 방지
            float dist = Vector2.Distance(pos, p.transform.position);
            if (p.Hidden) stuckTimer = 0;   // 루가 전선 이동 중이면 합류하지 않는다
            else if (dist > 14f || (!moved && remain > followDistance + 2.5f)) stuckTimer += Time.deltaTime; else stuckTimer = 0;
            if (stuckTimer > 2.0f) Regroup();
            lastPos = pos;
        }

        IEnumerator Wire(PowerLine line, Vector2 exitPos, int exitAbs)
        {
            wiring = true;
            if (line != null) yield return line.Travel(game, transform, View, false);
            else { View.SetVisible(false); yield return new WaitForSeconds(0.4f); transform.position = exitPos; View.SetVisible(true); }
            transform.position = exitPos;
            cursorAbs = exitAbs + 1;
            wiring = false;
        }

        /// <summary>루가 손을 잡고 함께 전원선을 타는 동안 (모습 숨김, 따라가기 정지).</summary>
        public void BeginCarried() { wiring = true; pendingLine = null; View.SetVisible(false); }
        /// <summary>전원선 출구에서 루 바로 뒤에 함께 나온다 (반대편에 남거나 떨어지지 않게).</summary>
        public void EndCarried()
        {
            View.SetVisible(true);
            PlaceBehindPlayer();
            Fx.Spawn("Spark", transform.position + Vector3.up * 0.6f, false, 30, 0.6f);
            wiring = false;
        }

        /// <summary>루 쪽으로 짧게 끌려오기 (손 잡기). 거리가 멀면 바로 옆으로.</summary>
        /// <summary>
        /// 2026-11-27 플레이 메모 3차 3: 승강기에 탄 베넬이 다시 내려 왼쪽을 찍고 돌아오던 문제. 끌려오는 동안에도 따라가기(Update)가
        /// 루의 옛 경로를 따라 움직였고, 도착한 뒤에도 경로 커서가 뒤에 남아 그 길을 되짚어 갔다.
        /// 끌려오는 동안 따라가기를 멈추고, 도착하면 커서를 루의 지금 위치로 옮겨 그 자리에 그대로 서 있게 한다.
        /// </summary>
        public IEnumerator PullTo(Vector2 at, float time, string holdPose = null)
        {
            pulling = true;
            Vector2 from = transform.position;
            View.Play("Walk"); View.Face(at.x > from.x ? 1 : -1);
            for (float t = 0; t < time && this != null; t += Time.deltaTime) { transform.position = Vector2.Lerp(from, at, t / time); yield return null; }
            if (this == null) yield break;
            transform.position = at; View.Play("Idle");
            if (game != null && game.Player != null) ResetCursor();
            following = false; movingHold = 0;
            if (!string.IsNullOrEmpty(holdPose)) HoldPose = holdPose;   // 도착한 자리에 그대로 (루가 아직 걸어오는 중이어도 마중 나가지 않게)
            pulling = false;
        }
        bool pulling;
        public bool Pulling => pulling;

        /// <summary>루 뒤 안전한 바닥으로 순간 합류.</summary>
        public void Regroup()
        {
            stuckTimer = 0;
            var p = game.Player;
            if (p == null) return;
            Vector2 at = (Vector2)p.transform.position + Vector2.left * p.Facing * 0.9f;
            var buf = new Collider2D[4];
            if (Physics2D.OverlapBox(at + Vector2.up * 0.7f, new Vector2(0.5f, 1.2f), 0, solid, buf) > 0) at = p.transform.position;
            transform.position = at;
            Fx.Spawn("Spark", (Vector3)at + Vector3.up * 0.6f, false, 30, 0.6f);
            p.ClearTrail(); p.RecordTrail(false, false);
            ResetCursor();
            pendingLine = null;
        }

        /// <summary>연출 이동이 끝난 뒤: 지금 자리에서 루의 최근 발자취부터 다시 따라간다 (지나온 옛 경로를 되짚지 않게).</summary>
        public void ResyncFollow()
        {
            if (game == null) game = Game.I;
            if (game != null && game.Player != null) ResetCursor();
            following = false; movingHold = 0;
        }

        public void PlaceBehindPlayer()
        {
            var p = game.Player;
            transform.position = (Vector2)p.transform.position + Vector2.left * p.Facing * followDistance;
            p.ClearTrail(); p.RecordTrail(false, false); ResetCursor();
        }
    }
}
