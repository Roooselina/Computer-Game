using UnityEngine;

namespace EW
{
    /// <summary>
    /// 임시 수용소 바닥을 가로지르는 보안 레이저 (Notes N). 허리 높이에 걸려 있어 웅크려 지나가면 닿지 않는다.
    /// 서서 닿으면 경보가 울리고 감시관에게 잡힌다 (구간 시작점에서 다시).
    /// </summary>
    public class FloorLaser : MonoBehaviour
    {
        public float floorY, height = 1.12f, width = 1.4f;   // 웅크린 키 0.95 와 선 키 1.3 사이
        public bool Tripped { get; private set; }
        SpriteRenderer sr;

        public static FloorLaser Spawn(float x, float floorY)
        {
            var g = Game.I;
            var go = new GameObject("FloorLaser");
            var l = go.AddComponent<FloorLaser>();
            l.floorY = floorY;
            go.transform.position = new Vector3(x, floorY + l.height, 0);
            l.sr = go.AddComponent<SpriteRenderer>();
            if (g != null) l.sr.sprite = g.Config.pixel;
            l.sr.color = new Color(1f, 0.15f, 0.15f, 0.85f); l.sr.sortingOrder = 8;
            float s = l.sr.sprite != null ? l.sr.sprite.bounds.size.x : 0.125f;
            go.transform.localScale = new Vector3(l.width / s, 0.06f / s, 1);
            // 2026-11-26 플레이 메모 M27: 가운데에 선 하나가 아니라 천장의 장치에서 아래로 내리쬐는 빛 (루의 웅크린 키 위에서 끝난다)
            var cur = new GameObject("LaserCurtain");
            cur.transform.position = new Vector3(x, floorY + l.height + 2.6f, 0);
            var csr = cur.AddComponent<SpriteRenderer>(); csr.sprite = l.sr.sprite; csr.color = new Color(1f, 0.15f, 0.15f, 0.18f); csr.sortingOrder = 7;
            cur.transform.localScale = new Vector3(l.width / s, 5.2f / s, 1);
            cur.transform.SetParent(go.transform, true);
            var emit = new GameObject("LaserEmitter");
            emit.transform.position = new Vector3(x, floorY + l.height + 5.3f, 0);
            var esr = emit.AddComponent<SpriteRenderer>(); esr.sprite = l.sr.sprite; esr.color = new Color(0.25f, 0.25f, 0.3f); esr.sortingOrder = 8;
            emit.transform.localScale = new Vector3((l.width + 0.4f) / s, 0.35f / s, 1);
            emit.transform.SetParent(go.transform, true);
            return l;
        }

        void Update()
        {
            var g = Game.I;
            if (g == null || g.Player == null || Tripped || Hazard.Dt <= 0) return;
            if (sr != null) sr.color = new Color(1f, 0.15f, 0.15f, 0.6f + 0.3f * Mathf.Sin(Time.time * 9f));
            var p = g.Player;
            Vector2 f = p.transform.position;
            SoundDirector.ReportLaser(Mathf.Abs(f.x - transform.position.x));   // 2026-11-30 사운드 설정: 레이저에 다가가면 예열음
            bool overlapX = Mathf.Abs(f.x - transform.position.x) < width / 2f + 0.2f;
            bool reaches = f.y < transform.position.y && f.y + p.CurrentHeight > transform.position.y;
            if (overlapX && reaches)
            {
                Tripped = true;
                Sfx.Play("sfx_alarm", 1f);
                g.UI.Toast("보안 레이저! 경보가 울렸다", 1.6f);
                g.State.Set(Facility.AlarmFlag);
                g.OnPlayerDown();
            }
        }
    }
}
