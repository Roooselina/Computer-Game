using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-27 5차 6번: 마지막 맵(M46, 콘크리트 아래)처럼 MapController.dimGlow 가 켜진 맵에서 루의 발광.
    /// 밝지 않게, 전등이 나갈 것처럼 깜빡... 깜빡.. 흐릿하게. 값을 바꾸려면 여기만 고친다.
    /// </summary>
    public static class LuGlowSettings
    {
        /// <summary>최대 밝기 (보통 발광의 몇 배, 기본 0.35 = 35%). 빛 그림의 알파와 루 그림의 밝기에 곱한다.</summary>
        public static float MaxBrightness = 0.35f;
        /// <summary>켜져 있는 시간 (초) 범위. 무작위.</summary>
        public static Vector2 OnSeconds = new Vector2(0.4f, 1.0f);
        /// <summary>꺼져 있는 시간 (초) 범위. 무작위.</summary>
        public static Vector2 OffSeconds = new Vector2(0.8f, 2.0f);
        /// <summary>켜져 있는 동안 1초당 짧은 깜빡임이 섞일 확률.</summary>
        public static float FlickerPerSecond = 1.2f;
        /// <summary>짧은 깜빡임 한 번의 길이 (초)와 그때 밝기 (최대 밝기의 몇 배).</summary>
        public static float FlickerSeconds = 0.07f, FlickerLevel = 0.2f;
        /// <summary>꺼져 있을 때 루 그림의 밝기 (어둠 속에 겨우 보이게).</summary>
        public static float OffSpriteLevel = 0.12f;
    }
}
