using UnityEngine;

namespace EW
{
    /// <summary>
    /// 건물 폐쇄 3분 타이머 (Notes S): 상층 회랑에서 경보가 울린 뒤 비상구에 닿을 때까지.
    /// Game 오브젝트에 붙어 맵을 옮겨도 이어진다. 남은 시간은 저장 변수 s_left (초) 에 둔다 (체크포인트와 함께 되돌아간다).
    /// 시간이 다 되면 문이 잠겨 갇힌다: 폐쇄 시작 지점에서 다시 (s_left 180 으로).
    /// </summary>
    public class LockdownTimer : MonoBehaviour
    {
        public const int Seconds = 180;
        public static LockdownTimer I { get; private set; }
        float left, saveT;
        bool fired;

        public static void Ensure(Game g)
        {
            if (g == null || g.State == null) return;
            if (I == null) I = g.gameObject.AddComponent<LockdownTimer>();
            int v = g.State.GetVar("s_left");
            if (v <= 0) { v = Seconds; g.State.SetVar("s_left", v); }
            I.left = v; I.fired = false; I.enabled = true;
        }

        public static void Stop(Game g)
        {
            if (I != null) { I.enabled = false; }
            if (g != null && g.UI != null) g.UI.hud.SetHint("");
        }

        public float Left => left;

        void Update()
        {
            var g = Game.I;
            if (g == null || g.State == null || fired) return;
            if (!g.State.Has("s_lockdown") || g.State.Has("s_exit_denied")) { Stop(g); return; }
            float dt = Hazard.Dt;
            if (dt <= 0) return;
            left -= dt;
            saveT -= dt;
            if (saveT <= 0) { saveT = 1f; g.State.SetVar("s_left", Mathf.Max(1, Mathf.CeilToInt(left))); }
            int s = Mathf.Max(0, Mathf.CeilToInt(left));
            g.UI.hud.SetHint("폐쇄까지  " + (s / 60) + ":" + (s % 60).ToString("00"));
            if (left <= 0)
            {
                fired = true;
                Sfx.Play("sfx_door_bang", 1f, 0.8f);
                g.UI.Toast("문이 잠겨 버렸다", 2f);
                g.State.SetVar("s_left", Seconds);
                g.OnPlayerDown();
            }
        }
    }
}
