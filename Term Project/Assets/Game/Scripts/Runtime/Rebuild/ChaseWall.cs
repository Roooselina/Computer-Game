using System.Collections;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 뒤에서 쫓아오는 것 (Notes E 괴물들의 타임러시, F2 시체 포식자 추격, O 실험동 경비 무리).
    /// 오른쪽으로 일정 속도로 다가온다. 루에게 닿으면 잡힌다 (구간 시작점에서 다시). 너무 멀어지면 조금 빨라진다.
    /// Stall 로 잠깐 멈춘다 (파이프 떨어뜨리기, 방화벽). shootEvery 가 있으면 폭탄/빔을 쏜다.
    /// 그림은 색 사각형 (필요한 그림 목록에 있음).
    /// </summary>
    public class ChaseWall : MonoBehaviour
    {
        public static ChaseWall Current;
        public float speed = 3f, floorY, endX, shootEvery, height = 3.2f, width = 2.4f, grace = 1.6f;
        public int shotDamage = 6;
        public float X { get; private set; }
        public bool Caught { get; private set; }
        public int Stalls { get; private set; }
        float pause, shootT;
        SpriteRenderer sr;
        bool predatorSprite;
        /// <summary>추격 중 대시를 누르면 대시 대신 이 대사(첫 줄)를 머리 위에 띄운다 (바닥이 울퉁불퉁). 비어 있으면 대시 가능.</summary>
        [System.NonSerialized] public string noDashLine;
        float noDashCd;
        /// <summary>2026-11-30 사운드 설정: stepEvery 초마다 보내는 신호 (포식자 추격의 "포식자 쾅 1초마다"). 비어 있으면 없음.</summary>
        [System.NonSerialized] public string stepCue; [System.NonSerialized] public float stepEvery; float stepT;
        readonly System.Collections.Generic.List<Transform> crowd = new System.Collections.Generic.List<Transform>();
        readonly System.Collections.Generic.List<Vector3> crowdBase = new System.Collections.Generic.List<Vector3>();

        /// <summary>
        /// 2026-11-26 플레이 메모 M48, M52: 색 사각형 하나 대신 기계 그림을 여러 개 겹치고 복제해 기계 덩어리, 경비봇 무리처럼 보이게 한다.
        /// 크기와 높이, 방향, 흔들림을 조금씩 다르게. 그림은 기존 경비 기계 그림 (새 그림 없음).
        /// </summary>
        public void MakeCrowd(string[] arts, int count)
        {
            var g = Game.I; if (g == null) return;
            for (int i = 0; i < count; i++)
            {
                var art = g.Config.GetArt(arts[i % arts.Length]); if (art == null) continue;
                var holder = new GameObject("CrowdBot" + i).transform;
                holder.SetParent(null, false);
                var v = CharacterView.Create(holder, art, 24 - (i % 4));
                v.Face(1);
                float sc = Random.Range(0.8f, 1.35f);
                holder.localScale = new Vector3(sc, sc, 1);
                var off = new Vector3(-Random.Range(0f, width + 2.5f), Random.Range(0f, height * 0.8f), 0);
                crowd.Add(holder); crowdBase.Add(off);
                if (v.sr != null) v.sr.color = Color.Lerp(Color.white, new Color(0.7f, 0.6f, 0.75f), Random.value * 0.6f);
            }
            PlaceCrowd();
        }

        void PlaceCrowd()
        {
            for (int i = 0; i < crowd.Count; i++)
            {
                if (crowd[i] == null) continue;
                var b = crowdBase[i];
                float bob = Mathf.Sin(Time.time * (3f + i % 3) + i) * 0.12f;
                crowd[i].position = new Vector3(X + b.x, floorY + b.y + bob, 0);
            }
        }

        public static ChaseWall Spawn(float startX, float floorY, float endX, float speed, Color c, float shootEvery = 0, string name = "Chaser")
        {
            var go = new GameObject(name);
            var w = go.AddComponent<ChaseWall>();
            w.X = startX; w.floorY = floorY; w.endX = endX; w.speed = speed; w.shootEvery = shootEvery; w.shootT = shootEvery;
            var g = Game.I;
            w.sr = go.AddComponent<SpriteRenderer>();
            if (g != null) w.sr.sprite = g.Config.pixel;
            w.sr.color = c; w.sr.sortingOrder = 25;
            float s = w.sr.sprite != null ? w.sr.sprite.bounds.size.x : 0.125f;
            go.transform.localScale = new Vector3(w.width / s, w.height / s, 1);
            if (name == "CorpsePredatorChase" && PredatorPuppet.SpriteFor("Chase") != null)
            {
                w.predatorSprite = true;
                w.sr.sprite = PredatorPuppet.SpriteFor("Chase");
                w.sr.flipX = true;
                w.sr.color = Color.white;
                go.transform.localScale = Vector3.one * PredatorPuppet.VisualScale;
            }
            w.Place();
            Current = w;
            SoundDirector.Fire("code:chase_start:" + name);   // 2026-11-30 사운드 설정
            return w;
        }

        void OnDestroy() { if (Current == this) Current = null; foreach (var c in crowd) if (c != null) Destroy(c.gameObject); }

        void Place()
        {
            float y = floorY + height / 2f;
            if (predatorSprite)
            {
                y = floorY;
                var map = Game.I?.Map;
                if (map != null && map.TryGetJunkyardHeapHeight(X - width / 2f, out var surface)) y = Mathf.Max(y, surface);
                sr.sprite = PredatorPuppet.SpriteFor(Mathf.Repeat(Time.time * 6f, 2f) >= 1f ? "Chase" : "Idle");
            }
            transform.position = new Vector3(X - width / 2f, y, 0);
        }

        public IEnumerator PredatorExitJump(float landingX)
        {
            if (!predatorSprite) yield break;
            sr.sprite = PredatorPuppet.SpriteFor("Idle");
            yield return Cutscene.Wait(0.18f);
            Vector3 start = transform.position;
            Vector3 end = new Vector3(landingX, start.y, start.z);
            var map = Game.I?.Map;
            if (map != null && map.TryGetJunkyardHeapHeight(landingX, out float heapY))
                end.y = Mathf.Max(floorY, heapY);
            sr.sprite = PredatorPuppet.SpriteFor("Chase");
            const float duration = 0.65f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float progress = t / duration;
                transform.position = Vector3.Lerp(start, end, progress) +
                    Vector3.up * (Mathf.Sin(progress * Mathf.PI) * 1.5f);
                yield return null;
            }
            transform.position = end;
            sr.sprite = PredatorPuppet.SpriteFor("Idle");
        }

        public void Stall(float t)
        {
            pause = Mathf.Max(pause, t); Stalls++;
            Fx.Spawn("Smoke", new Vector2(X, floorY + 1f), false, 31, 1f);
            if (!SoundDirector.FireIf("code:chase_stall:" + name)) Sfx.Play("sfx_debris", 0.9f, 0.7f);   // 2026-11-30 사운드 설정: 파이프 떨어뜨리면 폭발소리
        }

        void Update()
        {
            var g = Game.I;
            if (g == null || g.Player == null || Caught) return;
            float dt = Hazard.Dt;
            if (dt <= 0) return;
            var p = g.Player;
            float px = p.transform.position.x;
            if (px >= endX) { enabled = false; SoundDirector.Fire("code:chase_end:" + name); return; }
            if (grace > 0) { grace -= dt; return; }
            if (pause > 0) pause -= dt;
            else X += speed * (px - X > 14f ? 1.8f : 1f) * dt;
            if (!string.IsNullOrEmpty(stepCue) && stepEvery > 0 && pause <= 0) { stepT -= dt; if (stepT <= 0) { stepT = stepEvery; SoundDirector.Fire(stepCue); } }
            Place();
            PlaceCrowd();
            // 바닥이 울퉁불퉁해 대시가 안 된다 (포식자 추격)
            if (noDashCd > 0) noDashCd -= dt;
            if (!string.IsNullOrEmpty(noDashLine) && p.Dodging)
            {
                p.CancelDash();
                if (noDashCd <= 0) { g.MonologueId(noDashLine, 2.2f); noDashCd = 2.5f; }
            }
            if (sr != null) sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, pause > 0 ? 0.6f : 0.9f);
            if (sr != null && crowd.Count > 0) sr.enabled = false;   // 기계 무리가 있으면 색 사각형은 숨긴다 (판정 범위만 쓴다)
            if (shootEvery > 0 && pause <= 0)
            {
                shootT -= dt;
                if (shootT <= 0)
                {
                    shootT = shootEvery;
                    // 같은 방향 같은 높이로만 날아오지 않게: 높이, 각도, 속도를 무작위로 (무리 속 여러 자리에서)
                    float y = floorY + Random.Range(0.3f, Mathf.Max(1.4f, height * 0.9f));
                    float ang = Random.Range(-14f, 14f) * Mathf.Deg2Rad;
                    float spd = Random.Range(8.5f, 12.5f);
                    EnemyShot.Fire(new Vector2(X + Random.Range(-1.2f, 0.3f), y), new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * spd, shotDamage, "electric", 3.5f, new Color(1f, 0.4f, 0.3f));
                    SoundDirector.Fire("code:chase_shot:" + name);   // 2026-11-30 사운드 설정: 경비 봇 빔 소리
                    if (crowd.Count > 0 && Random.value < 0.5f) shootT *= 0.5f;   // 무리가 있으면 이따금 연달아 쏜다
                }
            }
            if (px - X < 0.5f && !p.Invulnerable)
            {
                Caught = true;
                Sfx.Play("sfx_alert", 0.9f, 0.8f);
                g.OnPlayerDown();
            }
        }
    }
}
