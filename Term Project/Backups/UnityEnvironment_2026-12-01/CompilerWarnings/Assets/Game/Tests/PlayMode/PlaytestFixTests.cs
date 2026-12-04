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
    /// 2026-11-26 플레이 메모 1-A 재현과 고침 확인: P01 현재 목표 창, M50 숨기와 부품, 포식자에게 잡힌 뒤 다시 시작, C02 조작 안내 문구.
    /// 자동 테스트이며 사람 플레이가 아니다.
    /// </summary>
    public class PlaytestFixTests
    {
        string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "ew_pf_" + Guid.NewGuid().ToString("N"));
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

        static Game G => Game.I;
        static IEnumerator Until(Func<bool> c, float t, string w) => Stage3Tests.Until(c, t, w);
        static IEnumerator Secs(float s) => Stage3Tests.Secs(s);

        /// <summary>Esc 로 일시정지를 열고 현재 목표를 고른 뒤, 안내를 넘기고 Esc 로 닫으면 원래 화면(게임 조작)으로 돌아온다.</summary>
        static IEnumerator OpenGoalAndBack(string where)
        {
            GameInput.AutoAdvance = false; GameInput.Virtual.Skip = false;
            yield return Until(() => G.FieldInputAllowed, 30, where + " 조작 가능");
            GameInput.Virtual.Tap(Act.Cancel);
            yield return Until(() => GameInput.Context == InputCtx.Pause, 5, where + " 일시정지 열림");
            // 현재 목표 창은 Space, Esc, Enter 어느 것으로도 닫힌다 (메모: 어떤 버튼을 눌러도 돌아가지 않음)
            foreach (var key in new[] { Act.Cancel, Act.Skip, Act.Interact })
            {
                MenuList.ScriptedChoices.Enqueue(5);   // "현재 목표" (Menus.cs optList 순서. 2026-11-30: 기록, 기술 장착을 빼서 7 -> 5)
                yield return Until(() => PauseMenu.GoalOpen, 5, where + " 목표 창 열림");
                yield return Secs(0.2f);
                GameInput.Virtual.Tap(key);
                yield return Until(() => !PauseMenu.GoalOpen && GameInput.Context == InputCtx.Pause, 5, where + " " + key + " 로 목표 창 닫히고 메뉴로");
                yield return Secs(0.2f);
            }
            yield return Secs(0.2f);
            GameInput.Virtual.Tap(Act.Cancel);
            yield return Until(() => G.FieldInputAllowed && GameInput.Context == InputCtx.Gameplay, 5, where + " 일시정지 닫히고 게임으로");
            GameInput.AutoAdvance = true; GameInput.Virtual.Skip = true;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator GoalWindow_ClosesBackToGame_P01AndP03()
        {
            SceneManager.LoadScene("Title");
            yield return Until(() => Game.I != null, 10, "Game 생성");
            yield return null;
            // P01: 불타는 마을 연출이 끝난 뒤 그 맵에 머문 상태 (검수 이동, 이어하기와 같은 상태)
            var d = SaveData.NewGame(); d.flags.Add("op_village_done");
            G.State = new GameState(d, G.Db);
            G.GoToMap("P01", "start");
            yield return Until(() => G.CurrentMapId != null && !G.Loading, 30, "P01 이후 로드");
            yield return Until(() => G.CurrentMapId == "P03" && !G.Loading && !G.InEvent && !Cutscene.Running, 60, "P03 도착");
            yield return OpenGoalAndBack("P03");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator GoalWindow_ClosesBackToGame_DuringP01Intro()
        {
            SceneManager.LoadScene("Title");
            yield return Until(() => Game.I != null, 10, "Game 생성");
            yield return null;
            GameInput.AutoAdvance = false; GameInput.Virtual.Skip = false;
            G.NewGame();
            yield return Until(() => G.CurrentMapId == "P01" && !G.Loading && Cutscene.Running, 30, "P01 연출");
            yield return Secs(1.5f);
            // 연출 중 Esc: 일시정지가 열리면 닫기까지 되어야 하고, 안 열리면 연출이 그대로 이어진다
            GameInput.Virtual.Tap(Act.Cancel);
            yield return Secs(0.5f);
            if (GameInput.Context == InputCtx.Pause)
            {
                MenuList.ScriptedChoices.Enqueue(7);
                yield return Until(() => PauseMenu.GoalOpen, 5, "목표 창");
                yield return Secs(0.3f);
                GameInput.Virtual.Tap(Act.Cancel);
                yield return Secs(0.5f);
                GameInput.Virtual.Tap(Act.Cancel);
                yield return Until(() => GameInput.Context != InputCtx.Pause, 5, "일시정지 닫힘");
            }
            GameInput.AutoAdvance = true; GameInput.Virtual.Skip = true;
            yield return Until(() => G.CurrentMapId == "P03" && !G.Loading, 120, "프롤로그가 이어져 P03 도착");
        }

        // ================================================================ M50
        [UnityTest, Timeout(180000)]
        public IEnumerator M50_HiddenInCover_PredatorWalksPast()
        {
            yield return Stage3Tests.StartPreset("ch4_parts");
            Assert.That(G.CurrentMapId, Is.EqualTo("M50"));
            var pred = UnityEngine.Object.FindAnyObjectByType<PredatorPatrol>();
            Assert.That(pred, Is.Not.Null, "포식자");
            var cover = UnityEngine.Object.FindObjectsByType<HideSpot>(FindObjectsSortMode.None).OrderBy(h => Mathf.Abs(h.transform.position.x - pred.transform.position.x)).First();
            var p = G.Player;
            Hazard.ForcePause = true;   // 숨기 전에 순찰 중인 포식자에게 걸리지 않게 잠깐 멈춘다
            p.Teleport(new Vector2(cover.transform.position.x, pred.floorY + 0.05f));
            GameInput.Virtual.Hold(Act.Down, true);
            yield return Until(() => p.HiddenInCover, 3, "엄폐물 뒤에 숨음");
            yield return Secs(0.3f);
            Hazard.ForcePause = false;
            // 포식자를 루 바로 옆에 두고 루 쪽으로 지나가게 한다 (몸이 겹친다)
            pred.transform.position = new Vector3(cover.transform.position.x - 4f, pred.floorY, 0);
            pred.DebugWalkTo(cover.transform.position.x + 6f);
            var log = new List<string>();
            for (float s = 0; s < 4f && !pred.CaughtLu; s += Time.unscaledDeltaTime)
            {
                log.Add("x=" + pred.transform.position.x.ToString("0.0") + " hid=" + p.HiddenInCover + " cr=" + p.Crouching + " gr=" + p.Grounded + " zone=" + (p.InHideZone != null) + " ly=" + p.transform.position.y.ToString("0.00"));
                yield return null;
            }
            Assert.That(pred.CaughtLu, Is.False, "숨은 채 포식자가 지나가면 잡히지 않는다: " + string.Join(" / ", log.Skip(Math.Max(0, log.Count - 4))));
            GameInput.Virtual.ReleaseAll();
            Assert.That(pred.CaughtLu, Is.False, "숨은 채 포식자가 지나가면 잡히지 않는다");
            Assert.That(G.CurrentMapId, Is.EqualTo("M50"));
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator M50_PartPickup_RemovesItemFromMap()
        {
            yield return Stage3Tests.StartPreset("ch4_parts");
            var part = UnityEngine.Object.FindObjectsByType<Inspect>(FindObjectsSortMode.None).First(i => i.id == "m50_pump");
            var sr = part.GetComponentInChildren<SpriteRenderer>();
            Assert.That(sr != null && sr.enabled, "줍기 전에는 보인다");
            G.RunEvent(part.Interact(G));
            yield return Until(() => !G.InEvent, 10, "줍기");
            yield return null;
            Assert.That(G.State.Has("part_pump"));
            Assert.That(!sr.enabled, "주운 부품은 맵에서 사라진다");
            Assert.That(!part.CanInteract(G));
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator M50_CaughtByPredator_RetryKeepsPredatorAndExit()
        {
            yield return Stage3Tests.StartPreset("ch4_parts");
            var pred = UnityEngine.Object.FindAnyObjectByType<PredatorPatrol>();
            Assert.That(pred, Is.Not.Null);
            float floor = pred.floorY;
            // 위쪽 통로에서 저장된 다시 시작 지점 (자동 저장이 위쪽에서 일어난 경우)
            var upper = G.Map.GetSpawn("pipe_hide");
            Vector2 high = upper != null && upper.transform.position.y > floor + 1f ? (Vector2)upper.transform.position : new Vector2(pred.transform.position.x, floor + 9f);
            G.Player.Teleport(high);
            G.SaveNow("test_upper", false);
            yield return null;
            G.Player.Teleport(new Vector2(pred.transform.position.x, floor + 0.05f));
            int loads = G.MapLoadCount;
            yield return Until(() => G.MapLoadCount > loads && !G.Loading && G.Player != null, 20, "잡힌 뒤 다시 시작");
            yield return Until(() => !G.InEvent, 20, "다시 시작 사건 끝");
            yield return null;
            Assert.That(G.CurrentMapId, Is.EqualTo("M50"));
            var again = UnityEngine.Object.FindObjectsByType<PredatorPatrol>(FindObjectsSortMode.None);
            Assert.That(again.Length, Is.EqualTo(1), "다시 시작해도 포식자가 하나 있다");
            Assert.That(Mathf.Abs(again[0].floorY - floor), Is.LessThan(0.3f), "포식자는 같은 바닥에 선다");
            var west = UnityEngine.Object.FindObjectsByType<TriggerZone>(FindObjectsSortMode.None).First(z => z.kind == TriggerZone.Kind.MapExit && z.targetMap == "M49");
            Assert.That(west.Passable(G), "다시 시작한 뒤에도 M49 로 돌아가는 출구가 열려 있다");
        }

        // ================================================================ C02 조작 안내
        [UnityTest, Timeout(180000)]
        public IEnumerator ControlHint_FromComputer_DoesNotFollowIntoLab()
        {
            SceneManager.LoadScene("Title");
            yield return Until(() => Game.I != null, 10, "Game 생성");
            yield return null;
            var d = SaveData.NewGame(); foreach (var f in new[] { "op_village_done", "op_house_done" }) d.flags.Add(f);
            G.State = new GameState(d, G.Db);
            G.GoToMap("P03", "start");
            yield return Until(() => G.CurrentMapId == "P03" && !G.Loading && !G.InEvent && !Cutscene.Running, 60, "P03");
            G.RunEvent(StoryEvents.Run(G, "pc_internet"));
            yield return Until(() => !G.InEvent, 10, "인터넷");
            G.RunEvent(StoryEvents.Run(G, "pc_guide"));
            yield return Until(() => GuideBook.Open, 5, "안내서 열림");
            for (int i = 0; i < 20 && GuideBook.Open; i++) { yield return new WaitForSecondsRealtime(0.3f); GameInput.Virtual.Tap(Act.Interact); }
            yield return Until(() => G.CurrentMapId == "C01" && !G.Loading && !G.InEvent, 60, "C01");
            Assert.That(G.UI.hud.Hint, Is.Empty, "컴퓨터 안 조작 안내가 실험실까지 남지 않는다");
            G.GoToMap("C02", "start");
            yield return Until(() => G.CurrentMapId == "C02" && !G.Loading, 30, "C02");
            Assert.That(G.UI.hud.Hint, Is.Empty, "C02 에 조작 안내가 남지 않는다");
        }
    }
}
