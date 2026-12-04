using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-26 플레이 메모 B8: 분쇄기 작전 제한 시간 설정. 전체 제한 시간 (008 이 괴물을 끌고 있는 시간) 과
    /// 그 안에서 분쇄기 전원 미니게임을 끝내야 하는 시간. 값을 바꾸려면 여기만 고친다.
    /// </summary>
    public static class GrinderOpSettings
    {
        /// <summary>전체 제한 시간 (초). 기본 60.</summary>
        public static float TotalSeconds = 60f;
        /// <summary>분쇄기 전원 미니게임 제한 (초). 전체 남은 시간보다 길지 않다. 기본 30.</summary>
        public static float PowerSeconds = 30f;
        /// <summary>전원 미니게임에서 이만큼 넘게 놓치면 실패.</summary>
        public static int PowerMaxMiss = 4;
    }

    /// <summary>
    /// 화면 위 가운데 힌트 줄에 남은 시간을 보여 주는 타임어택. Start 로 시작, Stop 으로 끝내고 문구를 지운다
    /// (2026-11-26 플레이 메모 B8, B11: 두 번째 타임어택에서 앞 구간 문구가 남지 않게, 시작할 때도 먼저 지운다).
    /// 맵을 옮기면 저절로 멈춘다.
    /// </summary>
    public class TimeAttack : MonoBehaviour
    {
        public static TimeAttack I { get; private set; }
        float left; string label; string mapId;
        public static bool Running => I != null && I.enabled;
        public static float Left => I != null ? I.left : 0;
        public static bool Expired => I != null && !I.enabled && I.left <= 0;

        public static void Begin(Game g, float seconds, string label)
        {
            if (g == null) return;
            if (I == null) I = g.gameObject.AddComponent<TimeAttack>();
            if (g.UI != null) g.UI.hud.SetHint("");
            I.left = seconds; I.label = label; I.mapId = g.CurrentMapId; I.enabled = true;
            I.Show(g);
        }

        public static void Stop(Game g)
        {
            if (I != null) I.enabled = false;
            if (g != null && g.UI != null) g.UI.hud.SetHint("");
        }

        void Show(Game g)
        {
            if (g.UI != null) g.UI.hud.SetHint(label + "  " + Mathf.CeilToInt(Mathf.Max(0, left)) + "초");
        }

        void Update()
        {
            var g = Game.I;
            if (g == null) return;
            if (g.CurrentMapId != mapId) { Stop(g); return; }
            if (Time.timeScale > 0f && GameInput.Context != InputCtx.Pause && (g.UI == null || !g.UI.dialogue.Open)) left -= Time.unscaledDeltaTime;
            if (left <= 0) { left = 0; enabled = false; if (g.UI != null) g.UI.hud.SetHint(""); return; }
            Show(g);
        }
    }
}
