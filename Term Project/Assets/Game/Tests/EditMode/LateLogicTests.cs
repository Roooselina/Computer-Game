using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace EW.Tests
{
    /// <summary>7~11장 규칙 (2026-11-15): 한계 방출 최대치 감소, 휴지통 복원 순서, 검수 프리셋, 배치 데이터 검사.</summary>
    public class LateLogicTests
    {
        static GameState S() => new GameState(SaveData.NewGame(), DefaultContent.Create());

        [Test]
        public void LimitRelease_ReducesMax20PercentEach_To40_NoDoubleOnRetry()
        {
            var s = S();
            int baseMax = s.MaxHp("lu");
            s.D.lu.hp = baseMax;
            Assert.That(s.ApplyLimitRelease(1), Is.True);
            Assert.That(s.MaxHp("lu"), Is.EqualTo(baseMax - Mathf.RoundToInt(baseMax * 0.2f)));
            Assert.That(s.D.lu.hp, Is.EqualTo(s.MaxHp("lu")), "현재 안정도는 새 최대치를 넘는 만큼만 줄어든다");
            var snap = s.D.Clone();
            Assert.That(s.ApplyLimitRelease(1), Is.False, "같은 번호는 한 번만");
            // 재시도: 체크포인트로 되돌린 뒤 다시 1번을 적용해도 누적되지 않는다
            s.RestoreForRetry(snap);
            s.ApplyLimitRelease(1);
            Assert.That(s.D.limitReleases, Is.EqualTo(1));
            Assert.That(s.MaxHp("lu"), Is.EqualTo(baseMax - Mathf.RoundToInt(baseMax * 0.2f)));
            s.D.lu.hp = 5;
            s.ApplyLimitRelease(2);
            Assert.That(s.D.lu.hp, Is.EqualTo(5), "새 최대치보다 낮은 현재값은 그대로");
            s.ApplyLimitRelease(3);
            Assert.That(s.MaxHp("lu"), Is.EqualTo(baseMax - 3 * Mathf.RoundToInt(baseMax * 0.2f)));
            Assert.That(s.MaxHp("lu"), Is.EqualTo(Mathf.RoundToInt(baseMax * 0.4f)).Within(1), "세 번 뒤 최초 최대치의 40%");
            Assert.That(s.ApplyLimitRelease(4), Is.False);
        }

        [Test]
        public void RecycleBin_SortSelectRestore_ThenRelease_EitherOrderWaits()
        {
            var b = RecycleBinUI.MakeDefault();
            Assert.That(b.RestoreSelected(), Does.Contain("먼저"));
            Assert.That(b.Items.FindIndex(i => i.isLu), Is.GreaterThan(0), "처음엔 이름 순으로 묻혀 있다");
            b.SortByDeleted();
            Assert.That(b.Items[0].isLu, Is.True, "최근 삭제 순 맨 위");
            Assert.That(b.Items[0].origin + b.Items[0].name, Is.EqualTo(RecycleBinUI.LuOrigin));
            b.Selected = b.Items.FindIndex(i => i.name.Contains("손상"));
            b.RestoreSelected();
            Assert.That(b.LuRestored, Is.False, "손상된 옛 사본은 복원되지 않는다");
            b.Released = true;   // 라비엘이 먼저 구속 해제를 눌러도
            Assert.That(b.CanConfirm, Is.False, "복원 전에는 내부 확인 불가 (대기)");
            b.Selected = 0;
            Assert.That(b.RestoreSelected(), Does.Contain(RecycleBinUI.LuOrigin));
            Assert.That(b.CanConfirm, Is.True);
            b.Selected = b.Items.FindIndex(i => i.isDoc);
            b.RestoreSelected();
            Assert.That(b.DocRestored, Is.True);
        }

        [Test]
        public void ReviewPresets_BuildConsistentStates()
        {
            // 2026-11-25 스토리 재구성: 프리셋마다 베넬 분기(초콜릿 / 도망 / 처치)로 바로 들어갈 수 있어야 한다
            WorldLayout.Reload();
            var L = WorldLayout.I;
            Assert.That(L.Errors, Is.Empty, string.Join("\n", L.Errors));
            Assert.That(L.Events.Count, Is.GreaterThanOrEqualTo(30));
            foreach (var e in L.Events)
            {
                Assert.That(L.Get(e.map), Is.Not.Null, e.id + ": 없는 맵 " + e.map);
                var opts = ReviewMode.VenelleOptions(e);
                if (opts.Count == 0) opts.Add("keep");
                foreach (var v in opts)
                {
                    var d = ReviewMode.BuildPreset(SaveData.NewGame(), e, v, out _);
                    Assert.That(d.chapterId, Is.EqualTo(e.chapterId), e.id);
                }
            }
            var a = ReviewMode.BuildPreset(SaveData.NewGame(), L.GetEvent("ch2_rush"), "ally", out _);
            Assert.That(a.venelleState, Is.EqualTo("ally")); Assert.That(a.flags, Does.Contain("venelle_choco"));
            var f = ReviewMode.BuildPreset(SaveData.NewGame(), L.GetEvent("ch2_rush"), "flee", out _);
            Assert.That(f.venelleState, Is.EqualTo("apart")); Assert.That(f.flags, Does.Contain("venelle_fled"));
            var k = ReviewMode.BuildPreset(SaveData.NewGame(), L.GetEvent("ch2_rush"), "kill", out _);
            Assert.That(k.venelleState, Is.EqualTo("downed")); Assert.That(k.flags, Does.Contain("c3_killed"));
            // 확정 결정: 7장 봉인 이후는 어느 루트든 베넬이 죽었다
            foreach (var v in new[] { "ally", "flee", "kill" })
            {
                var d = ReviewMode.BuildPreset(SaveData.NewGame(), L.GetEvent("ch8_raviel"), v, out _);
                Assert.That(d.venelleState, Is.EqualTo("dead"), v); Assert.That(d.flags, Does.Contain("meilin_dead"), v);
            }
            var sv = ReviewMode.BuildPreset(SaveData.NewGame(), L.GetEvent("ch7_survive"), "ally", out _);
            Assert.That(sv.vars.Find(x => x.k == "caged").v, Is.EqualTo(2));
            var fin = ReviewMode.BuildPreset(SaveData.NewGame(), L.GetEvent("ch10_final"), "ally", out _);
            Assert.That(fin.limitReleases, Is.EqualTo(2)); Assert.That(fin.ravielState, Is.EqualTo("ally"));
            var pre = ReviewMode.BuildPreset(SaveData.NewGame(), L.GetEvent("ch1_venelle"), "keep", out _);
            Assert.That(pre.venelleState, Is.EqualTo("pending")); Assert.That(pre.flags, Does.Not.Contain("c3_boss_done"));
        }

        [Test]
        public void Layout_SafeSpawn_ForRemovedMapsAndChapters()
        {
            WorldLayout.Reload();
            var L = WorldLayout.I;
            // 2026-11-26: 맵 추가/삭제(플레이 메모 3단계)로 수가 바뀐다. 배치 데이터의 맵 수 = 씬을 만드는 방 정의 수
            Assert.That(L.Maps.Count, Is.EqualTo(EW.EditorTools.EWRooms.All().Count));
            Assert.That(L.SafeSpawnFor("M05", "ch1").map, Is.EqualTo("C02"));
            Assert.That(L.SafeSpawnFor("C06", "ch3").map, Is.EqualTo("C02"));
            Assert.That(L.SafeSpawnFor("M39", "ch9").map, Is.EqualTo("M37"));
            Assert.That(L.SafeSpawnFor("M47", "end").map, Is.EqualTo("M46"));
            Assert.That(L.SafeSpawnFor("M99_REMOVED", "ch9").map, Is.EqualTo("M33"));
            Assert.That(L.SafeSpawnFor("X", "nochapter"), Is.Null);
            Assert.That(L.NextOf("M27").Select(n => n.map), Does.Contain("M53").And.Contain("M52"));
            Assert.That(L.NextOf("M24").Select(n => n.map), Does.Contain("M27"));
        }

        [Test]
        public void SaveV4_MigratesToRebuildChapterStart()
        {
            var d = SaveData.NewGame(); d.version = 4; d.mapId = "M36"; d.chapterId = "ch9"; d.venelleState = "dead"; d.lu.level = 5;
            d.items.Add(new KV("snack", 3)); d.items.Add(new KV("staff_card", 1)); d.flags.Add("c9_enter_seen");
            SaveSystem.Migrate(d);
            Assert.That(d.version, Is.EqualTo(SaveSystem.CurrentVersion));
            Assert.That(d.mapId, Is.EqualTo("M37")); Assert.That(d.chapterId, Is.EqualTo("ch9"));
            Assert.That(d.lu.level, Is.EqualTo(5), "루의 레벨은 유지");
            Assert.That(d.items.Exists(x => x.k == "snack" && x.v >= 3)); Assert.That(d.items.Exists(x => x.k == "staff_card"), Is.False, "옛 이야기 물건은 버린다");
            Assert.That(d.flags, Does.Not.Contain("c9_enter_seen")); Assert.That(d.flags, Does.Contain("s_ride_done"));
            Assert.That(d.venelleState, Is.EqualTo("dead"));
            var p = SaveData.NewGame(); p.version = 4; p.mapId = "P03"; p.chapterId = "ch1";
            SaveSystem.Migrate(p);
            Assert.That(p.mapId, Is.EqualTo("P03"), "컴퓨터 안 저장은 그대로");
        }

        [Test]
        public void Rebuild_RouteVariantsAndDevNotes_HaveDialogue()
        {
            // VS(g, "x") 로 부르는 대사는 동행판 x_v 와 혼자판 x_solo 가 둘 다 있어야 한다. DevNote, MonologueId 의 대사도 있어야 한다.
            var db = DialogueDB.Parse(System.IO.File.ReadAllText("Assets/Game/Data/Dialogue/dialogue_ko.json"));
            int n = 0;
            foreach (var f in System.IO.Directory.GetFiles("Assets/Game/Scripts/Runtime/Story", "*.cs"))
            {
                var t = System.IO.File.ReadAllText(f);
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(t, "VS\\(g, \"([a-z0-9_]+)\"\\)"))
                {
                    n++;
                    Assert.That(db.Get(m.Groups[1].Value + "_v"), Is.Not.Null, m.Groups[1].Value + "_v");
                    Assert.That(db.Get(m.Groups[1].Value + "_solo"), Is.Not.Null, m.Groups[1].Value + "_solo");
                }
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(t, "(?:DevNote|MonologueId|AskEx)\\((?:g, )?\"([a-z0-9_]+)\""))
                    Assert.That(db.Get(m.Groups[1].Value), Is.Not.Null, m.Groups[1].Value);
            }
            Assert.That(n, Is.GreaterThan(20), "검사 대상 수집 실패");
        }

        [Test]
        public void Layout_Check_NoBrokenExits_Unreachable_OrDuplicates()
        {
            var problems = EW.EditorTools.EWLayoutCheck.Check();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void SaveData_OldSaveWithoutNewFields_Sanitizes()
        {
            var json = "{\"version\":4,\"mapId\":\"M24\",\"flags\":[\"c3_boss_done\"]}";
            var d = JsonUtility.FromJson<SaveData>(json);
            d.Sanitize();
            Assert.That(d.ravielState, Is.EqualTo("none")); Assert.That(d.friendRoute, Is.EqualTo("none"));
            Assert.That(d.limitReleases, Is.EqualTo(0)); Assert.That(d.visitedMaps, Is.Not.Null);
        }
    }
}
