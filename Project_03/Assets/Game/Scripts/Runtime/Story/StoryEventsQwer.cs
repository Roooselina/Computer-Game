using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EW
{
    /// <summary>Story sequences for the opening, laboratory escape, and Venelle encounter.</summary>
    public static partial class StoryEvents
    {
        // ============================================================ 공통 연출 도우미
        /// <summary>의성어 글자 (화면 안 짧게 떠올랐다 사라짐). 소리를 못 듣는 환경에서도 사건이 읽히게.</summary>
        public static void Onoma(Game g, Vector2 world, string text, Color c, float time = 1.1f, int size = 14)
        {
            // Sound-effect captions are deliberately disabled. Audio and physical reactions carry the event.
            return;
        }

        static LineRenderer Line(Game g, Color c, float w, int order)
        {
            var go = new GameObject("FxLine");
            Cutscene.Temp(go);
            var lr = go.AddComponent<LineRenderer>();
            lr.material = g.Config.lineMaterial != null ? g.Config.lineMaterial : new Material(Shader.Find("Sprites/Default"));
            lr.startColor = lr.endColor = c; lr.startWidth = lr.endWidth = w; lr.sortingOrder = order; lr.useWorldSpace = true; lr.numCapVertices = 0;
            return lr;
        }

        static float FlashK => Mathf.Clamp(GameSettings.Flash, 0.25f, 1f);

        // ============================================================ 오프닝 A: 불타는 마을 (짧게)
        static IEnumerator Village2(Game g)
        {
            var ui = g.UI; var p = g.Player;
            ui.SetFade(1f);
            ui.LetterboxImmediate(18);
            p.ScriptControl = true;
            p.AnimOverride = "BackIdle";
            Vector2 lu = LuPos(g);
            // 루를 왼쪽 1/3 에 작게, 불타는 마을이 오른쪽으로 펼쳐진 넓은 구도 (확대 없음)
            float lift = CameraRig.IntroLift;
            Cutscene.CamSnap(new Vector2(lu.x + 5.2f, lu.y + lift));
            Cutscene.Parallel(g, Cutscene.Pan(new Vector2(lu.x + 6.6f, lu.y + lift), 6f, false));
            yield return ui.Fade(0f, 0.9f);
            yield return g.Say("op_v_2");
            p.AnimOverride = "BackLook";
            yield return Cutscene.Wait(0.35f);
            yield return g.Say("op_v_4");
            // 몸을 돌려 걷기 시작 — 걷는 장면은 2초 정도만 보여 주고 끊는다
            p.SetFacing(1);
            p.AnimOverride = "LimpIdle";
            yield return Cutscene.Wait(0.25f);
            Cutscene.Parallel(g, Cutscene.Pan(new Vector2(lu.x + 7.6f, lu.y + lift), 1.8f));
            yield return Cutscene.LuLimp(g, lu.x + 2.1f, 2.2f, 2.2f);
            p.SetFacing(-1); p.AnimOverride = "BackLook";
            yield return Cutscene.Wait(0.65f);
            yield return g.Say("op_v_no");
            p.AnimOverride = "Sad";
            yield return Cutscene.Wait(1.15f);
            p.SetFacing(1);
            yield return Cutscene.LuLimp(g, lu.x + 5.4f, 2.1f, 2.5f);
            // 편집 컷: 짧은 암전 → 집 문 앞 (같은 진행 방향, 문은 화면 오른쪽, 루는 왼쪽에서 들어옴)
            yield return ui.Fade(1f, 0.55f);
            Vector2 door = M("house_door", new Vector2(lu.x + 30, lu.y));
            p.Teleport(new Vector2(door.x - 2.0f, door.y));
            Cutscene.CamSnap(new Vector2(door.x - 0.6f, door.y + lift));
            yield return ui.Fade(0f, 0.55f);
            yield return Cutscene.LuLimp(g, door.x - 0.3f, 9f, 2.2f);
            Sfx.Play("sfx_metal_creak", 0.4f, 1.6f);
            yield return Cutscene.FadeSprite(p.View.sr, 0f, 0.35f);
            yield return ui.Fade(1f, 0.3f);
        }

        static void FinVillage2(Game g)
        {
            if (Cutscene.LastSkipped)
                SoundDirector.I?.StopNamedChannelSound("bgm", "bgm_intro");
            var war = Object.FindAnyObjectByType<MeteorShower>();
            if (war != null) { war.enabled = false; Object.Destroy(war.gameObject); }
            g.State.Set("op_village_done");
            g.UI.SetFade(1f);
            g.UI.LetterboxImmediate(0);
        }

        // ============================================================ 오프닝 B: 무너진 집 → 컴퓨터 → 전기화
        static IEnumerator House2(Game g)
        {
            var ui = g.UI; var p = g.Player;
            ui.SetFade(1f);
            p.ScriptControl = true;
            p.AnimOverride = "LimpIdle";
            p.SetFacing(1);
            Vector2 pc = M("pc", new Vector2(12.6f, 5));
            Vector2 lu = LuPos(g);
            // 컴퓨터를 오른쪽 1/3, 루는 왼쪽 — 시선 방향(오른쪽)에 여백. 집 바깥은 검정.
            Cutscene.CamSnap(new Vector2(pc.x - 3.0f, lu.y + 2.3f));
            yield return ui.Fade(0f, 0.4f);
            yield return Cutscene.LuLimp(g, pc.x - 1.25f, 9f, 3.0f);
            p.AnimOverride = "Sad";
            yield return g.Say("op_h_a");
            yield return g.Say("op_h_b");
            yield return g.Say("op_h_c");
            // 눈을 질끈 감는다
            p.AnimOverride = p.View.HasState("EyesClosed") ? "EyesClosed" : "Sad";
            Sfx.Play("sfx_heartbeat", 0.35f);
            yield return Cutscene.Wait(0.55f);
            yield return g.Say("op_h_d");
            yield return g.Say("op_h_return");
            yield return Cutscene.Wait(0.6f);
            // 부팅음 "위잉—"
            var pcm = Marker.Find("pc");
            var frames = pcm != null ? pcm.GetComponent<FrameSet>() : null;
            if (frames != null) frames.Show(1);
            Vector2 screen = M("pc_screen", pc + new Vector2(0, 0.8f));
            Vector2 touch = M("pc_touch", pc + new Vector2(-0.4f, 0.6f));
            Sfx.Play("sfx_pc_on", 0.9f);
            var gl = Cutscene.Glow(screen, 0.55f, new Color(0.5f, 0.75f, 1f, 0.0f));
            Cutscene.Temp(gl != null ? gl.gameObject : null);
            Cutscene.Parallel(g, Cutscene.FadeSprite(gl, 0.55f, 0.4f));
            yield return Cutscene.Wait(0.45f);
            p.AnimOverride = "ReachPC";
            yield return Cutscene.Wait(0.3f);
            if (frames != null) frames.Show(2);
            yield return Electrify(g, p, touch, screen, gl);
            if (frames != null) frames.Show(3);
            yield return ui.Fade(1f, 0.15f);
        }

        /// <summary>
        /// 전기화·흡입: ① 접촉 지점으로 작은 전기·입자가 모인다(짧은 충전) ② 윤곽이 빛나며 몸이 전기 신호로 갈라진다
        /// ③ 주변의 가는 빛줄기가 컴퓨터로 빨려 든다 ④ 실루엣이 방향성 잔상과 함께 화면 쪽으로 압축된다
        /// ⑤ "위이잉—팍! 촥!" 에 맞춰 마지막 전기 꼬리가 화면 안으로 사라진다. 무작위 파티클을 흩뿌리지 않고 모든 움직임이 한 점(화면)을 향한다.
        /// </summary>
        static IEnumerator Electrify(Game g, PlayerController p, Vector2 touch, Vector2 screen, SpriteRenderer screenGlow)
        {
            var view = p.View; var sr = view.sr;
            Vector2 body = (Vector2)p.transform.position + new Vector2(0, 0.85f);
            // ① 수렴 (0.55초)
            Sfx.Play("sfx_charge_up", 0.8f, 1.3f);
            var dots = new List<(LineRenderer lr, Vector2 from)>();
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI * 2 / 9f + 0.3f;
                var from = touch + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(0.9f, 1.4f);
                dots.Add((Line(g, new Color(0.7f, 0.95f, 1f, 0.9f), 0.05f, 46), from));
            }
            var tg = Cutscene.Glow(touch, 0.2f, new Color(0.8f, 0.95f, 1f, 0.9f), 45);
            Cutscene.Temp(tg != null ? tg.gameObject : null);
            for (float t = 0; t < 0.85f; t += Time.deltaTime)
            {
                float k = t / 0.85f; float e = k * k;
                foreach (var (lr, from) in dots)
                {
                    Vector2 head = Vector2.Lerp(from, touch, e), tail = Vector2.Lerp(from, touch, Mathf.Max(0, e - 0.25f));
                    lr.positionCount = 2; lr.SetPosition(0, tail); lr.SetPosition(1, head);
                }
                if (tg != null) tg.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.2f, k);
                yield return null;
            }
            foreach (var (lr, _) in dots) lr.enabled = false;
            // ② 윤곽이 빛나며 전기 신호로 분해 (0.3초)
            p.AnimOverride = view.HasState("Electrify") ? "Electrify" : "Connect";
            Sfx.Play("sfx_connect", 0.9f, 1.2f);
            var strips = new List<LineRenderer>();
            for (int i = 0; i < 7; i++) strips.Add(Line(g, new Color(0.85f, 0.97f, 1f, 0.95f), 0.04f, 47));
            var cage = Line(g,new Color(1f,0.35f,0.25f),0.045f,40);
            var tether = Line(g,new Color(0.5f,0.9f,1f),0.04f,41);
            for (float t = 0; t < 2.2f; t += Time.deltaTime)
            {
                float k = t / 2.2f;
                if(PixelScreen.I!=null)PixelScreen.I.SetSignalDistortion(k*0.85f);
                float dx=(GameInput.RawIsHeld(Act.Right)?1:0)-(GameInput.RawIsHeld(Act.Left)?1:0);
                float dy=(GameInput.RawIsHeld(Act.MenuUp)?1:0)-(GameInput.RawIsHeld(Act.Down)?1:0);
                p.transform.position+=new Vector3(dx,dy,0)*Mathf.Lerp(1.2f,0,k)*Time.deltaTime;
                sr.color = Color.Lerp(Color.white, new Color(0.7f, 0.95f, 1f, 1f), k);
                for (int i = 0; i < strips.Count; i++)
                {
                    float y = p.transform.position.y + 0.2f + i * 0.24f;
                    float half = 0.25f + 0.1f * Mathf.Sin(i * 1.7f);
                    var lr = strips[i]; lr.positionCount = 2;
                    float off = (i % 2 == 0 ? 1 : -1) * k * 0.15f;
                    lr.SetPosition(0, new Vector2(p.transform.position.x - half + off, y)); lr.SetPosition(1, new Vector2(p.transform.position.x + half + off, y));
                }
                yield return null;
            }
            // ③ 가는 빛줄기 흡입 + ④ 실루엣 압축·잔상 (0.38초, 빠르고 강하게)
            Sfx.Play("sfx_absorb", 1f, 1.1f);
            var threads = new List<(LineRenderer lr, Vector2 from)>();
            for (int i = 0; i < 6; i++)
            {
                Vector2 from = body + new Vector2(Random.Range(-2.6f, -0.6f), Random.Range(-0.6f, 1.6f));
                threads.Add((Line(g, new Color(0.6f, 0.9f, 1f, 0.75f), 0.025f, 45), from));
            }
            var vt = view.transform; Vector3 start = vt.position;
            float afterT = 0;
            for (float t = 0; t < 0.95f; t += Time.deltaTime)
            {
                float k = t / 0.95f; float e = k * k * k;
                vt.position = Vector3.Lerp(start, (Vector3)screen + Vector3.down * 0.4f, e);
                vt.localScale = Vector3.one;
                sr.enabled = k < 0.65f || (int)(k * 30) % 3 != 0;
                foreach (var lr in strips)
                {
                    var a = lr.GetPosition(0); var b = lr.GetPosition(1);
                    lr.SetPosition(0, Vector3.Lerp(a, (Vector3)screen, e * 0.3f)); lr.SetPosition(1, Vector3.Lerp(b, (Vector3)screen, e * 0.3f));
                }
                foreach (var (lr, from) in threads)
                {
                    Vector2 head = Vector2.Lerp(from, screen, e), tail = Vector2.Lerp(from, screen, Mathf.Max(0, e - 0.35f));
                    lr.positionCount = 2; lr.SetPosition(0, tail); lr.SetPosition(1, head);
                }
                afterT -= Time.deltaTime;
                if (afterT <= 0 && sr.sprite != null)
                {
                    afterT = 0.045f;
                    var ghost = new GameObject("Afterimage"); Cutscene.Temp(ghost);
                    ghost.transform.position = vt.position; ghost.transform.localScale = vt.localScale;
                    var gs = ghost.AddComponent<SpriteRenderer>(); gs.sprite = sr.sprite; gs.flipX = sr.flipX; gs.sortingOrder = 11;
                    gs.color = new Color(0.6f, 0.9f, 1f, 0.55f);
                    g.StartCoroutine(Cutscene.FadeSprite(gs, 0f, 0.22f));
                }
                yield return null;
            }
            // ⑤ 팍! 촥! — 마지막 전기 꼬리가 화면 안으로
            sr.enabled = true; view.SetVisible(false);
            vt.localPosition = Vector3.zero; vt.localScale = Vector3.one; sr.color = Color.white;
            foreach (var lr in strips) lr.enabled = false;
            foreach (var (lr, _) in threads) lr.enabled = false;
            var tail2 = Line(g, new Color(0.95f, 1f, 1f, 1f), 0.08f, 48);
            Sfx.Play("sfx_discharge_small", 1f, 1.4f);
            Cutscene.Shake(0.1f, 0.18f);
            for (float t = 0; t < 0.18f; t += Time.deltaTime)
            {
                float k = t / 0.18f;
                tail2.positionCount = 2; tail2.SetPosition(0, Vector2.Lerp(body, screen, 0.4f + k * 0.6f)); tail2.SetPosition(1, screen);
                if (screenGlow != null) screenGlow.transform.localScale = Vector3.one * Mathf.Lerp(1f, 2.2f, k);
                yield return null;
            }
            tail2.enabled = false;
            yield return g.UI.Flash(new Color(0.85f, 0.95f, 1f), 0.45f * FlashK, 0.35f);
            yield return Cutscene.Wait(0.5f);
        }

        static void FinHouse2(Game g)
        {
            g.State.Set("op_house_done");
            if (g.Player != null) { g.Player.View.transform.localPosition = Vector3.zero; g.Player.View.RestoreVisualScale(); }
            g.UI.SetFade(1f);
        }

        // ============================================================ 오프닝 C: 컴퓨터 안 — 착지 뒤 바로 조작
        static IEnumerator DesktopLand(Game g)
        {
            var ui = g.UI; var p = g.Player;
            p.ScriptControl = true;
            Vector2 land = LuPos(g);
            p.Teleport(land + new Vector2(1f, 3.5f));
            p.Frozen = true; p.AnimOverride = "Jump";
            ui.SetFade(0f);
            Sfx.Play("sfx_connect",0.65f);
            yield return Cutscene.Wait(0.7f);
            yield return g.Say("op_d_1");
            p.AnimOverride = "GetUp";
            yield return Cutscene.Wait(0.4f);
            p.AnimOverride = "LookAround";
            yield return Cutscene.Wait(0.5f);
        }

        static void FinDesktopLand(Game g)
        {
            var s = g.State;
            s.Set("op_desktop_land");
            g.UI.SetFade(0f);
            if (g.Player != null && !g.Player.Grounded) g.Player.Teleport(Marker.Pos("land", new Vector2(5.5f, 1f)));
            g.MonologueId("op_d_2");
            g.UI.hud.SetGoal("인터넷과 안내서를 확인하자");   // 조작 키 설명은 쓰지 않는다 (플레이 메모 1-C)
            g.Checkpoint("pc_land");
        }

        static IEnumerator PcInternet(Game g)
        {
            g.State.Set("pc_internet_checked");
            var p = g.Player;
            if (!SoundDirector.FireIf("code:desktop_icon")) Sfx.Play("sfx_pc_beep",0.7f,0.7f);   // 2026-11-30 사운드 설정: 루가 아이콘 만질 때
            Fx.Spawn("Spark",p.Chest,false,30,0.5f);
            p.Teleport((Vector2)p.transform.position + Vector2.left * 0.32f);
            yield return g.Say("pc_internet_denied");
            if (g.State.Has("pc_guide_read"))
            {
                g.UI.hud.SetGoal("안내서를 닫으면 감지 사건이 시작된다");
            }
        }

        static IEnumerator PcGuide(Game g)
        {
            SoundDirector.Fire("code:desktop_icon");
            yield return GuideBook.Run(g);
            g.SaveNow("pc_guide",false);
            if (g.State.Has("pc_internet_checked"))
            {
                yield return Cutscene.Play(g,"op_transfer",Transfer(g),FinTransfer);
                yield return g.LoadMap("C01","tank");
            }
            else g.UI.hud.SetGoal("인터넷 아이콘을 확인한 뒤 안내서를 다시 닫아 보자");
        }

        static IEnumerator PcLog(Game g, bool exit)
        {
            SoundDirector.Fire("code:desktop_icon");
            if (!g.State.Has("pc_guide_read")) { yield return g.Say("pc_log_early"); yield break; }
            yield return g.Say(exit ? "pc_exit" : "pc_log");
            g.UI.hud.SetHint(""); g.UI.hud.SetGoal("");
            yield return Cutscene.Play(g, "op_transfer", Transfer(g), FinTransfer);
            yield return g.LoadMap("C01", "tank");
        }

        // ============================================================ 감지·강제 전송 (작중 단말 연출 — 실제 셸 명령 없음)
        static IEnumerator Transfer(Game g)
        {
            var ui = g.UI; var p = g.Player;
            p.ScriptControl = true; p.AnimOverride = "Idle";
            // 1) 작은 시스템 알림 (오른쪽 아래)
            var note = new SystemWindow(ui.Root, "알림", new Vector2(206, -118), new Vector2(180, 44));
            Cutscene.Temp(note.root.gameObject);
            note.Style(new Color(0.25f, 0.4f, 0.62f), new Color(0.1f, 0.13f, 0.2f, 0.96f), new Color(0.85f, 0.9f, 1f));
            note.SetBody("이상 접속이 감지되었습니다.");
            Sfx.Play("sfx_window_pop", 0.8f);
            yield return note.Pop(true);
            p.SetFacing(1); p.AnimOverride = "LookAround";
            yield return Cutscene.Wait(0.55f);
            // 2) 터미널 창: 빠른 로그 (대부분은 속도감, 중요한 3줄만 잠깐 강조)
            Object.Destroy(note.root.gameObject);
            var term = new TerminalWindow(ui.Root);
            Cutscene.Temp(term.root.gameObject);
            Sfx.Play("sfx_pc_beep", 0.6f, 1.3f);
            string[] fast =
            {
                "> attach session  remote://7동/retrieval", "  handshake ............ ok", "  route table .......... 14 hops",
                "> scan local bus", "  device: display ok  input ok  power ok",
                "> scan bio-electric signature",
                "!대상 식별: E-D05-47 (전기 반응 생체 1)",
                "  match 0.993  last seen: 격리 실험동", "> lock session",
                "!세션 고정 — 입력 권한 회수 / 연결 끊기 차단",
                "  input .......... revoked", "  disconnect ..... denied", "> prepare transfer  target: 7동 실험 통 3",
                "  buffer ......... 64%", "  buffer ......... 100%",
                "!강제 전송 준비 완료 — 단말 → 제7연구동 실험 통 3",
            };
            for (int index = 0; index < fast.Length; index++)
            {
                string line = fast[index];
                bool key = line.StartsWith("!");
                term.Add(key ? line.Substring(1) : line, key);
                Sfx.Play("sfx_text", 0.25f, 1.6f);
                if (key)
                {
                    Sfx.Play("sfx_pc_beep", 0.6f, 0.9f);
                    if (line.Contains("대상")) p.AnimOverride = "Fear";
                    if (index == 6)
                    {
                        yield return Cutscene.Wait(0.160f);
                        if (!SoundDirector.FireIf("code:pc_send")) Sfx.Play("sfx_transfer", 1f);
                    }
                    yield return Cutscene.Wait(index == 6 ? 0.390f : 0.55f);
                }
                else yield return Cutscene.Wait(0.045f);
            }
            // 3) 붉은 경고창: 입력 권한 차단
            Sfx.Play("sfx_alarm", 0.8f);
            var warn = new SystemWindow(ui.Root, "경고", new Vector2(140, -90), new Vector2(240, 70));
            Cutscene.Temp(warn.root.gameObject);
            warn.SetBody("입력 권한이 차단되었습니다.\n강제 전송을 시작합니다.");
            yield return warn.Pop(true);
            // 4) 창과 루가 흔들리며 압축된다 (붙잡혀 끌려가는 느낌)
            var vt = p.View.transform;
            Vector3 basePos = vt.localPosition;
            Vector2 wBase = warn.root.anchoredPosition, tBase = term.root.anchoredPosition;
            var cage = Line(g,new Color(1f,0.35f,0.25f),0.045f,40);
            var tether = Line(g,new Color(0.5f,0.9f,1f),0.04f,41);
            for (float t = 0; t < 2.2f; t += Time.deltaTime)
            {
                float k = t / 2.2f;
                float j = (1 - k * 0.3f) * 3f * GameSettings.Shake;
                warn.root.anchoredPosition = wBase + new Vector2(Random.Range(-j, j), Random.Range(-j, j));
                term.root.anchoredPosition = tBase + new Vector2(Random.Range(-j, j), Random.Range(-j, j));
                warn.SetProgress(k);
                vt.localPosition = basePos + new Vector3(Random.Range(-0.06f, 0.06f) * GameSettings.Shake, 0, 0);
                vt.localScale = Vector3.one;
                float radius = Mathf.Lerp(2.8f,0.65f,k);
                Vector2 center = p.Chest;
                cage.positionCount = 5;
                cage.SetPosition(0, center + new Vector2(-radius,-radius)); cage.SetPosition(1,center + new Vector2(-radius,radius));
                cage.SetPosition(2,center + new Vector2(radius,radius)); cage.SetPosition(3,center + new Vector2(radius,-radius)); cage.SetPosition(4,cage.GetPosition(0));
                tether.positionCount = 9;
                for(int jx=0;jx<9;jx++) tether.SetPosition(jx, center + new Vector2((jx-4)*0.35f,Mathf.Sin(jx*1.8f+t*32)*0.45f*(0.3f+k)));
                p.View.sr.enabled = k < 0.65f || (int)(t*18)%3 != 0;
                p.View.sr.color = Color.Lerp(Color.white, new Color(1f, 0.6f, 0.6f), k);
                yield return null;
            }
            ReactionParticles.Emit(p.Chest,1,false,48,1.1f);
            p.View.sr.enabled = true; p.View.SetVisible(false);
            vt.localPosition = Vector3.zero; vt.localScale = Vector3.one; p.View.sr.color = Color.white;
            // 5) 짧은 흰 섬광 한 번 + 충격음 (섬광 줄이기 설정이면 옅게, 대신 글자로 사건을 알린다)
            Sfx.Play("sfx_discharge_big", 0.9f, 1.3f);
            Cutscene.Shake(0.18f, 0.25f);
            if (FlashK < 0.6f) term.Add("[전송됨]", true);
            yield return ui.Flash(Color.white, 0.95f * FlashK, 0.18f);
            yield return ui.Fade(1f, 0.12f);
            yield return Cutscene.Wait(0.25f);
        }

        static void FinTransfer(Game g)
        {
            g.State.Set("op_desktop_done");
            if (g.Player != null) { g.Player.View.transform.localPosition = Vector3.zero; g.Player.View.RestoreVisualScale(); }
            g.UI.SetFade(1f);
        }

        // ============================================================ B 실험실: 연구원 → 제압 장치 → "오지마..!" → 방전 → 쓰러짐 → 깨어남 → 경보 → 문으로
        /// <summary>
        /// Notes B. 통 안에 떨어진 루 → 유리 뒤 연구원 "왔다!" → 문 열림 → 다가와 말을 건다 → 제압 장치 → 방전 →
        /// 잠시 쓰러짐 → 일어나 둘러봄 → 경보와 붉은 빛, 생포 메시지 → 조작 (문까지 비틀대며 간다).
        /// 구도와 소품 배치(sk_07)는 단계 4 에서 맞춘다.
        /// </summary>
        static IEnumerator LabScene(Game g)
        {
            var ui = g.UI; var p = g.Player; var s = g.State;
            p.ScriptControl = true;
            Vector2 tank = M("tank", LuPos(g));
            Vector2 door = M("door", tank + new Vector2(15, 0));
            Cutscene.CamSnap(new Vector2(tank.x + 2.2f, tank.y + 2.3f));
            p.Teleport(tank + new Vector2(0, 2.0f));
            p.SetFacing(1);
            p.AnimOverride = "Fall";
            ui.SetFade(0f);
            Cutscene.Parallel(g, ui.Flash(new Color(0.8f, 0.95f, 1f), 0.8f * FlashK, 0.35f));
            Sfx.Play("sfx_fall_whoosh", 0.6f, 1.2f);
            for (float t = 0; t < 1.2f && !(p.Grounded && t > 0.08f); t += Time.deltaTime) yield return null;
            p.AnimOverride = p.View.HasState("TankCrouch") ? "TankCrouch" : "Crouch";
            Sfx.Play("sfx_land", 1f); Sfx.Play("sfx_glass_knock", 0.4f, 0.7f);
            Cutscene.Shake(0.06f, 0.15f);
            yield return Cutscene.Wait(0.6f);
            // 유리 뒤에서 기다리던 연구원들: "왔다!" 하고 사라짐 → 위잉, 문 열림
            yield return g.Say("n_b_arrive");
            var doorObj = Marker.Find("door");
            var df = doorObj != null ? doorObj.GetComponent<FrameSet>() : null;
            // 2026-11-30 사운드 설정: "3. 문 열리는 소리" 를 내고, 그 소리가 끝날 무렵(최대 1.5초) 연구원들이 들어온다
            if (SoundDirector.FireIf("code:c01_door")) yield return Cutscene.Wait(Mathf.Min(SoundDirector.Bank.labDoorMaxWait, SoundDirector.CueSeconds("code:c01_door")));
            else Sfx.Play("sfx_door_slide", 0.8f, 1.2f);
            if (df != null) df.Show(1);
            s.Set("op_r_in");
            yield return null;
            var r1 = A("r1"); var r2 = A("r2");
            Vector2 r1Near = M("r1_near", tank + new Vector2(2.6f, 0)), r2Near = M("r2_near", tank + new Vector2(3.8f, 0));
            if (r1 != null) r1.transform.position = door;
            if (r2 != null) r2.transform.position = door + new Vector2(0.7f, 0);
            Cutscene.Parallel(g, Cutscene.Walk(r1, r1Near.x + 0.4f, 3.4f));
            Cutscene.Parallel(g, Cutscene.Walk(r2, r2Near.x, 3.1f));
            yield return LabGlassResistance(p, tank, 3);
            for (float t = 0; t < 2.5f && r1 != null && Mathf.Abs(r1.transform.position.x - (r1Near.x + 0.4f)) > 0.05f; t += Time.deltaTime) yield return null;
            if (r1 != null) { r1.view.Face(-1); r1.view.Play("Talk"); }
            if (r2 != null) { r2.view.Face(-1); r2.view.Play("BatonOut", true); Sfx.Play("sfx_baton_on", 0.9f); }
            p.AnimOverride = "TankCrouch";
            yield return g.Say("n_b_talk", beforeLine: index =>
                index == 8 ? LabGlassResistance(p, tank, 2) :
                index == 9 ? LabPainOnset(p) : null);
            // ==== 방전
            if (AudioManager.I != null) AudioManager.I.PlayAmbience(null, 0.2f);
            p.AnimOverride = "TankCower";
            Cutscene.Parallel(g, LabDischarge(g, tank));
            SoundDirector.Fire("code:c01_discharge");   // 2026-11-30 사운드 설정: 전기 응축 시작 (음원 "3. 전기 대폭발 소리" 없음)
            Sfx.Play("sfx_charge_up", 1f);
            var luGlow = Cutscene.Glow(p.transform.position + Vector3.up * 0.8f, 0.5f, new Color(1f, 0.95f, 0.6f, 0f));
            Cutscene.Temp(luGlow != null ? luGlow.gameObject : null);
            for (float t = 0; t < 0.8f; t += Time.deltaTime)
            {
                float k = t / 0.8f;
                if (luGlow != null) { luGlow.color = new Color(1f, 0.95f, 0.6f, k * 0.85f); luGlow.transform.localScale = Vector3.one * Mathf.Lerp(0.9f, 2.0f, k); }
                if (t > 0.5f) Cutscene.Shake(0.03f, 0.08f);
                yield return null;
            }
            yield return Cutscene.HitStop(0.14f);
            Sfx.Play("sfx_discharge_big", 1f);
            Cutscene.Parallel(g, ui.Flash(new Color(1f, 1f, 0.85f), 0.6f * FlashK, 0.4f));
            Cutscene.Shake(0.35f, 0.7f);
            p.AnimOverride = "Discharge";
            Fx.Spawn("Explosion", p.transform.position + Vector3.up * 0.9f, false, 42, 3f);
            s.Set("c1_tank_broken");
            Sfx.Play("sfx_glass_break", 1f);
            yield return null;
            Vector2 r1Down = M("r1_down", tank + new Vector2(5.5f, 0)), r2Down = M("r2_down", tank + new Vector2(7.2f, 0));
            if (r1 != null) { r1.view.Play("Hurt", true); Cutscene.Parallel(g, Cutscene.Arc(r1.transform, r1Down, 0.8f, 0.45f)); }
            if (r2 != null) { r2.view.Play("Hurt", true); Cutscene.Parallel(g, Cutscene.Arc(r2.transform, r2Down, 0.9f, 0.5f)); }
            foreach (var d in Marker.Prefix("debris"))
            {
                var t = d.transform; Vector3 final = t.position;
                t.position = final + Vector3.up * 5f;
                Cutscene.Parallel(g, DropDebris(t, final, Random.Range(0.15f, 0.4f)));
            }
            yield return Cutscene.Wait(0.8f);
            Sfx.Play("sfx_power_down", 1f);
            s.Set("c1_researchers_down");
            if (df != null) df.Show(2);
            if (luGlow != null) Cutscene.Parallel(g, Cutscene.FadeSprite(luGlow, 0f, 0.8f));
            // 잠시 쓰러짐 → 윽... (파지직) → 젠장... 머리가....
            p.AnimOverride = p.View.HasState("Down") ? "Down" : "Hurt";
            yield return ui.Fade(0.85f, 0.6f);
            yield return Cutscene.Wait(0.8f);
            yield return ui.Fade(0f, 0.6f);
            Fx.Spawn("Spark", p.transform.position + Vector3.up * 0.68f, false, 31, 0.7f);
            p.AnimOverride = "PainCrouch";
            p.View.PlayHeld("PainCrouch");
            yield return Cutscene.Wait(0.4f);
            yield return g.Say("n_b_wake", false, beforeLine: index => LabWakePose(p, index));
            p.AnimOverride = "LookAround";
            Vector2 bed = M("bed", tank + new Vector2(-20f, 0));
            yield return Cutscene.Pan(new Vector2(bed.x + 5.5f, bed.y + 2.3f), 0.85f);
            yield return Cutscene.Pan(new Vector2(door.x - 4.5f, door.y + 2.3f), 1.0f);
            yield return Cutscene.Pan(new Vector2(tank.x + 2.5f, tank.y + 2.0f), 0.6f);
            g.UI.dialogue.Show(false);
            // 경보: 왜애애앵, 붉은 빛, 깨진 모니터에 생포 메시지
            for (int i = 1; i <= 4; i++) s.Set("lab_power_" + i);
            s.Set("lab_power");
            s.Set(Facility.AlarmFlag);
            SoundDirector.Fire("code:c01_alarm");   // 2026-11-30 사운드 설정: 경고등 빨간불
            Sfx.Play("sfx_alarm", 0.9f);
            if (AudioManager.I != null) AudioManager.I.PlayAmbience("amb_lab_alarm", 0.8f);
            Cutscene.Parallel(g, ui.Flash(new Color(1f, 0.15f, 0.1f), 0.25f * FlashK, 0.5f));
            for (int beat = 0; beat < 2; beat++)
            {
                p.AnimOverride = "PainRise";
                p.View.PlayHeld("PainRise");
                yield return Cutscene.Wait(0.23f);
                p.AnimOverride = "PainCrouch";
                yield return Cutscene.Wait(0.47f + beat * 0.1f);
                p.AnimOverride = "PainRise";
                p.View.PlayHeld("PainRise");
                yield return Cutscene.Wait(0.32f);
            }
            yield return g.Say("lab_broadcast");
        }
        static IEnumerator LabWakePose(PlayerController player, int lineIndex)
        {
            string pose = lineIndex < 2 ? "PainCrouch" : lineIndex == 2 ? "PainRise" : "LookAround";
            player.AnimOverride = pose;
            if (pose == "LookAround") player.View.Play(pose);
            else player.View.PlayHeld(pose);
            yield return null;
        }

        static IEnumerator LabGlassResistance(PlayerController player, Vector2 tank, int hits)
        {
            player.SetFacing(1);
            for (int i = 0; i < hits; i++)
            {
                player.AnimOverride = "TankCrouch";
                yield return Cutscene.Wait(i == 0 ? 0.21f : 0.10f);
                player.AnimOverride = "TankStruggle";
                player.View.Play("TankStruggle", true);
                yield return Cutscene.Wait(1f / 7f);
                player.View.PlayHeld("TankStruggle");
                Sfx.Play("sfx_glass_knock", 0.48f + 0.09f * i, 0.98f - 0.06f * i);
                Cutscene.Shake(0.035f + 0.008f * i, 0.13f);
                Vector2 rim = new Vector2(tank.x + 0.60f, player.transform.position.y + 0.92f);
                var reflection = Cutscene.Glow(rim, 0.28f, new Color(0.62f, 0.9f, 1f, 0.44f), 22);
                yield return Cutscene.Wait(0.11f);
                if (reflection != null) Object.Destroy(reflection.gameObject);
            }
        }

        static IEnumerator LabPainOnset(PlayerController player)
        {
            player.AnimOverride = "PainRise";
            yield return Cutscene.Wait(0.18f);
            player.AnimOverride = "PainCrouch";
            yield return Cutscene.Wait(0.36f);
        }

        static IEnumerator LabDischarge(Game g, Vector2 tank)
        {
            var arcs = new List<LineRenderer>();
            for(int i=0;i<8;i++) arcs.Add(Line(g,new Color(0.65f,0.88f,1f,0.9f),i<3?0.065f:0.035f,33));
            for(float t=0;t<3.4f;t+=Time.deltaTime)
            {
                float reach = t<0.85f ? Mathf.Lerp(0.4f,1.4f,t/0.85f) : t<1.7f ? 6f : Mathf.Lerp(4f,0.3f,(t-1.7f)/1.7f);
                for(int i=0;i<arcs.Count;i++)
                {
                    var lr=arcs[i]; lr.positionCount=9;
                    Vector2 origin=tank+Vector2.up*0.9f;
                    Vector2 end=origin+new Vector2(Mathf.Cos(i*Mathf.PI/4)*reach,Mathf.Sin(i*Mathf.PI/4)*reach*0.55f);
                    for(int j=0;j<9;j++) lr.SetPosition(j,Vector2.Lerp(origin,end,j/8f)+(j==0||j==8?Vector2.zero:Random.insideUnitCircle*0.22f));
                    lr.enabled=t<1.8f || (int)(t*12+i)%4==0;
                }
                yield return null;
            }
            foreach(var lr in arcs) if(lr!=null) lr.enabled=false;
        }

        static void FinLabScene(Game g)
        {
            var s = g.State;
            foreach (var f in new[] { "op_r_in", "c1_tank_broken", "c1_researchers_down", "op_tank_done", "lab_woke", "lab_realized", "lab_power" }) s.Set(f);
            for (int i = 1; i <= 4; i++) s.Set("lab_power_" + i);
            s.Set(Facility.AlarmFlag);
            GameState.AddUnique(s.D.dialogueSeen, "lab_broadcast");
            // 루의 옷 주머니에 있던 초콜릿 (3장 상자 장면과 관제실 008 선택에 쓴다)
            if (s.Once("got_pocket_chocolate")) s.AddItem("chocolate", 2);   // 2026-11-26 플레이 메모 C01: 혼잣말 "초콜릿 아직 있네" 삭제
            var door = Marker.Find("door");
            var df = door != null ? door.GetComponent<FrameSet>() : null;
            if (df != null) df.Show(2);
            foreach (var d in Marker.Prefix("debris")) d.GetComponent<DebrisHome>()?.Home();
            ActorSpawn.ApplyDownAll();
            var p = g.Player;
            if (p != null)
            {
                Vector2 tank = Marker.Pos("tank", p.transform.position);
                if (Mathf.Abs(p.transform.position.x - tank.x) > 2.5f) p.Teleport(tank);
                p.SetFacing(1);
            }
            if (AudioManager.I != null) AudioManager.I.PlayAmbience("amb_lab_alarm", 0.5f);
            g.UI.SetFade(0f);
            g.Checkpoint("c1_escape");
        }

        // ============================================================ 전원선 이동 (R) — 동행 중 첫 장면
        public static IEnumerator WireTravel(Game g, PowerLine line)
        {
            var s = g.State; var p = g.Player;
            var comp = g.Companion;
            bool ally = comp != null && s.VenelleIsAlly;
            if (!ally) { yield return line.Travel(g, p.transform, p.View, true); yield break; }
            bool first = !s.Has("wire_duo_done");
            if (first)
            {
                bool skipped = false;
                yield return Cutscene.Play(g, "wire_duo_first", WireDuoA(g, comp), gg => { gg.State.Set("wire_duo_done"); skipped = Cutscene.LastSkipped; });
                line.carryCompanion = comp;
                if (!skipped) g.StartCoroutine(WireEnQuip(g, line));
                yield return line.Travel(g, p.transform, p.View, true);
                if (!skipped) yield return Cutscene.Play(g, "wire_duo_arrive", WireDuoB(g, comp), null);
            }
            else
            {
                // 이후: 짧은 손잡기 동작만 보이고 바로 이동 (같은 대화 반복 없음)
                Vector2 side = (Vector2)p.transform.position + Vector2.left * p.Facing * 0.7f;
                yield return comp.PullTo(side, 0.18f);
                p.AnimOverride = p.View.HasState("HoldHand") ? "HoldHand" : "Idle";
                yield return new WaitForSeconds(0.12f);
                p.AnimOverride = null;
                line.carryCompanion = comp;
                yield return line.Travel(g, p.transform, p.View, true);
            }
        }

        static IEnumerator WireDuoA(Game g, Companion comp)
        {
            var p = g.Player;
            p.ScriptControl = true; p.AnimOverride = "Idle";
            comp.View.Face(p.transform.position.x > comp.transform.position.x ? 1 : -1);
            yield return g.Say("w_first_1");
            yield return g.Say("w_first_2");
            // 루가 베넬의 손을 붙잡는다 (접촉 유지) → 둘이 함께 전기화
            Vector2 side = (Vector2)p.transform.position + Vector2.left * p.Facing * 0.7f;
            yield return comp.PullTo(side, 0.25f);
            p.AnimOverride = p.View.HasState("HoldHand") ? "HoldHand" : "Idle";
            Sfx.Play("sfx_connect", 0.8f, 1.2f);
            Fx.Spawn("Spark", (p.transform.position + comp.transform.position) / 2f + Vector3.up * 0.7f, false, 31, 0.6f);
            yield return Cutscene.Wait(0.3f);
        }

        static IEnumerator WireEnQuip(Game g, PowerLine line)
        {
            yield return new WaitForSeconds(0.35f);
            var mid = line.path != null && line.path.Length > 0 ? (Vector2)line.path[line.path.Length / 2] : (Vector2)line.transform.position + Vector2.up;
            g.UI.AddLog("베넬", "엥?!");
        }

        static IEnumerator WireDuoB(Game g, Companion comp)
        {
            var p = g.Player;
            p.ScriptControl = true; p.AnimOverride = "Idle";
            comp.View.Face(p.transform.position.x > comp.transform.position.x ? 1 : -1);
            yield return g.Say("w_first_4");
        }

        // ============================================================ C 격리 복도: 베넬 등장과 전투 (Notes C)
        static IEnumerator VenelleCorridor(Game g)
        {
            var s = g.State;
            s.D.chapterId = "ch1";
            if (s.Has("c3_boss_done")) yield break;
            if (!s.Has("c3_boss_intro"))
                yield return Cutscene.Play(g, "c3_boss_intro", VenelleIntro(g), FinVenelleIntro);
            // 검수 프리셋: 쓰러진 베넬 앞에서 바로 시작
            if (s.Has("v_downed_ready"))
            {
                s.Set("v_downed_ready", false);
                var b0 = Boss();
                if (b0 != null) { StartVenelleFight(g); yield return null; b0.ForceDown(); }
                yield break;
            }
            StartVenelleFight(g);
        }

        static VenelleBoss Boss() => Object.FindAnyObjectByType<VenelleBoss>();

        /// <summary>2026-11-26 플레이 메모 B2: 숨 고르기. 허리를 숙인 자세(LimpIdle)로 멈춰 어깨가 들썩인다 (그림을 위아래로 조금 늘였다 줄인다).</summary>
        public static IEnumerator Pant(Game g, float time)
        {
            var p = g.Player; if (p == null) yield break;
            p.AnimOverride = p.View.HasState("LimpIdle") ? "LimpIdle" : "Idle";
            var vt = p.View.transform; Vector3 s0 = vt.localScale;
            Sfx.Play("sfx_step_drag", 0.3f, 1.4f);
            for (float t = 0; t < time && p != null; t += Time.deltaTime)
            {
                float k = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3.2f));
                vt.localScale = new Vector3(s0.x, s0.y * (1f - 0.04f * k), s0.z);
                yield return null;
            }
            if (vt != null) vt.localScale = s0;
        }

        /// <summary>
        /// Notes C: 어두운 방, 루에게 초점 → "헉헉... 출구는 어딘거야.." → 쾅! 뒤 문이 닫힘 → 검은 실루엣 "쥐잡이 놀이" →
        /// 반대편 문이 열리고 실루엣이 걸어 나옴 → 핑거스냅, 뒷 문 쾅, 경고등 → 쾅! 루 앞에 떨어짐, 루 넘어짐 → 실루엣이 드러남 → 전투.
        /// 가림막이 유리 패널을 덮는 연출과 스케치 구도(sk_10, sk_13)는 단계 4.
        /// </summary>
        /// <summary>2026-11-27 플레이 메모 3차 2: 베넬 첫 만남에서 루가 걸어간 시작과 멈춘 위치 (테스트용).</summary>
        public static float IntroWalkStart, IntroWalkEnd = float.NaN;

        static IEnumerator VenelleIntro(Game g)
        {
            var p = g.Player; var v = A("venelle"); var s = g.State;
            p.ScriptControl = true;
            s.Set("c6_door_open");
            Vector2 enter = M("lu_enter", LuPos(g));
            Vector2 lean = M("lu_lean", enter + new Vector2(4.8f, 0));
            IntroWalkStart = enter.x; IntroWalkEnd = float.NaN;
            Vector2 vStart = M("venelle_start", enter + new Vector2(21f, 0));
            Vector2 vStop = M("venelle_stop", lean + new Vector2(8.4f, 0));
            Vector2 bdoor = M("back_door", enter + new Vector2(2.2f, 0));
            p.Teleport(enter);
            if (v != null) { v.transform.position = vStart; v.view.Face(-1); v.view.SetVisible(false); var sp = v.GetComponent<ActorSpawn>(); if (sp != null) sp.HideForCutscene = true; }
            Cutscene.CamSnap(new Vector2((bdoor.x + vStop.x) / 2f + 1.6f, lean.y + 2.2f));
            if (AudioManager.I != null) { AudioManager.I.PlayMusic(null, 1f); AudioManager.I.PlayAmbience("amb_lab_dark", 0.4f, 0.45f); }
            g.UI.SetFade(1f);
            yield return g.UI.Fade(0f, 0.4f);
            // 2026-11-26 플레이 메모 B2: 제자리걸음을 오래 하지 않고, 앞으로 걸어가다 멈춰 헉헉대며 숨을 고른다 (두 번)
            float seg = (lean.x - LuPos(g).x) / 2f;
            for (int i = 0; i < 2; i++)
            {
                yield return Cutscene.LuMove(g, LuPos(g).x + seg, 3.2f, "Walk", 2.5f);
                yield return Pant(g, i == 0 ? 0.9f : 0.7f);
            }
            IntroWalkEnd = LuPos(g).x;   // 테스트: 실제로 앞으로 걸었는지 (시작과 멈춘 위치의 차이)
            p.AnimOverride = p.View.HasState("WallLean") ? "WallLean" : "LimpIdle";
            p.SetFacing(1);
            yield return g.Say("n_c_in");
            // 쾅! 루 뒤의 문이 닫힘
            s.Set("c6_door_open", false);
            if (!SoundDirector.FireIf("code:c02_shake")) Sfx.Play("sfx_door_bang", 1f, 0.85f);   // 2026-11-30 사운드 설정: "뭐, 뭐야!" 전 흔들릴 때 문 열리는 소리
            Cutscene.Shake(0.1f, 0.2f);
            p.SetFacing(-1); p.AnimOverride = "Fear";
            yield return g.Say("n_c_bang");
            yield return Cutscene.LuMove(g, lean.x + 0.5f, 1.6f, "BackAway", 0.6f);
            yield return g.Say("n_c_sil");
            // 루가 반대편 복도를 봄 → 우우웅, 오른쪽 문 열림 → 실루엣이 걸어 나옴
            p.SetFacing(1);
            var entryDoor = Marker.Find("venelle_door");
            var entryFrames = entryDoor != null ? entryDoor.GetComponent<FrameSet>() : null;
            Sfx.Play("sfx_door_slide", 0.8f, 0.9f);
            if (entryFrames != null) entryFrames.Show(1);
            if (v != null) { var sp = v.GetComponent<ActorSpawn>(); if (sp != null) sp.HideForCutscene = false; v.view.SetVisible(true); v.view.sr.color = new Color(0.05f, 0.05f, 0.07f); }
            bool walking = v != null;
            if (v != null) Cutscene.Parallel(g, WalkVenelleSilhouette(g, v, vStop.x + 2.4f, () => walking = false));
            yield return g.Say("n_c_door");
            while (walking) yield return null;
            // 핑거스냅 → 뒷 문 쾅, 경고음과 빨간 경고등
            if (v != null) v.view.Play(v.view.HasState("Snap") ? "Snap" : "Idle", true);
            Sfx.Play("sfx_spark_small", 0.9f);
            if (entryFrames != null) entryFrames.Show(0);
            Sfx.Play("sfx_door_bang", 0.9f);
            Sfx.Play("sfx_alarm", 1f, 0.9f);
            s.Set(Facility.AlarmFlag);
            SoundDirector.Fire("code:c02_snap");   // 2026-11-30 사운드 설정: 베넬을 만나고 다시 경고등 소리
            Cutscene.Parallel(g, g.UI.Flash(new Color(1f, 0.15f, 0.1f), 0.22f * FlashK, 0.4f));
            yield return g.Say("n_c_snap");
            // 쾅! 루 바로 앞에 떨어짐, 루 넘어짐
            if (v != null)
            {
                Vector3 land = new Vector3(lean.x + 2.2f, v.transform.position.y, 0);
                v.view.Play(v.view.HasState("Leap") ? "Leap" : "Idle", true);
                SoundDirector.Fire("code:c02_venelle_jump");   // 2026-11-30 사운드 설정: 베넬 점프 (루 점프 소리)
                yield return Cutscene.Arc(v.transform, land, 3.2f, 0.55f);
                if (!SoundDirector.FireIf("code:c02_venelle_land")) Sfx.Play("sfx_land", 1f);
            }
            Cutscene.Shake(0.3f, 0.5f);
            p.AnimOverride = p.View.HasState("Down") ? "Down" : "Hurt";
            yield return Cutscene.Wait(0.5f);
            if (v != null) { v.view.sr.color = Color.white; v.view.Play(v.view.HasState("Laugh") ? "Laugh" : "Idle"); }
            yield return g.Say("n_c_land");
            p.AnimOverride = p.View.HasState("GetUp") ? "GetUp" : "Idle";
            yield return Cutscene.Wait(0.3f);
            if (v != null) v.view.Play(v.view.HasState("Windup") ? "Windup" : "Idle");
            p.AnimOverride = null;
        }

        static IEnumerator WalkVenelleSilhouette(Game g, Actor actor, float x, System.Action done)
        {
            bool stepping = false;
            try
            {
                if (Mathf.Abs(actor.transform.position.x - x) < 0.02f) yield break;
                stepping = true;
                Cutscene.Parallel(g, VenelleSilhouetteSteps(() => stepping));
                yield return Cutscene.Walk(actor, x, 1.8f, actor.view.HasState("TalkWalk") ? "TalkWalk" : "Walk", "Idle");
            }
            finally { stepping = false; SoundDirector.I?.StopChannel("heels", 0f); done(); }
        }

        static IEnumerator VenelleSilhouetteSteps(System.Func<bool> walking)
        {
            while (walking())
            {
                SoundDirector.I?.StopChannel("heels", 0f);
                SoundDirector.Fire("code:c02_heels");
                yield return Cutscene.Wait(1f / (3f * SceneWalk.Multiplier));
            }
        }

        static void FinVenelleIntro(Game g)
        {
            SoundDirector.I?.StopChannel("heels", 0f);
            var s = g.State;
            s.Set("c3_boss_intro");
            s.Set("c6_combat_locked", true);
            s.Set("c6_door_open", false);
            s.Set(Facility.AlarmFlag, false);
            var v = Actor.Find("venelle");
            var stop = Marker.Find("venelle_stop");
            if (v != null && stop != null)
            {
                var sp = v.GetComponent<ActorSpawn>(); if (sp != null) sp.HideForCutscene = false;
                v.transform.position = stop.transform.position; v.view.Face(-1); v.view.SetVisible(true); v.view.sr.color = Color.white;
            }
            var lean = Marker.Find("lu_lean");
            if (g.Player != null && lean != null) g.Player.Teleport((Vector2)lean.transform.position + Vector2.left * 0.45f);
            if (g.Player != null) g.Player.SetFacing(1);
            if (AudioManager.I != null) AudioManager.I.PlayMusic("bgm_tension", 0.8f, 0.8f);
        }

        static void StartVenelleFight(Game g)
        {
            var b = Boss();
            if (b == null) { Debug.LogError("[EW] 격리 복도에 VenelleBoss 가 없습니다"); return; }
            var s = g.State;
            var stop = Marker.Find("venelle_stop");
            if (stop != null && b.State == VenelleBoss.VState.Inactive) b.transform.position = stop.transform.position;
            if (AudioManager.I != null) { AudioManager.I.PlayAmbience("amb_lab_dark", 1f); if (AudioManager.I.CurrentMusic != "bgm_tension") AudioManager.I.PlayMusic("bgm_tension", 0.8f, 0.8f); }
            VenelleMind.InitIfNeeded();
            b.Activate();
            SoundDirector.Fire("code:venelle_fight_start");   // 2026-11-30 사운드 설정: 베넬 전투 ost, 경고등 끔
            g.StartCoroutine(VenelleGas(g, b));
            if (s.Once("cp_venelle_fight")) g.Checkpoint("venelle_fight");
        }

        /// <summary>Notes C: 시간이 지날수록 독성 가스가 기화해 화면이 초록색으로 (아주 약한 안개). 전투가 끝나면 걷힌다.</summary>
        static IEnumerator VenelleGas(Game g, VenelleBoss b)
        {
            float t = 0;
            while (b != null && b.Alive)
            {
                t += Hazard.Dt;
                Vfx.Tint(g, new Color(0.35f, 0.75f, 0.2f, Mathf.Clamp01(t / 120f) * 0.18f));
                yield return null;
            }
            Vfx.ClearTint();
        }

        /// <summary>잡혀 들어 올려진 채 짧은 대사 뒤 던진다 (옛 협상 선택지는 2026-11-25 삭제).</summary>
        public static IEnumerator VenelleGrabTalk(Game g, VenelleBoss b)
        {
            var s = g.State;
            yield return g.Say(s.Once("v_grab_talked") ? "v_grab_first" : "v_grab_again");
            yield return b.ThrowLu();
            g.Player.Skills?.CancelTargeting();
        }

        /// <summary>옛 전투 중 말 걸기 (삭제). VenelleTalk 컴포넌트는 쓰러진 뒤에만 열린다.</summary>
        public static IEnumerator VenelleTalk(Game g, VenelleBoss b) { yield break; }

        /// <summary>
        /// 쓰러진 베넬에게 다가가 J: 처치 / 살림 (기존 처치 루트 유지, REBUILD_PROMPT 3장).
        /// 처치: 쓰러져 움직이지 않는다 (시설이 회수해 7장 메이린전 직전에 다시 나타난다 - 결정 3-3). 상자 장면 없이 오른쪽 문으로.
        /// 살림: 루가 베넬을 끌고 방을 나가 상자 위에 앉힌다 (M15 상자 장면).
        /// </summary>
        public static IEnumerator VenelleDownedChoice(Game g, VenelleBoss b)
        {
            var s = g.State; var p = g.Player;
            if (s.Has("c3_boss_done")) yield break;
            SoundDirector.Fire("code:venelle_defeated");   // 2026-11-30 사운드 설정: 루 몸에서 전기 신호 (전기소리 1), 전투 ost 페이드아웃
            p.SetFacing(b.transform.position.x > p.transform.position.x ? 1 : -1);
            p.ScriptControl = true; p.AnimOverride = "Idle";
            yield return g.Say("v_down_1");
            yield return g.AskEx("v_down_ask", null, true);
            if (AudioManager.I != null) AudioManager.I.PlayMusic(null, 2f);
            if (g.LastChoice == 0)
            {
                yield return g.Say("v_kill");
                p.AnimOverride = "Discharge";
                Sfx.Play("sfx_discharge_big", 0.9f);
                Cutscene.Shake(0.2f, 0.4f);
                yield return g.UI.Flash(Color.white, 0.8f * FlashK, 0.3f);
                b.Deactivate();
                var v = A("venelle"); if (v != null) v.view.Play("Down", true);
                s.D.venelleState = "downed"; s.D.venelle.state = "incapacitated"; s.D.venelleDeathScene = "none";
                s.Set("c3_killed"); s.Set("c3_boss_done"); s.Set("c6_combat_locked", false); s.Set("c1_done"); s.Set("d_box_done");
                p.AnimOverride = "Idle";
                yield return g.Say("v_kill_after");
                p.ScriptControl = false; p.AnimOverride = null;
                g.Checkpoint("c1_after_kill");
                yield break;
            }
            yield return g.Say("v_spare");
            s.Set("venelle_spared");
            b.Stop();
            var va = A("venelle"); if (va != null) va.view.Play(va.view.HasState("Collapsed") ? "Collapsed" : "Down");
            yield return WalkWithInjuredVenelle(g, p, va);
            p.AnimOverride = null; p.ScriptControl = false;
            s.Set("c3_boss_done"); s.Set("c6_combat_locked", false); s.Set("d_to_box");
            g.Checkpoint("c1_after_spare");
            yield return g.LoadMap("M15", "box");
        }

        static IEnumerator WalkWithInjuredVenelle(Game g, PlayerController player, Actor venelle)
        {
            const float duration = 0.9f;
            const float walkSpeed = 1.3f;
            var frames = venelle != null ? CarriedFollow.LoadFrames() : null;

            player.SetFacing(1);
            player.AnimOverride = "Walk";
            venelle?.view?.Face(1);
            venelle?.view?.Play("Supported");
            SpriteRenderer duo = null;
            var luSprite = player.View?.sr;
            var venelleSprite = venelle?.view?.sr;
            bool luHidden = luSprite != null && luSprite.forceRenderingOff;
            bool venelleHidden = venelleSprite != null && venelleSprite.forceRenderingOff;
            try
            {
                if (frames != null && luSprite != null && venelleSprite != null)
                {
                    // Both characters share a frame so the supporting arm stays aligned.
                    var visual = new GameObject("LuSupportingVenelle");
                    visual.transform.SetParent(player.transform, false);
                    visual.transform.localPosition = Vector3.left * CarriedFollow.PairOffset;
                    duo = visual.AddComponent<SpriteRenderer>();
                    duo.sortingLayerID = luSprite.sortingLayerID;
                    duo.sortingOrder = Mathf.Max(luSprite.sortingOrder, venelleSprite.sortingOrder);
                    duo.sprite = frames[0];
                    luSprite.forceRenderingOff = true;
                    venelleSprite.forceRenderingOff = true;
                }
                Vector3 luStart = player.transform.position;
                Vector3 venelleStart = venelle != null ? venelle.transform.position : luStart;
                for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
                {
                    Vector3 offset = Vector3.right * (walkSpeed * Mathf.Min(duration, elapsed));
                    player.transform.position = luStart + offset;
                    if (venelle != null) venelle.transform.position = venelleStart + offset;
                    if (duo != null) duo.sprite = frames[(int)(elapsed * CarriedFollow.FrameRate) % frames.Length];
                    yield return null;
                }
                player.transform.position = luStart + Vector3.right * (walkSpeed * duration);
                if (venelle != null) venelle.transform.position = venelleStart + Vector3.right * (walkSpeed * duration);
                yield return g.UI.Fade(1f, 0.35f);
            }
            finally
            {
                if (duo != null) Object.Destroy(duo.gameObject);
                if (luSprite != null) luSprite.forceRenderingOff = luHidden;
                if (venelleSprite != null) venelleSprite.forceRenderingOff = venelleHidden;
            }
        }
    }

    /// <summary>작중 단말의 명령 프롬프트 같은 창 (연출 전용 — 실제 명령을 실행하지 않는다). 중요 줄은 노란색으로 강조.</summary>
    public class TerminalWindow
    {
        public readonly RectTransform root;
        readonly Text body;
        readonly List<string> lines = new List<string>();
        public TerminalWindow(Transform parent)
        {
            root = UIKit.Rect("Terminal", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UIKit.Place(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(140, 80), new Vector2(260, 150));
            UIKit.Solid(root, "Bg", new Color(0.03f, 0.04f, 0.05f, 0.96f));
            var bar = UIKit.Rect("Bar", root, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -13), Vector2.zero);
            UIKit.Solid(bar, "B", new Color(0.2f, 0.22f, 0.26f));
            var t = UIKit.Label(bar, "T", "retrieval.exe — 원격 세션", 8, TextAnchor.MiddleLeft, new Color(0.8f, 0.82f, 0.88f));
            t.rectTransform.offsetMin = new Vector2(5, 0);
            body = UIKit.Label(root, "Body", "", 9, TextAnchor.LowerLeft, new Color(0.6f, 0.85f, 0.65f));
            body.font = UIKit.Pixel; body.supportRichText = true;
            body.rectTransform.offsetMin = new Vector2(6, 4); body.rectTransform.offsetMax = new Vector2(-6, -16);
            body.verticalOverflow = VerticalWrapMode.Truncate;
            root.SetAsLastSibling();
        }

        public void Add(string line, bool key)
        {
            lines.Add(key ? "<color=#ffe680><b>" + line + "</b></color>" : line);
            if (lines.Count > 13) lines.RemoveAt(0);
            body.text = string.Join("\n", lines);
        }
    }
}
