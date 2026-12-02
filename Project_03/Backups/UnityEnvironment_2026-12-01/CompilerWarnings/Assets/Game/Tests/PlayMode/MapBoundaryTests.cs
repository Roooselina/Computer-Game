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
    /// 2026-11-26 플레이 메모 1-A: 모든 맵에서 양끝으로 계속 걷고 대시하고 점프해도 맵 밖으로 나가거나 아래로 떨어지지 않는지.
    /// 각 맵의 검수 프리셋(그 맵의 첫 사건)으로 시작해 양끝 가까이 옮긴 뒤 바깥쪽으로 밀어 본다.
    /// 출구로 다른 맵에 넘어가는 것은 정상이다. 원인 후보(가장자리 충돌체, 이동 속도, 스폰과 카메라, 맵 크기 데이터)를 맵마다
    /// Temp/EWBridge/boundary.txt 에 적는다. 자동 테스트이며 사람 플레이가 아니다.
    /// </summary>
    public class MapBoundaryTests
    {
        string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "ew_mb_" + Guid.NewGuid().ToString("N"));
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
            Game.SkipMapEnterEvents = false;
            if (Game.I != null) UnityEngine.Object.DestroyImmediate(Game.I.gameObject);
            if (PixelScreen.I != null) UnityEngine.Object.DestroyImmediate(PixelScreen.I.gameObject);
            if (AudioManager.I != null) UnityEngine.Object.DestroyImmediate(AudioManager.I.gameObject);
            GameInput.ClearContexts();
            TimeCtl.ClearAll();
            SaveSystem.OverrideDirectory = null;
            try { Directory.Delete(dir, true); } catch { }
        }

        static Game G => Game.I;

        static readonly ContactFilter2D Solid = MakeSolid();
        static ContactFilter2D MakeSolid() { var f = new ContactFilter2D { useTriggers = false }; f.SetLayerMask(Physics2D.AllLayers); return f; }

        static bool IsLevel(Collider2D c)
        {
            if (c == null || c.isTrigger) return false;
            if (c.GetComponentInParent<PlayerController>() != null || c.GetComponentInParent<Companion>() != null) return false;
            if (c.transform.parent != null && c.transform.parent.name == "BoundarySeal") return false;   // 보험 벽은 맵 충돌체가 아니다
            return true;
        }

        /// <summary>바닥 윗면 높이 (위에서 아래로 쏘아 루가 설 자리가 있는 첫 윗면). 없으면 null.</summary>
        static float? FloorAt(float x, Rect b)
        {
            var hits = new RaycastHit2D[16];
            int n = Physics2D.Raycast(new Vector2(x, b.yMax - 0.5f), Vector2.down, Solid, hits, b.height + 2f);
            var probe = new Collider2D[4];
            foreach (var h in hits.Take(n).Where(h => IsLevel(h.collider)).OrderBy(h => h.distance))
            {
                if (h.distance <= 0.01f) continue;
                int c = Physics2D.OverlapBox(h.point + new Vector2(0, 0.75f), new Vector2(0.5f, 1.2f), 0, Solid, probe);
                if (c == 0) return h.point.y;
            }
            return null;
        }

        /// <summary>그 x 위치에서 바닥 높이 fy 위로 루 몸 높이만큼 막는 벽이 있는가.</summary>
        static bool WallAt(float x, float fy)
        {
            var buf = new Collider2D[8];
            int n = Physics2D.OverlapBox(new Vector2(x, fy + 0.75f), new Vector2(0.3f, 1.1f), 0, Solid, buf);
            for (int i = 0; i < n; i++) if (IsLevel(buf[i]) && buf[i].GetComponent<OneWayPlatform>() == null) return true;
            return false;
        }

        /// <summary>정적 조사: 원인 후보 1 (가장자리 충돌체), 3 (스폰과 카메라 범위), 4 (맵 크기 데이터와 실제 충돌체 범위), 전선 끝점.</summary>
        static string Survey(Rect b, float floorL, float floorR)
        {
            var parts = new List<string>();
            float x0 = float.PositiveInfinity, x1 = float.NegativeInfinity, y0 = float.PositiveInfinity;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
            {
                if (!IsLevel(c) || c.name == "ExitGate") continue;
                x0 = Mathf.Min(x0, c.bounds.min.x); x1 = Mathf.Max(x1, c.bounds.max.x); y0 = Mathf.Min(y0, c.bounds.min.y);
            }
            parts.Add("경계 " + b.xMin + ".." + b.xMax + " x " + b.yMin + ".." + b.yMax + " / 충돌체 x " + x0.ToString("0.0") + ".." + x1.ToString("0.0") + " 최저 " + y0.ToString("0.0"));
            foreach (int dir in new[] { -1, 1 })
            {
                float ex = dir < 0 ? b.xMin + 0.25f : b.xMax - 0.25f;
                float fy = dir < 0 ? floorL : floorR;
                var f = FloorAt(ex, b);
                bool wall = WallAt(ex, f ?? fy);
                var exits = UnityEngine.Object.FindObjectsByType<TriggerZone>(FindObjectsSortMode.None)
                    .Where(z => z.kind == TriggerZone.Kind.MapExit && (dir < 0 ? z.transform.position.x < b.xMin + 2.5f : z.transform.position.x > b.xMax - 2.5f))
                    .Select(z => z.targetMap
                        + (string.IsNullOrEmpty(z.requireFlag) ? "" : " 필요:" + z.requireFlag + (G.State.Has(z.requireFlag) ? "(있음)" : "(없음)"))
                        + (string.IsNullOrEmpty(z.blockFlag) ? "" : " 막힘:" + z.blockFlag + (G.State.Has(z.blockFlag) ? "(있음)" : "(없음)")));
                parts.Add((dir < 0 ? "왼끝" : "오른끝") + " 벽=" + (wall ? "있음" : "없음") + " 끝바닥=" + (f.HasValue ? f.Value.ToString("0.0") : "없음") + " 출구=[" + string.Join(", ", exits) + "]");
            }
            foreach (var sp in UnityEngine.Object.FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None))
            {
                Vector2 p = sp.transform.position;
                if (!b.Contains(p)) parts.Add("스폰 " + sp.id + " 경계 밖 (" + p.x.ToString("0.0") + "," + p.y.ToString("0.0") + ")");
            }
            var rig = CameraRig.Main;
            if (rig != null && rig.bounds != b) parts.Add("카메라 범위 다름 " + rig.bounds);
            foreach (var pl in UnityEngine.Object.FindObjectsByType<PowerLine>(FindObjectsSortMode.None))
            {
                if (pl.path != null)
                    foreach (var q in pl.path) if (!b.Contains((Vector2)q)) { parts.Add("전선 " + pl.name + " 경로 점이 경계 밖 " + q); break; }
                if (pl.exit != null && !b.Contains((Vector2)pl.exit.position)) parts.Add("전선 " + pl.name + " 출구가 경계 밖");
            }
            return string.Join(" | ", parts);
        }

        static string LogPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/EWBridge/boundary.txt"));
        static void Log(string s) { File.AppendAllText(LogPath, s + "\n"); }

        [UnityTest, Timeout(2400000)]
        public IEnumerator AllMaps_WalkAndDashToBothEdges_StayInside()
        {
            try { File.Delete(LogPath); } catch { }
            SceneManager.LoadScene("Title");
            yield return Stage3Tests.Until(() => Game.I != null, 10, "Game 생성");
            yield return null;
            var problems = new List<string>();
            var walked = new HashSet<string>();
            int wires = 0;
            // 두 번째 차례: 도입 사건이 다른 맵으로 옮겨 가 걷지 못한 맵을 도입 사건 없이 다시 연다
            // 맵 하나씩 고칠 때: Temp/EWBridge/boundary_only.txt 에 맵 id 를 쉼표로 적으면 그 맵만 본다 (없으면 전 맵)
            var onlyPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/EWBridge/boundary_only.txt"));
            var only = File.Exists(onlyPath) ? new HashSet<string>(File.ReadAllText(onlyPath).Split(',').Select(x => x.Trim()).Where(x => x.Length > 0)) : null;
            var maps = WorldLayout.I.Maps.Where(x => only == null || only.Contains(x.id)).ToList();
            var order = maps.Select(x => (x, false)).ToList();
            order.AddRange(maps.Select(x => (x, true)));
            foreach (var (m, noIntro) in order)
            {
                if (noIntro && walked.Contains(m.id)) continue;
                Game.SkipMapEnterEvents = noIntro;
                G.HardReset();   // 앞 맵에서 끝나지 않은 사건을 끊는다
                yield return null;
                var e = WorldLayout.I.Events.FirstOrDefault(x => x.map == m.id);
                var d = e != null ? ReviewMode.BuildPreset(SaveData.NewGame(), e, "ally", out _) : SaveData.NewGame();
                G.State = new GameState(d, G.Db);
                Hazard.ForcePause = false;
                G.GoToMap(m.id, e != null && !string.IsNullOrEmpty(e.spawn) ? e.spawn : "start");
                float t = 0;
                while (!(G.CurrentMapId == m.id && !G.Loading && G.Player != null) && t < 30) { t += Time.unscaledDeltaTime; yield return null; }
                if (G.CurrentMapId != m.id || G.Player == null) { Log(m.id + ": 로드 안 됨 (지금 " + G.CurrentMapId + ")"); continue; }
                var b = G.Map.bounds;
                Vector2 sp0 = G.Player.transform.position;
                if (!b.Contains(sp0)) problems.Add(m.id + " 로드 직후 루가 경계 밖 " + sp0);
                t = 0;
                while ((G.InEvent || Cutscene.Running) && t < 40) { t += Time.unscaledDeltaTime; yield return null; }
                if (G.Player == null || G.CurrentMapId != m.id) { Log(m.id + ": 도입 사건 뒤 다른 맵 " + G.CurrentMapId); continue; }
                Vector2 sp1 = G.Player.transform.position;
                if (!b.Contains(sp1)) problems.Add(m.id + " 도입 연출 직후 루가 경계 밖 " + sp1);
                if (G.InEvent || Cutscene.Running) { Log(m.id + ": 도입 사건이 끝나지 않음 (걷기 건너뜀)"); continue; }
                Hazard.ForcePause = true;   // 적과 함정은 멈춘다. 루의 이동은 멈추지 않는다
                // 보험 벽(BoundarySeal)을 끄고 검사한다: 보험 없이도 근본 처리만으로 경계 안에 남는지 본다
                var seal = G.Map.transform.Find("BoundarySeal");
                if (seal != null) seal.gameObject.SetActive(false);
                int rec0 = PlayerController.OutOfBoundsRecoveries;
                float fl = FloorAt(b.xMin + 2.5f, b) ?? sp1.y, fr = FloorAt(b.xMax - 2.5f, b) ?? sp1.y;
                string survey = Survey(b, fl, fr);
                Log(m.id + (noIntro ? " (도입 사건 없이)" : "") + (G.Map.zeroG ? " (무중력)" : "") + ": " + survey);
                // 전선 이동: 경로와 도착점이 맵 안이어야 한다 (전선 이동은 도착점으로 순간 이동한다)
                if (survey.Contains("전선 ")) problems.Add(m.id + " 전선 경로나 도착점이 경계 밖: " + survey);
                foreach (var pl in UnityEngine.Object.FindObjectsByType<PowerLine>(FindObjectsSortMode.None)) wires++;
                walked.Add(m.id);
                foreach (int dir in new[] { -1, 1 })
                {
                    if (G.CurrentMapId != m.id || G.Player == null) break;
                    if (G.InEvent) { float w = 0; while (G.InEvent && w < 20) { w += Time.unscaledDeltaTime; yield return null; } }
                    float sx = dir < 0 ? b.xMin + 2.5f : b.xMax - 2.5f;
                    var fy = FloorAt(sx, b);
                    var p = G.Player;
                    p.Teleport(new Vector2(sx, (fy ?? p.transform.position.y) + 0.05f));
                    p.GrantInvuln(99f);
                    GameInput.Virtual.Hold(dir < 0 ? Act.Left : Act.Right, true);
                    float minY = 999, extX = 0, maxStep = 0; string how = "";
                    bool changed = false;
                    Vector2 prev = p.transform.position;
                    for (float s = 0; s < 3.5f; s += Time.unscaledDeltaTime)
                    {
                        if (G.CurrentMapId != m.id || G.Loading) { changed = true; break; }
                        if (G.Player == null) break;
                        int f = Time.frameCount % 40;
                        if (f == 0) GameInput.Virtual.Tap(Act.Dodge);
                        if (f == 20) GameInput.Virtual.Tap(Act.Jump);
                        var pos = (Vector2)G.Player.transform.position;
                        maxStep = Mathf.Max(maxStep, Mathf.Abs(pos.x - prev.x));
                        minY = Mathf.Min(minY, pos.y);
                        float outX = dir < 0 ? b.xMin - pos.x : pos.x - b.xMax;
                        if (outX > extX)
                        {
                            if (extX <= 0)
                                how = (G.Player.Dodging ? "대시" : G.Player.ScriptControl ? "스크립트 이동(막힌 출구 물러서기 등)" : !G.Player.Grounded ? "공중" : "걷기")
                                    + ", 처음 넘은 프레임 x " + prev.x.ToString("0.00") + "->" + pos.x.ToString("0.00") + " y " + pos.y.ToString("0.00") + " 사건중=" + G.InEvent;
                            extX = outX;
                        }
                        prev = pos;
                        yield return null;
                    }
                    GameInput.Virtual.ReleaseAll();
                    string side = dir < 0 ? "왼쪽" : "오른쪽";
                    if (changed) { Log("  " + side + ": 출구로 " + G.CurrentMapId + " 이동 (정상)"); break; }
                    if (G.Player == null) continue;
                    var end = (Vector2)G.Player.transform.position;
                    Log("  " + side + ": 끝 x=" + end.x.ToString("0.00") + " y=" + end.y.ToString("0.00") + " 최저 y=" + minY.ToString("0.00") + " 한 프레임 최대 이동 " + maxStep.ToString("0.00")
                        + (extX > 0 ? " 경계 밖 " + extX.ToString("0.00") + " [" + how + "]" : ""));
                    if (extX > 0.05f) problems.Add(m.id + " " + side + " 끝 밖으로 " + extX.ToString("0.00") + " (" + how + ")");
                    if (minY < b.yMin - 0.05f) problems.Add(m.id + " " + side + " 아래로 떨어짐 (최저 y " + minY.ToString("0.00") + ")");
                }
                if (PlayerController.OutOfBoundsRecoveries != rec0) problems.Add(m.id + " 경계 밖 복귀(보험)가 " + (PlayerController.OutOfBoundsRecoveries - rec0) + "번 일어남");
                if (seal != null) seal.gameObject.SetActive(true);
                Hazard.ForcePause = false;
            }
            Game.SkipMapEnterEvents = false;
            var notWalked = maps.Where(x => !walked.Contains(x.id)).Select(x => x.id).ToList();
            if (notWalked.Count > 0) problems.Add("걷지 못한 맵: " + string.Join(", ", notWalked));
            Log("걸은 맵 " + walked.Count + " / " + maps.Count + (only != null ? " (일부만: " + string.Join(",", only) + ")" : "") + ", 검사한 전선 " + wires);
            Log("문제 " + problems.Count + "\n" + string.Join("\n", problems));
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }
    }
}
