using System.Collections;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 카메라: 루를 따라가되 진행 방향에 여유를 두고 방 경계에서 멈춘다 (GDD 4.1). 픽셀 격자에 맞춘다.
    /// 연출: 지정 위치로 이동(Pan), 정수 배율 확대(Zoom 1×/2×, 전투 구도), 흔들림(설정 배율 적용).
    /// 2026-11-26 구도 (공통 설정 CameraFramingSettings 하나, 맵별 예외는 MapController.cameraFraming):
    /// LowerQuarter (기본): 루 몸 가운데가 화면 아래에서 25%. 세로는 방 경계에 막히지 않고, 방 바깥은 검게 보인다 (MapController 가림막).
    ///   점프 중에는 땅 높이를 기준으로 두어 화면이 출렁이지 않고, 높이 올라가면 (사다리, 계단, 높은 발판) 천천히 따라 올라간다.
    ///   하단 대화창이 열리면 발이 대화창 바로 위로 오게 올린다 (대화창에 가리지 않게).
    /// Classic: 오프닝(P01, P02, P03)과 컴퓨터 안(무중력) 맵. 예전 구도 (발 기준 3.2 위, 방 경계 안, 위로 1.8 여유).
    /// 연출(Pan, SnapTo, 초점 고정)은 모드와 상관없이 예전처럼 방 경계 안에서 움직인다.
    /// </summary>
    /// <summary>
    /// 2026-11-26 공통 카메라 구도 설정. 맵마다 다르게 하려면 MapController.cameraFraming (RoomDef.cameraFraming) 로 예외를 둔다.
    /// </summary>
    public static class CameraFramingSettings
    {
        /// <summary>루 몸 가운데가 올 화면 높이 (아래에서). 0.25 = 아래에서 1/4.</summary>
        public const float BodyAt = 0.25f;
        /// <summary>대화창이 아래에 열렸을 때 루 발 높이 (대화창 위 끝 26% 바로 위).</summary>
        public const float FeetAtDialogue = 0.285f;
        /// <summary>그림을 못 읽을 때 발에서 몸 가운데까지.</summary>
        public const float DefaultBodyOffset = 0.95f;
        /// <summary>점프 중 이만큼 위까지는 카메라가 땅 높이를 유지한다 (화면 출렁임 방지).</summary>
        public const float JumpBand = 2.2f;
        /// <summary>세로 따라가기 속도 (가로 7 보다 느리게, 부드럽게).</summary>
        public const float VerticalRate = 4f;
        /// <summary>머리가 이 높이를 넘거나 발이 이 아래로 내려가면 빨리 따라간다.</summary>
        public const float TopGuard = 0.8f, BottomGuard = 0.08f;
        /// <summary>몸 가운데에서 카메라 중심까지.</summary>
        public static float Lift(float halfH) => (0.5f - BodyAt) * 2f * halfH;
        /// <summary>대화 중 발에서 카메라 중심까지.</summary>
        public static float DialogueLift(float halfH) => (0.5f - FeetAtDialogue) * 2f * halfH;
        /// <summary>
        /// 2026-11-27 플레이 메모 3차 1: 컴퓨터 화면 안 (인터넷, 파일 접근) 맵. 방 크기가 모니터 화면 하나 (가로 20, 640 픽셀) 이고
        /// 카메라는 방 가운데에 고정해 스크롤하지 않는다. 이동은 화면 안 (PlayerController 의 무중력 이동 범위) 으로만.
        /// 창 비율이 달라도 PixelScreen 이 640x360 그림을 정수 배율로 띄우고 나머지는 검은 띠라 화면 밖이 보이지 않는다.
        /// </summary>
        public static readonly string[] FixedScreenMaps = { "P03", "M40" };
        public static bool IsFixedScreen(MapController m) => m != null && System.Array.IndexOf(FixedScreenMaps, m.mapId) >= 0;
    }

    public class CameraRig : MonoBehaviour
    {
        public Transform target;
        public Rect bounds;
        public float lookAhead = 2.2f;
        /// <summary>인물 발 기준 카메라 중심 높이 (유닛). 2.0 → 발이 화면 위에서 약 68% (11.25 화면 높이 기준).</summary>
        public float framingY = 3.2f;
        /// <summary>2026-11-26 플레이 메모 1-C: 발이 화면 아래 약 22%, 몸 가운데가 약 1/4. 낮은 방에서도 그 구도가 나오게 카메라가 방 위 경계를 이만큼 넘을 수 있다.</summary>
        public const float FramingFeet = 3.2f, TopSlack = 1.8f;
        public static float IntroLift => (0.5f - (Game.I?.Map?.introFeetAt ?? 0.4f)) * 2f * PixelScreen.OrthoSize;
        /// <summary>대화창이 열렸을 때의 구도 (발이 화면 아래 약 37%, 대화창 상단 26% 위).</summary>
        public float framingDialogue = 1.45f;
        float frame = 3.2f;
        Vector2 look;
        Vector2 pos;
        [System.NonSerialized] public Vector2? FocusOverride;
        /// <summary>
        /// 2026-11-28 6차 1, 3번: 장면 단위 가로 구도 오버라이드. 값이 있으면 루 + 시야 여유 대신 이 x 를 화면 가운데로 (맵 경계 안, 부드럽게).
        /// 세로는 평소 규칙(1/4 위치)을 그대로 쓴다. Release() (연출 끝, 건너뛰기 포함) 에서 지워져 원래 구도로 돌아간다.
        /// </summary>
        [System.NonSerialized] public float? SceneFocusX;
        /// <summary>SceneFocusX 를 따라갈 때의 부드러움 (클수록 빠름).</summary>
        [System.NonSerialized] public float SceneFocusRate = 4f;
        /// <summary>연출이 위치를 직접 정하는 동안 (Pan 코루틴).</summary>
        [System.NonSerialized] public bool Scripted;
        /// <summary>연출 중에도 방 경계를 지킬지.</summary>
        [System.NonSerialized] public bool ClampScripted = true;
        Camera cam;
        int zoom = 1;
        float shakeAmp, shakeTime, shakeDur, shakeFrequency, shakeFalloff = 1f;
        Vector2 shakeOff;

        public enum Framing { LowerQuarter, Classic }
        /// <summary>맵의 구도. 맵에 예외가 적혀 있으면 그것, 아니면 오프닝(P..)과 무중력 맵은 Classic, 나머지는 LowerQuarter.</summary>
        public static Framing ModeFor(MapController m)
        {
            if (m == null) return Framing.Classic;
            if (m.cameraFraming == MapController.CameraFramingOverride.LowerQuarter) return Framing.LowerQuarter;
            if (m.cameraFraming == MapController.CameraFramingOverride.Classic) return Framing.Classic;
            if ((m.mapId != null && m.mapId.StartsWith("P")) || m.zeroG) return Framing.Classic;
            return Framing.LowerQuarter;
        }
        public Framing Mode { get; private set; } = Framing.Classic;
        float bodyOff = CameraFramingSettings.DefaultBodyOffset;
        float baseY;   // 세로 기준 높이 (발). 땅에 있으면 발, 점프 중에는 땅 높이를 유지

        public static CameraRig Main => Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
        public Vector2 Position => pos;
        public int ZoomLevel => zoom;
        public float HalfH => PixelScreen.OrthoSize / zoom;
        public float HalfW => HalfH * PixelScreen.W / PixelScreen.H;

        public void Bind(Transform t, Rect b)
        {
            target = t; bounds = b; cam = GetComponent<Camera>();
            framingY = FramingFeet; frame = FramingFeet;   // 씬에 저장된 옛 값(2.0)보다 이 값을 쓴다
            var gm = Game.I;
            Mode = ModeFor(gm != null ? gm.Map : null);
            if (gm?.Map?.mapId == "P01") frame = framingY = IntroLift;
            bodyOff = BodyOffset(t);
            if (Mode == Framing.LowerQuarter) frame = framingY = bodyOff + CameraFramingSettings.Lift(PixelScreen.OrthoSize);
            baseY = t != null ? t.position.y : b.center.y;
            SetZoom(1);
            pos = Clamp(t != null ? (Vector2)t.position + Vector2.up * framingY : b.center);
            if (CameraFramingSettings.IsFixedScreen(gm != null ? gm.Map : null)) pos = b.center;
            Apply();
        }

        /// <summary>발에서 몸 가운데까지 (그림 높이의 절반). 그림이 없으면 기본값.</summary>
        static float BodyOffset(Transform t)
        {
            var pc = t != null ? t.GetComponent<PlayerController>() : null;
            var sr = pc != null && pc.View != null ? pc.View.sr : null;
            if (sr == null || sr.sprite == null) return CameraFramingSettings.DefaultBodyOffset;
            return Mathf.Clamp((sr.bounds.max.y - t.position.y) / 2f, 0.4f, 1.4f);
        }

        /// <summary>따라가기용 경계: LowerQuarter 는 가로만 방 안에 묶고 세로는 풀어 둔다 (방 바깥은 검은 가림막).</summary>
        public Vector2 Clamp(Vector2 p)
        {
            if (Mode == Framing.LowerQuarter)
            {
                var c = ClampClassic(p);
                return new Vector2(c.x, p.y);
            }
            return ClampClassic(p);
        }

        /// <summary>예전 경계: 방 안 (위로 TopSlack 여유). 오프닝 맵과 연출 카메라가 쓴다.</summary>
        public Vector2 ClampClassic(Vector2 p)
        {
            float hh = HalfH, hw = HalfW;
            float x = bounds.width <= hw * 2 ? bounds.center.x : Mathf.Clamp(p.x, bounds.xMin + hw, bounds.xMax - hw);
            var gm = Game.I;
            float slack = gm != null && gm.Map != null && gm.Map.zeroG ? 0f : TopSlack;   // 컴퓨터 안(한 화면짜리)은 그대로
            float y = bounds.height <= hh * 2 ? Mathf.Clamp(p.y, bounds.center.y, bounds.center.y + slack) : Mathf.Clamp(p.y, bounds.yMin + hh, bounds.yMax - hh + slack);
            return new Vector2(x, y);
        }

        /// <summary>정수 배율 확대. 2 이면 텍스처 1픽셀이 화면 2픽셀 (흐려지지 않는다).</summary>
        public void SetZoom(int z)
        {
            zoom = Mathf.Clamp(z, 1, 3);
            if (cam == null) cam = GetComponent<Camera>();
            if (cam != null) cam.orthographicSize = PixelScreen.OrthoSize / zoom;
        }

        void LateUpdate()
        {
            if (cam == null) cam = GetComponent<Camera>();
            var fixedMap = Game.I != null ? Game.I.Map : null;
            if (!Scripted && CameraFramingSettings.IsFixedScreen(fixedMap)) pos = bounds.center;   // 컴퓨터 화면 안: 고정
            else if (!Scripted)
            {
                float kx = 1f - Mathf.Exp(-Time.deltaTime * 7f);
                if (FocusOverride.HasValue) pos = Vector2.Lerp(pos, ClampClassic(FocusOverride.Value), kx);   // 초점 고정 (전선 이동 등): 예전처럼
                else if (target != null)
                {
                    var pc = target.GetComponent<PlayerController>();
                    float f = pc != null ? pc.Facing : 1;
                    // 방향을 바꾸면 시야 여유가 천천히 반대쪽으로 넘어간다 (즉시 튀지 않음)
                    look.x = Mathf.MoveTowards(look.x, f * lookAhead, Time.deltaTime * 2.4f);
                    var gm = Game.I;
                    bool dlg = gm != null && gm.UI != null && gm.UI.dialogue.Open;
                    if (Mode == Framing.LowerQuarter)
                    {
                        // 대화창이 아래에 열리면 발이 대화창 바로 위로 오게 (가리지 않게), 아니면 몸 가운데 25%
                        frame = Mathf.MoveTowards(frame, dlg && !DialogueBox.AtTop ? CameraFramingSettings.DialogueLift(HalfH) : framingY, Time.deltaTime * 2.5f);
                        float fy = target.position.y;
                        bool settled = pc == null || pc.Grounded || pc.Climbing || pc.ScriptControl;
                        if (settled) baseY = fy;
                        else
                        {
                            // 점프: 땅 높이를 유지하다 많이 올라가면 따라 올라가고, 아래로 떨어지면 바로 따라 내려간다
                            if (fy > baseY + CameraFramingSettings.JumpBand) baseY = fy - CameraFramingSettings.JumpBand;
                            if (fy < baseY) baseY = fy;
                        }
                        Vector2 c = Clamp(new Vector2(SceneFocusX ?? target.position.x + look.x, baseY + frame));
                        if (SceneFocusX.HasValue) kx = 1f - Mathf.Exp(-Time.deltaTime * SceneFocusRate);
                        // 세로는 가로보다 천천히 (위로 올라갈 때 부드럽게), 머리나 발이 화면 끝에 닿으려 하면 빨리
                        bool edge = TargetView(fy + bodyOff * 2f) > CameraFramingSettings.TopGuard || TargetView(fy) < CameraFramingSettings.BottomGuard;
                        float ky = 1f - Mathf.Exp(-Time.deltaTime * (edge ? 10f : CameraFramingSettings.VerticalRate));
                        pos = new Vector2(Mathf.Lerp(pos.x, c.x, kx), Mathf.Lerp(pos.y, c.y, ky));
                    }
                    else
                    {
                        frame = Mathf.MoveTowards(frame, dlg && fixedMap?.mapId != "P01" ? framingDialogue : framingY, Time.deltaTime * 2.5f);
                        var want = (Vector2)target.position + Vector2.up * frame + look;
                        if (SceneFocusX.HasValue) want.x = SceneFocusX.Value;
                        pos = Vector2.Lerp(pos, Clamp(want), kx);
                    }
                }
            }
            // 흔들림 (설정 배율, 시간이 갈수록 줄어듦)
            if (shakeTime > 0)
            {
                shakeTime -= Time.unscaledDeltaTime;
                float envelope = Mathf.Pow(Mathf.Clamp01(shakeTime / Mathf.Max(0.01f, shakeDur)), shakeFalloff);
                float k = envelope * shakeAmp * GameSettings.Shake;
                float sample = (shakeDur - shakeTime) * shakeFrequency;
                shakeOff = shakeFrequency > 0f
                    ? new Vector2(Mathf.PerlinNoise(sample, 0.24f) * 2f - 1f, Mathf.PerlinNoise(0.43f, sample) * 2f - 1f) * k
                    : new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * k;
            }
            else shakeOff = Vector2.zero;
            Apply();
        }

        /// <summary>화면 높이 비율 (0 아래, 1 위), 지금 카메라 위치 기준.</summary>
        float TargetView(float y) => (y - (pos.y - HalfH)) / (2f * HalfH);

        public void Snap()
        {
            if (target != null) { baseY = target.position.y; pos = Clamp((Vector2)target.position + Vector2.up * framingY); }
            if (CameraFramingSettings.IsFixedScreen(Game.I != null ? Game.I.Map : null)) pos = bounds.center;
            Apply();
        }
        public void SnapTo(Vector2 p) { pos = Scripted && !ClampScripted ? p : ClampClassic(p); Apply(); }

        public void Shake(float amplitude, float time, float frequency = 0f, float falloff = 1f)
        {
            if (amplitude * GameSettings.Shake <= 0.001f) return;
            shakeAmp = Mathf.Max(shakeAmp * (shakeTime > 0 ? 1 : 0), amplitude);
            shakeDur = Mathf.Max(time, shakeTime);
            shakeTime = shakeDur;
            shakeFrequency = frequency;
            shakeFalloff = Mathf.Max(0.1f, falloff);
        }

        public void ClearShake()
        {
            shakeAmp = shakeTime = shakeDur = 0f;
            shakeOff = Vector2.zero;
        }

        /// <summary>지정 위치로 부드럽게 이동 (연출). 끝나면 Scripted 상태로 남는다 — Release() 로 추적 복귀.</summary>
        public IEnumerator Pan(Vector2 to, float time, bool ease = true)
        {
            Scripted = true;
            Vector2 from = pos;
            Vector2 dst = ClampScripted ? ClampClassic(to) : to;
            for (float t = 0; t < time; t += Time.deltaTime)
            {
                float k = t / time;
                if (ease) k = k * k * (3 - 2 * k);
                pos = Vector2.Lerp(from, dst, k);
                yield return null;
            }
            pos = dst;
        }

        public void Release() { Scripted = false; FocusOverride = null; ClampScripted = true; SceneFocusX = null; SceneFocusRate = 4f; }
        /// <summary>지금 SceneFocusX 가 맵 경계 때문에 얼마나 잘렸는지 (원하는 x - 실제로 갈 수 있는 x).</summary>
        public float SceneFocusClampLoss => SceneFocusX.HasValue ? SceneFocusX.Value - Clamp(new Vector2(SceneFocusX.Value, pos.y)).x : 0f;

        void Apply()
        {
            float px = 1f / (PixelScreen.PPU * zoom);
            Vector2 p = pos + shakeOff;
            transform.position = new Vector3(Mathf.Round(p.x / px) * px, Mathf.Round(p.y / px) * px, -10);
        }
    }
}
