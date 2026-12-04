using UnityEngine;
using UnityEngine.UI;

namespace EW
{
    /// <summary>
    /// 최종전 UI 간섭 단계 (Notes W): 이동키 좌우가 바뀌고, 스킬창이 눌려 사라지고, 화면 송출 비율이 줄어든다 (검은 띠가 양쪽에서 좁혀 옴).
    /// Clear 는 여러 번 불러도 안전하다. 맵을 옮기거나 다시 시작할 때 Game 이 반드시 부른다 (조작이 바뀐 채 남지 않게).
    /// </summary>
    public static class UiInterference
    {
        public static bool On { get; private set; }
        static RectTransform left, right, top, bottom;
        static GameObject root;
        static float k, gestureTime;
        const float GripStart = 0.30f;
        const float WindowRelease = 0.78f;
        const float GestureEnd = 1.32f;
        static readonly EdgeHand[] hands = new EdgeHand[2];
        static readonly EdgeHand[] pressureHands = new EdgeHand[2];
        const float PressureEntryDuration = 0.56f;
        static RectTransform frame;
        static Game activeGame;

        sealed class EdgeHand
        {
            public RectTransform holder;
            public Image silhouette;
            public Image echo;
            public readonly Text[] digits = new Text[4];
            public int side;
        }

        public static void Apply(Game g)
        {
            if (g == null) return;
            On = true;
            PlayerController.InvertX = true;
            activeGame = g;
            g.State?.Set("hud_no_skills", false);
            if (root == null)
            {
                var canvas = UIKit.MakeCanvas("UiInterference", 55, g.transform);
                root = canvas.gameObject;
                left = Bar(canvas.transform, "L", new Vector2(0, 0), new Vector2(0, 1));
                right = Bar(canvas.transform, "R", new Vector2(1, 0), new Vector2(1, 1));
                top = Bar(canvas.transform, "T", new Vector2(0, 1), new Vector2(1, 1));
                bottom = Bar(canvas.transform, "B", new Vector2(0, 0), new Vector2(1, 0));
                frame = (RectTransform)canvas.transform;
                var sprite = Resources.Load<Sprite>("EW/Vfx/AureliusDataBent");
                hands[0] = CreateHand(frame, sprite, 1);
                hands[1] = CreateHand(frame, sprite, -1);
                var press = Resources.Load<Sprite>("EW/Vfx/AureliusUiPalmPush");
                pressureHands[0] = CreateHand(frame, press, 1, true);
                pressureHands[1] = CreateHand(frame, press, -1, true);
            }
            root.SetActive(true);
            k = gestureTime = 0f;
            PoseHands();
            PosePressureHands();
            if (g.UI != null) g.UI.Toast("이동키가 바뀌었다", 2f);
        }

        static EdgeHand CreateHand(RectTransform parent, Sprite sprite, int side, bool pushing = false)
        {
            var edge = new Vector2(side > 0 ? 0f : 1f, pushing ? 0.51f : 0.40f);
            string name = pushing ? "AureliusPressureHand" : "AureliusHand";
            var holder = UIKit.Rect(name + (side > 0 ? "Left" : "Right"),
                parent, edge, edge, Vector2.zero, Vector2.zero);
            var hand = new EdgeHand { holder = holder, side = side };
            hand.echo = HandImage(holder, "PhaseEcho", sprite, side);
            hand.silhouette = HandImage(holder, "Silhouette", sprite, side);
            if (pushing)
            {
                AnchorPalm(hand.silhouette.rectTransform);
                AnchorPalm(hand.echo.rectTransform);
            }
            for (int i = 0; i < hand.digits.Length; i++)
            {
                var label = UIKit.Label(holder, "Data", i % 2 == 0 ? "01010" : "10101", 10,
                    TextAnchor.MiddleCenter);
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = Vector2.one * 0.5f;
                label.rectTransform.sizeDelta = new Vector2(44f, 15f);
                hand.digits[i] = label;
            }
            return hand;
        }

        static void AnchorPalm(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.988f, 0.36f);
            rect.anchoredPosition = Vector2.zero;
        }

        static Image HandImage(RectTransform holder, string name, Sprite sprite, int side)
        {
            var rect = UIKit.Fill(name, holder);
            rect.localScale = new Vector3(side, 1f, 1f);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        static void PoseHands()
        {
            if (frame == null) return;
            float width = frame.rect.width, height = frame.rect.height;
            float grip = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, WindowRelease, gestureTime));
            float retreat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WindowRelease, GestureEnd, gestureTime));
            float alpha = 1f - retreat;
            foreach (var hand in hands)
            {
                if (hand == null) continue;
                bool visible = gestureTime < GestureEnd && hand.silhouette.sprite != null;
                hand.holder.gameObject.SetActive(visible);
                if (!visible) continue;
                float handWidth = Mathf.Min(width * 0.29f, height * 0.56f);
                hand.holder.sizeDelta = new Vector2(handWidth, height * 0.88f);
                float entry = Mathf.Lerp(-handWidth * 0.57f, handWidth * 0.20f, grip) - retreat * handWidth;
                hand.holder.anchoredPosition = new Vector2(entry * hand.side,
                    Mathf.Lerp(-height * 0.20f, height * 0.03f, grip) - retreat * height * 0.12f);
                hand.holder.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(23f, -13f, grip) * hand.side);
                hand.silhouette.color = new Color(1f, 1f, 1f, alpha);
                float phase = Mathf.Repeat(gestureTime * 14f + hand.side * 0.19f, 1f);
                hand.echo.rectTransform.anchoredPosition = new Vector2(-hand.side * (phase < 0.27f ? 8f : 3f), 3f);
                hand.echo.color = new Color(0.42f, 0.62f, 1f, alpha * (phase < 0.27f ? 0.26f : 0.07f));
                for (int i = 0; i < hand.digits.Length; i++)
                {
                    float drift = Mathf.Repeat(gestureTime * 2.2f + i * 0.26f, 1f);
                    var label = hand.digits[i];
                    label.rectTransform.anchoredPosition = new Vector2(hand.side * (2f + i * 7f),
                        height * (0.10f + drift * 0.13f));
                    label.color = new Color(0.56f, 0.77f, 1f, Mathf.Sin(drift * Mathf.PI) * 0.46f * alpha);
                }
            }
        }

        static void PosePressureHands()
        {
            if (frame == null) return;
            float elapsed = gestureTime - GestureEnd;
            float entry = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / PressureEntryDuration));
            float width = frame.rect.width, height = frame.rect.height;
            float boundaryWidth = width * 0.15f * k;
            foreach (var hand in pressureHands)
            {
                if (hand == null) continue;
                var sprite = hand.silhouette.sprite;
                bool active = elapsed >= 0f && sprite != null;
                hand.holder.gameObject.SetActive(active);
                if (!active) continue;

                float handWidth = Mathf.Min(width * 0.39f, height * 0.78f);
                float handHeight = handWidth * sprite.rect.height / sprite.rect.width;
                hand.holder.sizeDelta = new Vector2(handWidth, handHeight);
                hand.holder.anchoredPosition = new Vector2(hand.side *
                    Mathf.Lerp(-handWidth * 1.1f, boundaryWidth, entry), 0f);

                // Keep the leading palm on the moving boundary while the wrist strains.
                float strain = Mathf.Sin(elapsed * 5f + (hand.side < 0 ? 0.8f : 0f));
                var palm = hand.silhouette.rectTransform;
                var echo = hand.echo.rectTransform;
                palm.sizeDelta = echo.sizeDelta = hand.holder.sizeDelta;
                palm.localRotation = echo.localRotation = Quaternion.Euler(0f, 0f, hand.side * (2f + 1.5f * strain));
                hand.echo.rectTransform.anchoredPosition = new Vector2(-hand.side * (3f + strain), 2f);
                hand.echo.color = new Color(0.42f, 0.62f, 1f, 0.12f);
                for (int i = 0; i < hand.digits.Length; i++)
                {
                    var label = hand.digits[i];
                    float drift = Mathf.Repeat(elapsed * 1.8f + i * 0.27f, 1f);
                    label.rectTransform.anchoredPosition = new Vector2(-hand.side * (8f + i * 7f), 11f + drift * 35f);
                    label.color = new Color(0.56f, 0.77f, 1f, Mathf.Sin(drift * Mathf.PI) * 0.35f * entry);
                }
            }
        }

        static RectTransform Bar(Transform p, string n, Vector2 a, Vector2 b)
        {
            var rt = UIKit.Rect(n, p, a, b, Vector2.zero, Vector2.zero);
            rt.gameObject.AddComponent<Image>().color = Color.black;
            return rt;
        }

        /// <summary>매 프레임 (Game.Update): 검은 띠가 서서히 좁혀 와 화면의 30% 까지 가린다.</summary>
        public static void Tick()
        {
            if (!On || root == null) return;
            float before = gestureTime;
            gestureTime += Hazard.Dt;
            float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GripStart, WindowRelease, gestureTime));
            PoseHands();
            if (before < WindowRelease)
            {
                activeGame?.UI?.hud?.PushSkillWindow(push * 148f);
                if (gestureTime >= WindowRelease) activeGame?.State?.Set("hud_no_skills");
            }
            k = Mathf.MoveTowards(k, 1f, Hazard.Dt * 0.08f);
            PosePressureHands();
            float w = Mathf.Lerp(0, 0.15f, k);
            float h = Mathf.Lerp(0, 0.12f, k);
            Set(left, new Vector2(0, 0), new Vector2(w, 1));
            Set(right, new Vector2(1 - w, 0), new Vector2(1, 1));
            Set(top, new Vector2(0, 1 - h), new Vector2(1, 1));
            Set(bottom, new Vector2(0, 0), new Vector2(1, h));
        }

        static void Set(RectTransform r, Vector2 a, Vector2 b) { if (r == null) return; r.anchorMin = a; r.anchorMax = b; r.offsetMin = r.offsetMax = Vector2.zero; }

        public static void Clear(Game g)
        {
            PlayerController.InvertX = false;
            if (g != null && g.State != null) g.State.Set("hud_no_skills", false);
            if (root != null) root.SetActive(false);
            activeGame?.UI?.hud?.PushSkillWindow(0f);
            activeGame = null;
            On = false; k = gestureTime = 0;
        }
    }
}
