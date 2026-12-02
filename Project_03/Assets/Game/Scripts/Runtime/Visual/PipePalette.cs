using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-27 4차 5번: 지하 쓰레기 처리소 맵의 파이프 색. 밝은 색은 쓰지 않고 어두운 청회색, 녹슨 갈색, 낮은 채도의 어두운 녹색만 쓴다.
    /// 파이프 장식을 만드는 곳(EWRooms.Pipes)과 검사 테스트가 이 값을 함께 쓴다.
    /// </summary>
    public static class PipePalette
    {
        public static readonly Color Slate = new Color(0.16f, 0.19f, 0.23f);
        public static readonly Color Rust = new Color(0.26f, 0.16f, 0.11f);
        public static readonly Color Moss = new Color(0.14f, 0.19f, 0.15f);
        /// <summary>몸통 색 후보 (맵마다 섞어 쓴다).</summary>
        public static readonly Color[] Bodies = { Slate, Rust, Moss, new Color(0.12f, 0.14f, 0.17f), new Color(0.21f, 0.14f, 0.1f) };
        /// <summary>이음 플랜지, 밸브 휠은 몸통보다 조금 더 어둡게.</summary>
        public const float FlangeShade = 0.72f;
        public static readonly Color Valve = new Color(0.3f, 0.12f, 0.09f);
        /// <summary>위쪽 윤곽선 (몸통보다 조금 밝지만 여전히 어둡다).</summary>
        public const float RimLift = 0.05f;
        /// <summary>장식 파이프 색의 최대 밝기 (테스트 기준).</summary>
        public const float MaxLuminance = 0.3f;
        /// <summary>뒤 레이어일수록 어둡게.</summary>
        public const float BackShade = 0.7f, FrontShade = 0.55f;

        public static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        public static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
        public static Color Lift(Color c, float d) => new Color(Mathf.Min(1, c.r + d), Mathf.Min(1, c.g + d), Mathf.Min(1, c.b + d), c.a);

        /// <summary>쓰레기 처리소 맵 (가로 파이프 장식을 까는 맵).</summary>
        public static readonly string[] TrashMaps = { "M17", "M18", "M60", "M20", "M21", "M22", "M49", "M50", "M51" };
    }
}
