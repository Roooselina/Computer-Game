using UnityEngine;

namespace EW
{
    /// <summary>
    /// 분쇄기 홀의 시체 포식자 (Notes H, K).
    /// - 순찰: 좌우로 쿵쿵대며 돌아다니고 이따금 멈춰 쓰레기를 파헤친다. 앞쪽에 빨간 헤드라이트 센서.
    /// - 빨간 센서에 걸리면 바로 잡힌다 (엄폐물 뒤에 웅크려 숨어 있으면 걸리지 않는다).
    /// - 소리: 대시(소리 큼)는 멀리서도 듣고, 서서 걷는 발소리는 가까이에서 듣는다. 웅크려 걸으면 조용하다. 소리 나는 쪽으로 빠르게 다가온다.
    /// - resting: 5장 오전, 힘을 충전하며 늘어져 쉬는 중. 가까이에서 대시하거나 서서 뛰어다니면 깨어난다.
    /// 그림은 색 사각형과 빨간 빛 띠 (필요한 그림 목록에 있음).
    /// </summary>
    public class PredatorPatrol : MonoBehaviour
    {
        public float x0, x1, floorY, speed = 1.5f, sight = 5.5f, hearDash = 9f, hearStep = 2.6f, wakeRadius = 4f;
        public bool resting;
        public float investigateSpeed = 4.45f;
        public enum PState { Patrol, Dig, Investigate, Rest }
        public PState State { get; private set; } = PState.Patrol;
        public bool CaughtLu { get; private set; }
        public int Heard { get; private set; }
        public int Facing { get; private set; } = 1;
        // 2026-11-30 사운드 설정: 움직일 때 포식자 소리 (bass, 예열음, 작동음), 멈추면 멈추고 페이드아웃 (code:predator_patrol_move / _stop)
        float audioLastX; float audioMoveT; bool audioMoving;
        void AudioTick(float dt)
        {
            bool m = dt > 0 && Mathf.Abs(transform.position.x - audioLastX) > 0.0005f;
            audioLastX = transform.position.x;
            audioMoveT = m ? 0.25f : audioMoveT - dt;
            bool on = audioMoveT > 0;
            if (on && !audioMoving) SoundDirector.Fire("code:predator_patrol_move");
            if (!on && audioMoving) SoundDirector.Fire("code:predator_patrol_stop");
            audioMoving = on;
        }
        void OnDisable() { if (audioMoving) { audioMoving = false; SoundDirector.Fire("code:predator_patrol_stop"); } }
        float timer = 3f, target;
        const float SightNear = 2.5f;
        const float SightHeight = 1.8f;
        const int FanSteps = 12;
        SpriteRenderer body;
        MeshRenderer sensorRenderer;
        Mesh sensorMesh;
        readonly Vector3[] fanVertices = new Vector3[1 + (FanSteps + 1) * 2];
        readonly Color32[] fanColors = new Color32[1 + (FanSteps + 1) * 2];

        public static PredatorPatrol Spawn(float x, float floorY, float x0, float x1, bool resting)
        {
            var g = Game.I;
            var go = new GameObject("CorpsePredator");
            go.transform.position = new Vector3(x, floorY, 0);
            var p = go.AddComponent<PredatorPatrol>();
            p.x0 = x0; p.x1 = x1; p.floorY = floorY; p.resting = resting; p.State = resting ? PState.Rest : PState.Patrol;
            Sprite px = g != null ? g.Config.pixel : null;
            float s = px != null ? px.bounds.size.x : 0.125f;
            var b = new GameObject("Body"); b.transform.SetParent(go.transform, false);
            p.body = b.AddComponent<SpriteRenderer>(); p.body.sprite = px; p.body.sortingOrder = 6; p.body.color = new Color(0.22f, 0.13f, 0.13f);
            b.transform.localScale = new Vector3(6f / s, 2.8f / s, 1); b.transform.localPosition = new Vector3(0, 1.4f, 0);
            Noise.OnNoise += p.OnNoise;
            if (PredatorPuppet.SpriteFor("Idle") != null)
            {
                p.body.sprite = PredatorPuppet.SpriteFor("Idle");
                b.transform.localPosition = Vector3.zero;
                b.transform.localScale = Vector3.one * PredatorPuppet.VisualScale;
                p.body.color = Color.white;
            }
            p.body.flipX = p.Facing > 0;
            p.CreateSensor();
            p.UpdateSensor();
            return p;
        }

        void OnDestroy()
        {
            Noise.OnNoise -= OnNoise;
            if (sensorMesh != null) Destroy(sensorMesh);
        }

        void CreateSensor()
        {
            var node = new GameObject("EyeSensorFan");
            node.transform.SetParent(transform, false);
            sensorRenderer = node.AddComponent<MeshRenderer>();
            sensorRenderer.sortingOrder = body.sortingOrder - 1;
            sensorRenderer.sharedMaterial = body.sharedMaterial;
            sensorRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sensorRenderer.receiveShadows = false;
            sensorMesh = new Mesh { name = "PredatorGroundSweep" };
            sensorMesh.MarkDynamic();
            node.AddComponent<MeshFilter>().sharedMesh = sensorMesh;
            var triangles = new int[FanSteps * 9];
            for (int i = 0; i < FanSteps; i++)
            {
                int inner = 1 + i * 2, outer = inner + 1, next = inner + 2;
                int t = i * 9;
                triangles[t] = 0; triangles[t + 1] = inner; triangles[t + 2] = next;
                triangles[t + 3] = inner; triangles[t + 4] = outer; triangles[t + 5] = next;
                triangles[t + 6] = outer; triangles[t + 7] = next + 1; triangles[t + 8] = next;
            }
            sensorMesh.vertices = fanVertices;
            sensorMesh.triangles = triangles;
        }

        Vector2 EyePosition()
        {
            var sprite = body.sprite;
            if (sprite != null && sprite == PredatorPuppet.SpriteFor("Idle"))
                return SpritePixel(sprite, new Vector2(28f, 29f));
            if (sprite != null && sprite == PredatorPuppet.SpriteFor("Chase"))
                return SpritePixel(sprite, new Vector2(27f, 24f));
            return (Vector2)transform.position + new Vector2(Facing * 2.25f, 2f);
        }

        Vector2 SpritePixel(Sprite sprite, Vector2 pixelFromTop)
        {
            float x = (pixelFromTop.x + 0.5f - sprite.pivot.x) / sprite.pixelsPerUnit;
            float y = (sprite.rect.height - pixelFromTop.y - 0.5f - sprite.pivot.y) / sprite.pixelsPerUnit;
            return body.transform.TransformPoint(new Vector3(body.flipX ? -x : x, y, 0f));
        }

        float GroundAt(float x)
        {
            var map = Game.I?.Map;
            return map != null && map.TryGetJunkyardHeapHeight(x, out float y) ? Mathf.Max(floorY, y) : floorY;
        }

        void UpdateSensor()
        {
            sensorRenderer.enabled = !resting;
            if (resting) return;
            Vector2 eye = EyePosition();
            fanVertices[0] = sensorRenderer.transform.InverseTransformPoint(eye);
            fanColors[0] = new Color32(255, 221, 92, 140);
            for (int i = 0; i <= FanSteps; i++)
            {
                float u = i / (float)FanSteps;
                float x = transform.position.x + Facing * Mathf.Lerp(SightNear, 3f + sight, u);
                Vector2 edge = new Vector2(x, GroundAt(x) + 0.04f + Mathf.Sin(u * Mathf.PI) * 0.16f);
                int inner = 1 + i * 2;
                fanVertices[inner] = sensorRenderer.transform.InverseTransformPoint(Vector2.Lerp(eye, edge, 0.72f));
                fanVertices[inner + 1] = sensorRenderer.transform.InverseTransformPoint(edge);
                byte glow = (byte)(Mathf.Lerp(8f, CaughtLu ? 112f : 59f, Mathf.Sin(u * Mathf.PI)));
                fanColors[inner] = new Color32(255, 196, 55, glow);
                fanColors[inner + 1] = new Color32(255, 226, 132, (byte)(glow / 2));
            }
            sensorMesh.vertices = fanVertices;
            sensorMesh.colors32 = fanColors;
            sensorMesh.RecalculateBounds();
        }

        void OnNoise(Noise.Event e)
        {
            if (CaughtLu || this == null) return;
            float d = Mathf.Abs(e.pos.x - transform.position.x);
            if (d > Mathf.Max(e.radius * 3f, hearDash)) return;
            if (resting && d > wakeRadius * 1.6f) return;
            Hear(e.pos.x);
        }

        void Hear(float x)
        {
            Heard++;
            resting = false;
            State = PState.Investigate; target = Mathf.Clamp(x, x0, x1); timer = 4f;
            Sfx.Play("sfx_suspect", 0.8f, 0.6f);
        }

        void Update()
        {
            var g = Game.I;
            if (g == null || g.Player == null || CaughtLu) return;
            float dt = Hazard.Dt;
            AudioTick(dt);
            if (dt <= 0) return;
            var p = g.Player;
            float px = p.transform.position.x, dx = px - transform.position.x;
            // 소리 듣기
            bool moving = Mathf.Abs(p.Velocity.x) > 2.5f && p.Grounded && !p.Crouching;
            if (p.Dodging && Mathf.Abs(dx) < (resting ? wakeRadius * 1.6f : hearDash)) Hear(px);
            else if (moving && Mathf.Abs(dx) < (resting ? wakeRadius : hearStep)) Hear(px);
            switch (State)
            {
                case PState.Rest:
                    UpdateSensor();
                    return;
                case PState.Patrol:
                    Move(Facing * speed, dt);
                    if (transform.position.x <= x0 + 0.05f) Facing = 1; else if (transform.position.x >= x1 - 0.05f) Facing = -1;
                    timer -= dt;
                    if (timer <= 0) { State = PState.Dig; timer = 1.6f; Sfx.Play("sfx_clatter", 0.5f, 0.7f); }
                    break;
                case PState.Dig:
                    timer -= dt;
                    if (timer <= 0) { State = PState.Patrol; timer = Random.Range(3f, 5f); }
                    break;
                case PState.Investigate:
                    float to = target - transform.position.x;
                    if (Mathf.Abs(to) > 0.3f) { Facing = to > 0 ? 1 : -1; Move(Facing * investigateSpeed, dt); }
                    else { timer -= dt; if (timer <= 0) { State = PState.Patrol; timer = 3f; } }
                    break;
            }
            if (PredatorPuppet.SpriteFor("Idle") != null)
            {
                body.flipX = Facing > 0;
                bool movingSprite = State == PState.Patrol || State == PState.Investigate;
                body.sprite = PredatorPuppet.SpriteFor(movingSprite && Mathf.Repeat(Time.time * 5f, 2f) >= 1f ? "Chase" : "Idle");
            }
            // 빨간 센서
            float frontDistance = Facing * (px - transform.position.x);
            bool inFront = frontDistance > SightNear && frontDistance < 3f + sight;
            bool inBody = Mathf.Abs(px - transform.position.x) < 3f;
            if ((inFront || inBody) && Mathf.Abs(p.transform.position.y - GroundAt(px)) < SightHeight &&
                !p.HiddenInCover && !p.Invulnerable)
            {
                CaughtLu = true;
                Sfx.Play("sfx_alert", 1f, 0.6f);
                UpdateSensor();
                g.OnPlayerDown();
                return;
            }
            UpdateSensor();
        }

        /// <summary>테스트용: 순찰 대신 그 x 까지 곧장 걷게 한다.</summary>
        public void DebugWalkTo(float x) { State = PState.Investigate; target = Mathf.Clamp(x, x0, x1); timer = 0.1f; resting = false; }

        void Move(float vx, float dt)
        {
            var pos = transform.position;
            pos.x = Mathf.Clamp(pos.x + vx * dt, x0, x1);
            pos.y = GroundAt(pos.x);
            transform.position = pos;
        }
    }
}
