using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-28 6차 2번: 연출 걷기 속도 배율. 특정 장면(생존자 텐트에서 베넬이 나가고 루가 따라가는 구간)에서만 켠다.
    /// 이동 값(Cutscene.Walk, WalkOut, LuMove, 동료 따라가기 속도)에만 곱하고, 걷기 그림 재생 속도도 같은 비율로 올려 발이 미끄러지지 않게 한다.
    /// Time.timeScale 은 바꾸지 않는다. 배율 값은 action_tuning.json ui.sceneWalkSpeedMultiplier (기본 1.35).
    /// </summary>
    public static class SceneWalk
    {
        static int active;
        /// <summary>지금 적용할 배율 (켜진 장면이 없으면 1).</summary>
        public static float Multiplier => active > 0 ? Configured : 1f;
        public static float Configured => Mathf.Max(0.1f, ActionTuning.I.ui.sceneWalkSpeedMultiplier);
        public static bool Active => active > 0;
        public static void Begin() { active++; }
        public static void End() { active = Mathf.Max(0, active - 1); }
        public static void Reset() { active = 0; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { active = 0; }
    }
}
