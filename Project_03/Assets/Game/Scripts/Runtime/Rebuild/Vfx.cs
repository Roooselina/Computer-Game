using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace EW
{
    /// <summary>
    /// 2026-11-25 스토리 재구성 단계 4: 그림 없이 그리는 연출 도우미 (회색 박스 수준).
    /// 객체 감지 상자, 붉은 경보 화면, 루의 머리장식 빛, 화면 물들이기, 피 튀김, 가짜 오류 창.
    /// 번쩍임과 깜빡임은 설정의 '번쩍임 줄이기'(GameSettings.Flash)를 따라 약해진다.
    /// </summary>
    public static class Vfx
    {
        static float FlashK => Mathf.Clamp(GameSettings.Flash, 0.25f, 1f);

        static Image Overlay(Game g, string name, int order)
        {
            var canvas = UIKit.MakeCanvas(name, order, g.transform);
            var img = UIKit.Solid(canvas.transform, "Tint", new Color(0, 0, 0, 0));
            img.raycastTarget = false;
            return img;
        }

        // ------------------------------------------------------------ 객체 감지 (컴퓨터 속처럼 붉은 네모가 대상을 잡는다)
        /// <summary>대상 둘레에 붉은 감지 상자를 그리고 seconds 동안 깜빡인다 (Notes U, A2).</summary>
        public static IEnumerator DetectBox(Game g, Transform target, float w, float h, float seconds, Color c)
        {
            if (target == null) yield break;
            var go = new GameObject("DetectBox");
            Cutscene.Temp(go);
            var lr = go.AddComponent<LineRenderer>();
            lr.material = g.Config.lineMaterial != null ? g.Config.lineMaterial : new Material(Shader.Find("Sprites/Default"));
            lr.startWidth = lr.endWidth = 0.06f; lr.sortingOrder = 45; lr.useWorldSpace = true; lr.positionCount = 5; lr.loop = false;
            Sfx.Play("sfx_pc_beep", 0.8f, 0.7f);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                if (target == null) break;
                float k = Mathf.Min(1f, t / 0.25f);
                float ww = Mathf.Lerp(w * 2.5f, w, k), hh = Mathf.Lerp(h * 2.5f, h, k);
                Vector2 c0 = (Vector2)target.position + new Vector2(0, h / 2f);
                lr.SetPosition(0, c0 + new Vector2(-ww / 2, -hh / 2)); lr.SetPosition(1, c0 + new Vector2(-ww / 2, hh / 2));
                lr.SetPosition(2, c0 + new Vector2(ww / 2, hh / 2)); lr.SetPosition(3, c0 + new Vector2(ww / 2, -hh / 2)); lr.SetPosition(4, lr.GetPosition(0));
                float a = (Time.time * 6f % 1f) < 0.5f ? 1f : Mathf.Lerp(1f, 0.35f, FlashK);
                lr.startColor = lr.endColor = new Color(c.r, c.g, c.b, a);
                yield return null;
            }
            Object.Destroy(go);
        }

        // ------------------------------------------------------------ 검은 손 (아우렐리우스 강림)
        public static IEnumerator BlackHands(Game g, Vector2 at)
        {
            var player = g.Player;
            var descent = Resources.Load<Sprite>("EW/Vfx/AureliusDataDescent");
            var press = Resources.Load<Sprite>("EW/Vfx/AureliusDataPress");
            if (player == null || descent == null || press == null) yield break;
            player.ScriptControl = player.Frozen = true;
            player.AnimOverride = "Crouch";
            var rig = CameraRig.Main;
            float handHeight = rig != null ? Mathf.Max(7.4f, rig.Position.y + rig.HalfH - at.y + 1.4f) : 8f;
            var shadow = Cutscene.Glow(at + Vector2.up * 0.04f, 0.9f, new Color(0.08f, 0.025f, 0.10f, 0.15f), 8);
            if (shadow != null) shadow.transform.localScale = new Vector3(2.8f, 0.20f, 1f);
            var go = new GameObject("AureliusPressHand");
            Cutscene.Temp(go);
            var hand = go.AddComponent<SpriteRenderer>();
            hand.sprite = descent;
            hand.sortingOrder = 44;
            if (shadow != null) shadow.sharedMaterial = hand.sharedMaterial;
            const float handSizeMultiplier = 0.94f;
            const float contactOffset = 3f / PixelScreen.PPU;
            float scale = handHeight * handSizeMultiplier / descent.bounds.size.y;
            go.transform.localScale = Vector3.one * scale;
            float tip = -descent.bounds.min.y * scale;
            var codes = MakeHandSignals(go.transform);
            var echo = new GameObject("HandPhaseEcho").AddComponent<SpriteRenderer>();
            echo.transform.SetParent(go.transform, false);
            echo.sortingOrder = 43;
            Vector2 spine = at + Vector2.left * player.Facing * 0.12f;
            for (float elapsed = 0; elapsed < 0.64f; elapsed += Time.deltaTime)
            {
                float u = elapsed / 0.64f;
                go.transform.position = spine + Vector2.up * (tip + Mathf.Lerp(6f, 0.42f - contactOffset, u * u * u));
                if (shadow != null) shadow.color = new Color(0.08f, 0.025f, 0.10f, Mathf.Lerp(0.15f, 0.7f, u));
                UpdateHandSignals(codes, u, tip / scale, 0.8f);
                UpdateHandPhaseEcho(echo, descent, elapsed);
                yield return null;
            }
            hand.sprite = press;
            scale = handHeight * handSizeMultiplier / press.bounds.size.y;
            go.transform.localScale = Vector3.one * scale;
            tip = -press.bounds.min.y * scale;
            go.transform.position = spine + Vector2.up * (tip + 0.45f - contactOffset);
            player.Teleport(at);
            player.AnimOverride = "Pressed";
            Sfx.Play("sfx_debris", 1f, 0.5f);
            Cutscene.Shake(0.33f, 0.62f);
            var dust = Fx.Spawn("Smoke", spine + new Vector2(0, 0.1f), false, 42, 0.72f);
            if (dust != null) Cutscene.Temp(dust);
            for (float elapsed = 0; elapsed < 0.22f; elapsed += Time.deltaTime)
            {
                go.transform.position = spine + Vector2.up * (tip + Mathf.Lerp(0.45f, 0.28f, elapsed / 0.22f) - contactOffset);
                UpdateHandSignals(codes, 1f + elapsed, tip / scale, 1f);
                UpdateHandPhaseEcho(echo, press, 0.64f + elapsed);
                yield return null;
            }
            go.transform.position = spine + Vector2.up * (tip + 0.28f - contactOffset);
            for (float elapsed = 0; elapsed < 0.32f; elapsed += Time.deltaTime)
            {
                UpdateHandSignals(codes, 1.22f + elapsed, tip / scale, 1f - elapsed / 0.64f);
                UpdateHandPhaseEcho(echo, press, 0.86f + elapsed);
                yield return null;
            }
            UpdateHandSignals(codes, 1.54f, tip / scale, 0f);
            echo.enabled = false;
        }

        static void UpdateHandPhaseEcho(SpriteRenderer echo, Sprite pose, float time)
        {
            echo.sprite = pose;
            float phase = Mathf.Repeat(time * 12f, 1f);
            echo.transform.localPosition = new Vector3(phase < 0.2f ? 0.14f : -0.08f, 0.05f, 0f);
            echo.color = new Color(0.28f, 0.65f, 1f, phase < 0.25f ? 0.38f : 0.08f);
        }

        static TextMesh[] MakeHandSignals(Transform hand)
        {
            var codes = new TextMesh[5];
            for (int i = 0; i < codes.Length; i++)
            {
                var node = new GameObject("HandBinary");
                node.transform.SetParent(hand, false);
                var label = node.AddComponent<TextMesh>();
                label.font = UIKit.Pixel;
                label.fontSize = 48;
                label.characterSize = 0.035f;
                label.anchor = TextAnchor.MiddleCenter;
                label.text = i % 2 == 0 ? "01010" : "101";
                var view = node.GetComponent<MeshRenderer>();
                view.sharedMaterial = label.font.material;
                view.sortingOrder = 45;
                codes[i] = label;
            }
            return codes;
        }

        static void UpdateHandSignals(TextMesh[] codes, float t, float tip, float alpha)
        {
            for (int i = 0; i < codes.Length; i++)
            {
                float phase = Mathf.Repeat(t * 1.4f + i * 0.27f, 1f);
                float zig = Mathf.Floor(Mathf.Sin(t * 22f + i * 2f) * 2f) * 0.04f;
                codes[i].transform.localPosition = new Vector3((i % 2 == 0 ? -1f : 1f) * (0.7f + i * 0.07f) + zig,
                    -tip + 0.42f + phase * 1.5f, 0);
                codes[i].color = new Color(0.28f, 0.77f, 1f, Mathf.Sin(phase * Mathf.PI) * alpha * 0.7f);
            }
        }

        // ------------------------------------------------------------ 붉은 경보 화면
        static Image alarm;
        /// <summary>경보 플래그가 켜져 있으면 화면 가장자리가 붉게 천천히 숨 쉬듯 (매 프레임 Game.Update).</summary>
        public static void TickAlarm(Game g)
        {
            bool on = g != null && g.State != null && g.State.Has(Facility.AlarmFlag) && !g.Loading;
            if (!on) { if (alarm != null) alarm.color = new Color(1, 0, 0, 0); return; }
            if (alarm == null) alarm = Overlay(g, "AlarmTint", 6);
            float a = (0.05f + 0.05f * Mathf.Sin(Time.unscaledTime * 3.2f)) * FlashK;
            alarm.color = new Color(1f, 0.08f, 0.05f, a);
        }

        // ------------------------------------------------------------ 화면 물들이기 (독성 가스, 계절)
        static Image tint;
        public static void Tint(Game g, Color c)
        {
            if (tint == null) tint = Overlay(g, "ScreenTint", 7);
            tint.color = c;
        }
        // 2026-11-26 플레이 메모 M17: 대화할 때 왼쪽, 오른쪽을 검게 가려 가운데에 집중
        static GameObject sideRoot;
        public static void SideFocus(Game g, bool on, float width = 0.08f)   // 2026-11-26 플레이 메모 B4: 보이는 가로 폭 0.56 -> 0.84 (1.5배)
        {
            if (!on) { if (sideRoot != null) sideRoot.SetActive(false); return; }
            if (sideRoot == null)
            {
                var canvas = UIKit.MakeCanvas("SideFocus", 5, g.transform);
                sideRoot = canvas.gameObject;
                foreach (var side in new[] { 0, 1 })
                {
                    var rt = UIKit.Rect(side == 0 ? "L" : "R", canvas.transform, new Vector2(side, 0), new Vector2(side, 1), Vector2.zero, Vector2.zero);
                    rt.gameObject.AddComponent<UnityEngine.UI.Image>().color = Color.black;
                    rt.anchorMin = new Vector2(side == 0 ? 0 : 1 - width, 0); rt.anchorMax = new Vector2(side == 0 ? width : 1, 1);
                    rt.offsetMin = rt.offsetMax = Vector2.zero;
                }
            }
            sideRoot.SetActive(true);
        }

        /// <summary>기계 그림 여러 개를 겹치고 복제한 무리가 fromX 에서 [x0, x1] 사이 자리로 걸어 들어온다 (연출용, 판정 없음).</summary>
        public static System.Collections.Generic.List<GameObject> Crowd(Game g, string[] arts, int count, float fromX, float x0, float x1, float floorY, float time)
        {
            var list = new System.Collections.Generic.List<GameObject>();
            for (int i = 0; i < count; i++)
            {
                var art = g.Config.GetArt(arts[i % arts.Length]); if (art == null) continue;
                var holder = new GameObject("CrowdBot" + i);
                var v = CharacterView.Create(holder.transform, art, 3 - (i % 3));
                v.Face(-1);
                float sc = Random.Range(0.8f, 1.3f);
                holder.transform.localScale = new Vector3(sc, sc, 1);
                Vector3 to = new Vector3(Random.Range(x0, x1), floorY + Random.Range(0f, 2.4f), 0);
                holder.transform.position = new Vector3(fromX + Random.Range(0f, 3f), to.y, 0);
                g.StartCoroutine(WalkIn(holder.transform, to, time * Random.Range(0.8f, 1.2f)));
                list.Add(holder);
            }
            return list;
        }

        static System.Collections.IEnumerator WalkIn(Transform t, Vector3 to, float time)
        {
            Vector3 from = t.position;
            for (float k = 0; k < time && t != null; k += Time.deltaTime) { t.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, k / time)) + Vector3.up * Mathf.Sin(k * 9f) * 0.06f; yield return null; }
            if (t != null) t.position = to;
        }

        public static void ClearTint() { if (tint != null) tint.color = new Color(0, 0, 0, 0); }

        // ------------------------------------------------------------ 루의 머리장식 빛 (어두운 지하)
        public static void LuLight(Game g)
        {
            if (g == null || g.Player == null) return;
            var dg = g.Player.GetComponent<LuDarkGlow>(); if (dg != null) dg.keepGlow = true;
            if (!LuDarkGlow.DarkSceneHere(g)) return;   // 2026-11-27 4차 2번: 밝은 맵에서는 켜지 않는다
            if (g.Player.transform.Find("LuLight") != null) return;
            var glow = Cutscene.Glow(g.Player.transform.position + Vector3.up * 1.1f, 3.6f, new Color(1f, 0.95f, 0.65f, 0.35f), 41);
            if (glow == null) return;
            glow.name = "LuLight";
            glow.transform.SetParent(g.Player.transform, true);
        }

        // ------------------------------------------------------------ 피 튀김 (관찰실 모니터)
        public static IEnumerator BloodSplatter(Game g)
        {
            var canvas = UIKit.MakeCanvas("Splatter", 58, g.transform);
            Cutscene.Temp(canvas.gameObject);
            var splatter = Resources.Load<Sprite>("EW/Vfx/MonitorSplatter");
            for (int i = 0; i < 9; i++)
            {
                float x = Random.Range(0.1f, 0.9f), y = Random.Range(0.15f, 0.9f), r = Random.Range(0.06f, 0.16f);
                var rt = UIKit.Rect("Drop" + i, canvas.transform, new Vector2(x - r, y - r * 1.6f), new Vector2(x + r, y + r * 1.6f), Vector2.zero, Vector2.zero);
                var im = rt.gameObject.AddComponent<Image>(); im.color = new Color(0.45f, 0.02f, 0.02f, 0.9f); im.raycastTarget = false;
                im.sprite = splatter;
                Sfx.Play("sfx_baton_hit", 0.4f, 0.6f + i * 0.05f);
                yield return new WaitForSeconds(0.08f);
            }
            yield return new WaitForSeconds(1.2f);
        }

        /// <summary>
        /// 2026-11-26 플레이 메모 B13: 관찰실 컴퓨터의 녹화 재생. 관찰실 배경을 가리고 (검은 바탕), 화면 테두리에 모니터 틀을 두른 뒤
        /// 그 안에 아까 전투가 있던 인체 개조실(M28) 을 녹화 화면처럼 보여 준다 (그림 자리: 색 블록 벽, 유리벽, 바닥, 수술대 + 베넬과 메이린 그림).
        /// 피는 틀 안의 녹화 화면에만 튄다 (ReplayBlood). 돌려주는 값: 지울 때 쓰는 루트, 녹화 화면 영역.
        /// </summary>
        /// <summary>녹화 재생 화면의 캔버스 순서. 대화창(UIRoot, 10) 보다 낮아야 한다.</summary>
        public const int ReplayFeedOrder = 8;

        public static GameObject ReplayFeed(Game g, string label, out RectTransform view)
        {
            // 2026-11-27 플레이 메모 3차 12: 예전 순서 30 은 대화창 캔버스(10) 위라 녹화 화면이 대화창을 덮어 대사가 보이지 않았다 (진행 막힘).
            // 대화창 아래(8)로 둔다. 화면 위쪽 대부분은 녹화 화면이고, 아래 대화창 자리만 대화창이 덮는다.
            var canvas = UIKit.MakeCanvas("ReplayFeed", ReplayFeedOrder, g.transform);
            UIKit.Solid(canvas.transform, "Back", new Color(0.01f, 0.01f, 0.015f, 1f)).raycastTarget = false;
            var bezel = UIKit.Rect("Bezel", canvas.transform, Vector2.zero, Vector2.one, new Vector2(18, 102), new Vector2(-18, -14));
            bezel.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.17f, 0.2f);
            var vw = UIKit.Rect("View", bezel, Vector2.zero, Vector2.one, new Vector2(10, 18), new Vector2(-10, -10));
            vw.gameObject.AddComponent<RectMask2D>();
            view = vw;
            // 인체 개조실 (M28) 배경: 연구소 벽 띠, 위쪽 유리벽, 바닥, 수술대
            UIKit.Solid(vw, "Wall", new Color(0.14f, 0.2f, 0.2f)).raycastTarget = false;
            for (int i = 0; i < 8; i++)
            {
                var pr = UIKit.Rect("Panel" + i, vw, new Vector2(i / 8f + 0.01f, 0.22f), new Vector2((i + 1) / 8f - 0.01f, 0.55f), Vector2.zero, Vector2.zero);
                pr.gameObject.AddComponent<Image>().color = new Color(0.18f, 0.26f, 0.26f);
            }
            var glass = UIKit.Rect("Glass", vw, new Vector2(0.04f, 0.58f), new Vector2(0.96f, 0.95f), Vector2.zero, Vector2.zero);
            glass.gameObject.AddComponent<Image>().color = new Color(0.45f, 0.65f, 0.75f, 0.25f);
            var floor = UIKit.Rect("Floor", vw, new Vector2(0, 0), new Vector2(1, 0.22f), Vector2.zero, Vector2.zero);
            floor.gameObject.AddComponent<Image>().color = new Color(0.1f, 0.12f, 0.13f);
            var table = UIKit.Rect("Table", vw, new Vector2(0.42f, 0.22f), new Vector2(0.58f, 0.32f), Vector2.zero, Vector2.zero);
            table.gameObject.AddComponent<Image>().color = new Color(0.55f, 0.58f, 0.6f);
            // 베넬 (왼쪽) 과 메이린 (오른쪽)
            void Figure(string id, float x, bool flip)
            {
                var art = g.Config.GetArt(id); if (art == null || art.defaultSprite == null) return;
                var fr = UIKit.Rect("Fig_" + id, vw, new Vector2(x - 0.07f, 0.2f), new Vector2(x + 0.07f, 0.55f), Vector2.zero, Vector2.zero);
                var im = fr.gameObject.AddComponent<Image>(); im.sprite = art.defaultSprite; im.preserveAspect = true; im.raycastTarget = false;
                fr.pivot = new Vector2(0.5f, 0f);
                fr.offsetMin = fr.offsetMax = Vector2.zero;
                float scale = art.visualScale;
                bool flipSprite = art.flipForLeft && art.facesRight == flip;
                fr.localScale = new Vector3(flipSprite ? -scale : scale, scale, 1f);
            }
            Figure("venelle", 0.3f, false);
            Figure("meilin", 0.72f, true);
            // 녹화 화면 느낌: 초록 기운, 주사선, 기록 표시
            UIKit.Solid(vw, "Tint", new Color(0.2f, 0.9f, 0.5f, 0.12f)).raycastTarget = false;
            for (int i = 0; i < 30; i++)
            {
                var line = UIKit.Rect("Scan" + i, vw, new Vector2(0, i / 30f), new Vector2(1, i / 30f), Vector2.zero, new Vector2(0, 1));
                line.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.22f);
            }
            var cap = UIKit.Label(bezel, "Caption", label, 10, TextAnchor.LowerLeft, new Color(0.6f, 1f, 0.7f));
            cap.rectTransform.offsetMin = new Vector2(12, 2); cap.rectTransform.offsetMax = new Vector2(0, 0);
            var rec = UIKit.Label(vw, "Rec", "REC", 10, TextAnchor.UpperRight, new Color(1f, 0.3f, 0.3f));
            rec.rectTransform.offsetMin = new Vector2(0, 0); rec.rectTransform.offsetMax = new Vector2(-6, -4);
            return canvas.gameObject;
        }

        /// <summary>녹화 화면(view) 안에만 피가 튄다 (모니터로 보고 있는 느낌).</summary>
        public static IEnumerator ReplayBlood(Game g, RectTransform view)
        {
            if (view == null) yield break;
            var splatter = Resources.Load<Sprite>("EW/Vfx/MonitorSplatter");
            for (int i = 0; i < 9; i++)
            {
                float x = Random.Range(0.1f, 0.9f), y = Random.Range(0.2f, 0.9f), r = Random.Range(0.05f, 0.12f);
                var rt = UIKit.Rect("Drop" + i, view, new Vector2(x - r, y - r * 1.6f), new Vector2(x + r, y + r * 1.6f), Vector2.zero, Vector2.zero);
                var im = rt.gameObject.AddComponent<Image>(); im.color = new Color(0.45f, 0.02f, 0.02f, 0.9f); im.raycastTarget = false;
                im.sprite = splatter;
                Sfx.Play("sfx_baton_hit", 0.4f, 0.6f + i * 0.05f);
                yield return new WaitForSeconds(0.08f);
            }
            yield return new WaitForSeconds(1.2f);
        }

        /// <summary>관찰실 모니터 화면 틀 (녹화 재생 표시). 끝나면 닫는다.</summary>
        public static GameObject MonitorFrame(Game g, string label)
        {
            var canvas = UIKit.MakeCanvas("MonitorFrame", 8, g.transform);
            var dim = UIKit.Solid(canvas.transform, "Dim", new Color(0.02f, 0.05f, 0.04f, 0.55f)); dim.raycastTarget = false;
            var t = UIKit.Label(canvas.transform, "Label", label, 10, TextAnchor.UpperLeft, new Color(0.6f, 1f, 0.7f));
            t.rectTransform.offsetMin = new Vector2(14, 0); t.rectTransform.offsetMax = new Vector2(0, -10);
            return canvas.gameObject;
        }

        // ------------------------------------------------------------ 게임 튕긴 효과 (실제로 끄지 않는다)
        /// <summary>화면이 멈추고 뒤틀린 뒤 검은 화면 위에 작품 안에서 그린 오류 창. 아무 키나 누르면 끝난다.</summary>
        public static IEnumerator CrashWindow(Game g, string title, string body)
        {
            if (PixelScreen.I != null) PixelScreen.I.SetSignalDistortion(1f);
            Sfx.Play("sfx_power_down", 1f, 0.4f);
            float hold = 1.4f;
            for (float t = 0; t < hold; t += Time.unscaledDeltaTime) { Time.timeScale = 0f; yield return null; }
            Time.timeScale = 1f;
            if (PixelScreen.I != null) PixelScreen.I.SetSignalDistortion(0f);
            g.UI.SetFade(1f);
            var canvas = UIKit.MakeCanvas("CrashWindow", 62, g.transform);
            UIKit.Solid(canvas.transform, "Black", Color.black);
            var w = new SystemWindow(canvas.transform, title, Vector2.zero, new Vector2(260, 90));
            w.Style(new Color(0.55f, 0.15f, 0.15f), new Color(0.12f, 0.12f, 0.14f, 1f), new Color(0.9f, 0.9f, 0.92f));
            w.SetBody(body);
            yield return w.Pop(true);
            Sfx.Play("sfx_alarm", 0.5f, 1.4f);
            yield return new WaitForSecondsRealtime(0.6f);
            if (!GameInput.AutoAdvance)
                while (GameInput.AnyKeyDown() == UnityEngine.InputSystem.Key.None && !GameInput.Down(Act.Interact, GameInput.Context) && !GameInput.Down(Act.Jump, GameInput.Context)) yield return null;
            Object.Destroy(canvas.gameObject);
        }
    }
}
