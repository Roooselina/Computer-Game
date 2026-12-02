using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-28 6차 3-1: 분쇄기에 전기를 줄 때 루의 손이 분쇄기 문의 스파크 접점에 닿아 있는 모습.
    /// 루 자세 그림에 뒤로 뻗은 팔이 없어 기존 자세(Electrify) 위에 팔 블록(색 블록)을 겹치고, 손 끝과 접점 둘레에 지글거리는 전기 아크(선)와 스파크를 재생한다.
    /// 손 위치(손 앵커)는 매 프레임 루의 발 위치와 방향에서 계산한다 (어깨 + 팔 길이, 접점 쪽). 루가 움직이면 손이 접점에서 떨어지므로 테스트가 거리를 잰다.
    /// 필요한 그림: 왼쪽을 보며 한 팔을 뒤(문 쪽)로 뻗은 루 자세 (Docs 그림 목록).
    /// </summary>
    public class DoorTouch : MonoBehaviour
    {
        /// <summary>손 높이 (발 기준), 루 발에서 접점까지의 가로 거리, 어깨 높이, 팔 길이.</summary>
        public const float HandHeight = 0.85f, Reach = 0.6f, ShoulderHeight = 1.0f, ArmLength = 0.55f;
        /// <summary>테스트 허용 오차 (손 앵커와 접점 사이 최대 거리).</summary>
        public const float Tolerance = 0.1f;

        static DoorTouch cur;
        public static bool Active => cur != null;
        /// <summary>측정 (테스트용): 접촉한 프레임 수, 손과 접점 사이 최대 거리.</summary>
        public static int Frames; public static float MaxGap;
        public Vector2 contact;
        SpriteRenderer arm; LineRenderer arc, arc2; float nextJag;

        public static void Begin(Game g, Vector2 contact)
        {
            if (cur != null) { cur.contact = contact; return; }
            var go = new GameObject("DoorTouch");
            cur = go.AddComponent<DoorTouch>();
            cur.contact = contact;
            Frames = 0; MaxGap = 0;
            var px = g.Config.pixel;
            var a = new GameObject("Arm"); a.transform.SetParent(go.transform, false);
            cur.arm = a.AddComponent<SpriteRenderer>(); cur.arm.sprite = px; cur.arm.color = new Color(0.2f, 0.22f, 0.32f); cur.arm.sortingOrder = 12;
            cur.arc = Line(go.transform, g, new Color(0.65f, 0.9f, 1f), 0.035f);
            cur.arc2 = Line(go.transform, g, new Color(1f, 1f, 0.85f), 0.02f);
            Sfx.Play("sfx_gen_crackle", 0.5f);
        }

        public static void End() { if (cur != null) Destroy(cur.gameObject); cur = null; }

        static LineRenderer Line(Transform parent, Game g, Color c, float w)
        {
            var go = new GameObject("Arc"); go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.material = g.Config.lineMaterial != null ? g.Config.lineMaterial : new Material(Shader.Find("Sprites/Default"));
            lr.startColor = lr.endColor = c; lr.startWidth = lr.endWidth = w; lr.sortingOrder = 33; lr.useWorldSpace = true; lr.positionCount = 6;
            return lr;
        }

        /// <summary>손 앵커: 어깨에서 접점 쪽으로 팔 길이만큼 (닿지 않으면 그만큼 모자란다).</summary>
        public static Vector2 HandAnchor(PlayerController p, Vector2 contact)
        {
            Vector2 sh = (Vector2)p.transform.position + new Vector2(-p.Facing * 0.12f, ShoulderHeight);
            var d = contact - sh;
            return d.magnitude <= ArmLength ? contact : sh + d.normalized * ArmLength;
        }

        void LateUpdate()
        {
            var g = Game.I; var p = g != null ? g.Player : null;
            if (p == null) { End(); return; }
            Vector2 sh = (Vector2)p.transform.position + new Vector2(-p.Facing * 0.12f, ShoulderHeight);
            Vector2 hand = HandAnchor(p, contact);
            float gap = Vector2.Distance(hand, contact);
            Frames++; MaxGap = Mathf.Max(MaxGap, gap);
            // 팔: 어깨에서 손까지 얇은 블록
            float s = arm.sprite != null ? arm.sprite.bounds.size.x : 0.125f;
            var mid = (sh + hand) / 2f; float len = Vector2.Distance(sh, hand);
            arm.transform.position = new Vector3(mid.x, mid.y, 0);
            arm.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(hand.y - sh.y, hand.x - sh.x) * Mathf.Rad2Deg);
            arm.transform.localScale = new Vector3(Mathf.Max(0.05f, len) / s, 0.09f / s, 1);
            // 아크: 손에서 문 면을 따라 위아래로 지글거리는 선 (0.05초마다 새 모양)
            if (Time.time >= nextJag)
            {
                nextJag = Time.time + 0.05f;
                Jag(arc, hand, contact + new Vector2(0.02f, Random.Range(0.3f, 0.55f)), 0.06f);
                Jag(arc2, hand, contact + new Vector2(0.02f, -Random.Range(0.25f, 0.5f)), 0.05f);
                if (Random.value < 0.6f) Fx.Spawn("Spark", contact + Random.insideUnitCircle * 0.12f, false, 33, 0.3f);
            }
        }

        static void Jag(LineRenderer lr, Vector2 a, Vector2 b, float amp)
        {
            for (int i = 0; i < lr.positionCount; i++)
            {
                float u = i / (float)(lr.positionCount - 1);
                var p = Vector2.Lerp(a, b, u);
                if (i > 0 && i < lr.positionCount - 1) p += new Vector2(Random.Range(-amp, amp), Random.Range(-amp, amp));
                lr.SetPosition(i, p);
            }
        }

        void OnDestroy() { if (cur == this) cur = null; }
    }
}
