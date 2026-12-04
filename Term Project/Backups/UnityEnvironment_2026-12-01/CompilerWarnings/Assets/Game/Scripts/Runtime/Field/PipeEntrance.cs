using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-27 5차 1번: 문 대신 쓰는 파이프 입구. 조사 키로 들어가거나, 같은 경로를 쓰는 가장자리 출구(TriggerZone.pipe)로 걸어 나가면 이동한다.
    /// 도착 맵은 routes 중 조건(requireFlag 있음, blockFlag 없음)이 맞는 첫 경로. 예: M17 왼쪽 파이프는 쫓겨난 밤에는 틈 통로(M60), 평소에는 쓰레기 홀(M49).
    /// </summary>
    public class PipeEntrance : Interactable
    {
        [System.Serializable]
        public class Route
        {
            public string exitId, map, spawn, requireFlag, blockFlag;
        }
        public List<Route> routes = new List<Route>();
        public string lockedDialogue;
        [Tooltip("파이프 입구의 월드 x (들어가는 연출이 여기까지 걷고 안으로 들어간다)")]
        public float mouthX;

        void Reset() { promptText = "파이프로 들어가기"; }

        public Route Resolve(GameState s)
        {
            if (s == null) return null;
            foreach (var r in routes)
            {
                if (!string.IsNullOrEmpty(r.requireFlag) && !s.Has(r.requireFlag)) continue;
                if (!string.IsNullOrEmpty(r.blockFlag) && s.Has(r.blockFlag)) continue;
                return r;
            }
            return null;
        }

        public override IEnumerator Interact(Game g)
        {
            var r = Resolve(g.State);
            if (r == null)
            {
                if (!string.IsNullOrEmpty(lockedDialogue)) yield return g.Say(lockedDialogue);
                else yield return g.Info("지금은 지나갈 수 없다.");
                yield break;
            }
            yield return g.LoadMap(r.map, r.spawn);
        }

        /// <summary>이 맵의 파이프 입구 (없으면 null).</summary>
        public static PipeEntrance Find(string exitIdPrefix = null)
        {
            foreach (var p in Object.FindObjectsByType<PipeEntrance>(FindObjectsSortMode.None))
                if (string.IsNullOrEmpty(exitIdPrefix) || (p.id ?? "").StartsWith(exitIdPrefix)) return p;
            return null;
        }
    }
}
