using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 장면 연출. 대사 원문은 dialogue_ko.json 에 있고 여기서는 ID 로만 부른다.
    /// 2026-11-25 스토리 재구성: 기준은 Docs/설정/스토리/NOTES_STORY.md, 맵과 사건 대응은 Docs/기획/REBUILD_PLAN.md.
    /// 모든 1회성 사건은 플래그로 중복 실행을 막고, 컷신은 Cutscene.Play 로 실행해 건너뛰기와 완료 상태 적용을 보장한다.
    /// 파일 구성:
    ///   StoryEventsQwer.cs     프롤로그, 컴퓨터 안, 실험실, 베넬 등장과 전투 (A~C)
    ///   StoryEventsRebuildA.cs 상자 장면부터 베넬의 방까지 (D~M, 1~6장)
    ///   StoryEventsRebuildB.cs 수용소부터 라크리모사와 강림까지 (N~U, 7~9장)
    ///   StoryEventsRebuildC.cs 바이너리 분석기, 최종전, 엔딩 (V~X, 10~11장)
    /// 장 번호는 내부 데이터(chapterId)에만 두고 화면에 장 제목 카드를 띄우지 않는다.
    /// </summary>
    public static partial class StoryEvents
    {
        static readonly Dictionary<string, Func<Game, IEnumerator>> events = new Dictionary<string, Func<Game, IEnumerator>>
        {
            { "checkpoint", g => CheckpointHere(g) },
            // 컴퓨터 안 탐색
            { "pc_photo", g => Mono(g, "pc_photo_m") }, { "pc_trash", g => Mono(g, "pc_trash_m") },
            { "pc_internet", PcInternet }, { "pc_guide", PcGuide }, { "pc_status", g => g.Say("pc_status") },
            { "pc_log", g => PcLog(g, false) }, { "pc_exit", g => PcLog(g, true) },
            { "pc_enter", g => Nothing() },
            // 실험실
            { "lab_tank_label", g => SayRepeatOnce(g, "lab_clue_tank") },
            { "c01_door", LabDoor },
        };

        /// <summary>2026-11-28 6차 6번: 마지막으로 시작한 사건 id 와 맵 진입 (연출 기록이 어느 사건에서 시작했는지 알려고).</summary>
        public static string LastRunId = "", LastEnterMap = "";

        public static IEnumerator Run(Game g, string id)
        {
            if (string.IsNullOrEmpty(id)) yield break;
            LastRunId = id;
            if (events.TryGetValue(id, out var f)) yield return f(g);
            else if (rebuildA.TryGetValue(id, out var f2)) yield return f2(g);
            else if (rebuildB.TryGetValue(id, out var f3)) yield return f3(g);
            else if (rebuildC.TryGetValue(id, out var f4)) yield return f4(g);
            else Debug.LogError("[EW] 없는 이벤트 id: " + id);
        }

        public static IEnumerable<string> EventIds
        {
            get
            {
                foreach (var k in events.Keys) yield return k;
                foreach (var k in rebuildA.Keys) yield return k;
                foreach (var k in rebuildB.Keys) yield return k;
                foreach (var k in rebuildC.Keys) yield return k;
            }
        }

        static IEnumerator Nothing() { yield break; }

        static IEnumerator SayOnce(Game g, string id)
        {
            if (!g.State.Once("done_" + id)) yield break;
            yield return g.Say(id);
        }

        /// <summary>같은 대사를 다시 봐도 되는 조사 (반복 가능).</summary>
        static IEnumerator SayRepeatOnce(Game g, string id) { yield return g.Say(id); }

        static Actor A(string id) => Actor.Find(id);
        static Vector2 M(string id, Vector2 fb = default) => Marker.Pos(id, fb);
        static Vector2 LuPos(Game g) => g.Player != null ? (Vector2)g.Player.transform.position : Vector2.zero;

        // ============================================================ 맵 진입
        /// <summary>도입 연출이 직접 화면을 여는 장소 (불러오기 직후 검은 화면 유지).</summary>
        public static bool WantsBlackIntro(Game g, string mapId)
        {
            var s = g.State;
            if (s == null) return false;
            switch (mapId)
            {
                case "P01": return !s.Has("op_village_done");
                case "P02": return !s.Has("op_house_done");
                case "P03": return !s.Has("op_desktop_land");
                case "C01": return !s.Has("op_tank_done");
                case "C02": return !s.Has("c3_boss_intro");
                case "M15": return s.Has("d_to_box") && !s.Has("d_box_done");
                case "M16": return !s.Has("e2_crash_done");
                case "M54": case "M55": return true;
                case "M40": return !s.Has("v_fall_done");
                case "M44": return !s.Has("w_confront_done");
                case "M46": return !s.Has("x_done");
            }
            return false;
        }

        public static IEnumerator OnMapEnter(Game g, string mapId)
        {
            LastRunId = "enter:" + mapId; LastEnterMap = mapId;
            var s = g.State;
            switch (mapId)
            {
                case "P01":
                    s.D.chapterId = "prologue";
                    if (!s.Has("op_village_done")) yield return Cutscene.Play(g, "op_village", Village2(g), FinVillage2);
                    yield return g.LoadMap("P02", "start");
                    break;
                case "P02":
                    if (!s.Has("op_house_done")) yield return Cutscene.Play(g, "op_house", House2(g), FinHouse2);
                    yield return g.LoadMap("P03", "start");
                    break;
                case "P03":
                    s.D.chapterId = "ch1";
                    // 착지 연출 뒤 바로 조작. 안내서와 접속 기록 조사 후에 강제 전송 (PcLog)
                    if (!s.Has("op_desktop_land")) yield return Cutscene.Play(g, "op_desktop_land", DesktopLand(g), FinDesktopLand);
                    else if (s.Has("op_desktop_done")) yield return g.LoadMap("C01", "tank");
                    break;
                case "C01":
                    s.D.chapterId = "ch1";
                    if (!s.Has("op_tank_done")) yield return Cutscene.Play(g, "op_tank", LabScene(g), FinLabScene);
                    break;
                case "C02":
                    yield return VenelleCorridor(g);
                    break;
                default:
                    yield return OnEnterRebuildA(g, mapId);   // 상자 장면 ~ 6장
                    yield return OnEnterRebuildB(g, mapId);   // 7~9장
                    yield return OnEnterRebuildC(g, mapId);   // 10~11장
                    break;
            }
        }

        static IEnumerator DropDebris(Transform t, Vector3 final, float delay)
        {
            yield return Cutscene.Wait(delay);
            Vector3 from = t.position;
            for (float k = 0; k < 0.35f; k += Time.deltaTime)
            {
                if (t == null) yield break;
                float e = k / 0.35f; t.position = Vector3.Lerp(from, final, e * e);
                yield return null;
            }
            if (t == null) yield break;
            t.position = final;
            Sfx.Play("sfx_debris", 0.5f, 1.1f);
            Fx.Spawn("Smoke", final + Vector3.up * 0.3f, false, 20, 1f);
        }

        /// <summary>실험실 문: Notes B "나갈 때에 애니메이션 효과 없이 바로 복도로".</summary>
        static IEnumerator LabDoor(Game g)
        {
            if (!g.State.Has("op_tank_done")) yield break;
            g.State.Set("c1_left_lab");
            // 2026-11-26 플레이 메모 B1: 실험실 통에서 도망쳐 복도에 나오면 경보등이 왱왱 돈다 (베넬 전투가 끝나면 Facility.AlarmOn 이 꺼진다)
            g.State.Set(Facility.AlarmFlag);
            yield return g.LoadMap("M58", "start");   // 2026-11-26: 베넬을 만나기 전 복도 (복원)
        }
    }
}
