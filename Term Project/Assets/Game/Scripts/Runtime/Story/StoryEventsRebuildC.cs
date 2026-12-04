using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-25 스토리 재구성 (Notes V~X): 바이너리 분석기 (한계 방출 1 구속 해제, 보안 프로그램, 한계 방출 2 출구) ->
    /// 최종 홀 아우렐리우스 (1단계 -> 한계 방출 3 전체 감전 -> 세 아이들 연출 -> UI 간섭 단계 -> 붕괴, 자폭) -> 크레딧 -> 콘크리트 아래 -> 튕긴 효과.
    /// 한계 방출 위치는 결정 1 (Docs/기획/REBUILD_PLAN.md 7장). GameState.ApplyLimitRelease 는 같은 번호를 한 번만 적용한다.
    /// 최종전은 AureliusNotesBoss (1단계: 검은 손, 바닥 전기, 탄막 / 2단계: UI 간섭).
    /// </summary>
    public static partial class StoryEvents
    {
        static readonly Dictionary<string, System.Func<Game, IEnumerator>> rebuildC = new Dictionary<string, System.Func<Game, IEnumerator>>
        {
            { "v_security", AnalyzerSecurity }, { "v_exit", AnalyzerExit }, { "rv_win", ReviewWin }, { "rv_credits", ReviewCredits }, { "rv_grinder_op", ReviewGrinderOp }, { "rv_k_fail", ReviewGrinderFail }, { "rv_wire_duo", ReviewWireDuo }, { "rv_meilin_kill", g => ReviewMeilinChoice(g, 0) }, { "rv_meilin_spare", g => ReviewMeilinChoice(g, 1) }, { "rv_security_after", ReviewSecurityAfter },
        };

        /// <summary>
        /// 2026-11-26 플레이 메모 C1: 검수 "전투 직후" 항목. 지금 맵의 전투(보스, 1분 버티기)를 바로 끝내 전투 직후의 대사와 연출부터 본다.
        /// </summary>
        static IEnumerator ReviewSecurityAfter(Game g)
        {
            if (!g.State.Has("v_fall_done")) yield break;
            yield return ReviewWin(g);
        }

        /// <summary>검수 (4차 6-3): 베넬 없는 루트의 메이린 전투를 바로 끝내고 선택을 미리 정한다 (0 죽인다, 1 데려간다).</summary>
        static IEnumerator ReviewMeilinChoice(Game g, int choice)
        {
            MenuList.ScriptedChoices.Clear(); MenuList.ScriptedChoices.Enqueue(choice);
            yield return ReviewWin(g);
        }

        /// <summary>검수 (4차 7번): 최종전이 끝난 지점처럼 크레딧을 재생하고 엔딩 맵으로 간다.</summary>
        static IEnumerator ReviewCredits(Game g)
        {
            g.UI.SetFade(1f);
            yield return EndingScreens.Credits(g);
            yield return g.LoadMap("M46", "start");
        }

        /// <summary>2026-11-28 6차 6번: 검수 시작점. 분쇄기 작전 실패 연출 (전기 공급 실패 -> 쓰러져 다시 시작).</summary>
        static IEnumerator ReviewGrinderFail(Game g)
        {
            yield return Cutscene.Play(g, "k_fail", Body(g, "n_k_fail"), null);
            g.OnPlayerDown();
        }

        /// <summary>2026-11-28 6차 6번: 검수 시작점. 동행 중 첫 전원선 이동 (맵의 첫 전원선으로 베넬과 함께).</summary>
        static IEnumerator ReviewWireDuo(Game g)
        {
            var line = Object.FindAnyObjectByType<PowerLine>();
            if (line == null) { g.UI.Toast("이 맵에 전원선이 없습니다", 2f); yield break; }
            if (g.Player != null) g.Player.Teleport(line.transform.position);
            yield return null;
            yield return WireTravel(g, line);
        }

        static IEnumerator ReviewWin(Game g)
        {
            BossBase boss = null;
            for (float t = 0; t < 20f && boss == null; t += Time.unscaledDeltaTime)
            {
                foreach (var b in Object.FindObjectsByType<BossBase>()) if (b != null && b.Active) { boss = b; break; }
                if (boss == null) yield return null;
            }
            if (boss == null)
            {
                var vb = Object.FindAnyObjectByType<VenelleBoss>();   // 베넬 전투는 따로 (BossBase 가 아니다)
                if (vb != null) { vb.DebugDamage(999); yield break; }
                g.UI.Toast("이 맵에서 진행 중인 전투가 없습니다", 2f); yield break;
            }
            if (boss is PatternBoss pb) pb.DebugKill();
            else boss.DebugWin();
        }

        static IEnumerator OnEnterRebuildC(Game g, string mapId)
        {
            var s = g.State;
            switch (mapId)
            {
                case "M40":
                    ChapterStart(g, "ch10", "ch10_start");
                    if (!s.Has("v_fall_done")) yield return Cutscene.Play(g, "v_fall", AnalyzerFall(g), FinAnalyzerFall);
                    if (!s.Has("v_security_done")) StartSecurity(g);
                    else if (!s.Has("v_exit_done")) StartCircuitEscape(g, new Vector2(12f, 6f));   // 2026-11-27 5차 4번: 재시도 지점 (보안 프로그램 뒤)
                    break;
                case "M44":
                    s.D.chapterId = "ch10";
                    ShowActor("meilin", false);
                    if (s.Has("w_end_done")) { ShowActor("aurelius", false); break; }
                    if (!s.Has("w_confront_done")) yield return Cutscene.Play(g, "w_confront", ConfrontBody(g), gg => { gg.State.Set("w_confront_done"); ShowActor("raviel_inj", true); gg.SaveNow("w_phase1", false); });   // 6차 0번: 다친 라비엘 (건너뛰어도)
                    yield return ResumeFinal(g);
                    break;
                case "M46":
                    ChapterStart(g, "ch11", "ch11_start");
                    if (!s.Has("x_done")) yield return Ending(g);
                    break;
            }
        }

        // ============================================================ V 바이너리 분석기 (M40)
        static IEnumerator AnalyzerFall(Game g)
        {
            yield return Lock(g);
            g.UI.SetFade(1f);
            yield return g.UI.Fade(0f, 0.6f);
            yield return g.Say("n_v_fall");
            yield return LimitBody(g, "n_v_limit1");
        }

        static void FinAnalyzerFall(Game g)
        {
            var s = g.State;
            s.Set("v_fall_done");
            s.ApplyLimitRelease(1);
            s.D.lu.hp = s.MaxHp("lu");
            g.SaveNow("v_limit1", false);
        }

        /// <summary>한계 방출 연출 (전하를 끌어모아 터뜨림). 실제 수치 적용은 마무리 함수에서 (건너뛰어도 적용된다).</summary>
        static IEnumerator LimitBody(Game g, string lineId)
        {
            var p = g.Player;
            p.ScriptControl = true;
            Cutscene.LuAnim(g, p.View.HasState("Limit") ? "Limit" : "Discharge");
            Sfx.Play("sfx_charge_up", 1f, 0.7f);
            SoundDirector.Fire("code:limit:" + lineId);   // 2026-11-30 사운드 설정: 한계 방출 (전기 공격, 탈출 차징)
            yield return Cutscene.Wait(0.6f);
            Sfx.Play("sfx_discharge_big", 1f);
            Cutscene.Shake(0.15f, 0.6f);
            Fx.Spawn("Arc", p.Chest, false, 31, 2.2f);
            Cutscene.Parallel(g, g.UI.Flash(new Color(0.85f, 0.95f, 1f), 0.8f * FlashK, 0.5f));
            yield return g.Say(lineId);
        }

        /// <summary>보안 프로그램 전투 자리 (단계 3). 지금은 조사로 쓰러뜨린 것으로 친다.</summary>
        static IEnumerator AnalyzerSecurity(Game g)
        {
            var s = g.State;
            if (!s.Has("v_fall_done") || s.Has("v_security_done")) yield break;
            var sp0 = Object.FindAnyObjectByType<SecurityProgram>();
            Vector2 boxAt = sp0 != null ? (Vector2)sp0.transform.position + Vector2.up * 0.7f : new Vector2(12f, 6f);
            yield return Cutscene.Play(g, "v_security", Body(g, "n_v_after"), gg => { gg.State.Set("v_security_done"); var sp = Object.FindAnyObjectByType<SecurityProgram>(); if (sp != null) Object.Destroy(sp.gameObject); gg.Checkpoint("v_security"); });
            // 2026-11-27 5차 4번: 쓰러진 보안 프로그램이 자폭하려고 에너지를 모은다 -> 5층 꼭대기 방 회로를 눌러 탈출
            StartCircuitEscape(g, boxAt);
        }

        /// <summary>2026-11-27 5차 4번: 회로 탈출 단계 시작 (CircuitEscape). 정답 회로를 누르면 AnalyzerExit.</summary>
        static void StartCircuitEscape(Game g, Vector2 boxAt)
        {
            if (g.State.Has("v_exit_done")) return;
            CircuitEscape.Begin(g, boxAt, AnalyzerExit);
        }

        /// <summary>보안 프로그램 전투 (무중력 공간). 쓰러뜨리면 원본 데이터 제거 절차 대사.</summary>
        static void StartSecurity(Game g)
        {
            SoundDirector.Fire("code:security_spawn");   // 2026-11-30 사운드 설정: 경비봇(보안 프로그램) 생성
            var b = SecurityProgram.Spawn(new Vector2(12f, 6f), 1.5f, 18.5f, 1f);
            b.OnDefeated = () => g.RunEvent(AnalyzerSecurity(g));
            // 2026-11-26 플레이 메모 M40: 보안 프로그램 등장도 애니메이션으로 (작게 깜빡이다 커지며 스파크)
            g.StartCoroutine(SecurityAppear(g, b));
        }

        static IEnumerator SecurityAppear(Game g, SecurityProgram b)
        {
            if (GameInput.AutoAdvance) { b.Activate(); yield break; }   // 자동 테스트: 바로 전투
            var t = b.transform; Vector3 full = t.localScale;
            Sfx.Play("sfx_target_on", 0.9f, 0.7f);
            for (float k = 0; k < 0.9f && t != null; k += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0, 1, k / 0.9f);
                t.localScale = full * Mathf.Max(0.05f, u) * (1f + 0.1f * Mathf.Sin(k * 40f));
                if (Random.value < 0.3f) Fx.Spawn("Spark", (Vector2)t.position + Random.insideUnitCircle * 1.2f + Vector2.up * 0.7f, false, 31, 0.6f);
                yield return null;
            }
            if (t != null) t.localScale = full;
            Cutscene.Shake(0.1f, 0.3f);
            if (b != null) b.Activate();
        }

        /// <summary>
        /// 정답 회로(5F TOP)를 누른 뒤: 루 "이건... 5층 꼭대기 방 회로...! 가자!" -> 전기가 회로를 따라 퍼진다 -> 탈출 (한계 방출 2) -> 최종 홀.
        /// 예전에는 출구 네모칸(m40_exit)을 조사해서 시작했다 (지웠다). 사건 id v_exit 는 정답을 누른 것으로 친다 (검수, 경로 테스트).
        /// </summary>
        static IEnumerator AnalyzerExit(Game g)
        {
            var s = g.State;
            if (!s.Has("v_security_done")) { yield return g.Say("n_wait"); yield break; }
            var ce = CircuitEscape.I;
            if (ce != null) ce.Solved = true;
            yield return Cutscene.Play(g, "v_exit", ExitBody(g), gg =>
            {
                var st = gg.State;
                st.ApplyLimitRelease(2);
                st.D.lu.hp = st.MaxHp("lu");
                st.Set("v_exit_done");
            });
            yield return g.LoadMap("M44", "start");
        }

        static IEnumerator ExitBody(Game g)
        {
            yield return Lock(g);
            yield return g.Say("n_v_circuit");
            var ce = CircuitEscape.I;
            if (ce != null) yield return ce.SpreadFrom(ce.CorrectNode);
            yield return g.Say("n_v_exit");
            yield return LimitBody(g, "n_v_limit2");
            yield return g.UI.Flash(Color.white, 1f * FlashK, 0.6f);
            yield return g.UI.Fade(1f, 0.3f);
        }

        // ============================================================ W 최종 홀 (M44)
        /// <summary>테스트 기록: 서버에서 튕겨 나와 날아가는 동안 바닥 위 최고 높이, 착지 시각.</summary>
        public static float ConfrontPeak, ConfrontLandedAt;

        /// <summary>
        /// 2026-11-27 5차 5번: 도착해서 "악..!" 할 때 루가 이미 바닥에 있던 문제. 순서를 바꿨다:
        /// 벽면 서버 컴퓨터(ServerRack)에서 스파크가 튀고 -> 루가 서버 앞에서 튕겨져 나와 공중으로 날아가 -> 기존 연출 자리(confront)에 쓰러지고 -> 그 다음 "악..!".
        /// (n_w_in 첫 지문 박자의 던지기 throwto 는 뺐다: 대사보다 먼저 여기서 한다)
        /// </summary>
        static IEnumerator ArriveFromServer(Game g)
        {
            var p = g.Player;
            float floor = M("floor", (Vector2)p.transform.position).y;
            Vector2 server = M("server", new Vector2(2f, floor + 2.2f));
            Vector2 land = new Vector2(M("confront", (Vector2)p.transform.position).x, floor);
            Vector2 start = new Vector2(server.x + 0.7f, server.y - 0.9f);   // 서버 컴퓨터 앞
            p.Frozen = true;
            p.AnimOverride = p.View.HasState("Thrown") ? "Thrown" : "Hurt";
            p.Teleport(start);
            p.transform.position = start;
            ConfrontPeak = 0; ConfrontLandedAt = -1;
            g.UI.SetFade(1f);
            yield return g.UI.Fade(0f, 0.3f);
            // 서버에서 스파크
            Sfx.Play("sfx_gen_crackle", 1f); Sfx.Play("sfx_zap_shot", 0.9f, 0.8f);
            for (int i = 0; i < 24; i++) Fx.Spawn("Spark", server + Random.insideUnitCircle * 1.1f, false, 31, Random.Range(0.5f, 0.9f));
            Cutscene.Shake(0.12f, 0.3f);
            yield return Cutscene.Wait(0.25f);
            // 튕겨 나와 날아간다
            Sfx.Play("sfx_fall_whoosh", 0.9f);
            float dur = 0.8f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float u = t / dur;
                Vector2 q = Vector2.Lerp(start, land, u) + Vector2.up * Mathf.Sin(u * Mathf.PI) * 1.8f;
                p.transform.position = q;
                ConfrontPeak = Mathf.Max(ConfrontPeak, q.y - floor);
                if (p.View != null) p.View.transform.localRotation = Quaternion.Euler(0, 0, -360f * u);
                if (Random.value < 0.4f) Fx.Spawn("Spark", q + Vector2.up * 0.6f, false, 31, 0.4f);
                yield return null;
            }
            if (p.View != null) p.View.transform.localRotation = Quaternion.identity;
            p.transform.position = land;
            p.AnimOverride = p.View.HasState("Down") ? "Down" : "Hurt";
            Sfx.Play("sfx_land", 1f); Sfx.Play("sfx_hit_phys", 0.8f); Cutscene.Shake(0.18f, 0.35f);
            p.Frozen = false;   // 바닥 판정이 다시 돌도록 (조작은 ScriptControl 로 막혀 있다)
            yield return null; yield return null;
            ConfrontLandedAt = Time.time;
            yield return Cutscene.Wait(0.3f);
        }

        static IEnumerator ConfrontBody(Game g)
        {
            var p = g.Player;
            yield return Lock(g);
            yield return ArriveFromServer(g);
            ShowActor("raviel_inj", true);
            // 2026-11-26 플레이 메모 M44: 컴퓨터에서 빠져나와 던져지는 모습 (n_w_in 첫 박자), 라비엘을 찾는 말 뒤 카메라가 오른쪽으로 옮겨
            // 아우렐리우스가 라비엘의 목을 쥐고 있는 모습과 쓰러진 라크리모사를 보여 준다
            var aur = A("aurelius"); var rav = A("raviel_inj");
            if (aur != null && rav != null) { rav.transform.position = aur.transform.position + new Vector3(-0.9f, 1.1f, 0); rav.view.Play(rav.view.HasState("Hurt") ? "Hurt" : "Down"); }
            // 2026-11-26 플레이 메모 B18: 탈출 직후 바로 카메라를 옮기지 않는다. 루가 튀어나와 바닥에 쓰러지고 "라비는..?" 하고 찾은 뒤
            // 지문 박자(camto)에서 아우렐리우스 쪽으로 옮긴다. 라비엘은 떨어뜨릴 때 바닥까지 떨어져 쓰러진다 (drop)
            var rig0 = CameraRig.Main; if (rig0 != null) { rig0.Release(); rig0.Snap(); }
            yield return g.Say("n_w_in");
            GroundRaviel();
            var cam = CameraRig.Main; if (cam != null) cam.Release();
        }

        static void GroundRaviel()
        {
            var raviel = A("raviel_inj");
            if (raviel == null || raviel.view == null) return;
            Vector3 at = raviel.transform.position;
            raviel.transform.position = new Vector3(at.x, M("floor", Vector2.zero).y, at.z);
            raviel.view.transform.localRotation = Quaternion.identity;
            raviel.view.transform.localPosition = Vector3.zero;
            raviel.view.Play("Down");
        }

        static IEnumerator ResumeFinal(Game g)
        {
            var s = g.State;
            ShowActor("raviel_inj", true);
            GroundRaviel();
            int phase = s.Has("aur_phase_2_done") ? 3 : s.Has("aur_phase_1_done") ? 2 : 1;
            // 전하 모으기: 빈 슬롯이 없으면 전원선 이동 칸에 임시로 넣는다 (전투 뒤 되돌림)
            var sk = g.Player != null ? g.Player.Skills : null;
            if (sk != null && !s.D.skills.Contains("gather")) sk.Unlock("gather", false);
            if (!s.D.slots.Contains("gather"))
            {
                int slot = s.D.slots.IndexOf("wire"); if (slot < 0) slot = 3;
                s.SetVar("gather_swapped_" + slot, 1);
                s.D.slots[slot] = "gather";
            }
            ArenaGuard.Reset();
            var a = A("aurelius");
            if (a == null) yield break;
            var b = a.GetComponent<AureliusNotesBoss>(); if (b == null) b = a.gameObject.AddComponent<AureliusNotesBoss>();
            b.bossName = "아우렐리우스"; b.bodyHeight = 2.2f;
            b.floorY = M("floor", Vector2.zero).y;
            b.arenaMin = M("arena0", new Vector2(3, 0)).x; b.arenaMax = M("arena1", new Vector2(45, 0)).x;
            b.OnPhaseOne = () => g.RunEvent(PhaseOneEnd(g, b));
            b.OnPhaseTwo = () => g.RunEvent(PhaseTwoEnd(g, b));
            b.OnDefeated = () => g.RunEvent(FinalEnd(g));
            b.StartPhase(phase);
        }

        /// <summary>
        /// 1단계 끝: 한계 방출 3 "전기 맛 좀 봐라!" (전체 감전) -> 세 아이들 연출 (결정 4) -> "전투 방식을 바꾸겠습니다" -> UI 간섭 단계.
        /// </summary>
        static IEnumerator PhaseOneEnd(Game g, AureliusNotesBoss b)
        {
            yield return Cutscene.Play(g, "w_limit3", Phase1End(g), gg =>
            {
                var st = gg.State;
                st.ApplyLimitRelease(3);
                st.Set("aur_phase_1_done"); st.Set("w_kids_done");
                st.D.lu.hp = st.MaxHp("lu"); st.D.lu.charge = Mathf.Min(st.MaxCharge("lu"), 2);
                gg.SaveNow("w_phase2", false);
            });
            if (b != null) b.StartPhase(2);
        }

        static IEnumerator Phase1End(Game g)
        {
            yield return LimitBody(g, "n_w_limit3");
            yield return Cutscene.Wait(0.3f);
            // 세 아이들: 아우렐리우스 뒤에 베넬, 메이린, 라크리모사의 실루엣이 비친다 -> 2차 전투 (그들의 능력)
            yield return g.UI.Flash(Color.white, 0.7f * FlashK, 0.5f);
            var b = Object.FindAnyObjectByType<AureliusNotesBoss>();
            if (b != null) foreach (var who in new[] { "venelle", "meilin", "lacrimosa" }) b.ShowSilhouette(who);
            yield return g.Say("n_w_kids");
            Cutscene.Shake(0.1f, 0.5f);
        }

        /// <summary>2차 전투(세 아이들) 끝: "전투 방식을 바꾸겠습니다" -> 3차 UI 간섭.</summary>
        static IEnumerator PhaseTwoEnd(Game g, AureliusNotesBoss b)
        {
            yield return Cutscene.Play(g, "w_ui", Body(g, "n_w_ui"), gg => { gg.State.Set("aur_phase_2_done"); gg.SaveNow("w_phase3", false); });
            if (b != null) b.StartPhase(3);
        }

        public const float OutroFadeStart = 0.5f;
        public static float OutroMusicGain(float progress) => 1f - Mathf.InverseLerp(OutroFadeStart, 1f, progress);

        static IEnumerator FinalEnd(Game g)
        {
            yield return Cutscene.Play(g, "w_end", FinalEndBody(g), gg =>
            {
                var st = gg.State;
                st.Set("w_end_done"); st.Set("aurelius_dead");
                for (int i = 0; i < 4; i++) if (st.GetVar("gather_swapped_" + i) == 1) { st.D.slots[i] = st.D.skills.Contains("wire") ? "wire" : ""; st.SetVar("gather_swapped_" + i, 0); }
                ArenaGuard.Reset();
                if (Cutscene.LastSkipped)
                {
                    SoundDirector.I?.StopAllChannels(0.65f);
                    SoundDirector.I?.ClearFinalImpact();
                }
                ShowActor("aurelius", false);
                gg.SaveNow("w_end", false);
            });
            var audio = SoundDirector.I;
            bool outro = audio != null && !Cutscene.LastSkipped && audio.ChannelSound("bgm") == "bgm_aurelius_end";
            if (outro) audio.StopChannel("alarm", 2f);
            try
            {
                yield return EndingScreens.Credits(g, outro ? (System.Action<float>)(progress =>
                    audio.SetChannelScale("bgm", OutroMusicGain(progress))) : null);
            }
            finally
            {
                if (outro)
                {
                    audio.StopChannel("bgm", 0f);
                    audio.SetChannelScale("bgm", 1f);
                }
                audio?.ClearFinalImpact();
            }
            yield return g.LoadMap("M46", "start");
        }

        static IEnumerator FinalEndBody(Game g)
        {
            yield return Lock(g);
            var a = A("aurelius");
            if (a != null) a.view.Play(a.view.HasState("Ruined") ? "Ruined" : "Down");
            yield return g.Say("n_w_end");
            if (a == null) yield break;
            Fx.Spawn("Explosion", a.transform.position + Vector3.up, false, 31, 2.4f);
            if (!SoundDirector.FireIf("code:final_boom")) { Sfx.Play("sfx_discharge_big", 1f, 0.5f); Sfx.Play("sfx_debris", 1f, 0.5f); }
            var bank = SoundDirector.Bank;
            CameraRig.Main?.Shake(bank != null ? bank.finalShakeAmplitude : 0.85f, bank != null ? bank.finalShakeDuration : 1.6f,
                bank != null ? bank.finalShakeFrequency : 18f, bank != null ? bank.finalShakeFalloff : 1.7f);
            if (SoundDirector.Active) SoundDirector.I?.BeginFinalImpact();
            yield return g.UI.Flash(Color.white, 1f * FlashK, 0.8f);
            yield return g.UI.Fade(1f, 0.4f);
        }

        // ============================================================ X 콘크리트 아래 (M46)
        static IEnumerator Ending(Game g)
        {
            yield return Cutscene.Play(g, "x_end", EndingBody(g), gg => { gg.State.Set("x_done"); gg.State.Set("ending_seen"); gg.SaveNow("x_done", false); });
            yield return CrashEffect(g);
            g.ReturnToTitle();
        }

        static IEnumerator LuSparks(Game g)
        {
            while (g.Player != null)
            {
                Fx.Spawn("Spark", g.Player.Chest + new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(-0.3f, 0.6f)), Random.value < 0.5f, 31, Random.Range(0.4f, 0.8f));
                if (Random.value < 0.3f) Sfx.Play("sfx_spark_small", 0.35f, Random.Range(0.9f, 1.3f));
                yield return new WaitForSeconds(Random.Range(0.08f, 0.22f));
            }
        }

        static IEnumerator EndingBody(Game g)
        {
            var p = g.Player;
            yield return Lock(g);
            p.AnimOverride = p.View.HasState("Down") ? "Down" : "Hurt";
            g.UI.SetFade(1f);
            // 2026-11-26 플레이 메모 M46: 블랙아웃 시간 단축, 이때부터 루 몸에 스파크가 계속 튄다
            yield return Cutscene.Wait(0.4f);
            SoundDirector.Fire("code:m46_light");   // 2026-11-30 사운드 설정: 불빛을 내려는 시도 (약한 전기, 불타는 건물)
            for (int i = 0; i < 2; i++) { yield return g.UI.Fade(0.2f, 0.2f); yield return g.UI.Fade(0.9f, 0.15f); }
            yield return g.UI.Fade(0f, 0.4f);
            var sparks = g.StartCoroutine(LuSparks(g));
            yield return g.Say("n_x_wake");
            g.StopCoroutine(sparks);
            Fx.Spawn("Spark", p.Chest + Vector2.up * 0.8f, false, 31, 0.8f);
            Sfx.Play("sfx_charge_up", 1f, 0.5f);
            yield return Cutscene.Wait(0.8f);
            if (!SoundDirector.FireIf("code:m46_boom")) Sfx.Play("sfx_discharge_big", 1f, 0.4f);   // 2026-11-30 사운드 설정: 마지막 폭발 (건물 붕괴)
            yield return g.UI.Flash(Color.white, 1f * FlashK, 1.5f);
            g.UI.SetFade(1f);
        }

        /// <summary>게임 튕긴 효과: 실제로 프로그램을 끄지 않는다 (1.1절 해석). 화면 멈춤, 뒤틀림, 작품 안에서 그린 오류 창.</summary>
        static IEnumerator CrashEffect(Game g)
        {
            SoundDirector.Fire("code:crash");   // 2026-11-30 사운드 설정: 신호 없음 화면으로 바뀌면 소리를 끊고 신호 없음
            var e = g.Dialogue.Get("n_x_crash");
            string body = e != null && e.lines.Length > 0 ? string.Join("\n", System.Array.ConvertAll(e.lines, l => l.t)) : "";
            yield return Vfx.CrashWindow(g, "ElectricWorld", body);
        }
    }
}
