using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EW
{
    /// <summary>시작 화면: 새 게임 / 이어하기 / 종료.</summary>
    public class TitleController : MonoBehaviour
    {
        MenuList menu;
        Text info;
        Canvas canvas;
        bool busy;

        IEnumerator Start()
        {
            Game.Ensure();
            while (Game.I == null) yield return null;
            var g = Game.I;
            g.UI.hud.SetVisible(false);
            var cam = Camera.main;
            if (cam != null) PixelScreen.Ensure().Attach(cam);
            canvas = UIKit.MakeCanvas("TitleCanvas", 5, transform);
            AddTitleArt(canvas.transform);
            info = UIKit.Label(canvas.transform, "Info", "", 11, TextAnchor.LowerCenter, UIKit.Ink);
            info.rectTransform.offsetMin = new Vector2(20, 8);
            menu = new MenuList(canvas.transform, "Menu", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0, -6), 130, 18);
            menu.SetItems(new[] { "새 게임", "이어하기", "설정", "종료" }, new[] { true, SaveSystem.HasAnySave, true, true });
            AudioManager.I?.StopAll(0f);
            SoundDirector.ResetAll(0f);
        }

        static void AddTitleArt(Transform parent)
        {
            var background = Resources.Load<Texture2D>("EW/Title/LastLightTitleBackground");
            if (background != null)
                AddArt(parent, "TitleBackground", background, AspectRatioFitter.AspectMode.EnvelopeParent);

            var logo = Resources.Load<Texture2D>("EW/Title/LastLightTitleLogo");
            if (logo != null)
            {
                var lockup = UIKit.Rect("LogoLockup", parent, new Vector2(0.225f, 1f), new Vector2(0.775f, 1f),
                    new Vector2(0f, -124f), new Vector2(0f, -30f));
                AddArt(lockup, "EnglishLogo", logo, AspectRatioFitter.AspectMode.FitInParent);
                return;
            }

            UIKit.Label(parent, "EnglishLogo", "ELECTRIC WORLD: LAST LIGHT", 22,
                TextAnchor.UpperCenter, UIKit.Accent).rectTransform.offsetMax = new Vector2(0f, -80f);
        }

        static void AddArt(Transform parent, string name, Texture2D texture, AspectRatioFitter.AspectMode mode)
        {
            var rect = UIKit.Fill(name, parent);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            var fit = rect.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = texture.width / (float)texture.height;
            fit.aspectMode = mode;
        }

        void Update()
        {
            if (menu == null || busy || Game.I == null) return;
            int r = menu.Tick(false);
            if (r < 0) return;
            if (r == 0) StartCoroutine(NewGame());
            else if (r == 1)
            {
                if (!Game.I.ContinueGame(out string msg)) { info.text = msg; info.color = UIKit.Danger; menu.enabled[1] = false; menu.Refresh(); }
                else { busy = true; if (!string.IsNullOrEmpty(msg)) Game.I.UI.Toast(msg, 4f); }
            }
            else if (r == 2) StartCoroutine(Settings());
            else if (r == 3)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        IEnumerator Settings()
        {
            busy = true;
            menu.SetActive(false);
            yield return SettingsMenu.Run(canvas.transform);
            menu.SetActive(true);
            busy = false;
        }

        IEnumerator NewGame()
        {
            busy = true;
            if (SaveSystem.HasAnySave)
            {
                info.text = "새 게임을 시작하면 첫 저장 시점에 기존 저장을 덮어씁니다.";
                yield return Game.I.Choose(new[] { "새로 시작", "취소" });
                if (Game.I.LastChoice != 0) { busy = false; yield break; }
            }
            Game.I.NewGame();
        }
    }
}
