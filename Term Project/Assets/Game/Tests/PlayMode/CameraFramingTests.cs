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
    /// 2026-11-26 카메라 구도: 오프닝(P01, P02, P03)과 맵별 예외를 뺀 모든 맵에서 루가 화면 아래에서 약 1/4 에 오는지.
    /// 맵마다 도입 사건을 끝낸 뒤 (그리고 도입 사건 없이 한 번 더) 카메라가 자리잡을 때까지 기다리고
    /// 루 몸 가운데와 발의 화면 높이, 카메라가 원한 높이와 실제 높이, 연출 잠금 상태를 Temp/EWBridge/camera.txt 에 적는다.
    /// 바닥에서 높은 곳(사다리, 계단 위)으로 옮겼을 때 루가 화면 위로 너무 올라가지 않는지도 본다. 자동 테스트이며 사람 플레이가 아니다.
    /// </summary>
    public class CameraFramingTests
    {
        string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "ew_cam_" + Guid.NewGuid().ToString("N"));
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
        static string LogPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/EWBridge/camera.txt"));
        static void Log(string s) { File.AppendAllText(LogPath, s + "\n"); }

        /// <summary>루 몸 가운데와 발의 화면 높이 (0 = 화면 아래, 1 = 화면 위).</summary>
        static (float body, float feet, float top) ViewY()
        {
            var rig = CameraRig.Main;
            var p = G.Player;
            float camY = rig.transform.position.y, hh = rig.HalfH;
            float feet = p.transform.position.y;
            float top = feet + 1.6f;
            var sr = p.View != null ? p.View.sr : null;
            if (sr != null && sr.sprite != null) top = sr.bounds.max.y;
            float body = (feet + top) / 2f;
            float V(float y) => (y - (camY - hh)) / (2 * hh);
            return (V(body), V(feet), V(top));
        }

        static IEnumerator Settle(float time = 1.6f)
        {
            for (float s = 0; s < time; s += Time.unscaledDeltaTime) yield return null;
        }

        [UnityTest, Timeout(2400000)]
        public IEnumerator AllMaps_PlayerAtLowerQuarter()
        {
            try { File.Delete(LogPath); } catch { }
            SceneManager.LoadScene("Title");
            yield return Stage3Tests.Until(() => Game.I != null, 10, "Game 생성");
            yield return null;
            var problems = new List<string>();
            var done = new HashSet<string>();
            var onlyPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/EWBridge/camera_only.txt"));
            var only = File.Exists(onlyPath) ? new HashSet<string>(File.ReadAllText(onlyPath).Split(',').Select(x => x.Trim()).Where(x => x.Length > 0)) : null;
            var maps = WorldLayout.I.Maps.Where(x => only == null || only.Contains(x.id)).ToList();
            var order = maps.Select(x => (x, false)).ToList();
            order.AddRange(maps.Select(x => (x, true)));
            foreach (var (m, noIntro) in order)
            {
                if (noIntro && done.Contains(m.id)) continue;
                Game.SkipMapEnterEvents = noIntro;
                G.HardReset();
                yield return null;
                var e = WorldLayout.I.Events.FirstOrDefault(x => x.map == m.id);
                var d = e != null ? ReviewMode.BuildPreset(SaveData.NewGame(), e, "ally", out _) : SaveData.NewGame();
                G.State = new GameState(d, G.Db);
                Hazard.ForcePause = false;
                G.GoToMap(m.id, e != null && !string.IsNullOrEmpty(e.spawn) ? e.spawn : "start");
                float t = 0;
                while (!(G.CurrentMapId == m.id && !G.Loading && G.Player != null) && t < 30) { t += Time.unscaledDeltaTime; yield return null; }
                if (G.CurrentMapId != m.id || G.Player == null) continue;
                t = 0;
                while ((G.InEvent || Cutscene.Running) && t < 40) { t += Time.unscaledDeltaTime; yield return null; }
                if (G.Player == null || G.CurrentMapId != m.id || G.InEvent || Cutscene.Running) continue;
                Hazard.ForcePause = true;
                var rig = CameraRig.Main;
                yield return Settle();
                if (G.Player == null || G.CurrentMapId != m.id) { Hazard.ForcePause = false; continue; }
                done.Add(m.id);
                var b = G.Map.bounds;
                var (body, feet, top) = ViewY();
                var mode = CameraRig.ModeFor(G.Map);
                string line = m.id + (noIntro ? " (도입 없이)" : "") + ": 방 " + b.width + "x" + b.height + " 루 y " + G.Player.transform.position.y.ToString("0.0")
                    + " 카메라 y " + rig.transform.position.y.ToString("0.00") + " 구도 " + mode
                    + " | 몸 가운데 " + (body * 100).ToString("0") + "% 발 " + (feet * 100).ToString("0") + "% 머리 " + (top * 100).ToString("0") + "%"
                    + (rig.Scripted ? " [연출 잠금 남음]" : "") + (rig.FocusOverride.HasValue ? " [초점 고정 남음]" : "") + (rig.ZoomLevel != 1 ? " [확대 " + rig.ZoomLevel + "]" : "");
                Log(line);
                if (rig.Scripted || rig.FocusOverride.HasValue) problems.Add(m.id + " 도입 뒤 카메라 연출 잠금이 남음");
                if (mode == CameraRig.Framing.LowerQuarter && Mathf.Abs(body - 0.25f) > 0.05f)
                    problems.Add(m.id + " 몸 가운데가 화면 아래에서 " + (body * 100).ToString("0") + "% (목표 25%)");
                // 점프: 제자리 점프 동안 머리가 화면 안에 있고 카메라가 크게 출렁이지 않는지
                if (mode == CameraRig.Framing.LowerQuarter && G.Player.Grounded)
                {
                    float cam0 = rig.transform.position.y, camMax = cam0, headMax = 0, feet0 = G.Player.transform.position.y, feetMax = feet0;
                    GameInput.Virtual.Tap(Act.Jump);
                    for (float s = 0; s < 1.4f && G.Player != null; s += Time.unscaledDeltaTime)
                    {
                        camMax = Mathf.Max(camMax, rig.transform.position.y);
                        headMax = Mathf.Max(headMax, ViewY().top);
                        feetMax = Mathf.Max(feetMax, G.Player.transform.position.y);
                        yield return null;
                    }
                    GameInput.Virtual.ReleaseAll();
                    Log("  점프: 높이 " + (feetMax - feet0).ToString("0.0") + " 카메라 출렁임 " + (camMax - cam0).ToString("0.00") + " 머리 최고 " + (headMax * 100).ToString("0") + "%");
                    if (headMax > 0.97f) problems.Add(m.id + " 점프 때 머리가 화면 위로 나감");
                    yield return Settle(0.6f);
                    if (G.Player == null || G.CurrentMapId != m.id) { Hazard.ForcePause = false; continue; }
                }
                // 높은 곳: 루를 위로 옮기고 (공중에 떠 있어도 된다, 중력을 잠시 끈다) 카메라가 따라와 머리가 화면 안에 남는지
                if (mode == CameraRig.Framing.LowerQuarter && b.height > rig.HalfH * 2 + 1)
                {
                    var p = G.Player; var rb = p.GetComponent<Rigidbody2D>();
                    Vector2 home = p.transform.position;
                    float hy = Mathf.Min(b.yMax - 2.5f, home.y + 6f);
                    float gs = rb != null ? rb.gravityScale : 0;
                    if (rb != null) { rb.gravityScale = 0; rb.linearVelocity = Vector2.zero; }
                    p.Teleport(new Vector2(home.x, hy));
                    float worst = 0;
                    for (float s = 0; s < 1.6f && G.Player != null; s += Time.unscaledDeltaTime)
                    {
                        if (rb != null) rb.linearVelocity = Vector2.zero;
                        worst = Mathf.Max(worst, ViewY().top);
                        yield return null;
                    }
                    if (G.Player != null)
                    {
                        var hv = ViewY();
                        Log("  높은 곳 y " + hy.ToString("0.0") + ": 몸 가운데 " + (hv.body * 100).ToString("0") + "% 머리 최고 " + (worst * 100).ToString("0") + "%");
                        if (worst > 0.97f) problems.Add(m.id + " 높은 곳에서 머리가 화면 위로 나감 (" + (worst * 100).ToString("0") + "%)");
                        if (rb != null) rb.gravityScale = gs;
                        p.Teleport(home);
                    }
                }
                Hazard.ForcePause = false;
            }
            Game.SkipMapEnterEvents = false;
            var missing = maps.Where(x => !done.Contains(x.id)).Select(x => x.id).ToList();
            Log("확인한 맵 " + done.Count + " / " + maps.Count + (missing.Count > 0 ? " (못 본 맵: " + string.Join(", ", missing) + ")" : ""));
            Log("문제 " + problems.Count + "\n" + string.Join("\n", problems));
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }
    }
}
