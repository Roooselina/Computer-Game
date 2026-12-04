using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace EW
{
    /// <summary>
    /// 분쇄기 작전의 짧은 조작 (Notes K).
    /// - Hold: 조사 키를 누르고 있는 동안 게이지가 찬다 (용액 뿌리기). 떼면 조금씩 줄어든다.
    /// - Grinder: 스페이스바를 마구 연타해 게이지를 채우고, 가득 차면 움직이는 표시가 초록 칸에 왔을 때 스페이스바로 1칸 확정. 총 3칸.
    /// - SlowTiming: 슬로모션 속에서 표시가 초록 칸에 왔을 때 스페이스바. 놓치면 다시.
    /// 자동 테스트(대사 자동 진행, GameInput.AutoAdvance)에서는 바로 성공으로 처리한다.
    /// 화면 요소는 단순한 막대 (최종 그림과 소리는 단계 4).
    /// </summary>
    public static class Minigames
    {
        public static bool LastResult;

        class Panel
        {
            public GameObject root; public Image fill, marker, zone; public Text label; public Image[] slots;
        }

        static Panel Make(Game g, string title, int slotCount)
        {
            var p = new Panel();
            var canvas = UIKit.MakeCanvas("Minigame", 50, g.transform);
            p.root = canvas.gameObject;
            var box = UIKit.Rect("Box", canvas.transform, new Vector2(0.5f, 0.2f), new Vector2(0.5f, 0.2f), new Vector2(-150, -26), new Vector2(150, 34));
            box.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.04f, 0.06f, 0.9f);
            p.label = UIKit.Label(box, "Label", title, 10, TextAnchor.UpperCenter, new Color(0.9f, 0.92f, 0.95f));
            var track = UIKit.Rect("Track", box, new Vector2(0, 0), new Vector2(1, 0), new Vector2(12, 10), new Vector2(-12, 22));
            track.gameObject.AddComponent<Image>().color = new Color(0.15f, 0.18f, 0.2f);
            var z = UIKit.Rect("Zone", track, new Vector2(0.65f, 0), new Vector2(0.8f, 1), Vector2.zero, Vector2.zero);
            p.zone = z.gameObject.AddComponent<Image>(); p.zone.color = new Color(0.3f, 0.9f, 0.4f, 0.6f); p.zone.enabled = false;
            var f = UIKit.Rect("Fill", track, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, Vector2.zero);
            p.fill = f.gameObject.AddComponent<Image>(); p.fill.color = new Color(1f, 0.85f, 0.3f);
            var m = UIKit.Rect("Marker", track, new Vector2(0, 0), new Vector2(0, 1), new Vector2(-2, -3), new Vector2(2, 3));
            p.marker = m.gameObject.AddComponent<Image>(); p.marker.color = Color.white; p.marker.enabled = false;
            p.slots = new Image[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                var s = UIKit.Rect("Slot" + i, box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-30 + i * 22, 26), new Vector2(-14 + i * 22, 38));
                p.slots[i] = s.gameObject.AddComponent<Image>(); p.slots[i].color = new Color(0.25f, 0.25f, 0.28f);
            }
            return p;
        }

        static void SetFill(Image i, float k) { var rt = i.rectTransform; rt.anchorMax = new Vector2(Mathf.Clamp01(k), 1); }
        static void SetMarker(Image i, float k) { var rt = i.rectTransform; rt.anchorMin = new Vector2(k, 0); rt.anchorMax = new Vector2(k, 1); }
        static bool Space => GameInput.Down(Act.Jump, GameInput.Context) || GameInput.Down(Act.Interact, GameInput.Context);

        /// <summary>조사 키를 누르고 있어 seconds 만큼 채운다. 결과는 LastResult (항상 true, 취소 없음).</summary>
        public static IEnumerator Hold(Game g, string title, float seconds)
        {
            LastResult = true;
            if (GameInput.AutoAdvance) yield break;
            var p = Make(g, title, 0);
            float k = 0; bool wasHeld = false;
            while (k < 1f)
            {
                bool held = GameInput.Held(Act.Interact, GameInput.Context) || GameInput.Held(Act.Jump, GameInput.Context);
                // 2026-11-30 사운드 설정: 스페이스바를 누르는 동안 베넬 용액 분사, 떼면 멈춤
                if (held && !wasHeld) SoundDirector.Fire("code:hold_start");
                if (!held && wasHeld) SoundDirector.Fire("code:hold_end");
                wasHeld = held;
                k = Mathf.Clamp01(k + (held ? Time.deltaTime / seconds : -Time.deltaTime * 0.3f));
                SetFill(p.fill, k);
                yield return null;
            }
            SoundDirector.Fire("code:hold_end");
            Object.Destroy(p.root);
        }

        /// <summary>분쇄기: 연타로 게이지를 채우고 타이밍 칸으로 1칸씩, 총 slots 칸.</summary>
        /// <summary>
        /// 분쇄기 전원: 연타 게이지 -> 초록 칸 타이밍. 2026-11-26 플레이 메모 M18: 008 이 괴물을 끌고 있는 동안이라 타임어택.
        /// timeLimit 초 안에 못 채우거나 maxMiss 번 넘게 놓치면 실패 (LastResult false, 008 이 잡힌다).
        /// </summary>
        public static IEnumerator Grinder(Game g, int slots, System.Action<int> onSlot = null, float timeLimit = 0, int maxMiss = 0)
        {
            LastResult = true;
            if (GameInput.AutoAdvance) { for (int i = 0; i < slots; i++) onSlot?.Invoke(i + 1); yield break; }
            const string title = "스페이스바 연타! 가득 차면 초록 칸에서 스페이스바";
            var p = Make(g, title, slots);
            int done = 0, miss = 0;
            float gauge = 0, left = timeLimit; bool chargeOn = false;
            while (done < slots)
            {
                if (timeLimit > 0)
                {
                    left -= Time.deltaTime;
                    p.label.text = title + "   남은 시간 " + Mathf.CeilToInt(Mathf.Max(0, left)) + "초" + (maxMiss > 0 ? "   실패 " + miss + "/" + maxMiss : "");
                    p.label.color = left < 5f && (Time.time * 4f % 1f) < 0.5f ? new Color(1f, 0.4f, 0.35f) : new Color(0.9f, 0.92f, 0.95f);
                    if (left <= 0) { LastResult = false; break; }
                }
                if (maxMiss > 0 && miss >= maxMiss) { LastResult = false; break; }
                if (gauge < 1f)
                {
                    p.zone.enabled = false; p.marker.enabled = false; p.fill.enabled = true;
                    if (Space) { gauge += 0.09f; if (!chargeOn) { chargeOn = true; if (!SoundDirector.FireIf("code:grinder_charge")) chargeOn = false; } if (!chargeOn) Sfx.Play("sfx_metal_creak", 0.3f, 1.4f + gauge * 0.5f); }
                    // 2026-11-30 사운드 설정: 루 에너지 충전 (채워지는 만큼 크고 높게)
                    if (chargeOn && SoundDirector.I != null && SoundDirector.Bank != null)
                    {
                        var bk = SoundDirector.Bank; float gk = Mathf.Clamp01(gauge);
                        SoundDirector.I.SetChannelScale("lu_charge", Mathf.Lerp(bk.chargeVolumeMin, bk.chargeVolumeMax, gk));
                        SoundDirector.I.SetChannelPitch("lu_charge", Mathf.Lerp(bk.chargePitchMin, bk.chargePitchMax, gk));
                    }
                    gauge = Mathf.Max(0, gauge - Time.deltaTime * 0.22f);
                    SetFill(p.fill, gauge);
                    yield return null;
                    continue;
                }
                // 타이밍 칸
                p.fill.enabled = false; p.zone.enabled = true; p.marker.enabled = true;
                float t = 0; bool hit = false, pressed = false;
                while (!pressed && t < 3f)
                {
                    t += Time.deltaTime;
                    float m = Mathf.PingPong(t * 0.9f, 1f);
                    SetMarker(p.marker, m);
                    if (Space) { pressed = true; hit = m > 0.65f && m < 0.8f; }
                    yield return null;
                }
                if (hit)
                {
                    p.slots[done].color = new Color(0.4f, 0.95f, 0.5f);
                    done++;
                    if (!SoundDirector.FireIf("code:grinder_hit")) Sfx.Play("sfx_pc_beep", 0.8f, 0.8f + done * 0.15f);   // 초록 칸 성공: 폭발소리 (0.45초 지점부터)
                    onSlot?.Invoke(done);
                    gauge = 0;
                }
                else { gauge = 0.5f; miss++; Sfx.Play("sfx_pc_beep", 0.6f, 0.5f); }
            }
            if (chargeOn) SoundDirector.Fire("code:grinder_end");
            Object.Destroy(p.root);
        }

        /// <summary>슬로모션 타이밍 한 번. 성공할 때까지 반복한다 (실패해도 죽지 않는다).</summary>
        /// <summary>테스트용 호출 횟수 (4차 6-1: 베넬 없는 루트에서 용액·파이프 단계가 빠졌는지 확인).</summary>
        public static int SlowTimingCount, HoldCount;

        public static IEnumerator SlowTiming(Game g, string title, System.Func<bool> canContinue = null, bool singleAttempt = false)
        {
            SlowTimingCount++;
            LastResult = true;
            if (GameInput.AutoAdvance) yield break;
            TimeCtl.Set("qte", 0.2f);
            var p = Make(g, title, 0);
            p.fill.enabled = false; p.zone.enabled = true; p.marker.enabled = true;
            LastResult = false;
            try
            {
                while (canContinue?.Invoke() != false)
                {
                    float t = 0;
                    bool pressed = false;
                    while (!pressed && t < 2.5f && canContinue?.Invoke() != false)
                    {
                        if (Time.timeScale <= 0f) { yield return null; continue; }
                        t += Time.unscaledDeltaTime;
                        float position = Mathf.Clamp01(t / 2.2f);
                        SetMarker(p.marker, position);
                        if (Space)
                        {
                            pressed = true;
                            if (position > 0.65f && position < 0.8f)
                            {
                                LastResult = true;
                                yield break;
                            }
                        }
                        yield return null;
                    }
                    if (canContinue?.Invoke() != false) Sfx.Play("sfx_pc_beep", 0.6f, 0.5f);
                    if (singleAttempt) yield break;
                }
            }
            finally
            {
                TimeCtl.Clear("qte");
                Object.Destroy(p.root);
            }
        }
    }
}
