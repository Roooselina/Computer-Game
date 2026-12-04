using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EW.Tests
{
    /// <summary>
    /// 2026-11-26 두 번째 플레이 메모 (B, C) 의 막힘과 버그를 자동으로 확인한다. 자동 테스트이며 사람 플레이가 아니다.
    /// </summary>
    public class PlaytestRound2Tests
    {
        string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "ew_r2_" + Guid.NewGuid().ToString("N"));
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
        static IEnumerator Until(Func<bool> c, float t, string what) => Stage3Tests.Until(c, t, what);
        IEnumerator Idle(string what) { yield return Until(() => !G.Loading && !G.InEvent && !Cutscene.Running, 60, what + " 끝"); }
        IEnumerator At(string map, string what) { yield return Until(() => G.CurrentMapId == map && !G.Loading, 40, what + " (" + map + ")"); yield return Idle(what); }

        IEnumerator Boot(string presetId, string venelle = "ally")
        {
            SceneManager.LoadScene("Title");
            yield return Until(() => Game.I != null, 10, "Game 생성");
            yield return null;
            var e = WorldLayout.I.Events.First(x => x.id == presetId);
            var d = ReviewMode.BuildPreset(SaveData.NewGame(), e, venelle, out _);
            G.State = new GameState(d, G.Db);
            G.GoToMap(e.map, string.IsNullOrEmpty(e.spawn) ? "start" : e.spawn);
            yield return At(e.map, presetId);
        }

        IEnumerator UseDoor(string mapTo)
        {
            var p = (Vector2)G.Player.transform.position;
            // 2026-11-27 5차 1번: M17 의 왼쪽 출구는 문이 아니라 파이프 입구 (PipeEntrance) 라서 둘 다 찾는다
            var door = UnityEngine.Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None).Where(d => d is DoorExit || d is PipeEntrance).OrderBy(d => Vector2.Distance(d.transform.position, p)).First();
            G.Player.Teleport(door.transform.position);
            yield return null;
            Assert.That(door.CanInteract(G), Is.True, "문 " + door.id + " 을 쓸 수 있다");
            G.RunEvent(door.Interact(G));
            yield return At(mapTo, "문 " + door.id);
        }

        /// <summary>B5: 펌프 부품 잠입 맵(M50)에서 거대 쓰레기 홀(M49)로 돌아가고, 거처(M17)를 거쳐 다시 들어온 홀에서 양쪽으로 나갈 수 있다.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator B5_PartsMap_ConnectsBackToHall_AndHallCanBeLeftAgain()
        {
            yield return Boot("ch4_parts");
            var b = G.Map.bounds;
            G.Player.Teleport(new Vector2(b.xMin + 0.4f, G.Player.transform.position.y));
            yield return At("M49", "M50 왼쪽 출구 -> 거대 쓰레기 홀");
            // 다시 들어온 홀: 벽면 파이프로 거처, 거처에서 다시 홀, 홀 오른쪽 끝으로 분쇄기 홀
            yield return UseDoor("M17");
            yield return UseDoor("M49");
            var hb = G.Map.bounds;
            var fy = G.Player.transform.position.y;
            G.Player.Teleport(new Vector2(hb.xMax - 0.6f, fy));
            yield return At("M50", "홀 오른쪽 출구 -> 분쇄기 홀");
        }

        /// <summary>C2: 검수 목록을 키로 내리면 선택 줄이 항상 보이고 (스크롤), 위치/전체 개수가 보인다.</summary>
        [UnityTest]
        public IEnumerator C2_ReviewList_ScrollsToKeepSelectionVisible()
        {
            SceneManager.LoadScene("Title");
            yield return Until(() => Game.I != null, 10, "Game 생성");
            var list = new MenuList(G.UI.Root, "ScrollTest", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, 300, 15, 10);
            list.MaxVisible = 16;
            var labels = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 40; i++) labels.Add("항목 " + i);
            list.SetItems(labels);
            Assert.That(list.items.Count(t => t.gameObject.activeSelf), Is.EqualTo(16), "16줄만 보인다");
            list.index = 30; list.Refresh();
            Assert.That(list.items[30].gameObject.activeSelf, Is.True, "선택 줄이 보인다");
            Assert.That(list.Scroll, Is.EqualTo(15));
            var counter = list.root.Find("ScrollCount").GetComponent<UnityEngine.UI.Text>();
            Assert.That(counter.text, Is.EqualTo("31 / 40"));
            list.index = 2; list.Refresh();
            Assert.That(list.items[2].gameObject.activeSelf && !list.items[30].gameObject.activeSelf, Is.True);
            list.Destroy();
        }

        /// <summary>B17: 라크리모사 보스전에는 경비봇이 하나도 없다.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator B17_LacrimosaFight_HasNoBots()
        {
            yield return Boot("ch9_lacrimosa");
            yield return Until(() => UnityEngine.Object.FindAnyObjectByType<LacrimosaNotesBoss>() != null && UnityEngine.Object.FindAnyObjectByType<LacrimosaNotesBoss>().Active, 20, "보스전 시작");
            yield return null;
            int bots = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => t.name.StartsWith("CrowdBot"));
            Assert.That(bots, Is.EqualTo(0), "보스전 동안 연출 경비봇 무리가 남아 있지 않다");
        }

        /// <summary>C1: 전투 직후 검수 항목 (예: 메이린 전투 직후) 으로 들어가면 전투가 끝나고 직후 사건이 시작된다.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator C1_AfterBattlePreset_StartsPostBattleScene()
        {
            var ids = WorldLayout.I == null ? null : WorldLayout.I.Events.Where(e => !string.IsNullOrEmpty(e.run)).Select(e => e.id).ToList();
            SceneManager.LoadScene("Title");
            yield return Until(() => Game.I != null, 10, "Game 생성");
            ids = WorldLayout.I.Events.Where(e => !string.IsNullOrEmpty(e.run)).Select(e => e.id).ToList();
            Assert.That(ids, Does.Contain("ch7_meilin_after").And.Contain("ch9_lacrimosa_after").And.Contain("ch10_final_after3"));
            var e = WorldLayout.I.Events.First(x => x.id == "ch7_meilin_after");
            var d = ReviewMode.BuildPreset(SaveData.NewGame(), e, "ally", out _);
            G.State = new GameState(d, G.Db);
            G.GoToMap(e.map, e.spawn);
            G.StartCoroutine(ReviewMode.RunAfter(G, e.map, e.run));
            yield return Until(() => G.State.Has("o2_meilin_done"), 60, "메이린 전투 직후 사건");
        }

        /// <summary>B5: 부품 셋을 다 주운 뒤 죽고 되살아나도 포식자가 남아 있다.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator B5_PredatorStaysAfterRespawnWithAllParts()
        {
            yield return Boot("ch4_parts");
            Assert.That(UnityEngine.Object.FindAnyObjectByType<PredatorPatrol>(), Is.Not.Null, "처음에는 포식자가 있다");
            foreach (var f in new[] { "part_pump", "part_pipe", "part_filter", "h_parts_done" }) G.State.Set(f);
            G.GoToMap("M50", "start");   // 되살아남과 같은 맵 다시 불러오기
            yield return At("M50", "다시 불러오기");
            Assert.That(UnityEngine.Object.FindAnyObjectByType<PredatorPatrol>(), Is.Not.Null, "부품을 다 주운 뒤 되살아나도 포식자가 있다");
        }
    }
}
