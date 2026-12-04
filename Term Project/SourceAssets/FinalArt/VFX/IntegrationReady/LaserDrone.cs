using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-26 플레이 메모 B11: 임시 수용소(M27) 감시. 바닥에 세운 막대 레이저와 땅 위 경비의 부채꼴 시야 대신,
    /// 위에서 날아다니는 경비봇이 아래로 빨간 레이저를 쏘며 좌우로 훑는다. 레이저에 몸이 닿으면 경보가 울리고 잡힌다 (구간 처음부터).
    /// 엄폐물 뒤에 숨어 있으면 (웅크려 숨기) 닿지 않는다.
    /// </summary>
    public class LaserDrone : MonoBehaviour
    {
        public float x0, x1, floorY, height = 4.8f, speed = 1.5f, sweep = 20f, sweepSpeed = 1.4f;
        public bool Tripped { get; private set; }

        /// <summary>앞으로의 움직임을 미리 계산하는 사본 (Update 와 같은 식). 테스트가 "피해 지나갈 수 있는 시간이 있는가" 를 확인할 때 쓴다.</summary>
        public struct Sim
        {
            public float x, t, x0, x1, floorY, height, speed, sweep, sweepSpeed; public int dir;
            public void Step(float dtt)
            {
                t += dtt; x += dir * speed * dtt;
                if (x > x1) { x = x1; dir = -1; }
                if (x < x0) { x = x0; dir = 1; }
            }
            /// <summary>발 높이 footY, 키 h 인 루가 luX 에 서 있으면 레이저에 닿는가.</summary>
            public bool Hits(float luX, float footY, float h)
            {
                float y0 = floorY + height + Mathf.Sin(t * 2.2f) * 0.08f;
                float ang = Mathf.Sin(t * sweepSpeed) * sweep, tanA = Mathf.Tan(ang * Mathf.Deg2Rad);
                for (float y = footY + 0.1f; y <= footY + h; y += 0.3f) if (Mathf.Abs(x + tanA * (y0 - y) - luX) < 0.32f) return true;
                return false;
            }
        }
        public Sim Snapshot() => new Sim { x = transform.position.x, t = t, x0 = x0, x1 = x1, floorY = floorY, height = height, speed = speed, sweep = sweep, sweepSpeed = sweepSpeed, dir = dir };
        int dir = 1;
        float t;
        Transform beam;
        SpriteRenderer beamSr, dot;
        CharacterView view;

        public static LaserDrone Spawn(float x0, float x1, float floorY, float phase = 0)
        {
            var g = Game.I;
            var go = new GameObject("LaserDrone");
            var d = go.AddComponent<LaserDrone>();
            d.x0 = x0; d.x1 = x1; d.floorY = floorY; d.t = phase;
            go.transform.position = new Vector3(Mathf.Lerp(x0, x1, 0.5f + 0.5f * Mathf.Sin(phase)), floorY + d.height, 0);
            var art = g != null ? g.Config.GetArt("droid02") : null;
            if (art != null) { d.view = CharacterView.Create(go.transform, art, 9); d.view.transform.localPosition = new Vector3(0, -0.4f, 0); }
            Sprite px = g != null ? g.Config.pixel : null;
            float s = px != null ? px.bounds.size.x : 0.125f;
            var bp = new GameObject("Beam"); bp.transform.SetParent(go.transform, false);
            d.beam = bp.transform;
            var b = new GameObject("BeamSprite"); b.transform.SetParent(bp.transform, false);
            d.beamSr = b.AddComponent<SpriteRenderer>(); d.beamSr.sprite = px; d.beamSr.sortingOrder = 8; d.beamSr.color = new Color(1f, 0.12f, 0.1f, 0.55f);
            b.transform.localScale = new Vector3(0.08f / s, d.height / s, 1);
            b.transform.localPosition = new Vector3(0, -d.height / 2f, 0);
            var dt = new GameObject("BeamDot"); dt.transform.SetParent(go.transform, false);
            d.dot = dt.AddComponent<SpriteRenderer>(); d.dot.sprite = Vfx.PixelSizedArt("LaserDroneContact", px); d.dot.sortingOrder = 9; d.dot.color = new Color(1f, 0.25f, 0.2f, 0.8f);
            dt.transform.localScale = new Vector3(0.5f / s, 0.1f / s, 1);
            return d;
        }

        void Update()
        {
            var g = Game.I;
            if (g == null || Tripped) return;
            float dtt = Hazard.Dt;
            if (dtt <= 0) return;
            t += dtt;
            var pos = transform.position;
            pos.x += dir * speed * dtt;
            if (pos.x > x1) { pos.x = x1; dir = -1; }
            if (pos.x < x0) { pos.x = x0; dir = 1; }
            pos.y = floorY + height + Mathf.Sin(t * 2.2f) * 0.08f;
            transform.position = pos;
            if (view != null) view.Face(dir);
            float ang = Mathf.Sin(t * sweepSpeed) * sweep;
            beam.localRotation = Quaternion.Euler(0, 0, ang);
            float drop = pos.y - floorY;
            float len = drop / Mathf.Max(0.2f, Mathf.Cos(ang * Mathf.Deg2Rad));
            beamSr.transform.localScale = new Vector3(beamSr.transform.localScale.x, len / (beamSr.sprite != null ? beamSr.sprite.bounds.size.y : 0.125f), 1);
            beamSr.transform.localPosition = new Vector3(0, -len / 2f, 0);
            float tanA = Mathf.Tan(ang * Mathf.Deg2Rad);   // 아래 방향 (0,-1) 을 ang 만큼 돌리면 (sin, -cos)
            float hitX = pos.x + tanA * drop;
            dot.transform.position = new Vector3(hitX, floorY + 0.05f, 0);
            beamSr.color = new Color(1f, 0.12f, 0.1f, 0.45f + 0.15f * Mathf.Sin(Time.time * 12f));
            // 판정: 루의 몸 (발부터 머리까지) 높이에서 레이저의 x 와 겹치는가
            var p = g.Player;
            if (p != null) SoundDirector.ReportLaser(Mathf.Abs(p.transform.position.x - hitX));   // 2026-11-30 사운드 설정: 레이저에 다가가면 예열음
            if (p == null || p.Hidden || p.HiddenInCover || p.Invulnerable) return;
            Vector2 f = p.transform.position;
            for (float y = f.y + 0.1f; y <= f.y + p.CurrentHeight; y += 0.3f)
            {
                float bx = pos.x + tanA * (pos.y - y);
                if (Mathf.Abs(bx - f.x) < 0.32f)
                {
                    Tripped = true;
                    Sfx.Play("sfx_alarm", 1f);
                    g.UI.Toast("감시봇의 레이저에 걸렸다! 경보가 울렸다", 1.6f);
                    g.State.Set(Facility.AlarmFlag);
                    g.OnPlayerDown();
                    return;
                }
            }
        }
    }
}
