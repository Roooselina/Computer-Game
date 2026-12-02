using System.Collections;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 바이너리 분석기의 보안 프로그램 (Notes V). 무중력 공간에서 떠다니며 둥근 탄막, 조준 탄, 가로 스캔 빔을 쏜다.
    /// 그림이 없어 색 사각형으로 그린다 (필요한 그림 목록에 있음).
    /// </summary>
    public class SecurityProgram : PatternBoss
    {
        Vector2 home;
        int step;
        float bob;
        SpriteRenderer body;

        public override string BarName => "보안 프로그램";

        public static SecurityProgram Spawn(Vector2 at, float minX, float maxX, float floor)
        {
            var go = new GameObject("SecurityProgram");
            go.transform.position = at;
            var g = Game.I;
            var sr = go.AddComponent<SpriteRenderer>();
            if (g != null) sr.sprite = g.Config.pixel;
            sr.color = new Color(0.95f, 0.25f, 0.3f); sr.sortingOrder = 20;
            float s = sr.sprite != null ? sr.sprite.bounds.size.x : 0.125f;
            var vis = new GameObject("Body"); vis.transform.SetParent(go.transform, false);
            var vsr = vis.AddComponent<SpriteRenderer>(); vsr.sprite = Vfx.PixelSizedArt("AnalyzerSecurityBody", sr.sprite); vsr.color = sr.color; vsr.sortingOrder = 20;
            vis.transform.localScale = new Vector3(1.4f / s, 1.4f / s, 1); vis.transform.localPosition = new Vector3(0, 0.7f, 0);
            sr.enabled = false;
            var b = go.AddComponent<SecurityProgram>();
            b.body = vsr; b.home = at; b.arenaMin = minX; b.arenaMax = maxX; b.floorY = floor; b.maxHp = 24; b.bodyHeight = 1.4f; b.bossName = "보안 프로그램";
            return b;
        }

        protected override void Update()
        {
            base.Update();
            if (!Active) return;
            bob += Hazard.Dt;
            transform.position = home + new Vector2(Mathf.Sin(bob * 0.7f) * 3f, Mathf.Sin(bob * 1.3f) * 1.2f);
            if (body != null) body.color = stun > 0 ? new Color(0.6f, 0.6f, 0.7f) : new Color(0.95f, 0.25f, 0.3f);
        }

        protected override string AIId => "security";

        /// <summary>2026-11-28 6차 8번: AI 가 고른 스킬 실행. 예고 없이 쏘던 탄은 예고(깜빡임)를 넣었다.</summary>
        protected override IEnumerator RunSkill(BossAI.SkillDef s)
        {
            Color red = new Color(1f, 0.35f, 0.35f);
            switch (s.id)
            {
                case "ring":
                    LastAttack = "ring";
                    yield return Warn(s.windup, new Color(1f, 0.8f, 0.8f));
                    for (int i = 0; i < s.count && Active; i++) { Ring(Center, 12, s.speed, (int)s.damage, red, i * 15f); yield return Wait(s.active / Mathf.Max(1, s.count)); }
                    yield return Wait(TailOf(s));
                    break;
                case "aimed":
                    LastAttack = "aimed";
                    yield return Warn(s.windup, new Color(1f, 0.8f, 0.8f));
                    for (int i = 0; i < s.count && Active; i++)
                    {
                        Vector2 aim = (P != null ? P.Chest : Center + Vector2.left) - Center;
                        Volley(Center, aim, 3, 20f, s.speed, (int)s.damage, red, "electric");
                        yield return Wait(s.active / Mathf.Max(1, s.count));
                    }
                    yield return Wait(TailOf(s));
                    break;
                default:
                    {
                        LastAttack = "scan";
                        float y = P != null ? P.transform.position.y : floorY;
                        yield return Beam(y + s.BandLow, s.BandHigh - s.BandLow, arenaMin, arenaMax, s.windup, s.active, (int)s.damage, red);
                        SelfStun(s);
                        break;
                    }
            }
        }

        protected override IEnumerator NextAttack()
        {
            int k = step++ % 3;
            Color red = new Color(1f, 0.35f, 0.35f);
            switch (k)
            {
                case 0:
                    LastAttack = "ring";
                    for (int i = 0; i < 3 && Active; i++) { Ring(Center, 12, 4.5f, 5, red, i * 15f); yield return Wait(0.6f); }
                    break;
                case 1:
                    LastAttack = "aimed";
                    for (int i = 0; i < 4 && Active; i++)
                    {
                        Vector2 aim = (P != null ? P.Chest : Center + Vector2.left) - Center;
                        Volley(Center, aim, 3, 20f, 7f, 5, red, "electric");
                        yield return Wait(0.5f);
                    }
                    break;
                default:
                    LastAttack = "scan";
                    float y = P != null ? P.transform.position.y : floorY;
                    yield return Beam(y, 1.2f, arenaMin, arenaMax, 1.1f, 0.5f, 8, new Color(1f, 0.3f, 0.3f));
                    Stun(1.6f);
                    break;
            }
        }
    }
}
