using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 대기소 1분 생존 전투 (Notes N2): 경보 속에서 경비원이 몰려온다. 남은 시간을 화면에 보여 주고, 끝나면 남은 경비원은 물러간다.
    /// 쓰러지면 구간 시작점에서 다시. 자동 테스트(대사 자동 진행) 중에는 시간을 짧게 줄인다.
    /// </summary>
    public class SurviveWaves : MonoBehaviour
    {
        // 2026-11-26 플레이 메모 M27/M53: 쓰러뜨릴 때만 생기지 않고 문으로 계속 들어온다 (물량 공세). 베넬이 동료면 같이 싸운다.
        public float duration = 60f, every = 2.0f;   // 2026-11-26 플레이 메모 B11: 기계가 더 빨리, 더 많이 (3.5 -> 2.0, 최대 6 -> 9)
        public int maxAlive = 9;
        float assistT = 2f;
        public Vector2 spawnA, spawnB;
        public float Left { get; private set; }
        public bool Done { get; private set; }
        public int Spawned { get; private set; }
        readonly List<Guard> guards = new List<Guard>();
        float next = 1.5f;

        public static SurviveWaves Begin(Vector2 a, Vector2 b)
        {
            var go = new GameObject("SurviveWaves");
            var s = go.AddComponent<SurviveWaves>();
            s.spawnA = a; s.spawnB = b;
            if (GameInput.AutoAdvance) s.duration = 4f;
            s.Left = s.duration;
            return s;
        }

        void Update()
        {
            var g = Game.I;
            if (g == null || Done) return;
            float dt = Hazard.Dt;
            if (dt <= 0) return;
            Left -= dt;
            g.UI.hud.SetHint("버텨라  " + Mathf.CeilToInt(Mathf.Max(0, Left)) + "초");
            guards.RemoveAll(x => x == null || !x.Alive);
            next -= dt;
            if (next <= 0 && guards.Count < maxAlive && Left > 3f)
            {
                next = every;
                Spawn(Spawned % 2 == 0 ? spawnA : spawnB);
            }
            // 베넬도 같이 싸운다: 가까운 경비원에게 약품을 분사한다
            if (g.State != null && g.State.VenelleIsAlly && g.Companion != null)
            {
                assistT -= dt;
                if (assistT <= 0)
                {
                    assistT = 2.6f;
                    Guard best = null; float bd = 7f;
                    foreach (var gd in guards) if (gd != null && gd.Alive) { float d = Mathf.Abs(gd.transform.position.x - g.Companion.transform.position.x); if (d < bd) { bd = d; best = gd; } }
                    if (best != null)
                    {
                        var cv = g.Companion.View; if (cv != null) cv.Play(cv.HasState("Spray") ? "Spray" : "Attack");
                        Fx.Spawn("ToxicMist", (Vector2)best.transform.position + Vector2.up * 0.8f, false, 31, 0.8f);
                        Sfx.Play("sfx_acid", 0.7f);
                        ((IDamageable)best).TakeHit(2, 0.6f, g.Companion.transform.position, "acid");
                    }
                }
            }
            if (Left <= 0)
            {
                Done = true;
                g.UI.hud.SetHint("");
                foreach (var gd in guards) if (gd != null) Destroy(gd.gameObject);
                guards.Clear();
            }
        }

        void Spawn(Vector2 at)
        {
            var go = new GameObject("Guard_wave" + Spawned);
            go.transform.position = at;
            var gd = go.AddComponent<Guard>();
            gd.enemyId = "patrol_guard"; gd.guardId = "wave_" + Spawned;
            gd.patrolMin = at.x - 3f; gd.patrolMax = at.x + 3f; gd.startFacing = -1; gd.endWait = 0.5f; gd.Reinforcement = true;
            guards.Add(gd);
            Spawned++;
            Sfx.Play("sfx_door_slide", 0.6f, 1.1f);
            StartCoroutine(AlertLater(gd));
        }

        System.Collections.IEnumerator AlertLater(Guard gd)
        {
            for (int i = 0; i < 30 && gd != null && !gd.Alive; i++) yield return null;
            var g = Game.I;
            if (gd != null && g != null && g.Player != null) gd.Alert(g.Player.transform.position, true);
        }

        void OnDestroy() { if (Game.I != null && Game.I.UI != null) Game.I.UI.hud.SetHint(""); }
    }
}
