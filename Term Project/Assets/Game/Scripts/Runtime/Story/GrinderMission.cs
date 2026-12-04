using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-27 5차 2-1: 분쇄기 홀(M50) 미션 상태. 목표 문구를 전역 진행도(맵의 기본 목표 "펌프 부품 셋을 찾는다")가 아니라 이 미션 상태에서 만든다.
    /// 상태는 모두 저장 데이터의 플래그 (k_spray_1~3, k_wire_found, k_pipes_found, k_report_done, k_ready, k_lure_done, k_grind_done) 라서
    /// 체크포인트 저장 때 함께 저장되고, 포식자에게 잡혀 되살아나면 그 저장 그대로 돌아온다. 뿌리기, 전선, 파이프를 마칠 때마다 체크포인트를 저장한다.
    /// 예전 원인: 되살아나면 맵 이동이 목표 문구를 지우고, 준비 혼잣말(목표 줄)은 한 번만 나와서 비어 있는 목표 대신 일시정지 메뉴가 맵의 기본 목표
    /// ("포식자를 피해 펌프 부품 셋을 찾는다")를 보여 주었다. 뿌린 웅덩이도 맵을 다시 읽으면 사라졌다.
    /// </summary>
    public static class GrinderMission
    {
        public enum Stage { None, Parts, PartsReturn, Prep, Report, Ready, Operation, Done }

        public static readonly int[] SprayIds = { 1, 2, 3 };

        public static Stage Get(GameState s)
        {
            if (s == null) return Stage.None;
            if (s.Has("k_grind_done")) return Stage.Done;
            if (s.Has("k_ready")) return s.Has("k_lure_done") ? Stage.Operation : Stage.Ready;
            if (s.Has("k_report_done")) return Stage.Report;
            if (s.Has("j_night_done")) return Stage.Prep;
            if (s.Has("g2_net_done") && !s.Has("h_return_done")) return s.Has("h_parts_done") ? Stage.PartsReturn : Stage.Parts;
            return Stage.None;
        }

        /// <summary>아직 용액을 뿌리지 않은 자리 번호 (1~3).</summary>
        public static List<int> SprayLeft(GameState s)
        {
            var o = new List<int>();
            if (s == null) return o;
            foreach (var i in SprayIds) if (!s.Has("k_spray_" + i)) o.Add(i);
            return o;
        }

        /// <summary>용액 자리 n 에 지금 뿌릴 수 있는가 (미션 단계가 준비 단계이고 아직 안 뿌림, 혼자면 뿌리는 단계가 없다).</summary>
        public static bool CanSpray(GameState s, int n, bool solo) => !solo && Get(s) == Stage.Prep && !s.Has("k_spray_" + n);

        public static string Goal(GameState s, bool solo)
        {
            switch (Get(s))
            {
                case Stage.Parts:
                    {
                        int left = 0; foreach (var p in new[] { "part_pump", "part_pipe", "part_filter" }) if (!s.Has(p)) left++;
                        return "포식자를 피해 펌프 부품을 찾는다 (남은 부품 " + left + ")";
                    }
                case Stage.PartsReturn: return "찾은 부품을 008 에게 가져간다";
                case Stage.Prep:
                    {
                        int left = solo ? 0 : SprayLeft(s).Count;
                        if (left > 0) return "쉬고 있는 포식자 주변 바닥에 용액을 뿌린다 (남은 곳 " + left + ")";
                        if (!s.Has("k_wire_found")) return "분쇄기 옆 끊어진 전선을 찾는다";
                        if (!solo && !s.Has("k_pipes_found")) return "위쪽 거대한 파이프를 살펴본다";
                        return "008 에게 돌아가 준비한 것을 알린다";
                    }
                case Stage.Report: return "준비가 되면 008 에게 말을 건다";
                case Stage.Ready: return "포식자를 분쇄기 쪽으로 끌고 가 배선관을 조작한다";
                case Stage.Operation: return "분쇄기에 전기를 넣어 포식자를 처리한다";
                default: return "";
            }
        }

        /// <summary>M50 에 들어올 때와 미션 상태가 바뀔 때: 목표 문구와 뿌린 웅덩이를 상태에 맞춘다.</summary>
        public static void Apply(Game g)
        {
            if (g == null || g.State == null || g.UI == null) return;
            bool solo = !(g.State.VenelleIsAlly);
            g.UI.hud.SetGoal(Goal(g.State, solo));
            if (g.CurrentMapId != "M50") return;
            // 용액 자리는 준비 단계에서만 조사할 수 있다 (작전 날, 작전 중에는 숨긴다)
            foreach (var i in SprayIds)
            {
                var go = GameObject.Find("Inspect_m50_spray" + i);
                var it = go != null ? go.GetComponent<Inspect>() : null;
                if (it != null) it.enabled = CanSpray(g.State, i, solo);
            }
            foreach (var i in SprayIds)
                if (g.State.Has("k_spray_" + i) && !g.State.Has("k_solution_skipped") && GameObject.Find("AcidPuddle_" + i) == null)
                {
                    var mk = Marker.Find("spray" + i);
                    if (mk != null) Puddle(g, i, mk.transform.position);
                }
        }

        /// <summary>바닥에 남는 용액 웅덩이 (그림 자리: 초록 반투명 띠). 자리 번호로 이름을 붙여 다시 들어와도 한 번만 만든다.</summary>
        public static GameObject Puddle(Game g, int n, Vector2 at)
        {
            var old = GameObject.Find("AcidPuddle_" + n); if (old != null) return old;
            var go = new GameObject("AcidPuddle_" + n);
            go.transform.position = new Vector3(at.x + 1.2f, at.y + 0.04f, 0);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = g.Config.pixel; sr.color = new Color(0.45f, 0.95f, 0.35f, 0.45f); sr.sortingOrder = 3;
            float sz = sr.sprite != null ? sr.sprite.bounds.size.x : 0.125f;
            go.transform.localScale = new Vector3(2.6f / sz, 0.1f / sz, 1);
            return go;
        }
    }
}
