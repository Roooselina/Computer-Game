using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EW.Tests
{
    /// <summary>
    /// 2026-11-28 7차 (보스 AI 템포, 연계, 학습): 실제 게임에서 숙련자 봇으로 보스전을 돌려 유휴 비율, 공격 간격, 연계 비율을 잰다.
    /// 봇은 사람이 아니다: 보스의 예고 표시(Telegraph, BeamRect)와 날아오는 탄을 읽고 반응 시간 0.3초 뒤 피하며, 예고마다 20% 확률로 실수한다
    /// (시뮬레이션의 숙련자 정책과 같은 값). 공격은 톡! (근접). 시간 배율은 바꾸지 않는다.
    /// 판마다 전투 로그(스킬 시작, 끝, 사거리 안, 거리, 적중)를 Docs/Redesign/BOSS_AI_TRAIN/game_logs 에 CSV 로 남긴다.
    /// </summary>
    public class PlaytestRound7Tests
    {
        string dir;
        public const string LogDir = "Docs/Redesign/BOSS_AI_TRAIN/game_logs";

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "ew_r7_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.OverrideDirectory = dir;
            GameInput.AutoAdvance = true; GameInput.AutoReadDelay = 0;
            GameInput.Virtual.ReleaseAll(); GameInput.Virtual.Skip = false;
            GameInput.ClearContexts();
            MenuList.ScriptedChoices.Clear();
            TimeCtl.ClearAll();
            Hazard.ForcePause = false;
        }

        [TearDown]
        public void TearDown()
        {
            BossAI.BrainFactory.ModeOverride = null;
            if (Game.I != null) UnityEngine.Object.DestroyImmediate(Game.I.gameObject);
            if (PixelScreen.I != null) UnityEngine.Object.DestroyImmediate(PixelScreen.I.gameObject);
            if (AudioManager.I != null) UnityEngine.Object.DestroyImmediate(AudioManager.I.gameObject);
            ReviewMode.OnReturnToTitle();
            GameInput.ResetTestHooks();
            GameInput.ClearContexts();
            Hazard.ForcePause = false;
            Game.SkipMapEnterEvents = false;
            SceneWalk.Reset();
            SaveSystem.OverrideDirectory = null;
            try { Directory.Delete(dir, true); } catch { }
        }

        static Game G => Game.I;
        static IEnumerator Until(Func<bool> c, float t, string what) => Stage3Tests.Until(c, t, what);

        internal static void Report(string line)
        {
            Debug.Log("[EW] " + line);
            try { Directory.CreateDirectory("Temp/EWBridge"); File.AppendAllText("Temp/EWBridge/r7_report.txt", DateTime.Now.ToString("HH:mm:ss") + " " + line + Environment.NewLine); } catch { }
        }

        IEnumerator Title()
        {
            SceneManager.LoadScene("Title");
            yield return Until(() => Game.I != null, 10, "Game 생성");
            yield return null;
        }

        IEnumerator Boot(string presetId, Action<GameState> extra = null)
        {
            if (Game.I != null) UnityEngine.Object.DestroyImmediate(Game.I.gameObject);
            ReviewMode.OnReturnToTitle();
            GameInput.ClearContexts(); GameInput.Virtual.ReleaseAll(); GameInput.Virtual.Skip = false;
            yield return Title();
            var e = WorldLayout.I.Events.First(x => x.id == presetId);
            var opts = ReviewMode.VenelleOptions(e);
            var d = ReviewMode.BuildPreset(SaveData.NewGame(), e, opts.Count > 0 ? opts[0] : "keep", out _);
            G.State = new GameState(d, G.Db);
            extra?.Invoke(G.State);
            G.GoToMap(e.map, string.IsNullOrEmpty(e.spawn) ? "start" : e.spawn);
            if (!string.IsNullOrEmpty(e.run)) G.StartCoroutine(ReviewMode.RunAfter(G, e.map, e.run));
            yield return Until(() => G.CurrentMapId == e.map && !G.Loading, 40, "프리셋 " + presetId);
        }

        public static readonly (string preset, string boss, Action<GameState> extra)[] Fights =
        {
            ("ch7_meilin", "meilin", null), ("ch9_lacrimosa", "lacrimosa", s => s.Set("t_lac_met")), ("ch10_analyzer", "security", null),
            ("ch10_final", "aurelius1", null), ("ch10_final_ui", "aurelius2", null), ("ch10_final_p3", "aurelius3", null),
        };

        static PatternBoss ActiveBoss() => UnityEngine.Object.FindObjectsByType<PatternBoss>(FindObjectsSortMode.None).FirstOrDefault(b => b.Active);

        // ====================================================================== 숙련자 봇
        /// <summary>
        /// 실제 게임용 숙련자 봇. 예고 표시를 처음 본 뒤 react 초가 지나면 반응한다 (예고마다 error 확률로 놓침).
        /// 수평 띠(BeamRect): 띠 아래가 숙인 키보다 높으면 숙이고, 아니면 발동 직전에 뛴다. 바닥, 기둥 표시가 루 자리를 덮으면: 낮은 판정이고 점프로 피할 수 있으면 뛰고,
        /// 아니면 보스 쪽(또는 반대쪽)으로 비켜서며 시간이 모자라면 대시. 움직이는 표시(충격파)는 가까워지면 뛴다. 돌진과 근접은 가까우면 뛰거나 대시로 빠진다.
        /// 위협이 없으면 다가가 톡! 으로 때린다.
        /// </summary>
        public class SkilledBot
        {
            public float react = 0.3f, error = 0.2f; readonly System.Random rng;
            readonly Dictionary<GameObject, (float seen, float x, bool err, bool done)> tele = new Dictionary<GameObject, (float, float, bool, bool)>();
            float moveUntil = -1, crouchUntil = -1, jumpAt = -1; int moveDir; float lastMeleeSeen = -1; PatternBoss meleeFor;
            int tokSlot = -1; float lastTok = -1;
            public int Dodges, Attacks;
            public SkilledBot(int seed) { rng = new System.Random(seed); }

            static void Hold(Act a, bool on) => GameInput.Virtual.Hold(a, on);
            /// <summary>방향 키 (3단계 UI 간섭으로 좌우가 바뀌면 봇도 바꿔 누른다).</summary>
            static Act DirKey(int d) { bool inv = PlayerController.InvertX; return (d > 0) != inv ? Act.Right : Act.Left; }

            public void Release() { GameInput.Virtual.ReleaseAll(); }

            public void Step(PlayerController p, PatternBoss b, float now)
            {
                if (p == null || b == null) return;
                if (tokSlot < 0) { var slots = Game.I.State.D.slots; tokSlot = slots != null ? slots.IndexOf("tok") : -1; }
                float lx = p.transform.position.x, ly = p.transform.position.y, bxp = b.transform.position.x;
                float floor = b.floorY;
                var sk = b.CurrentSkill;
                bool threat = false;
                // 예고 표시
                foreach (var go in b.Telegraphs)
                {
                    if (go == null || !go.activeInHierarchy) continue;
                    var sr = go.GetComponent<SpriteRenderer>(); if (sr == null) continue;
                    var bd = sr.bounds; var id = go;
                    if (!tele.TryGetValue(id, out var info)) { info = (now, bd.center.x, rng.NextDouble() < error, false); tele[id] = info; }
                    float age = now - info.seen;
                    bool moving = Mathf.Abs(bd.center.x - info.x) > 0.05f;
                    if (age < react || info.err) continue;
                    if (go.name == "BeamRect")
                    {
                        threat = true;
                        if (info.done) continue;
                        float lo = bd.min.y - ly, hi = bd.max.y - ly;
                        if (bd.size.y < 0.1f) { lo = bd.center.y - ly - 0.1f; hi = bd.center.y - ly + 0.1f; }
                        float wind = sk != null ? sk.windup : 0.8f, active = sk != null ? sk.active : 0.3f;
                        if (lo >= PlayerController.CrouchHeight + 0.02f) crouchUntil = Mathf.Max(crouchUntil, info.seen + wind + active + 0.15f);
                        else if (lo < PlayerController.Height) jumpAt = Mathf.Max(now, info.seen + wind - 0.12f);
                        tele[id] = (info.seen, info.x, info.err, true); Dodges++;
                        continue;
                    }
                    if (moving || (sk != null && sk.kind == "wave"))
                    {
                        // 충격파: 가까워지면 뛴다
                        float wx = bd.center.x; float dirw = Mathf.Sign(wx - info.x);
                        if (Mathf.Abs(wx - lx) < 1.4f && (lx - wx) * dirw > -0.3f && p.Grounded) { GameInput.Virtual.Tap(Act.Jump); Dodges++; }
                        tele[id] = (info.seen, wx, info.err, info.done);
                        threat = true;
                        continue;
                    }
                    if (sk != null && sk.kind == "dash") { threat = true; continue; }
                    // 바닥, 기둥
                    float half = bd.size.x / 2f, cx = bd.center.x;
                    if (Mathf.Abs(lx - cx) < half + 0.28f + 0.35f)
                    {
                        threat = true;
                        if (info.done) continue;
                        float wind = sk != null ? sk.windup : 0.8f;
                        float toFire = Mathf.Max(0f, info.seen + wind - now);
                        bool canJump = sk != null && sk.dodge != null && Array.IndexOf(sk.dodge, "jump") >= 0 && sk.BandHigh < 1.4f;
                        if (canJump) jumpAt = Mathf.Max(now, info.seen + wind - 0.1f);
                        else
                        {
                            float need = half + 0.28f + 0.35f - Mathf.Abs(lx - cx);
                            int dir = Mathf.Abs(lx - cx) < 0.5f ? (Mathf.Abs(bxp - lx) > 2.2f ? (int)Mathf.Sign(bxp - lx) : -(int)Mathf.Sign(bxp - lx)) : (lx >= cx ? 1 : -1);
                            if (dir == 0) dir = 1;
                            if ((dir > 0 && lx > b.arenaMax - 1.2f) || (dir < 0 && lx < b.arenaMin + 1.2f)) dir = -dir;
                            moveDir = dir; moveUntil = now + toFire + 0.15f;
                            if (need > 4f * toFire * 0.9f) { Hold(DirKey(dir), true); GameInput.Virtual.Tap(Act.Dodge); }
                        }
                        tele[id] = (info.seen, info.x, info.err, true); Dodges++;
                    }
                }
                // 돌진: 가까워지면 뛰어넘는다
                if (sk != null && sk.kind == "dash" && now - b.SkillStartedAt >= react && Mathf.Abs(bxp - lx) < 1.8f && p.Grounded) { GameInput.Virtual.Tap(Act.Jump); }
                // 근접 (찌르기, 절규): 사거리 안이면 대시로 빠진다
                if (sk != null && sk.kind == "melee" && b.AIClock - b.SkillStartedAt >= react)
                {
                    if (meleeFor != b || lastMeleeSeen != b.SkillStartedAt)
                    {
                        lastMeleeSeen = b.SkillStartedAt; meleeFor = b;
                        if (rng.NextDouble() >= error && Mathf.Abs(bxp - lx) < sk.width + 0.6f) { int dir = lx >= bxp ? 1 : -1; if ((dir > 0 && lx > b.arenaMax - 1.5f) || (dir < 0 && lx < b.arenaMin + 1.5f)) dir = -dir; moveDir = dir; moveUntil = now + 0.5f; Hold(DirKey(dir), true); GameInput.Virtual.Tap(Act.Dodge); Dodges++; }
                    }
                    threat = true;
                }
                // 탄: 가까이 오면 뛴다
                foreach (var sh in UnityEngine.Object.FindObjectsByType<EnemyShot>(FindObjectsSortMode.None))
                {
                    Vector2 sp = sh.transform.position, v = sh.Velocity;
                    float dx = lx - sp.x;
                    if (Mathf.Abs(dx) < 1.6f && dx * v.x > 0 && sp.y - ly < 1.3f && sp.y - ly > -0.2f && p.Grounded && rng.NextDouble() > error * 0.1) { GameInput.Virtual.Tap(Act.Jump); threat = true; break; }
                }
                if (jumpAt >= 0 && now >= jumpAt) { if (p.Grounded) GameInput.Virtual.Tap(Act.Jump); jumpAt = -1; }
                bool crouch = now < crouchUntil;
                Hold(Act.Down, crouch);
                int want = 0;
                if (now < moveUntil) want = moveDir;
                else if (!crouch && jumpAt < 0)
                {
                    float d = Mathf.Abs(bxp - lx);
                    if (d > 1.0f && !StepIntoDanger(b, lx + Mathf.Sign(bxp - lx) * 0.6f)) want = (int)Mathf.Sign(bxp - lx);
                    // 붙으면 톡!
                    if (d < 1.15f + b.BodyWidth / 2f && tokSlot >= 0 && now - lastTok > 0.2f)
                    {
                        if (Mathf.Sign(bxp - lx) != p.Facing) want = (int)Mathf.Sign(bxp - lx);
                        else { GameInput.Virtual.Tap(Act.Skill1 + tokSlot); lastTok = now; Attacks++; }
                    }
                }
                Hold(Act.Left, false); Hold(Act.Right, false);
                if (want != 0) Hold(DirKey(want), true);
            }

            bool StepIntoDanger(PatternBoss b, float nx)
            {
                foreach (var go in b.Telegraphs)
                {
                    if (go == null || go.name == "BeamRect") continue;
                    var sr = go.GetComponent<SpriteRenderer>(); if (sr == null) continue;
                    var bd = sr.bounds;
                    if (Mathf.Abs(nx - bd.center.x) < bd.size.x / 2f + 0.5f && (b.CurrentSkill == null || b.CurrentSkill.kind != "wave")) return true;
                }
                return b.CurrentSkill != null && (b.CurrentSkill.kind == "dash" || b.CurrentSkill.kind == "feint");
            }
        }

        // ====================================================================== 측정 판
        public class FightResult { public int luMax; public string boss, outcome; public float seconds, luDamage; public BossAI.BossTimeline tl; public int dodges, attacks; public double decideMs; }

        /// <summary>보스전 한 판: 프리셋으로 시작해 봇이 싸운다. 보스가 쓰러지거나 단계가 바뀌면 승, 루가 쓰러지면(다시 시작) 패, 90초면 시간 끝.</summary>
        IEnumerator Fight((string preset, string boss, Action<GameState> extra) f, int seed, List<FightResult> outp, string tag, int index)
        {
            yield return Boot(f.preset, f.extra);
            PatternBoss boss = null;
            yield return Until(() => (boss = ActiveBoss()) != null && !Cutscene.Running && !G.Loading, 120, f.preset + " 전투 시작");
            int phase = boss is AureliusNotesBoss au ? au.Phase : 0;
            boss.ResetTimeline();
            BossAI.LearnedV2Policy.Ticks = 0; BossAI.LearnedV2Policy.Calls = 0;
            var bot = new SkilledBot(seed);
            int retries = G.State.D.retries; int hp = G.State.D.lu.hp; float dmg = 0, t0 = Time.time;
            int luMax = G.State.MaxHp("lu");
            string outcome = "time";
            while (Time.time - t0 < 90f)
            {
                if (boss == null || boss.Defeated || !boss.Active) { outcome = "win"; break; }
                if (boss is AureliusNotesBoss a2 && a2.Phase != phase) { outcome = "win"; break; }
                if (G.State.D.retries != retries) { outcome = "loss"; break; }
                int h = G.State.D.lu.hp; if (h < hp) dmg += hp - h; hp = h;
                if (!Cutscene.Running && G.FieldInputAllowed) bot.Step(G.Player, boss, Time.time);
                yield return null;
            }
            bot.Release();
            if (BossAI.BrainFactory.ModeOverride == "Learned_v2" && boss != null && boss.BrainName != "Learned_v2") BrainFails.Add(f.boss + " 두뇌 " + boss.BrainName + " (" + boss.BrainNote + ")");
            var tl = boss != null ? boss.Timeline : new BossAI.BossTimeline();
            var r = new FightResult { luMax = luMax, boss = f.boss, outcome = outcome, seconds = Time.time - t0, luDamage = dmg, tl = tl, dodges = bot.Dodges, attacks = bot.Attacks, decideMs = BossAI.LearnedV2Policy.AvgMs };
            outp.Add(r);
            WriteLog(tag, f.boss, index, r, boss);
            // 보스가 쓰러질 때 게임의 멈칫 효과(Vfx, 실시간 짧은 정지)가 끝날 때까지 기다린 뒤 시간 배율이 1 인지 본다 (테스트는 시간 배율을 바꾸지 않는다)
            yield return Until(() => Time.timeScale == 1f, 10, "멈칫 효과 끝");
            Assert.That(Time.timeScale, Is.EqualTo(1f), "시간 배율");
            // 이긴 판: 전투 종료 연출이나 다음 단계로 이어진다 (보스 AI 는 종료 트리거를 건드리지 않는다)
            if (CheckEndings && outcome == "win")
            {
                float w0 = Time.time; bool ok = false;
                while (Time.time - w0 < 60f) { if (Cutscene.Running || !G.InEvent || (f.boss.StartsWith("aurelius") && ActiveBoss() != null && ActiveBoss() != boss)) { ok = true; break; } yield return null; }
                if (!ok) EndingFails.Add(f.boss + " " + index + ": 이긴 뒤 60초 안에 종료 연출/사건 진행 없음");
            }
        }

        static void WriteLog(string tag, string boss, int i, FightResult r, PatternBoss b)
        {
            Directory.CreateDirectory(LogDir);
            var sb = new StringBuilder("t_start,t_end,skill,attack,combo,step,follow_up,in_range,distance,hit\n");
            foreach (var e in r.tl.events)
                sb.Append(e.t.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(e.end.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(e.id).Append(',').Append(e.attack ? 1 : 0).Append(',')
                  .Append(e.combo).Append(',').Append(e.step).Append(',').Append(e.followUp ? 1 : 0).Append(',').Append(e.inRange ? 1 : 0).Append(',').Append(e.dist.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(e.hit ? 1 : 0).Append('\n');
            sb.Append("# lu_max=" + r.luMax + " outcome=" + r.outcome + " seconds=" + r.seconds.ToString("0.0") + " lu_damage=" + r.luDamage + " brain=" + (b != null ? b.BrainName + " (" + b.BrainNote + ")" : "-"));
            for (int k = 0; k < 9; k++) sb.Append(' ').Append(((BossAI.BossPhaseKind)k).ToString()).Append('=').Append(r.tl.time[k].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            sb.Append('\n');
            File.WriteAllText(Path.Combine(LogDir, tag + "_" + boss + "_" + i + ".csv"), sb.ToString());
        }

        static string F(double v) => v.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>보스마다 n 판을 돌리고 측정값을 한 줄씩 보고한다 (Temp/EWBridge/r7_game_&lt;tag&gt;.txt 에도 기계용으로 쓴다).</summary>
        IEnumerator MeasureAll(string tag, string mode, int n, List<string> lines, Func<string, bool> only = null)
        {
            BossAI.BrainFactory.ModeOverride = mode;
            var machine = new StringBuilder();
            foreach (var f in Fights)
            {
                if (only != null && !only(f.boss)) continue;
                var res = new List<FightResult>();
                for (int i = 0; i < n; i++) yield return Fight(f, 7000 + i * 13, res, tag, i);
                var m = new BossAI.BossMetrics();
                foreach (var r in res) m.Add(r.tl);
                int wins = res.Count(r => r.outcome == "win"), losses = res.Count(r => r.outcome == "loss");
                double luDps = res.Sum(r => r.luDamage) / Math.Max(0.01, res.Sum(r => r.tl.total));
                string line = tag + " " + f.boss + ": 판 " + res.Count + ", 승 " + wins + ", 패 " + losses + ", 시간 끝 " + (res.Count - wins - losses) + ", 유휴 " + F(m.IdleRatio) + " (회복 " + F(m.PhaseShare(BossAI.BossPhaseKind.Stun)) + ", 쉬는 " + F(m.PhaseShare(BossAI.BossPhaseKind.Rest)) + ", 간격 " + F(m.PhaseShare(BossAI.BossPhaseKind.Gap)) + ", 결정 " + F(m.PhaseShare(BossAI.BossPhaseKind.Decide) + m.PhaseShare(BossAI.BossPhaseKind.Wait)) + ", 시작 " + F(m.PhaseShare(BossAI.BossPhaseKind.Start)) + ")"
                    + ", 사거리 안 공격 간격 " + F(m.Interval) + "초, 첫 공격 " + F(m.FirstAttack) + "초, 연계 비율 " + F(m.ComboRatio) + ", 전이 엔트로피 " + F(m.TransitionEntropy) + ", 공격 " + m.attacks + ", 루가 받은 초당 피해 " + F(luDps) + ", 이동 평균 속도 " + F(m.MoveSpeed) + ", 결정 비용 " + F(res.Count > 0 ? res.Average(r => r.decideMs) : 0) + "ms, 두뇌 " + (ActiveBossBrain ?? "-");
                lines.Add(line); Report(line);
                machine.AppendLine(string.Join(",", f.boss, res.Count, wins, losses, F(m.IdleRatio), F(m.Interval), F(m.FirstAttack), F(m.ComboRatio), F(m.TransitionEntropy), F(luDps), F(m.MoveSpeed), F(m.PhaseShare(BossAI.BossPhaseKind.Stun)), F(m.PhaseShare(BossAI.BossPhaseKind.Rest)), F(m.PhaseShare(BossAI.BossPhaseKind.Gap)), F(res.Count > 0 ? res.Average(r => r.decideMs) : 0)));
            }
            File.WriteAllText("Temp/EWBridge/r7_game_" + tag + ".txt", "boss,fights,wins,losses,idle,interval,first_attack,combo_ratio,entropy,lu_dps,move_speed,stun,rest,gap,decide_ms\n" + machine);
            BossAI.BrainFactory.ModeOverride = null;
        }
        static string ActiveBossBrain;

        /// <summary>
        /// 7차 3번: 게임에서 보스마다 검증을 통과한 연계 매크로를 하나씩 강제로 쓰게 해 (Scripted_v2, 루 무적) 실제로 이어지는지 본다.
        /// 후속 단계는 후속 예고 시간(데이터)으로 실행되고 시각 신호(번쩍임)가 나온다. 공정성 위반 0, 예외 0. 거부된 연계는 강제해도 쓰이지 않는다.
        /// </summary>
        [UnityTest, Timeout(1800000)]
        public IEnumerator R7_3_Combos_InGame()
        {
            BossAI.BrainFactory.ModeOverride = "Scripted_v2";
            foreach (var f in Fights)
            {
                BossAI.FairnessGuard.ResetCounters(); PatternBoss.SkillLog.Clear(); PatternBoss.SkillsUsed = 0;
                yield return Boot(f.preset, f.extra);
                PatternBoss boss = null;
                yield return Until(() => (boss = ActiveBoss()) != null && !Cutscene.Running && !G.Loading, 120, f.preset + " 전투 시작");
                var def = boss.AIDef; var valid = BossAI.ComboVerifier.Cached(def, BossAI.BossAIConfigLoader.I);
                var used = new List<string>(); var notUsed = new List<string>();
                for (int k = 0; k < def.combos.Count; k++)
                {
                    var cb = def.combos[k];
                    int cues0 = boss.FollowCues; int log0 = PatternBoss.SkillLog.Count;
                    // 움직이지 않는 보스(아우렐리우스)는 루가 첫 스킬 사거리 안으로 다가간 상황으로 둔다
                    var first = def.Skill(cb.steps[0].skill);
                    float dist0 = Mathf.Abs(G.Player.transform.position.x - boss.transform.position.x);
                    if (dist0 > first.rangeMax - 0.5f) { float side = G.Player.transform.position.x < boss.transform.position.x ? -1 : 1; G.Player.Teleport(new Vector2(boss.transform.position.x + side * Mathf.Max(first.rangeMin + 0.5f, Mathf.Min(4f, first.rangeMax - 1f)), G.Player.transform.position.y)); }
                    boss.ForceCombo = cb.id;
                    float t = 0;
                    for (; t < 12f && boss.Active && !(PatternBoss.SkillLog.Skip(log0).Count(l => l.Contains("combo=" + cb.id + ":")) >= cb.steps.Count); t += Time.deltaTime) { G.Player.GrantInvuln(2f); G.State.D.lu.hp = G.State.MaxHp("lu"); yield return null; }
                    var steps = PatternBoss.SkillLog.Skip(log0).Where(l => l.Contains("combo=" + cb.id + ":")).ToList();
                    boss.ForceCombo = null;
                    if (valid[k])
                    {
                        var mk = boss.Agent.Mask(Mathf.Abs(G.Player.transform.position.x - boss.transform.position.x), false);
                        string dbg = " | 거리 " + Mathf.Abs(G.Player.transform.position.x - boss.transform.position.x).ToString("0.0") + ", 마스크 " + mk[boss.Agent.N + k] + ", 쿨다운 " + string.Join("/", cb.steps.Select(x => boss.Agent.cd[def.IndexOf(x.skill)].ToString("0.0"))) + ", 검증 " + valid[k] + ", 연계 창 " + boss.Agent.ChainOpen + ", 간격 " + (boss.Agent.now - boss.Agent.lastEnd).ToString("0.0") + ", 기록 " + string.Join(" / ", PatternBoss.SkillLog.Skip(log0).Take(8));
                        Assert.That(steps.Count, Is.EqualTo(cb.steps.Count), f.boss + "." + cb.id + " 모든 단계 실행: " + string.Join(" / ", steps) + dbg);
                        Assert.That(boss.FollowCues - cues0, Is.GreaterThanOrEqualTo(cb.steps.Count(s => def.Skill(s.skill).IsAttack) - (def.Skill(cb.steps[0].skill).IsAttack ? 1 : 0)), f.boss + "." + cb.id + " 후속 공격 신호");
                        for (int st = 1; st < cb.steps.Count; st++) { var sk = def.Skill(cb.steps[st].skill); float w = BossAI.BossSim.StepWindup(def.fairness, sk, cb.steps[st], true); Assert.That(steps[st], Does.Contain("windup=" + w.ToString("0.00")), f.boss + "." + cb.id + " 후속 예고"); }
                        used.Add(cb.id + " [" + string.Join(" > ", steps.Select(l => l.Split(' ')[1] + "(" + l.Split(' ')[2].Replace("windup=", "") + ")")) + "] " + t.ToString("0.0") + "초");
                    }
                    else { Assert.That(steps.Count, Is.EqualTo(0), f.boss + "." + cb.id + " 거부된 연계는 쓰이지 않는다"); notUsed.Add(cb.id); }
                }
                Report("7-3 " + f.boss + ": 연계 실행 " + string.Join(", ", used) + (notUsed.Count > 0 ? "; 거부되어 안 씀 " + string.Join(", ", notUsed) : "") + ", 신호 " + boss.FollowCues + ", 위반 " + BossAI.FairnessGuard.Violations + ", 예외 " + BossAI.FairnessGuard.Exceptions);
                Assert.That(BossAI.FairnessGuard.Violations, Is.EqualTo(0), f.boss + " " + string.Join(";", BossAI.FairnessGuard.ViolationLog.Take(5)));
                Assert.That(BossAI.FairnessGuard.Exceptions, Is.EqualTo(0));
                if (boss.Active) boss.DebugKill();
                yield return Until(() => Time.timeScale == 1f, 10, "멈칫 효과 끝");
            }
            BossAI.BrainFactory.ModeOverride = null;
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        /// <summary>
        /// 7차 2번: 같은 조건(루 무적, 가만히, 보스마다 20초)에서 6차 데이터(Scripted)와 7차 데이터(Scripted_v2, 템포 v2, 보스별 공정성)를 규칙 기반 두뇌로 돌려 비교한다.
        /// 공정성 위반 0, 스킬 선택 예외 0, 7차의 규칙 대기(쉬는 시간 + 간격 + 결정 대기) 비율이 6차보다 낮다, 시간 배율 1. 보스마다 30초.
        /// </summary>
        [UnityTest, Timeout(1800000)]
        public IEnumerator R7_2_TempoV2_InGame()
        {
            foreach (var f in Fights)
            {
                var idle = new Dictionary<string, double>(); var notes = new List<string>();
                foreach (var mode in new[] { "Scripted", "Scripted_v2" })
                {
                    BossAI.BrainFactory.ModeOverride = mode;
                    BossAI.FairnessGuard.ResetCounters(); PatternBoss.SkillLog.Clear(); PatternBoss.SkillsUsed = 0;
                    yield return Boot(f.preset, f.extra);
                    PatternBoss boss = null;
                    yield return Until(() => (boss = ActiveBoss()) != null && !Cutscene.Running && !G.Loading, 120, f.preset + " 전투 시작");
                    boss.ResetTimeline();
                    for (float t = 0; t < 30f && boss != null && boss.Active; t += Time.deltaTime) { G.Player.GrantInvuln(2f); G.State.D.lu.hp = G.State.MaxHp("lu"); yield return null; }
                    var m = new BossAI.BossMetrics(); m.Add(boss.Timeline);
                    // 규칙이 만든 대기 (쉬는 시간 + 간격 + 결정 대기): 2번이 직접 줄이는 부분. 회복(빈틈)은 3번의 캔슬 구간이 줄인다
                    idle[mode] = m.PhaseShare(BossAI.BossPhaseKind.Rest) + m.PhaseShare(BossAI.BossPhaseKind.Gap) + m.PhaseShare(BossAI.BossPhaseKind.Decide);
                    notes.Add(mode + " (" + boss.BrainNote + ", 결정 주기 " + boss.Agent.T.decisionPeriod + ", 최소 간격 " + boss.Agent.F.minGap + "): 유휴 " + F(m.IdleRatio) + " (회복 " + F(m.PhaseShare(BossAI.BossPhaseKind.Stun)) + ", 쉬는 " + F(m.PhaseShare(BossAI.BossPhaseKind.Rest)) + ", 간격 " + F(m.PhaseShare(BossAI.BossPhaseKind.Gap)) + ", 결정 " + F(m.PhaseShare(BossAI.BossPhaseKind.Decide)) + "), 공격 간격 " + F(m.Interval) + ", 공격 " + m.attacks);
                    Assert.That(BossAI.FairnessGuard.Violations, Is.EqualTo(0), f.boss + " " + mode + " " + string.Join(";", BossAI.FairnessGuard.ViolationLog.Take(5)));
                    Assert.That(BossAI.FairnessGuard.Exceptions, Is.EqualTo(0), f.boss + " " + mode + " 예외");
                    if (mode == "Scripted_v2") Assert.That(boss.BrainNote, Does.Contain("7차"), f.boss + " 7차 데이터");
                    if (boss.Active) boss.DebugKill();
                    yield return Until(() => Time.timeScale == 1f, 10, "멈칫 효과 끝");
                    Assert.That(Time.timeScale, Is.EqualTo(1f));
                }
                Report("7-2 " + f.boss + ": " + string.Join(" | ", notes));
                Assert.That(idle["Scripted_v2"], Is.LessThan(idle["Scripted"]), f.boss + " 규칙 대기(쉬는 시간, 간격, 결정)가 줄었다");
            }
            BossAI.BrainFactory.ModeOverride = null;
        }

        /// <summary>
        /// 7차 6번 시뮬레이션과 게임의 차이: 학습 정책 v2 (Learned_v2) 로 보스마다 숙련자 봇 5판 (판당 최대 90초, 시간 배율 그대로).
        /// 유휴 비율, 공격 간격, 연계 비율, 결정 비용을 재고 (시뮬레이션 값과의 비교는 보고서), 이긴 판 뒤에 전투 종료 연출/사건이 이어지는지 본다.
        /// </summary>
        [UnityTest, Timeout(5400000)]
        public IEnumerator R7_6_V2_InGame()
        {
            var lines = new List<string>();
            CheckEndings = true; EndingFails.Clear(); BrainFails.Clear(); BossAI.FairnessGuard.ResetCounters();
            yield return MeasureAll(V2Tag, "Learned_v2", 5, lines);
            CheckEndings = false;
            Assert.That(lines.Count, Is.EqualTo(Fights.Length));
            Assert.That(EndingFails, Is.Empty, string.Join("; ", EndingFails));
            Assert.That(BrainFails, Is.Empty, string.Join("; ", BrainFails));
            Report("v2 공정성 위반 " + BossAI.FairnessGuard.Violations + ", 예외 " + BossAI.FairnessGuard.Exceptions + (BossAI.FairnessGuard.Violations > 0 ? " (" + string.Join("; ", BossAI.FairnessGuard.ViolationLog.Take(5)) + ")" : ""));
            Assert.That(BossAI.FairnessGuard.Violations, Is.EqualTo(0), string.Join("; ", BossAI.FairnessGuard.ViolationLog.Take(5)));
            Assert.That(BossAI.FairnessGuard.Exceptions, Is.EqualTo(0));
        }
        public static string V2Tag = "v2";
        static bool CheckEndings; static readonly List<string> EndingFails = new List<string>(), BrainFails = new List<string>();

        /// <summary>7차 1번 진단 (수정 전): 6차 학습 두뇌(Learned, v1)로 보스마다 3판. 유휴 비율과 원인별 시간, 공격 간격, 연계 비율.</summary>
        [UnityTest, Timeout(3600000)]
        public IEnumerator R7_1_Diag_GameV1()
        {
            var lines = new List<string>();
            yield return MeasureAll("diag_v1", "Learned", 3, lines);
            Assert.That(lines.Count, Is.EqualTo(Fights.Length));
        }
    }
}
