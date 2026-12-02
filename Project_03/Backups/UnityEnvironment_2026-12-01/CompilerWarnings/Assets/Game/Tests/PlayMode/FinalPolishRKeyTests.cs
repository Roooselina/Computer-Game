using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EW.Tests
{
    /// <summary>
    /// 2026-11-30 R 키 기믹 (외부 전력 방전, 슬롯 R = pull) 배치 시험. 실제 입력 경로(가상 R 키)로 누른다. 자동 시험이며 사람 플레이를 대신하지 않는다.
    /// 결과는 Temp/EWBridge/fp_report.txt.
    /// </summary>
    public class FinalPolishRKeyTests
    {
        static Game G => Game.I;
        static void Report(string s) => FinalPolishTests.Report("R 키: " + s);

        static IEnumerator Ready(float t = 90f)
        {
            GameInput.AutoAdvance = true; GameInput.Virtual.Skip = true;
            for (float k = 0; k < t && !(!Cutscene.Running && G.FieldInputAllowed && !G.InEvent); k += Time.unscaledDeltaTime) yield return null;
            GameInput.Virtual.Skip = false;
            yield return new WaitForSecondsRealtime(0.3f);
        }

        static IEnumerator PressR()
        {
            // 순간 이동 뒤 카메라가 따라올 때까지 (R 은 화면 안의 전원과 대상만 고른다)
            var rig = CameraRig.Main; if (rig != null && G.Player != null) rig.SnapTo(G.Player.transform.position);
            yield return new WaitForSecondsRealtime(0.8f);
            GameInput.Virtual.Tap(Act.Skill3);
            for (int i = 0; i < 4; i++) yield return null;
            yield return new WaitForSecondsRealtime(1.4f);   // 준비 동작 + 번개 연출
        }

        static void Place(float x)
        {
            var p = G.Player; var y = p.transform.position.y;
            p.Teleport(new Vector2(x, y)); p.SetFacing(1);
            G.State.D.lu.charge = G.State.MaxCharge("lu");
        }

        /// <summary>
        /// M63 (학습): 전원 옆에서 R -> 순찰 경비봇이 쓰러진다, 전하 1 소모, 쿨다운 동안 다시 눌러도 두 번 나가지 않는다, 일시정지 중 R 은 아무 일도 하지 않는다.
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator FP_RKey_M63_TutorialKnocksOutGuard()
        {
            var fp = new FinalPolishTests(); fp.SetUp();
            yield return FinalPolishTests.Boot("ch1_venelle");
            G.GoToMap("M63", "start");
            for (float t = 0; t < 40f && (G.CurrentMapId != "M63" || G.Loading); t += Time.unscaledDeltaTime) yield return null;
            yield return Ready();
            Assert.That(PowerSource.All.Count(s => s != null && s.id == "M63_power"), Is.EqualTo(1), "M63 전원");
            var guard = UnityEngine.Object.FindObjectsByType<Guard>(FindObjectsSortMode.None).First(g => g.guardId == "M63_g2");
            Place(16.0f);
            guard.transform.position = new Vector3(19.5f, guard.transform.position.y, 0);
            yield return null;
            // 일시정지 중 R
            GameInput.Virtual.Tap(Act.Cancel);
            for (float t = 0; t < 5f && GameInput.Context != InputCtx.Pause; t += Time.unscaledDeltaTime) yield return null;
            int c0 = G.State.D.lu.charge;
            GameInput.Virtual.Tap(Act.Skill3);
            for (int i = 0; i < 10; i++) yield return null;
            bool pausedNothing = G.State.D.lu.charge == c0 && guard.State != Guard.GState.Down;
            GameInput.Virtual.Tap(Act.Cancel);
            for (float t = 0; t < 5f && GameInput.Context != InputCtx.Gameplay; t += Time.unscaledDeltaTime) yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
            // R
            c0 = G.State.D.lu.charge;
            yield return PressR();
            bool down = guard.State == Guard.GState.Down;
            int used = c0 - G.State.D.lu.charge;
            // 쿨다운 안에서 연타
            int c1 = G.State.D.lu.charge;
            GameInput.Virtual.Tap(Act.Skill3); yield return null; GameInput.Virtual.Tap(Act.Skill3);
            yield return new WaitForSecondsRealtime(0.3f);
            bool noDouble = G.State.D.lu.charge >= c1 - 1;
            Report("M63 일시정지 중 R 무시 " + pausedNothing + ", R -> 경비봇 쓰러짐 " + down + ", 전하 사용 " + used + ", 연타 중복 없음 " + noDouble + ", 실패 이유 '" + G.Player.Skills.LastFail + "'");
            Assert.That(pausedNothing, Is.True, "일시정지 중 R 은 막힌다");
            Assert.That(down, Is.True, "R 로 경비봇을 쓰러뜨린다 (" + G.Player.Skills.LastFail + ")");
            Assert.That(used, Is.EqualTo(1), "전하 1 사용");
            Assert.That(noDouble, Is.True, "쿨다운 안의 연타로 두 번 나가지 않는다");
            fp.TearDown();
        }

        /// <summary>
        /// M24 (환경): 전력이 끊긴 숙소 문. R -> 제어판에 전력 -> r_M24_dorm 플래그, 문이 열리고 배터리가 나타난다.
        /// 다시 R 을 눌러도 같은 문에 또 쓰이지 않는다. 맵을 다시 들어와도, 저장 뒤 이어하기에도 열린 상태가 남는다.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator FP_RKey_M24_PowerDoor_StatePersists()
        {
            var fp = new FinalPolishTests(); fp.SetUp();
            yield return FinalPolishTests.Boot("ch6_room");
            yield return Ready();
            Assert.That(G.State.Has("r_M24_dorm"), Is.False, "처음엔 닫혀 있다");
            var bat = UnityEngine.Object.FindObjectsByType<BatteryPack>(FindObjectsSortMode.InstanceID).FirstOrDefault(b => b.id == "battery_r_M24_dorm");
            yield return null;
            bool hiddenBefore = bat == null || !bat.gameObject.activeInHierarchy;
            Place(23.4f);
            int c0 = G.State.D.lu.charge;
            yield return PressR();
            bool open = G.State.Has("r_M24_dorm");
            yield return null;
            bat = UnityEngine.Object.FindObjectsByType<BatteryPack>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID).FirstOrDefault(b => b.id == "battery_r_M24_dorm");
            bool batShown = bat != null && bat.gameObject.activeInHierarchy;
            int used = c0 - G.State.D.lu.charge;
            // 다시 R: 이미 열린 문은 대상이 아니다
            yield return new WaitForSecondsRealtime(1.6f);
            int c1 = G.State.D.lu.charge;
            yield return PressR();
            bool notReused = G.State.D.lu.charge == c1;
            // 맵 다시 들어오기
            G.GoToMap("M24", "start");
            for (float t = 0; t < 40f && G.Loading; t += Time.unscaledDeltaTime) yield return null;
            yield return Ready(20f);
            yield return null;
            bat = UnityEngine.Object.FindObjectsByType<BatteryPack>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID).FirstOrDefault(b => b.id == "battery_r_M24_dorm");
            bool afterReenter = G.State.Has("r_M24_dorm") && bat != null && bat.gameObject.activeInHierarchy;
            // 저장 -> 이어하기
            G.SaveNow("fp_rkey", false);
            yield return null;
            bool ok = G.ContinueGame(out string msg);
            for (float t = 0; t < 40f && (G.Loading || !G.FieldInputAllowed); t += Time.unscaledDeltaTime) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            bool afterLoad = G.State.Has("r_M24_dorm");
            Report("M24 처음 배터리 숨김 " + hiddenBefore + ", R -> 문 열림 " + open + ", 배터리 보임 " + batShown + ", 전하 사용 " + used + ", 다시 R 에 또 쓰이지 않음 " + notReused
                + ", 다시 들어와도 열림 " + afterReenter + ", 이어하기 " + ok + " 뒤 열림 " + afterLoad);
            Assert.That(hiddenBefore, Is.True);
            Assert.That(open, Is.True, "R 로 문이 열린다 (" + G.Player.Skills.LastFail + ")");
            Assert.That(batShown, Is.True, "열린 문 안의 배터리");
            Assert.That(used, Is.EqualTo(1));
            Assert.That(notReused, Is.True, "같은 문에 두 번 쓰이지 않는다");
            Assert.That(afterReenter, Is.True, "맵을 다시 들어와도 열린 상태");
            Assert.That(ok && afterLoad, Is.True, "저장 뒤 이어하기에도 열린 상태 " + msg);
            fp.TearDown();
        }

        /// <summary>M27, M56 (전투 결합): 맵에 전원이 있고, 전원 옆에서 R 로 가까운 경비 기계를 쓰러뜨릴 수 있다 (경비를 전원 근처로 옮겨 확인).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator FP_RKey_CombatMaps_SourcesKnockOutGuards()
        {
            var lines = new List<string>(); var fails = new List<string>();
            foreach (var (preset, map, srcId, luX, gx, gdy) in new[] { ("ch7_holding", "M27", "M27_power_w", 35.2f, 39.5f, 0f), ("ch9_exit", "M56", "M56_power_b", 26f, 30f, 2.6f) })
            {
                var fp = new FinalPolishTests(); fp.SetUp();
                yield return FinalPolishTests.Boot(preset);
                yield return Ready();
                var src = PowerSource.All.FirstOrDefault(s => s != null && s.id == srcId);
                // 시험용 경비 하나 (그 맵의 경비 종류)
                var go = new GameObject("TestGuard");
                float floor = G.Player.transform.position.y;
                go.transform.position = new Vector3(gx, floor + gdy, 0);
                var gd = go.AddComponent<Guard>(); gd.guardId = "fp_test"; gd.enemyId = gdy > 0 ? "capture_drone" : "patrol_guard"; gd.flying = gdy > 0; gd.patrolMin = gx - 0.5f; gd.patrolMax = gx + 0.5f; gd.startFacing = -1;
                yield return new WaitForSecondsRealtime(0.5f);
                Place(luX);
                yield return PressR();
                bool down = gd != null && gd.State == Guard.GState.Down;
                lines.Add(map + " 전원 " + (src != null ? src.displayName : "없음") + ", R -> 경비 쓰러짐 " + down + " (" + G.Player.Skills.LastFail + ")");
                if (src == null) fails.Add(map + ": 전원 없음"); else if (!down) fails.Add(map + ": 쓰러지지 않음 " + G.Player.Skills.LastFail);
                fp.TearDown();
                yield return null;
            }
            foreach (var l in lines) Report(l);
            Assert.That(fails, Is.Empty, string.Join("\n", fails));
        }
    }
}
