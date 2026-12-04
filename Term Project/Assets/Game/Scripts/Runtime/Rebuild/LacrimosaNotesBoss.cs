using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 라크리모사 (Notes T): 음파 충격파, 공명 폭발, 고주파 레이저, 절규, 진동 붕괴.
    /// 복도에 설치된 스피커를 부수면 공격 능력이 줄어든다 (살아 있는 스피커 하나당 피해 25% 증가, 공명 폭발 기둥 하나 추가).
    /// 라비엘은 후방에서 경비봇을 막는다 (연출, 전투에 참여하지 않음).
    /// </summary>
    public class LacrimosaNotesBoss : PatternBoss
    {
        public readonly List<SpeakerTarget> speakers = new List<SpeakerTarget>();
        int step;

        public override string BarName => "라크리모사";
        public override string BarPhase => "스피커 " + LiveSpeakers + (stun > 0 ? "  빈틈" : "");
        public int LiveSpeakers { get { int n = 0; foreach (var s in speakers) if (s != null && s.Alive) n++; return n; } }

        protected override string AIId => "lacrimosa";

        /// <summary>2026-11-28 6차 8번: AI 가 고른 스킬 실행 (수치는 boss_ai.json).</summary>
        protected override IEnumerator RunSkill(BossAI.SkillDef s)
        {
            damageScale = 1f + 0.25f * LiveSpeakers;
            Color sonic = new Color(0.75f, 0.55f, 1f, 0.45f);
            switch (s.id)
            {
                case "shockwave":
                    LastAttack = "shockwave";
                    Anim(View != null && View.HasState("Sing") ? "Sing" : "Attack");
                    yield return Warn(s.windup, new Color(0.85f, 0.7f, 1f));
                    if (V2)
                    {
                        // 7차: 파동은 보스와 따로 날아가고 보스는 active 초만 묶인다 (6차는 파동이 다 지나갈 때까지 묶였다)
                        int waves = s.count + (LiveSpeakers > 0 ? 1 : 0);
                        for (int i = 0; i < waves && Active; i++)
                        {
                            StartCoroutine(GroundWave(transform.position.x, 1, s.speed, 20f, (int)s.damage, sonic));
                            StartCoroutine(GroundWave(transform.position.x, -1, s.speed, 20f, (int)s.damage, sonic));
                            if (i < waves - 1) yield return Wait(0.3f);
                        }
                        yield return Wait(s.active);
                        break;
                    }
                    for (int i = 0; i < s.count + (LiveSpeakers > 0 ? 1 : 0) && Active; i++)
                    {
                        StartCoroutine(GroundWave(transform.position.x, 1, s.speed, 20f, (int)s.damage, sonic));
                        yield return GroundWave(transform.position.x, -1, s.speed, 20f, (int)s.damage, sonic);
                        yield return Wait(0.3f);
                    }
                    break;
                case "resonance":
                    LastAttack = "resonance";
                    foreach (var sp in speakers) if (sp != null && sp.Alive) StartCoroutine(Column(sp.transform.position.x, 2f, s.windup, (int)s.damage, sonic, "sonic"));
                    yield return Column(LuX, s.width, s.windup, (int)s.damage, sonic, "sonic");
                    break;
                case "laser":
                    LastAttack = "laser";
                    yield return Laser(s);
                    SelfStun(s);
                    break;
                case "scream":
                    LastAttack = "scream";
                    Anim(View != null && View.HasState("Sing") ? "Sing" : "Attack");
                    for (float t = 0; t < s.windup && Active; t += Hazard.Dt) { Blink(new Color(1f, 0.7f, 1f), 12f); yield return null; }
                    White();
                    Sfx.Play("sfx_alarm", 0.7f, 1.6f);
                    { var rig = CameraRig.Main; if (rig != null) rig.Shake(0.25f, 0.8f); }
                    if (P != null && Mathf.Abs(DxToLu) < s.rangeMax) { P.Push(Mathf.Sign(DxToLu) * 9f); HitIf(LuBody(), (int)s.damage, "sonic"); }
                    break;
                case "collapse":
                    LastAttack = "collapse";
                    for (int i = 0; i < 4 && Active; i++) StartCoroutine(Column(Random.Range(arenaMin + 1f, arenaMax - 1f), s.width, s.windup, (int)s.damage, new Color(0.6f, 0.6f, 0.6f, 0.35f)));
                    yield return Column(LuX, s.width, s.windup + 0.1f, (int)s.damage, new Color(0.6f, 0.6f, 0.6f, 0.35f));
                    SelfStun(s);
                    break;
                default:
                    yield return MoveSkill(s);
                    break;
            }
        }

        /// <summary>
        /// 2026-11-28 6차 5번: 분홍색 고주파 레이저. 가슴 위 높이의 얇은 가로 띠 (바닥 기준 band[0]~band[1], 기본 1.0~1.15).
        /// 숙이면(몸 높이 0.95) 아래로 지나가고, 제때 뛰면(발이 띠 위) 위로 지나가며, 서 있으면(몸 높이 1.3) 맞는다.
        /// 예고선 windup 초(기본 0.8, 최소 0.6) 뒤 active 초(기본 0.25) 동안 판정. 그림과 판정은 같은 상자 (PatternBoss.Beam).
        /// </summary>
        public IEnumerator Laser(BossAI.SkillDef s)
        {
            float warn = Mathf.Max(0.6f, s.windup);
            yield return Beam(floorY + s.BandLow, s.BandHigh - s.BandLow, arenaMin - 2f, arenaMax + 2f, warn, s.active, (int)s.damage, new Color(1f, 0.4f, 0.9f));
        }

        /// <summary>테스트용: 레이저 한 번 (데이터 값).</summary>
        public IEnumerator TestLaser() { if (aiDef == null) SetupAI(AIId); yield return Laser(Sk("laser")); }

        protected override IEnumerator NextAttack()
        {
            damageScale = 1f + 0.25f * LiveSpeakers;
            int k = step++ % 5;
            Color sonic = new Color(0.75f, 0.55f, 1f, 0.45f);
            switch (k)
            {
                case 0:
                    LastAttack = "shockwave";
                    Anim(View != null && View.HasState("Sing") ? "Sing" : "Attack");
                    for (int i = 0; i < 1 + (LiveSpeakers > 0 ? 1 : 0) && Active; i++)
                    {
                        StartCoroutine(GroundWave(transform.position.x, 1, 7f, 20f, 8, sonic));
                        yield return GroundWave(transform.position.x, -1, 7f, 20f, 8, sonic);
                        yield return Wait(0.3f);
                    }
                    break;
                case 1:
                    LastAttack = "resonance";
                    foreach (var s in speakers) if (s != null && s.Alive) StartCoroutine(Column(s.transform.position.x, 2f, 1.0f, 9, sonic, "sonic"));
                    yield return Column(LuX, 1.6f, 1.0f, 9, sonic, "sonic");
                    break;
                case 2:
                    LastAttack = "laser";
                    // 높은 음역 레이저: 허리 높이 (웅크리면 피한다)
                    yield return Beam(floorY + 0.95f, 0.45f, arenaMin, arenaMax, 1.0f, 0.6f, 10, new Color(1f, 0.4f, 0.9f));
                    Stun(1.2f);
                    break;
                case 3:
                    LastAttack = "scream";
                    Anim(View != null && View.HasState("Sing") ? "Sing" : "Attack");
                    for (float t = 0; t < 0.8f && Active; t += Hazard.Dt) { Blink(new Color(1f, 0.7f, 1f), 12f); yield return null; }
                    White();
                    Sfx.Play("sfx_alarm", 0.7f, 1.6f);
                    var rig = CameraRig.Main; if (rig != null) rig.Shake(0.25f, 0.8f);
                    if (P != null && Mathf.Abs(DxToLu) < 6f) { P.Push(Mathf.Sign(DxToLu) * 9f); HitIf(LuBody(), 5, "sonic"); }
                    break;
                default:
                    LastAttack = "collapse";
                    for (int i = 0; i < 4 && Active; i++) StartCoroutine(Column(Random.Range(arenaMin + 1f, arenaMax - 1f), 1.4f, 1.1f, 8, new Color(0.6f, 0.6f, 0.6f, 0.35f)));
                    yield return Column(LuX, 1.4f, 1.2f, 8, new Color(0.6f, 0.6f, 0.6f, 0.35f));
                    Stun(1.8f);
                    break;
            }
        }
    }
}
