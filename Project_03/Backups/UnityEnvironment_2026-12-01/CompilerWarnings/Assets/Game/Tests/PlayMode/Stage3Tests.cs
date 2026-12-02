using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EW.Tests
{
    /// <summary>
    /// 스토리 재구성 단계 3 (메카닉과 보스) 검사. 실제 씬에서 컴포넌트 규칙을 확인한다.
    /// 자동 테스트이며 조작감, 난이도, 연출 타이밍 판단을 대신하지 않는다.
    /// </summary>
    public class Stage3Tests
    {
        string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "ew_s3_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.OverrideDirectory = dir;
            GameInput.AutoAdvance = true; GameInput.AutoReadDelay = 0;
            GameInput.Virtual.ReleaseAll(); GameInput.Virtual.Skip = true;
            GameInput.ClearContexts();
            MenuList.ScriptedChoices.Clear();
            TimeCtl.ClearAll();
            Hazard.ForcePause = false;
        }

        [TearDown]
        public void TearDown()
        {
            GameInput.AutoAdvance = false; GameInput.Virtual.ReleaseAll(); GameInput.Virtual.Skip = false;
            MenuList.ScriptedChoices.Clear();
            Hazard.ForcePause = false;
            if (Game.I != null) UnityEngine.Object.DestroyImmediate(Game.I.gameObject);
            if (PixelScreen.I != null) UnityEngine.Object.DestroyImmediate(PixelScreen.I.gameObject);
            if (AudioManager.I != null) UnityEngine.Object.DestroyImmediate(AudioManager.I.gameObject);
            GameInput.ClearContexts();
            TimeCtl.ClearAll();
            SaveSystem.OverrideDirectory = null;
            try { Directory.Delete(dir, true); } catch { }
        }

        public static Game G => Game.I;
        public static string Status()
        {
            var g = Game.I; if (g == null || g.State == null) return "no game";
            return "map=" + g.CurrentMapId + " ctx=" + GameInput.Context + " cut=" + Cutscene.CurrentId + " ev=" + g.InEvent + " load=" + g.Loading;
        }

        public static IEnumerator Until(Func<bool> cond, float timeout, string what)
        {
            float t = 0;
            while (!cond())
            {
                t += Time.unscaledDeltaTime;
                if (t > timeout) Assert.Fail("시간 초과: " + what + " | " + Status());
                yield return null;
            }
        }

        public static IEnumerator Secs(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }

        /// <summary>검수 프리셋으로 그 사건 앞에서 시작한다 (Esc 검수 도구와 같은 경로).</summary>
        public static IEnumerator StartPreset(string eventId, string venelle = "ally")
        {
            SceneManager.LoadScene("Title");
            yield return Until(() => Game.I != null, 10, "Game 생성");
            yield return null;
            var e = WorldLayout.I.GetEvent(eventId);
            Assert.That(e, Is.Not.Null, eventId);
            var d = ReviewMode.BuildPreset(SaveData.NewGame(), e, venelle, out _);
            G.State = new GameState(d, G.Db);
            G.GoToMap(e.map, string.IsNullOrEmpty(e.spawn) ? "start" : e.spawn);
            yield return Until(() => G.CurrentMapId == e.map && !G.Loading && G.Player != null, 30, e.map + " 로드");
            yield return Until(() => !G.InEvent && !Cutscene.Running, 30, e.map + " 도입");
            for (int i = 0; i < 3; i++) yield return null;
        }

        static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>();
        static object Call(object o, string m, params object[] a) => o.GetType().GetMethod(m, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Invoke(o, a);

        // ================================================================ 베넬 (Notes C)
        [UnityTest]
        public IEnumerator Venelle_LeapSlam_AndPuddleElectrocution()
        {
            yield return StartPreset("ch1_venelle", "pending");
            var b = Find<VenelleBoss>();
            Assert.That(b, Is.Not.Null);
            yield return Until(() => b.Alive, 10, "전투 시작");
            var p = G.Player;
            p.Teleport(new Vector2(b.transform.position.x - 6f, p.transform.position.y));
            Call(b, "BeginLeap");
            Assert.That(b.State, Is.EqualTo(VenelleBoss.VState.LeapWindup));
            yield return Until(() => b.State == VenelleBoss.VState.Recover, 4, "내리꽂기 착지");
            Assert.That(Mathf.Abs(b.transform.position.x - p.transform.position.x), Is.LessThan(1.5f), "루가 있던 자리로 내리꽂는다");
            // 웅덩이 위에서 전기 공격 -> 세 배 피해와 감전
            var puddles = (List<GameObject>)typeof(VenelleBoss).GetField("puddles", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(b);
            var life = (Dictionary<GameObject, float>)typeof(VenelleBoss).GetField("puddleLife", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(b);
            var pd = new GameObject("TestPuddle"); pd.transform.position = b.transform.position; puddles.Add(pd); life[pd] = 30f;
            int hp = b.Hp;
            b.TakeHit(3, 0, p.transform.position, "electric");
            Assert.That(hp - b.Hp, Is.EqualTo(9), "웅덩이 감전 세 배");
            Assert.That(b.Electrocuted, Is.EqualTo(1));
            Assert.That(b.State, Is.EqualTo(VenelleBoss.VState.Recover));
        }

        // ================================================================ 추격 (Notes F2): 닿으면 잡히고, 파이프로 멈춘다
        [UnityTest]
        public IEnumerator Chase_CatchesLu_AndPipeStalls()
        {
            yield return StartPreset("ch3_chase", "flee");
            var c = ChaseWall.Current;
            Assert.That(c, Is.Not.Null, "포식자 추격 시작");
            float x0 = c.X;
            yield return Secs(2.5f);
            Assert.That(c.X, Is.GreaterThan(x0), "다가온다");
            G.RunEvent(StoryEvents.Run(G, "f2_pipe_1"));
            yield return Until(() => !G.InEvent, 5, "파이프");
            Assert.That(c.Stalls, Is.EqualTo(1));
            float xs = c.X; yield return Secs(1f);
            Assert.That(c.X, Is.EqualTo(xs).Within(0.01f), "멈춤");
            G.Player.Teleport(new Vector2(c.X + 0.2f, G.Player.transform.position.y));
            G.Player.ResetCombatTimers();
            yield return Until(() => c == null || c.Caught, 8, "잡힘");
            yield return Until(() => G.State.D.retries >= 1 && !G.Loading, 15, "다시 시작");
        }

        // ================================================================ 펌프 부품 잠입 (Notes H): 빨간 센서와 소리
        [UnityTest]
        public IEnumerator Predator_RedSensorCatches_DashIsHeard()
        {
            yield return StartPreset("ch4_parts", "flee");
            var pr = Find<PredatorPatrol>();
            Assert.That(pr, Is.Not.Null);
            var p = G.Player;
            // 멀리서 대시하면 듣고 다가온다
            p.Teleport(new Vector2(pr.transform.position.x - 8.5f, p.transform.position.y));
            yield return Secs(0.2f);
            int heard = pr.Heard;
            GameInput.Virtual.Tap(Act.Dodge);
            yield return Secs(0.3f);
            Assert.That(pr.Heard, Is.GreaterThan(heard), "대시 소리를 들었다");
            Assert.That(pr.State, Is.EqualTo(PredatorPatrol.PState.Investigate));
            // 바로 앞 빨간 센서
            p.Teleport(new Vector2(pr.transform.position.x + pr.Facing * 4f, p.transform.position.y));
            p.ResetCombatTimers();
            yield return Until(() => pr == null || pr.CaughtLu, 5, "센서에 걸림");
        }

        // ================================================================ 수용소 감시 (2026-11-26 플레이 메모 B11): 위에서 레이저를 쏘는 감시봇. 엄폐물 뒤에 숨으면 통과, 레이저에 닿으면 경보
        [UnityTest]
        public IEnumerator LaserDrone_HiddenPasses_BeamTrips()
        {
            yield return StartPreset("ch7_holding", "ally");
            Assert.That(UnityEngine.Object.FindObjectsByType<FloorLaser>(FindObjectsSortMode.None).Length, Is.EqualTo(0), "바닥 막대 레이저는 없다");
            var drones = UnityEngine.Object.FindObjectsByType<LaserDrone>(FindObjectsSortMode.None).OrderBy(x => x.transform.position.x).ToList();
            Assert.That(drones.Count, Is.GreaterThanOrEqualTo(3), "날아다니는 감시봇");
            var d = drones[0];
            var p = G.Player;
            foreach (var o in drones) { o.x0 = o.x1 = o.transform.position.x > 30f ? 60f : 8f; }   // 시험 동안 다른 감시봇은 멀리
            yield return Secs(0.2f);
            // 엄폐물(13.2) 뒤에 숨은 채로 감시봇이 그 위를 지나가게 한다
            var cover = UnityEngine.Object.FindObjectsByType<HideSpot>(FindObjectsSortMode.None).OrderBy(h => Mathf.Abs(h.transform.position.x - 13.2f)).First();
            p.Teleport(new Vector2(cover.transform.position.x, p.transform.position.y));
            GameInput.Virtual.Hold(Act.Down, true);
            yield return Secs(0.4f);
            Assert.That(p.HiddenInCover, Is.True, "엄폐물 뒤에 숨었다");
            d.x0 = d.x1 = cover.transform.position.x; d.sweep = 0;
            yield return Secs(1.0f);
            Assert.That(d.Tripped, Is.False, "숨어 있으면 레이저에 닿지 않는다");
            GameInput.Virtual.Hold(Act.Down, false);
            p.Teleport(new Vector2(cover.transform.position.x + 3f, p.transform.position.y));
            d.x0 = d.x1 = cover.transform.position.x + 3f;
            yield return Until(() => d == null || d.Tripped, 4, "서 있는 몸에 레이저가 닿는다");
        }

        // ================================================================ 라비엘 (Notes Q): 루의 HP 가 1 만 남으면 멈추고, 한 번 치면 끝
        [UnityTest]
        public IEnumerator Raviel_FightKeepsLuAtOneHp_ThenOneHitEnds()
        {
            yield return StartPreset("ch8_raviel", "ally");
            MenuList.ScriptedChoices.Enqueue(1);   // 싸운다
            G.RunEvent(StoryEvents.Run(G, "q_stop"));
            yield return Until(() => !G.InEvent, 10, "멈춤");
            G.RunEvent(StoryEvents.Run(G, "c8_meet"));
            yield return Until(() => Find<RavielBeast>() != null && Find<RavielBeast>().Active && !G.InEvent, 15, "전투 시작");
            var b = Find<RavielBeast>();
            Assert.That(PlayerController.MinHp, Is.EqualTo(1));
            G.Player.ResetCombatTimers();
            G.Player.Hurt(999, b.transform.position, "physical");
            Assert.That(G.State.D.lu.hp, Is.EqualTo(1), "HP 1 에서 멈춘다");
            yield return Secs(0.3f);
            Assert.That(b.Trembling, Is.True, "떨기만 한다");
            b.TakeHit(1, 0, G.Player.transform.position, "physical");
            Assert.That(b.Defeated, Is.True, "한 번 치면 끝");
            yield return Until(() => G.CurrentMapId == "M33" && !G.Loading, 30, "연구실로");
            Assert.That(PlayerController.MinHp, Is.EqualTo(0));
        }

        // ================================================================ 메이린 (Notes O2): 실리콘 스프레이 위를 롤러로 지나가면 미끄러진다
        [UnityTest]
        public IEnumerator Meilin_SlipsOnSilicone()
        {
            yield return StartPreset("ch7_meilin", "ally");
            var b = Find<MeilinNotesBoss>();
            Assert.That(b, Is.Not.Null); Assert.That(b.Active, Is.True);
            b.SetSlick(b.arenaMin, b.arenaMax);
            yield return Until(() => b.Slips > 0, 20, "롤러 돌진 중 미끄러짐");
            Assert.That(b.StunLeft, Is.GreaterThan(1f));
        }

        // ================================================================ 라크리모사 (Notes T): 스피커를 부수면 공격이 약해진다
        [UnityTest]
        public IEnumerator Lacrimosa_SpeakersRaiseDamage_BreakingThemLowersIt()
        {
            yield return StartPreset("ch9_lacrimosa", "ally");
            var b = Find<LacrimosaNotesBoss>();
            Assert.That(b, Is.Not.Null);
            yield return Until(() => b.AttacksDone >= 1, 15, "첫 공격");
            Assert.That(b.damageScale, Is.EqualTo(1.75f).Within(0.01f));
            foreach (var s in b.speakers) s.TakeHit(9, 0, Vector2.zero, "electric");
            Assert.That(b.LiveSpeakers, Is.EqualTo(0));
            yield return Until(() => b.AttacksDone >= 2, 15, "다음 공격");
            Assert.That(b.damageScale, Is.EqualTo(1f).Within(0.01f));
        }

        // ================================================================ 폐쇄 타이머 (Notes S)
        [UnityTest]
        /// <summary>2026-11-26 플레이 메모 M56: 회랑 중간 문까지의 타임어택은 없다. 비상구 복도의 경비 기계는 경보 상태로 쫓아온다.</summary>
        public IEnumerator Lockdown_NoTimeAttack_AlertedMachines()
        {
            yield return StartPreset("ch9_lockdown", "ally");
            Assert.That(G.State.Has("s_lockdown"), Is.True);
            Assert.That(LockdownTimer.I == null || !LockdownTimer.I.enabled, Is.True, "타임어택 없음");
            G.GoToMap("M56", "start");
            yield return Until(() => G.CurrentMapId == "M56" && !G.Loading && !G.InEvent, 20, "비상구 복도");
            var machines = UnityEngine.Object.FindObjectsByType<RelentlessAlert>(FindObjectsSortMode.None);
            Assert.That(machines.Length, Is.EqualTo(4), "경보 상태 경비 기계 넷");
            G.RunEvent(StoryEvents.Run(G, "s_exit"));
            yield return Until(() => G.State.Has("s_exit_denied") && !G.InEvent, 10, "카드 거절");
        }
    }
}
