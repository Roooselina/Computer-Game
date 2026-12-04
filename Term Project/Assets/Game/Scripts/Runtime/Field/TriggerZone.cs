using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 들어가면 실행되는 영역: 맵 이동, 스토리 이벤트, 동료 말풍선 조건.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class TriggerZone : MonoBehaviour
    {
        public enum Kind { MapExit, Event, Bubble }
        public Kind kind;
        public string targetMap;
        public string targetSpawn;
        public string eventId;
        public string bubbleCond;
        [Tooltip("이 플래그가 있어야 동작")]
        public string requireFlag;
        [Tooltip("이 플래그가 있으면 동작하지 않음")]
        public string blockFlag;
        [Tooltip("조건 미충족일 때 안내 (대사 id)")]
        public string blockedDialogue;
        [Tooltip("2026-11-27 5차 1번: 파이프 입구와 같은 경로를 쓰는 가장자리 출구 (도착 맵은 파이프가 정한다)")]
        public PipeEntrance pipe;
        bool inside;
        bool armed;     // 맵에 들어온 직후 이미 영역 안이면 한 번 벗어난 뒤에 동작
        BoxCollider2D box;

        static readonly List<TriggerZone> all = new List<TriggerZone>();
        void OnEnable() { all.Add(this); box = GetComponent<BoxCollider2D>(); }
        void OnDisable() { all.Remove(this); }

        // 2026-11-26 맵 경계 (플레이 메모 1-A): 맵 가장자리의 출구는 벽이 뚫린 칸이고 그 바깥에는 바닥도 벽도 없다.
        // 조건이 안 맞아 막힌 출구는 예전에는 대사만 띄우고 몸은 막지 않아, 대시나 계속 걷기로 맵 밖으로 떨어졌다.
        // 막혀 있는 동안 출구 칸의 바깥쪽 절반을 실제 벽으로 닫는다 (안쪽 절반까지는 들어와 안내 대사를 본다).
        BoxCollider2D gate;
        bool gateChecked;

        /// <summary>지금 이 영역이 동작하는가 (막힘 / 필요 플래그).</summary>
        public bool Passable(Game g)
        {
            if (!string.IsNullOrEmpty(blockFlag) && g.State.Has(blockFlag) && !(blockFlag == "c6_combat_locked" && g.State.Has("c3_boss_done"))) return false;
            if (!string.IsNullOrEmpty(requireFlag) && !g.State.Has(requireFlag)) return false;
            return true;
        }

        void UpdateGate(Game g)
        {
            if (kind != Kind.MapExit || g.Map == null) return;
            if (!gateChecked)
            {
                gateChecked = true;
                var mb = g.Map.bounds; var zb = box.bounds;
                int side = zb.min.x <= mb.xMin + 0.05f ? -1 : zb.max.x >= mb.xMax - 0.05f ? 1 : 0;
                if (side == 0) return;   // 맵 안쪽의 출구 (문 등): 바깥으로 떨어질 일이 없다
                var go = new GameObject("ExitGate");
                go.transform.SetParent(transform, false);
                gate = go.AddComponent<BoxCollider2D>();
                float w = zb.size.x / 2f;
                gate.size = new Vector2(w, zb.size.y + 2f);
                // 바깥쪽 절반 (월드 기준). 영역 크기는 BoxCollider2D 의 size/offset 이고 transform 은 크기 1.
                gate.offset = new Vector2(box.offset.x + side * w / 2f, box.offset.y);
            }
            if (gate != null) gate.enabled = !Passable(g);
        }

        void Update()
        {
            var g = Game.I;
            if (g == null || g.Player == null || g.State == null) return;
            UpdateGate(g);
            bool now = box.OverlapPoint((Vector2)g.Player.transform.position + Vector2.up * 0.5f);
            if (!armed) { armed = true; inside = now; return; }
            if (now && !inside && g.FieldInputAllowed)
            {
                inside = true;
                Fire(g);
            }
            else if (!now) inside = false;
        }

        void Fire(Game g)
        {
            if (!Passable(g))
            {
                if (!string.IsNullOrEmpty(blockedDialogue)) g.RunEvent(Blocked(g));
                return;
            }
            switch (kind)
            {
                case Kind.MapExit:
                    if (pipe != null) { var r = pipe.Resolve(g.State); if (r != null) g.GoToMap(r.map, r.spawn); }
                    else g.GoToMap(targetMap, targetSpawn);
                    break;
                case Kind.Event: g.RunEvent(StoryEvents.Run(g, eventId)); break;
                case Kind.Bubble: g.Bubbles.Request(bubbleCond); break;
            }
        }

        IEnumerator Blocked(Game g)
        {
            yield return g.Say(blockedDialogue);
            // 막힌 출구에서 한 걸음 물러난다. 방향은 항상 맵 안쪽 (예전에는 영역 중심에서 멀어지는 쪽이라
            // 루가 영역 중심을 넘어 있으면 바깥으로 걸어 나갔다).
            var p = g.Player;
            if (p == null) yield break;
            float mid = g.Map != null ? g.Map.bounds.center.x : p.transform.position.x;
            float dir = Mathf.Sign(mid - transform.position.x);
            if (dir == 0) dir = -1;
            yield return p.WalkTo(transform.position.x + box.offset.x + dir * (box.size.x / 2f + 0.8f));
        }
    }
}
