using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 잠입 공용 사건 도우미: 짧은 혼잣말, 구간 시작점 저장, 맵을 떠날 때의 구간 보상.
    /// 2026-11-25 재구성으로 옛 정전 실험실 조사 반응(lab_*)과 깨달음 사건은 지웠다 (Notes B 는 경보가 바로 울린다).
    /// </summary>
    public static partial class StoryEvents
    {
        static IEnumerator Mono(Game g, string id) { g.MonologueId(id); yield break; }
        static IEnumerator MonoOnce(Game g, string id) { if (g.State.Once("mono_" + id)) g.MonologueId(id); yield break; }

        static IEnumerator CheckpointHere(Game g)
        {
            // 구간 시작점 (TriggerZone eventId = "checkpoint"): 같은 맵, 같은 위치 근처면 다시 저장하지 않는다
            string key = "cp_" + g.CurrentMapId + "_" + Mathf.RoundToInt(g.Player.transform.position.x / 4f);
            if (g.State.Once(key)) g.Checkpoint(key);
            yield break;
        }

        /// <summary>맵을 떠날 때: 구간 통과 보상(누구나) + 들키지 않고 통과한 보상. 적 처치 보상은 없다.</summary>
        public static void OnLeaveMap(Game g, string mapId)
        {
            Guard.NoGo.Clear();
            var s = g.State;
            if (s == null || string.IsNullOrEmpty(mapId) || !IsStealthMap(mapId)) return;
            if (s.Has("rw_section_" + mapId)) return;
            s.Reward("section_" + mapId, ActionTuning.I.expSection);
            bool watched = false;
            foreach (var se in Sensors.All) if (se != null) { watched = true; break; }
            if (watched && !s.Has("spotted_" + mapId))
            {
                s.Reward("quiet_" + mapId, ActionTuning.I.expQuiet);
                s.D.quietSections++;
                g.UI.Toast("들키지 않고 통과했다");
            }
        }

        public static bool IsStealthMap(string id) => id == "M50" || id == "M27" || id == "M56";

        static IEnumerator ClearHintLater(Game g, float t) { yield return new WaitForSeconds(t); g.UI.hud.SetHint(""); }
    }
}
