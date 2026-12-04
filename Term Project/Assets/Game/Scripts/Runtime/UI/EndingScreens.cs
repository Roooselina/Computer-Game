using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EW
{
    /// <summary>
    /// 마지막 — LAST LIGHT (GDD): 검은 화면 크레딧 → 게임 안에서 그린 '가상 바탕화면' 한 번.
    /// 방금 게임이 실행되던 창이 응답 없음 상태, '종료 / 대기'. 대기하면 5초 뒤 같은 선택으로 돌아온다 (몇 번이어도 다른 결말 없음).
    /// 종료하면 연출 속 창이 닫히고 빈 바탕화면만 남는다. 그 뒤 게임 자체 메뉴로 타이틀/게임 종료를 고른다.
    /// 실제 OS 창·파일·전원·시계는 건드리지 않는다. 스파크·움직이는 아이콘·목소리·새 파일·다음 세션 문구 없음.
    /// </summary>
    public static class EndingScreens
    {
        public static int WaitCount { get; private set; }
        public static bool DesktopShown { get; private set; }
        public static bool WindowClosed { get; private set; }
        public static float WaitSeconds = 5f;

        /// <summary>
        /// 2026-11-28 6차 7번: 크레딧 내용 교체 (예전 내용은 Assets/Game/Tests/PlayMode/Data/credits_old.txt 에 보존, 외부 에셋 표기 Foozle, ansimuz 포함).
        /// 마지막 줄은 기울임: 본문 글꼴(Pretendard)에 기울임 글꼴 파일이 없어 동적 글꼴의 합성 기울임(rich text i 태그)과 조금 다른 색으로 표시한다.
        /// 밑줄 문자(_)는 쓰지 않는다.
        /// </summary>
        public const string CreditsItalicLine = "컴퓨터 게임 과제 최종 제출물";
        public static readonly string[] CreditsLines = { "2026년 순천향대학교 컴퓨터 공학과", "20234014 이은정", "", CreditsItalicLine };
        static string CreditsText => string.Join("\n", CreditsLines, 0, CreditsLines.Length - 1) + "\n<i><color=#B8C4DE>" + CreditsItalicLine + "</color></i>";

        /// <summary>예전 크레딧의 화면 높이당 속도 (4차 7번: 22줄 분량 글을 20초에 화면 아래에서 위까지). 6차 7번 측정에서 쓰는 값은 테스트가 다시 잰다.</summary>
        public static float CreditsSpeed => ActionTuning.I.ui.creditsScrollSpeed;

        /// <summary>예전 크레딧 스크롤 시간 (초). 2026-11-27 4차 7번 측정: 22초 스크롤 + 1초 대기 = 23초, 글자는 화면 중간에서 멈춘 채 사라졌다.</summary>
        public const float OldCreditsSeconds = 22f;
        /// <summary>테스트·스크린샷용: 크레딧 진행 중인가, 진행률 (0~1), 마지막 재생에 걸린 시간 (초).</summary>
        public static bool CreditsRunning { get; private set; }
        public static float CreditsProgress { get; private set; }
        public static float LastCreditsSeconds { get; private set; }

        /// <summary>
        /// 크레딧: 검은 화면 아래 가장자리 바로 밑에서 글자가 시작해 일정한 속도로 올라가 위 가장자리 밖으로 완전히 나간다.
        /// 시간은 action_tuning.json 의 ui.creditsScrollSeconds (실제 시간, 시간 배율과 무관). Enter(건너뛰기)로 넘길 수 있다.
        /// 2026-11-27 4차 7번: 예전에는 글자 상자를 화면 위쪽 기준으로 정해진 거리(760)만 올려, 글이 화면 가운데쯤에서 멈춘 채 1초 뒤 사라졌다.
        /// </summary>
        public static IEnumerator Credits(Game g, System.Action<float> onProgress = null)
        {
            var c = BuildCredits(g.transform, null);
            CreditsRunning = true; CreditsProgress = 0;
            yield return null;   // 레이아웃 (글 높이, 캔버스 크기)
            // 2026-11-28 6차 7번: 속도(화면 높이 / 초, creditsScrollSpeed)로 정한다. 글이 화면 아래 밖에서 위 밖까지 (화면 높이 + 글 높이) 를 일정한 속도로
            float dur = CreditsDuration(c), k = 0;
            while (k < dur)
            {
                k += Time.unscaledDeltaTime;
                CreditsProgress = Mathf.Clamp01(k / dur);
                SetCreditsProgress(c, CreditsProgress);
                onProgress?.Invoke(CreditsProgress);
                if (GameInput.SkipDown) break;
                yield return null;
            }
            LastCreditsSeconds = k;
            CreditsProgress = 1f; SetCreditsProgress(c, 1f);
            onProgress?.Invoke(1f);
            yield return new WaitForSecondsRealtime(0.6f);
            CreditsRunning = false;
            Object.Destroy(c.gameObject);
        }

        /// <summary>크레딧 전체 시간 (초): (화면 높이 + 글 높이) / (속도 x 화면 높이). 속도가 0 이하이면 예전 creditsScrollSeconds.</summary>
        public static float CreditsDuration(Canvas c)
        {
            float sp = CreditsSpeed;
            if (sp <= 0f || c == null) return Mathf.Max(1f, ActionTuning.I.ui.creditsScrollSeconds);
            var t = c.transform.Find("T"); var text = t != null ? t.GetComponent<Text>() : null;
            float canvasH = ((RectTransform)c.transform).rect.height, textH = text != null ? text.preferredHeight : 0f;
            return Mathf.Max(1f, (canvasH + textH) / (sp * Mathf.Max(1f, canvasH)));
        }

        /// <summary>크레딧 화면을 만든다. cam 을 주면 그 카메라에 그리는 캔버스로 (화면 비율별 스크린샷 확인용). lines 를 주면 그 글로 (예전 속도 측정용).</summary>
        public static Canvas BuildCredits(Transform parent, Camera cam, string overrideText = null)
        {
            var canvas = UIKit.MakeCanvas("Credits", 60, parent);
            if (cam != null) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f; }
            UIKit.Solid(canvas.transform, "Black", Color.black);
            var t = UIKit.Label(canvas.transform, "T", overrideText ?? CreditsText, 12, TextAnchor.UpperCenter, new Color(0.85f, 0.86f, 0.9f));
            t.lineSpacing = 1.3f;
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(1, 0); rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0, 10); rt.anchoredPosition = Vector2.zero;
            return canvas;
        }

        /// <summary>진행률 k (0~1): 글 맨 윗줄이 화면 아래 가장자리에 있을 때 0, 맨 아랫줄이 위 가장자리를 넘었을 때 1. 속도는 일정.</summary>
        public static void SetCreditsProgress(Canvas canvas, float k)
        {
            if (canvas == null) return;
            var t = canvas.transform.Find("T"); if (t == null) return;
            var rt = (RectTransform)t; var text = t.GetComponent<Text>();
            float textH = text.preferredHeight;
            rt.sizeDelta = new Vector2(0, textH);
            float canvasH = ((RectTransform)canvas.transform).rect.height;
            rt.anchoredPosition = new Vector2(0, Mathf.Lerp(0, canvasH + textH, k));
        }

        public static IEnumerator Desktop(Game g)
        {
            WaitCount = 0; DesktopShown = true; WindowClosed = false;
            int ctx = GameInput.Push(InputCtx.Menu);
            var canvas = UIKit.MakeCanvas("EndingDesktop", 61, g.transform);
            // 바탕화면 (작품 안에서 그린 가상의 화면 — 특정 운영체제 그림을 쓰지 않는다)
            UIKit.Solid(canvas.transform, "Wallpaper", new Color(0.13f, 0.2f, 0.27f));
            var grad = UIKit.Rect("Grad", canvas.transform, new Vector2(0, 0), new Vector2(1, 0.45f), Vector2.zero, Vector2.zero);
            grad.gameObject.AddComponent<Image>().color = new Color(0.09f, 0.14f, 0.2f);
            string[] icons = { "U_IconFolder", "U_IconDoc", "U_IconBin", "U_IconGame" };
            string[] names = { "문서", "메모.txt", "휴지통", "LAST LIGHT" };
            for (int i = 0; i < icons.Length; i++)
            {
                var ic = UIKit.Rect("Icon" + i, canvas.transform, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
                UIKit.Place(ic, new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -16 - i * 46), new Vector2(28, 28));
                var im = ic.gameObject.AddComponent<Image>(); im.preserveAspect = true;
                var set = g.Config.GetSet(icons[i]); if (set != null && set.frames.Length > 0) im.sprite = set.frames[0];
                var lb = UIKit.Label(canvas.transform, "IconName" + i, names[i], 9, TextAnchor.UpperCenter, Color.white);
                UIKit.Place(lb.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(2, -46 - i * 46), new Vector2(60, 12));
            }
            var task = UIKit.Rect("Taskbar", canvas.transform, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 18));
            task.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.07f, 0.09f);
            var clock = UIKit.Label(task, "Clock", "03:12", 9, TextAnchor.MiddleRight, new Color(0.8f, 0.82f, 0.86f));
            clock.rectTransform.offsetMax = new Vector2(-8, 0);
            var taskBtn = UIKit.Label(task, "Btn", "  ▣ ELECTRIC WORLD: LAST LIGHT", 9, TextAnchor.MiddleLeft, new Color(0.8f, 0.82f, 0.86f));
            // 응답 없는 게임 창
            var win = UIKit.Rect("GameWindow", canvas.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UIKit.Place(win, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(20, 18), new Vector2(420, 250));
            UIKit.Solid(win, "Frame", new Color(0.75f, 0.77f, 0.8f));
            var wt = UIKit.Rect("Title", win, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -14), Vector2.zero);
            UIKit.Solid(wt, "Bg", new Color(0.55f, 0.57f, 0.6f));
            UIKit.Label(wt, "T", " ELECTRIC WORLD: LAST LIGHT (응답 없음)", 9, TextAnchor.MiddleLeft, new Color(0.15f, 0.15f, 0.18f));
            var content = UIKit.Rect("Content", win, Vector2.zero, Vector2.one, new Vector2(3, 3), new Vector2(-3, -15));
            content.gameObject.AddComponent<Image>().color = new Color(0.9f, 0.9f, 0.9f, 1f);   // 응답 없는 창의 흐린 화면
            // 안내 상자
            var box = UIKit.Rect("Dialog", canvas.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UIKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(20, 10), new Vector2(300, 90));
            UIKit.Solid(box, "Bg", new Color(0.93f, 0.94f, 0.95f));
            var bt = UIKit.Label(box, "T", "ELECTRIC WORLD: LAST LIGHT 이(가) 응답하지 않습니다.\n\n프로그램을 종료하면 저장하지 않은 정보가 사라질 수 있습니다.", 9, TextAnchor.UpperLeft, new Color(0.1f, 0.1f, 0.12f));
            bt.rectTransform.offsetMin = new Vector2(10, 26); bt.rectTransform.offsetMax = new Vector2(-10, -8);
            var opts = UIKit.Label(box, "Opts", "", 10, TextAnchor.LowerRight, new Color(0.1f, 0.1f, 0.12f));
            opts.rectTransform.offsetMin = new Vector2(10, 6); opts.rectTransform.offsetMax = new Vector2(-10, 0);
            int sel = -1;   // 기본 선택 없음 (흘러 들어온 입력으로 확정되지 않게)
            yield return new WaitForSecondsRealtime(1.2f);
            GameInput.LatchAll();
            while (true)
            {
                box.gameObject.SetActive(true);
                bool decided = false; int choice = -1;
                while (!decided)
                {
                    opts.text = (sel == 0 ? "[▶ 종료]" : "[ 종료 ]") + "   " + (sel == 1 ? "[▶ 대기]" : "[ 대기 ]");
                    if (MenuList.ScriptedChoices.Count > 0) { choice = MenuList.ScriptedChoices.Dequeue(); decided = true; break; }
                    int h = GameInput.NavHorizontal();
                    if (h != 0) { sel = sel < 0 ? (h > 0 ? 1 : 0) : (sel + h + 2) % 2; Sfx.Play("move"); }
                    var mouse = UnityEngine.InputSystem.Mouse.current;
                    if (GameInput.ConfirmDown && sel >= 0) { choice = sel; decided = true; }
                    if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                    {
                        Vector2 mp = mouse.position.ReadValue();
                        var r = opts.rectTransform; Vector2 local;
                        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(r, mp, null, out local) && r.rect.Contains(local))
                        { choice = local.x > r.rect.xMax - 60 ? 1 : 0; decided = true; }
                    }
                    yield return null;
                }
                if (choice == 1)
                {
                    WaitCount++;
                    box.gameObject.SetActive(false);
                    yield return new WaitForSecondsRealtime(WaitSeconds);
                    continue;   // 변화 없음, 같은 선택
                }
                break;
            }
            // 종료: 연출 속 창이 닫힌다
            box.gameObject.SetActive(false);
            Object.Destroy(win.gameObject);
            taskBtn.text = "";
            WindowClosed = true;
            yield return new WaitForSecondsRealtime(3.5f);
            // 게임 자체 메뉴 (이야기 밖의 정상 기능)
            var menu = new MenuList(canvas.transform, "AfterEnd", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), 140);
            menu.SetItems(new[] { "타이틀로", "게임 종료" });
            int r2;
            while ((r2 = menu.Tick(false)) < 0) yield return null;
            menu.Destroy();
            Object.Destroy(canvas.gameObject);
            GameInput.Pop(ctx);
            DesktopShown = false;
            if (r2 == 1)
            {
#if UNITY_EDITOR
                if (!Application.isBatchMode && !EndingTestMode) UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                if (EndingTestMode) g.ReturnToTitle();
            }
            else g.ReturnToTitle();
        }

        /// <summary>자동 검증 중에는 '게임 종료'가 플레이 모드를 끄지 않고 타이틀로 간다.</summary>
        public static bool EndingTestMode;
    }
}
