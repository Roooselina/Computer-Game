using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-26 플레이 메모 1-B: 대사 데이터의 지문 줄(beat)을 대화창 대신 효과음, 모션, 화면 효과로 실행한다.
    /// 문법은 Tools/stage_directions.py 머리말과 같다. 맞는 모션이 없는 줄은 잠깐 쉬기만 한다.
    /// </summary>
    public static class StageBeat
    {
        /// <summary>지문 박자 하나. 대화창은 닫힌 채로 진행하고, 진행 키를 누르면 쉬는 시간을 줄인다.</summary>
        /// <summary>박자가 자기 움직임이 끝나기를 기다리는 최대 시간 (초).</summary>
        public const float ActWaitMax = 8f;

        static IEnumerator Track(IEnumerator co, int[] left)
        {
            left[0]++;
            try { yield return co; }
            finally { left[0]--; }
        }

        /// <summary>지금 진행 중인 박자 수 (조작 복귀 안전장치가 정상 잠금으로 본다).</summary>
        public static int Active { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active = 0; }

        public static IEnumerator Run(Game g, DLine l)
        {
            if (g.UI.dialogue.Open) g.UI.dialogue.Show(false);
            g.UI.portraits.HideAll();
            int ctx = GameInput.Push(InputCtx.Cutscene);   // 박자 동안 위험 요소는 멈춘다 (Hazard.Paused)
            var restore = new List<System.Action>();
            // 2026-11-28 6차 0번: 연출을 건너뛰면 (이 박자가 Dispose 되면) 이 박자가 시작한 움직임도 함께 멈춘다.
            // 예전에는 계속 돌아, 건너뛴 뒤 맵이 바뀌어 사라진 루를 만지며 예외가 났다
            var started = new List<(Coroutine c, IEnumerator e)>();
            bool completed = false;
            Active++;
            try
            {
                float time = l.beatTime > 0 ? l.beatTime : 0.9f;
                if (GameInput.AutoAdvance) time = Mathf.Min(time, 0.05f);
                var sfx = ParseSfx(l.sfx);
                if (l.shake > 0) Cutscene.Shake(l.shake, Mathf.Min(time, 0.6f));
                var running = new List<IEnumerator>();
                if (!string.IsNullOrEmpty(l.act))
                    foreach (var a in l.act.Split('|')) { var co = DoAct(g, a.Trim(), time, restore); if (co != null) running.Add(co); }
                var left = new int[1];
                foreach (var co in running) started.Add((g.StartCoroutine(Track(co, left)), co));
                float t = 0; int next = 0;
                while (t < time)
                {
                    // 효과음은 박자 시간 안에 고르게 나눠 낸다
                    while (next < sfx.Count && t >= time * next / Mathf.Max(1, sfx.Count)) { Sfx.Play(sfx[next], 0.8f); next++; }
                    if (t > 0.15f && GameInput.Down(Act.Interact, InputCtx.Cutscene)) { GameInput.Consume(Act.Interact); break; }
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                while (next < sfx.Count) { Sfx.Play(sfx[next], 0.8f); next++; }
                // 2026-11-27 플레이 메모 3차 8: 다음 대화창은 이 박자의 움직임(걷기, 던지기, 물러서기 등)이 다 끝난 뒤에 나온다 (최대 ActWaitMax 초)
                for (float w = 0; left[0] > 0 && w < ActWaitMax; w += Time.unscaledDeltaTime) yield return null;
                completed = true;
            }
            finally
            {
                if (!completed)
                    foreach (var s in started)
                    {
                        if (s.c != null && g != null) g.StopCoroutine(s.c);
                        try { (s.e as System.IDisposable)?.Dispose(); } catch (System.Exception ex) { Debug.LogException(ex); }
                    }
                foreach (var r in restore) r();
                GameInput.Pop(ctx);
                Active = Mathf.Max(0, Active - 1);
            }
        }

        /// <summary>"a,b x3" -> [a, b, b, b]</summary>
        static List<string> ParseSfx(string s)
        {
            var o = new List<string>();
            if (string.IsNullOrEmpty(s)) return o;
            foreach (var part in s.Split(','))
            {
                var p = part.Trim(); int n = 1;
                int x = p.LastIndexOf(" x");
                if (x > 0 && int.TryParse(p.Substring(x + 2), out int k)) { n = Mathf.Clamp(k, 1, 8); p = p.Substring(0, x).Trim(); }
                for (int i = 0; i < n; i++) o.Add(p);
            }
            return o;
        }

        /// <summary>대사 화자 id 와 씬 인물 id 가 다른 경우.</summary>
        static readonly Dictionary<string, string[]> Alias = new Dictionary<string, string[]>
        {
            { "researcher1", new[] { "r1" } }, { "researcher2", new[] { "r2" } },
            { "survivor", new[] { "tent_a", "tent_b", "tent_c", "sv_control", "sv1", "sv2" } },
        };

        static Transform Who(Game g, string id)
        {
            if (id == "lu") return g.Player != null ? g.Player.transform : null;
            var a = Actor.FindLike(id);
            if (a == null && Alias.TryGetValue(id, out var names)) foreach (var n in names) { a = Actor.FindLike(n); if (a != null) break; }
            if (a != null) return a.transform;
            if ((id == "venelle" || id == "raviel") && g.Companion != null) return g.Companion.transform;
            return null;
        }

        static IEnumerator DoAct(Game g, string a, float time, List<System.Action> restore)
        {
            var p = a.Split(':');
            switch (p[0])
            {
                case "flash": g.StartCoroutine(g.UI.FlashWhite(0.3f)); return null;
                case "alarm": return Alarm(g, time);
                case "fade": return FadeDip(g, time);
                case "anim":
                    {
                        if (p.Length < 3) return null;
                        if (p[1] == "lu" && g.Player != null)
                        {
                            var pl = g.Player; var prev = pl.AnimOverride;
                            if (!pl.View.HasState(p[2])) { Debug.Log("[EW] 지문 모션 없음: lu " + p[2]); return null; }
                            pl.AnimOverride = p[2];
                            restore.Add(() => { if (pl != null && pl.AnimOverride == p[2]) pl.AnimOverride = prev; });
                            return null;
                        }
                        var t = Who(g, p[1]); if (t == null) { Debug.Log("[EW] 지문 인물 없음: " + p[1]); return null; }
                        var ac = t.GetComponent<Actor>();
                        if (ac != null && ac.view != null && ac.view.HasState(p[2])) ac.view.Play(p[2]);
                        else Debug.Log("[EW] 지문 모션 없음: " + p[1] + " " + p[2]);
                        return null;
                    }
                case "hop": { var t = Who(g, p.Length > 1 ? p[1] : "lu"); return t != null ? Hop(t) : null; }
                case "face":
                    {
                        if (p.Length < 3) return null;
                        var t = Who(g, p[1]); var o = Who(g, p[2].TrimStart('>', '<'));
                        if (t == null || o == null) return null;
                        int dir = o.position.x >= t.position.x ? 1 : -1;
                        if (p[2].StartsWith("<")) dir = -dir;
                        Face(g, t, dir);
                        return null;
                    }
                case "move":
                    {
                        if (p.Length < 3) return null;
                        var t = Who(g, p[1]); if (t == null) return null;
                        float dx;
                        if (p.Length >= 4 && (p[2].StartsWith(">") || p[2].StartsWith("<")))
                        {
                            var o = Who(g, p[2].Substring(1)); if (o == null || !float.TryParse(p[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dx)) return null;
                            int dir = o.position.x >= t.position.x ? 1 : -1;
                            if (p[2].StartsWith("<")) dir = -dir;
                            dx *= dir;
                        }
                        else if (!float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dx)) return null;
                        return Move(g, t, dx, time, p.Length >= 4 && p[p.Length - 1] == "back");
                    }
                case "reveal":
                    {
                        if (p.Length < 4) return null;
                        var t = Who(g, p[1]); var o = Who(g, p[2].TrimStart('>', '<')); if (t == null || o == null) return null;
                        float.TryParse(p[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float dx);
                        return Reveal(g, t, o.position.x >= t.position.x ? dx : -dx, time);
                    }
                case "moveto":
                    {
                        if (p.Length < 3) return null;
                        var t = Who(g, p[1]); var mk = Marker.Find(p[2]); if (t == null || mk == null) return null;
                        return Move(g, t, mk.transform.position.x - t.position.x, time);
                    }
                case "throwto":
                    {
                        if (p.Length < 3) return null;
                        var t = Who(g, p[1]); var mk = Marker.Find(p[2]); if (t == null || mk == null) return null;
                        return Throw(g, t, mk.transform.position, time);
                    }
                case "lower":
                    {
                        if (p.Length < 3) return null;
                        float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float d);
                        var list = new List<Transform>();
                        foreach (var tr in Object.FindObjectsByType<Transform>()) if (tr.name == p[1]) list.Add(tr);
                        return Lower(list, d, time);
                    }
                case "accuse":
                    {
                        // accuse:누구:대상  검은 실루엣으로 앉아 있던 사람이 일어서 대상을 손가락질한다 (2026-11-26 플레이 메모 B6)
                        if (p.Length < 3) return null;
                        var t = Who(g, p[1]); var o = Who(g, p[2]); if (t == null || o == null) return null;
                        return Accuse(t, o, time);
                    }
                case "lacenter":
                    return StoryEvents.LacEnter(g, time);
                case "pinraviel":
                    return StoryEvents.PinRaviel(g, time);
                case "hurl":
                    {
                        // hurl:누구:대상  누구가 대상에게 뛰어들어 오른쪽(누구가 보는 쪽) 벽으로 집어던진다 (2026-11-26 플레이 메모 B17)
                        if (p.Length < 3) return null;
                        var t = Who(g, p[1]); var o = Who(g, p[2]); if (t == null || o == null) return null;
                        return Hurl(g, t, o, time);
                    }
                case "camto":
                    {
                        // camto:누구  카메라가 그 인물 쪽으로 천천히 옮겨 간다 (2026-11-26 플레이 메모 B18)
                        var t = Who(g, p.Length > 1 ? p[1] : "lu"); if (t == null) return null;
                        return Cutscene.Pan((Vector2)t.position + new Vector2(-1f, 2.8f), Mathf.Max(0.8f, time));
                    }
                case "drop":
                    {
                        // drop:누구  잡혀 들려 있던 인물이 바닥으로 떨어져 쓰러진다 (2026-11-26 플레이 메모 B18)
                        var t = Who(g, p.Length > 1 ? p[1] : "raviel"); if (t == null) return null;
                        return DropDown(g, t);
                    }
                case "struggle":
                    {
                        // struggle:누구  루가 그 인물의 손아귀에 들려 바둥댄다 (2026-11-26 플레이 메모 B14)
                        var t = Who(g, p.Length > 1 ? p[1] : "raviel"); if (t == null) return null;
                        return Struggle(g, t, time);
                    }
                case "wallthrow":
                    {
                        // wallthrow:누구  그 인물이 루를 바라보는 쪽 벽으로 던진다 (포물선, 벽에 부딪혀 미끄러져 쓰러짐)
                        var t = Who(g, p.Length > 1 ? p[1] : "raviel"); if (t == null) return null;
                        return WallThrow(g, t, time);
                    }
                case "meilindrop":
                    return MeilinDrop(g, time);
                case "shyin":
                    {
                        // shyin:누구:표시  보이지 않던 인물이 나타나 쭈뼛쭈뼛 (걷다 멈추다) 표시까지 걸어온다 (2026-11-26 플레이 메모 B7)
                        if (p.Length < 3) return null;
                        var t = Who(g, p[1]); var mk = Marker.Find(p[2]); if (t == null || mk == null) return null;
                        return ShyIn(t, mk.transform.position.x, time);
                    }
                case "murmur":
                    return Murmur(g, time);
                case "grabthrow":
                    {
                        // grabthrow:누구  2026-11-27 플레이 메모 3차 11: 루에게 뛰어가 멱살을 잡아 들어 올리고 오른쪽 벽으로 던진다. 벽에 부딪힌 루는 사라진다
                        var t = Who(g, p.Length > 1 ? p[1] : "venelle"); if (t == null) return null;
                        return GrabThrow(g, t, time);
                    }
                case "sticks":
                    // sticks  2026-11-27 플레이 메모 3차 6: 웅성거림과 물러섬이 끝난 뒤, 서 있는 텐트 사람들이 한 손에 막대(파이프)를 쥐고 든다
                    return Sticks(g, time);
                case "pipe":
                    {
                        // pipe:누구:표시  2026-11-27 5차 1번: 그 인물이 표시(파이프 입구)까지 걸어가 파이프 안으로 들어가며 사라진다 (Cutscene.WalkIntoPipe)
                        var t = Who(g, p.Length > 1 ? p[1] : "venelle"); if (t == null) return null;
                        var mk = Marker.Find(p.Length > 2 ? p[2] : "pipe_left"); var ac = t.GetComponent<Actor>();
                        if (mk == null || ac == null) return null;
                        return Cutscene.WalkIntoPipe(g, ac, mk.transform.position.x, 2.8f);
                    }
                case "leave":
                    {
                        // leave:누구:dx  그 인물이 dx 만큼 걸어가며 사라진다 (끝에서 흐려지고 숨김)
                        var t = Who(g, p.Length > 1 ? p[1] : "f"); if (t == null) return null;
                        float dx = 5f; if (p.Length > 2) float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dx);
                        return Leave(t, dx, time);
                    }
                case "scan":
                    {
                        var t = Who(g, p.Length > 1 ? p[1] : "lu"); return t != null ? Scan(g, t, time) : null;
                    }
                case "grab":
                    {
                        if (p.Length < 3) return null;
                        var t = Who(g, p[1]); var o = Who(g, p[2]); if (t == null || o == null) return null;
                        return Grab(g, t, o, time);
                    }
                case "fx":
                    {
                        if (p.Length < 2) return null;
                        var t = Who(g, p.Length > 2 ? p[2] : "lu");
                        Vector3 at = t != null ? t.position + Vector3.up * 0.9f : (Vector3)(g.Player != null ? g.Player.Chest : Vector2.zero);
                        Fx.Spawn(p[1], at, false, 31, 1f);
                        return null;
                    }
            }
            Debug.Log("[EW] 모르는 지문 연출: " + a);
            return null;
        }

        static void Face(Game g, Transform t, int dir)
        {
            if (g.Player != null && t == g.Player.transform) { g.Player.SetFacing(dir); return; }
            var ac = t.GetComponent<Actor>(); if (ac != null && ac.view != null) ac.view.Face(dir);
        }

        /// <summary>back: 바라보는 방향은 그대로 두고 뒷걸음질 (2026-11-28 6차 1번: 008 쪽을 본 채 물러난다).</summary>
        static IEnumerator Move(Game g, Transform t, float dx, float time, bool back = false)
        {
            var pl = g.Player;
            if (back && pl != null && t == pl.transform) { pl.KeepFacing = true; try { yield return Move(g, t, dx, time, false); } finally { if (pl != null) pl.KeepFacing = false; } yield break; }
            if (back && t != null && t.GetComponent<Actor>() != null)
            {
                // 인물: 방향을 그대로 두고 미끄러지듯 뒤로 (따라가기는 잠깐 멈춘다)
                var ac0 = t.GetComponent<Actor>(); int f0 = ac0.view != null ? ac0.view.Facing : 1;
                var comp = t.GetComponent<Companion>();
                string hold = comp != null ? comp.HoldPose : null;
                if (comp != null) comp.HoldPose = "Idle";
                float bx0 = t.position.x, dur = Mathf.Max(0.25f, Mathf.Min(time, Mathf.Abs(dx) / 1.5f));
                try { for (float k = 0; k < dur && t != null; k += Time.deltaTime) { var q = t.position; q.x = Mathf.Lerp(bx0, bx0 + dx, k / dur); t.position = q; if (ac0.view != null) ac0.view.Face(f0); yield return null; } }
                finally
                {
                    if (t != null) { var q = t.position; q.x = bx0 + dx; t.position = q; }
                    if (ac0 != null && ac0.view != null) ac0.view.Face(f0);
                    if (comp != null) { comp.SetFace(f0); comp.HoldPose = hold; comp.ResyncFollow(); }
                }
                yield break;
            }
            if (pl != null && t == pl.transform)
            {
                // 맵이 바뀌어 루가 사라질 수 있다 (연출 뒤 맵 이동): 매 프레임 확인하며 걷는다
                float speed = Mathf.Clamp(Mathf.Abs(dx) / Mathf.Max(0.3f, time), 0.5f, 1.8f);
                float to = t.position.x + dx, guard = 4f;
                bool prevCtl = pl.ScriptControl;   // 연출이 이미 조종 중이면 끝난 뒤 그대로 돌려준다
                pl.ScriptControl = true;
                while (pl != null && Mathf.Abs(pl.transform.position.x - to) > 0.08f && guard > 0)
                {
                    pl.ScriptMoveX = Mathf.Sign(to - pl.transform.position.x) * speed;
                    guard -= Time.deltaTime;
                    yield return null;
                }
                if (pl != null) { pl.ScriptMoveX = 0; pl.ScriptControl = prevCtl; }
                yield break;
            }
            var ac = t.GetComponent<Actor>();
            if (ac != null) { yield return Cutscene.Walk(ac, t.position.x + dx, Mathf.Clamp(Mathf.Abs(dx) / Mathf.Max(0.3f, time), 1.5f, 6f)); yield break; }
            float x0 = t.position.x;
            for (float k = 0; k < time && t != null; k += Time.deltaTime) { if (t == null) yield break; var q = t.position; q.x = Mathf.Lerp(x0, x0 + dx, k / time); t.position = q; yield return null; }
        }

        /// <summary>검은 실루엣으로 걸어오다 빛을 받아 본래 색으로 드러난다.</summary>
        static IEnumerator Reveal(Game g, Transform t, float dx, float time)
        {
            var ac = t.GetComponent<Actor>();
            var sr = ac != null && ac.view != null ? ac.view.sr : null;
            if (sr != null) sr.color = Color.black;
            g.StartCoroutine(Move(g, t, dx, time * 0.7f));
            SoundDirector.Fire("act:reveal:" + t.name);   // 2026-11-30 사운드 설정: 걷기 시작 / 끝 (act:reveal:이름, act:reveal_end:이름)
            bool walked = false;
            for (float k = 0; k < time && t != null; k += Time.deltaTime)
            {
                if (!walked && k >= time * 0.7f) { walked = true; SoundDirector.Fire("act:reveal_end:" + t.name); }
                if (sr != null) sr.color = Color.Lerp(Color.black, Color.white, Mathf.Clamp01((k / time - 0.45f) / 0.5f));
                yield return null;
            }
            if (sr != null) sr.color = Color.white;
            if (!walked && t != null) SoundDirector.Fire("act:reveal_end:" + t.name);
        }

        static IEnumerator Throw(Game g, Transform t, Vector3 to, float time)
        {
            var pl = g.Player;
            bool isLu = pl != null && t == pl.transform;
            if (isLu) { pl.Frozen = true; pl.AnimOverride = pl.View.HasState("Thrown") ? "Thrown" : "Hurt"; }
            Vector3 from = t.position;
            float dur = Mathf.Max(0.5f, time * 0.8f);
            for (float k = 0; k < dur && t != null; k += Time.deltaTime)
            {
                float u = k / dur;
                t.position = Vector3.Lerp(from, to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 1.6f;
                yield return null;
            }
            if (t != null) t.position = to;
            Sfx.Play("sfx_hit_phys", 0.9f); Cutscene.Shake(0.15f, 0.3f);
            if (isLu && pl != null) { pl.Frozen = false; pl.AnimOverride = pl.View.HasState("Down") ? "Down" : "Hurt"; }
        }

        static IEnumerator Lower(List<Transform> list, float d, float time)
        {
            var from = new List<Vector3>(); foreach (var t in list) from.Add(t.position);
            for (float k = 0; k < time; k += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0, 1, k / time);
                for (int i = 0; i < list.Count; i++) if (list[i] != null) list[i].position = from[i] + Vector3.down * d * u;
                yield return null;
            }
        }

        /// <summary>
        /// 2026-11-26 플레이 메모 B12: 베넬(혼자 루트는 그림자처럼 뛰어든 베넬)이 루를 메이린에게서 멀리 던진다 (포물선, 발로 착지).
        /// 메이린은 원래 루가 있던 자리로 아주 빠르게 떨어져 착지 자세로 앉았다가 일어선다 (무술에 능한 느낌). 그 자리에 바늘이 꽂힌다.
        /// </summary>
        static IEnumerator MeilinDrop(Game g, float time)
        {
            var pl = g.Player; if (pl == null) yield break;
            Vector3 spot = pl.transform.position;
            var b = g.Map.bounds;
            int away = (b.xMax - spot.x) > (spot.x - b.xMin) ? 1 : -1;   // 넓은 쪽으로 던진다
            float landX = Mathf.Clamp(spot.x + away * 6.5f, b.xMin + 1.2f, b.xMax - 1.2f);
            var thrower = Who(g, "venelle");
            if (thrower != null)
            {
                var ac = thrower.GetComponent<Actor>();
                if (ac != null && ac.view != null) { ac.view.Face(away); ac.view.Play(ac.view.HasState("Throw") ? "Throw" : "Attack"); }
            }
            // 루: 포물선으로 멀리 날아가 발로 착지
            pl.Frozen = true; pl.AnimOverride = pl.View.HasState("Thrown") ? "Thrown" : "Jump";
            if (!SoundDirector.FireIf("act:meilindrop:throw")) Sfx.Play("sfx_fall_whoosh", 0.8f);   // 2026-11-30 사운드 설정
            Vector3 from = spot, to = new Vector3(landX, spot.y, 0);
            for (float k = 0; k < 0.75f && pl != null; k += Time.deltaTime)
            {
                float u = k / 0.75f;
                pl.transform.position = Vector3.Lerp(from, to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 2.6f;
                yield return null;
            }
            if (pl == null) yield break;
            pl.Teleport(to);
            pl.AnimOverride = pl.View.HasState("Land") ? "Land" : "Crouch";
            if (!SoundDirector.FireIf("act:meilindrop:land")) Sfx.Play("sfx_land", 0.8f);
            // 바늘이 루가 있던 자리에 파바밧 꽂힌다
            Sprite px = g.Config.pixel; float s = px != null ? px.bounds.size.x : 0.125f;
            for (int i = 0; i < 5; i++)
            {
                var n = new GameObject("Needle" + i);
                n.transform.position = spot + new Vector3(-0.8f + i * 0.4f, 0.35f, 0);
                n.transform.rotation = Quaternion.Euler(0, 0, -12f + i * 6f);
                var nsr = n.AddComponent<SpriteRenderer>(); nsr.sprite = px; nsr.color = new Color(0.85f, 0.85f, 0.95f); nsr.sortingOrder = 9;
                n.transform.localScale = new Vector3(0.06f / s, 0.7f / s, 1);
                Cutscene.Temp(n);
                Sfx.Play("sfx_baton_hit", 0.5f, 1.6f + i * 0.08f);
                yield return new WaitForSeconds(0.04f);
            }
            BreakMeilinGlass(g);
            // 메이린: 루가 있던 자리로 아주 빠르게 떨어진다
            StoryEvents.ShowActor("meilin", true);
            yield return null;
            var m = Actor.Find("meilin");
            if (m != null)
            {
                Vector3 top = spot + Vector3.up * 9f, land = spot;
                m.transform.position = top;
                if (m.view != null) { m.view.Face(away); m.view.Play(m.view.HasState("Dash") ? "Dash" : "Idle"); }
                for (float k = 0; k < 0.2f && m != null; k += Time.deltaTime) { m.transform.position = Vector3.Lerp(top, land, (k / 0.2f) * (k / 0.2f)); yield return null; }
                if (m == null) yield break;
                m.transform.position = land;
                m.view?.Face(1);
                var venelle = thrower != null ? thrower.GetComponent<Actor>() : null;
                if (venelle != null && venelle.view != null)
                {
                    venelle.view.Play("Idle");
                    venelle.view.Face(-1);
                    var ally = venelle.GetComponent<Companion>();
                    if (ally != null) { ally.SetFace(-1); ally.HoldPose = "Idle"; }
                }
                Cutscene.Shake(0.2f, 0.35f);
                Sfx.Play("sfx_land", 1f, 0.8f);
                Fx.Spawn("Smoke", (Vector2)land + Vector2.up * 0.4f, false, 31, 1.1f);
                // 착지 자세 (낮게 앉음) -> 일어선다
                var vt = m.view != null ? m.view.transform : null;
                Vector3 s0 = vt != null ? vt.localScale : Vector3.one;
                if (m.view != null) m.view.Play(m.view.HasState("Windup") ? "Windup" : "Idle");
                for (float k = 0; k < 0.55f && vt != null; k += Time.deltaTime) { float c = 1f - 0.28f * (1f - k / 0.55f); vt.localScale = new Vector3(s0.x * (2f - c), s0.y * c, 1); yield return null; }
                if (vt != null) vt.localScale = s0;
                if (m.view != null) m.view.Play("Idle");
            }
            if (pl != null) { pl.AnimOverride = "Idle"; pl.Frozen = false; pl.SetFacing(-away); }
        }

        public static void BreakMeilinGlass(Game g)
        {
            if (g.State.Has("m28_glass_cracked")) return;
            g.State.Set("m28_glass_cracked");
            // The source includes a long secondary shard tail. Keep only the initial break.
            AudioManager.I?.PlayOne("sfx_glass_break", 0.85f, cutAfter: 0.16f);
        }

        static IEnumerator Hurl(Game g, Transform who, Transform target, float time)
        {
            var wa = who.GetComponent<Actor>(); var ta = target.GetComponent<Actor>();
            int dir = target.position.x >= who.position.x ? 1 : -1;
            if (wa != null && wa.view != null) { wa.view.Face(dir); wa.view.Play("Walk"); }
            Vector3 w0 = who.position, near = target.position - new Vector3(dir * 0.8f, 0, 0);
            for (float k = 0; k < 0.35f && who != null; k += Time.deltaTime) { who.position = Vector3.Lerp(w0, near, k / 0.35f) + Vector3.up * Mathf.Sin(k / 0.35f * Mathf.PI) * 1.2f; yield return null; }
            if (who == null || target == null) yield break;
            if (wa != null && wa.view != null) wa.view.Play(wa.view.HasState("Catch") ? "Catch" : "Idle");
            if (!SoundDirector.FireIf("act:hurl:leap")) Sfx.Play("sfx_whip", 0.9f);   // 2026-11-30 사운드 설정
            var b = g.Map.bounds;
            float edgeR = Cutscene.OffscreenRightX(g, -0.8f), edgeL = CameraRig.Main != null ? CameraRig.Main.Position.x - CameraRig.Main.HalfW + 0.8f : b.xMin + 0.8f;   // 2026-11-27 3차 15: 화면 안 벽으로
            Vector3 t0 = target.position, wall = new Vector3(dir > 0 ? Mathf.Min(b.xMax - 0.8f, edgeR) : Mathf.Max(b.xMin + 0.8f, edgeL), t0.y + 1.6f, 0), down = new Vector3(wall.x - dir * 0.6f, t0.y, 0);
            for (float k = 0; k < 0.45f && target != null; k += Time.deltaTime) { float u = k / 0.45f; target.position = Vector3.Lerp(t0, wall, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 1.4f; yield return null; }
            if (target == null) yield break;
            if (!SoundDirector.FireIf("act:hurl:wall")) { Sfx.Play("sfx_debris", 1f, 0.5f); Sfx.Play("sfx_door_bang", 1f, 0.5f); }
            Cutscene.Shake(0.35f, 0.7f);
            Fx.Spawn("Smoke", wall, false, 31, 1.4f);
            for (float k = 0; k < 0.3f && target != null; k += Time.deltaTime) { target.position = Vector3.Lerp(wall, down, k / 0.3f); yield return null; }
            if (target != null) target.position = down;
            if (ta != null && ta.view != null) ta.view.Play(ta.view.HasState("Down") ? "Down" : "Hurt");
            if (wa != null && wa.view != null) wa.view.Play("Idle");
        }

        static IEnumerator DropDown(Game g, Transform t)
        {
            var ac = t.GetComponent<Actor>();
            float floor = t.position.y;
            var hits = Physics2D.RaycastAll((Vector2)t.position + Vector2.up * 0.1f, Vector2.down, 6f);
            foreach (var h in hits) if (h.collider != null && !h.collider.isTrigger && h.collider.GetComponentInParent<PlayerController>() == null) { floor = h.point.y; break; }
            var mk = Marker.Find("floor"); if (mk != null && mk.transform.position.y < t.position.y) floor = Mathf.Max(floor, mk.transform.position.y);
            Vector3 from = t.position, to = new Vector3(t.position.x - 0.3f, floor, 0);
            for (float k = 0; k < 0.3f && t != null; k += Time.deltaTime) { float u = k / 0.3f; t.position = Vector3.Lerp(from, to, u * u); yield return null; }
            if (t == null) yield break;
            t.position = to;
            Sfx.Play("sfx_land", 0.9f, 0.7f); Cutscene.Shake(0.08f, 0.2f);
            if (ac != null && ac.view != null) ac.view.Play(ac.view.HasState("Injured") ? "Injured" : ac.view.HasState("Down") ? "Down" : "Hurt");
        }

        static IEnumerator Struggle(Game g, Transform holder, float time)
        {
            var pl = g.Player; if (pl == null) yield break;
            var ac = holder.GetComponent<Actor>();
            int face = ac != null && ac.view != null ? ac.view.Facing : 1;
            if (ac != null && ac.view != null) ac.view.Play(ac.view.HasState("Hold") ? "Hold" : ac.view.HasState("Catch") ? "Catch" : "Idle");
            pl.Frozen = true; pl.AnimOverride = pl.View.HasState("Lifted") ? "Lifted" : "HandsUp";
            var vt = pl.View.transform;
            float dur = Mathf.Max(1.2f, time);
            for (float k = 0; k < dur && pl != null && holder != null; k += Time.deltaTime)
            {
                pl.transform.position = holder.position + new Vector3(face * 0.9f, 1.9f + Mathf.Abs(Mathf.Sin(k * 11f)) * 0.08f, 0);
                vt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(k * 18f) * 14f);   // 바둥바둥
                if ((int)(k * 5f) != (int)((k - Time.deltaTime) * 5f)) Sfx.Play("sfx_step", 0.35f, 1.5f);
                yield return null;
            }
            if (vt != null) vt.localRotation = Quaternion.identity;
        }

        static IEnumerator WallThrow(Game g, Transform holder, float time)
        {
            var pl = g.Player; if (pl == null) yield break;
            var ac = holder.GetComponent<Actor>();
            int face = ac != null && ac.view != null ? ac.view.Facing : 1;
            if (ac != null && ac.view != null) ac.view.Play(ac.view.HasState("Throw") ? "Throw" : ac.view.HasState("Swipe") ? "Swipe" : "Idle");
            var b = g.Map.bounds;
            float wallX = face > 0 ? b.xMax - 1.3f : b.xMin + 1.3f;
            float floor = holder.position.y;
            pl.Frozen = true; pl.AnimOverride = pl.View.HasState("Thrown") ? "Thrown" : "Hurt";
            Vector3 from = pl.transform.position, hit = new Vector3(wallX, floor + 2.2f, 0);
            Sfx.Play("sfx_fall_whoosh", 0.9f);
            for (float k = 0; k < 0.4f && pl != null; k += Time.deltaTime)
            {
                float u = k / 0.4f;
                pl.transform.position = Vector3.Lerp(from, hit, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.8f;
                pl.View.transform.localRotation = Quaternion.Euler(0, 0, -face * 300f * u);
                yield return null;
            }
            if (pl == null) yield break;
            pl.View.transform.localRotation = Quaternion.identity;
            if (!SoundDirector.FireIf("act:wallthrow:wall")) { Sfx.Play("sfx_hit_phys", 1f, 0.7f); Sfx.Play("sfx_debris", 0.7f); }   // 2026-11-30 사운드 설정
            Cutscene.Shake(0.25f, 0.4f);
            Fx.Spawn("Smoke", hit, false, 31, 0.9f);
            // 벽을 타고 미끄러져 바닥에 쓰러진다
            Vector3 down = new Vector3(wallX, floor, 0);
            g.StartCoroutine(FireLater("act:wallthrow:floor", 0.35f));
            for (float k = 0; k < 0.35f && pl != null; k += Time.deltaTime) { pl.transform.position = Vector3.Lerp(hit, down, k / 0.35f); yield return null; }
            if (pl == null) yield break;
            pl.Teleport(down);
            pl.AnimOverride = pl.View.HasState("Down") ? "Down" : "Hurt";
        }

        static IEnumerator ShyIn(Transform t, float toX, float time)
        {
            var ac = t.GetComponent<Actor>(); var v = ac != null ? ac.view : null;
            var sp = t.GetComponent<ActorSpawn>(); if (sp != null) { sp.HideForCutscene = false; sp.ForceRefresh(); }
            if (v != null) { v.SetVisible(true); v.Face(toX >= t.position.x ? 1 : -1); }
            float from = t.position.x, total = Mathf.Abs(toX - from);
            if (total < 0.05f) yield break;
            int steps = 3;
            float stepLen = total / steps, walkT = Mathf.Max(0.35f, time / steps * 0.6f), pauseT = Mathf.Max(0.2f, time / steps * 0.4f);
            for (int i = 0; i < steps && t != null; i++)
            {
                if (v != null) v.Play("Walk");
                float a = t.position.x, b = Mathf.MoveTowards(from, toX, stepLen * (i + 1));
                for (float k = 0; k < walkT && t != null; k += Time.deltaTime) { var p = t.position; p.x = Mathf.Lerp(a, b, k / walkT); t.position = p; yield return null; }
                if (t == null) yield break;
                var q = t.position; q.x = b; t.position = q;
                if (v != null) v.Play("Idle");   // 멈칫
                yield return new WaitForSeconds(pauseT);
            }
        }

        static IEnumerator Accuse(Transform t, Transform target, float time)
        {
            var ac = t.GetComponent<Actor>(); var v = ac != null ? ac.view : null;
            if (v == null) yield break;
            float dur = Mathf.Max(0.9f, time);
            for (float k = 0; k < dur * 0.45f && v != null; k += Time.deltaTime)
            {
                if (v.sr != null) v.sr.color = Color.Lerp(Color.black, Color.white, k / (dur * 0.45f));
                yield return null;
            }
            if (v == null) yield break;
            if (v.sr != null) v.sr.color = Color.white;
            v.Play("Idle");   // 일어선다
            Sfx.Play("sfx_step", 0.6f, 0.8f);
            yield return new WaitForSeconds(dur * 0.15f);
            if (v == null || target == null) yield break;
            v.Face(target.position.x >= t.position.x ? 1 : -1);
            v.Play(v.HasState("Point") ? "Point" : v.HasState("Strike") ? "Strike" : "Idle");   // 손가락질 (전용 그림이 없으면 팔을 뻗는 Strike 로)
        }

        /// <summary>
        /// 2026-11-26 플레이 메모 B6: 텐트 회의에서 F 가 "우리를 속이려는겐가" 한 뒤. 사람들이 좌우로 고개를 돌리며 두리번거리고,
        /// 머리 위에 속삭임 말풍선을 서로 겹치지 않게 띄운 뒤, 다들 오른쪽으로 몇 발짝 물러선다. 그 다음에 대화가 이어진다.
        /// </summary>
        public static readonly string[] Whispers = { "진짜야...?", "연구소... 간부?", "어쩐지...", "쉿..." };
        static IEnumerator Murmur(Game g, float time)
        {
            var crowd = new List<Actor>();
            foreach (var a in Object.FindObjectsByType<Actor>())
                if (a != null && a.actorId != null && (a.actorId.StartsWith("tent_") || a.actorId == "sv2") && a.view != null && a.view.sr != null && a.view.sr.enabled) crowd.Add(a);
            crowd.Sort((x, y) => x.transform.position.x.CompareTo(y.transform.position.x));
            if (crowd.Count == 0) yield break;
            // 1. 두리번거림 (좌우 반전)
            var flipT = new float[crowd.Count];
            for (int i = 0; i < crowd.Count; i++) flipT[i] = Random.Range(0.05f, 0.35f);
            var canvas = UIKit.MakeCanvas("Whispers", 12, g.transform);
            Cutscene.Temp(canvas.gameObject);
            var bubbles = new List<(RectTransform rt, Actor who, float lift)>();
            // 속삭임: 서로 가로로 2칸 넘게 떨어진 사람만 고르고, 가까우면 높이를 엇갈린다
            float lastX = float.NegativeInfinity; int wi = 0; bool up = false;
            foreach (var a in crowd)
            {
                if (wi >= Whispers.Length) break;
                if (a.actorId == "sv2") continue;
                float x = a.transform.position.x;
                if (x - lastX < 1.2f) continue;
                up = x - lastX < 2.6f ? !up : false;
                lastX = x;
                var rt = UIKit.Rect("W" + wi, canvas.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                rt.pivot = new Vector2(0.5f, 0);
                UIKit.Panel(rt, "Bg", new Color(0.92f, 0.92f, 0.96f, 0.85f), true);
                var tx = UIKit.Label(rt, "T", Whispers[wi], 9, TextAnchor.MiddleCenter, new Color(0.15f, 0.15f, 0.22f));
                tx.horizontalOverflow = HorizontalWrapMode.Overflow;
                rt.sizeDelta = new Vector2(tx.preferredWidth + 10, 14);
                rt.gameObject.SetActive(false);
                bubbles.Add((rt, a, up ? 0.55f : 0f));
                g.UI.AddLog("생존자", Whispers[wi]);
                wi++;
            }
            float longest = 0; foreach (var w in Whispers) longest = Mathf.Max(longest, ActionTuning.ReadableSeconds(w));
            float look = GameInput.AutoAdvance ? 1.9f : Mathf.Max(1.9f, longest), walk = 1.2f;   // 속삭임은 입력 없이 사라지므로 최소 표시 시간
            for (float t = 0; t < look; t += Time.deltaTime)
            {
                for (int i = 0; i < crowd.Count; i++)
                {
                    if (crowd[i] == null) continue;
                    flipT[i] -= Time.deltaTime;
                    if (flipT[i] <= 0) { crowd[i].view.Face(crowd[i].view.Facing > 0 ? -1 : 1); flipT[i] = Random.Range(0.3f, 0.55f); }
                }
                for (int b = 0; b < bubbles.Count; b++)
                {
                    var (rt, who, lift) = bubbles[b];
                    if (rt == null || who == null) continue;
                    bool on = t > 0.35f + b * 0.3f;
                    rt.gameObject.SetActive(on);
                    if (on) rt.anchoredPosition = g.UI.WorldToCanvas(who.HeadPos + new Vector3(0, 0.15f + lift, 0));
                }
                yield return null;
            }
            foreach (var (rt, _, _) in bubbles) if (rt != null) rt.gameObject.SetActive(false);
            // 2. 다들 오른쪽으로 몇 발짝 물러선다 (앉아 있던 사람은 제자리)
            var from = new float[crowd.Count];
            var dist = new float[crowd.Count];
            for (int i = 0; i < crowd.Count; i++)
            {
                if (crowd[i] == null) continue;
                from[i] = crowd[i].transform.position.x;
                bool sitting = crowd[i].view.Current == "Sit" || crowd[i].actorId == "sv2";
                dist[i] = sitting ? 0 : Random.Range(0.7f, 1.3f);
                crowd[i].view.Face(-1);
                if (dist[i] > 0) crowd[i].view.Play("Walk");
            }
            Sfx.Play("sfx_step", 0.6f, 0.9f);
            for (float t = 0; t < walk; t += Time.deltaTime)
            {
                for (int i = 0; i < crowd.Count; i++)
                {
                    if (crowd[i] == null || dist[i] <= 0) continue;
                    var pos = crowd[i].transform.position; pos.x = from[i] + dist[i] * Mathf.SmoothStep(0, 1, t / walk);
                    crowd[i].transform.position = pos;
                }
                yield return null;
            }
            for (int i = 0; i < crowd.Count; i++) if (crowd[i] != null && dist[i] > 0) { crowd[i].view.Play("Scared"); crowd[i].view.Face(-1); }
            canvas.gameObject.SetActive(false);   // 같은 프레임에 바로 사라지게 (Destroy 는 프레임 끝)
            Object.Destroy(canvas.gameObject);
        }

        /// <summary>한 손에 쥔 막대 소품 (그림 자리: 갈색 색 블록). 인물의 자식으로 붙어 함께 움직이고, 인물이 숨으면 같이 숨는다.</summary>
        public static GameObject HoldStick(Game g, Actor a, bool raised)
        {
            if (a == null || a.view == null) return null;
            var old = a.transform.Find("HeldStick"); if (old != null) Object.Destroy(old.gameObject);
            var go = new GameObject("HeldStick");
            go.transform.SetParent(a.view.transform, false);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = g.Config.pixel; sr.color = new Color(0.45f, 0.3f, 0.16f);
            sr.sortingOrder = a.view.sr != null ? a.view.sr.sortingOrder + 1 : 5;
            float s = sr.sprite != null ? sr.sprite.bounds.size.x : 0.125f;
            int f = a.view.Facing >= 0 ? 1 : -1;
            go.transform.localScale = new Vector3(0.11f / s, 1.05f / s, 1);
            go.transform.localPosition = raised ? new Vector3(f * 0.3f, 1.75f, 0) : new Vector3(f * 0.36f, 0.95f, 0);
            go.transform.localRotation = Quaternion.Euler(0, 0, raised ? -f * 25f : -f * 20f);
            return go;
        }

        static IEnumerator Sticks(Game g, float time)
        {
            var crowd = new List<Actor>();
            foreach (var a in Object.FindObjectsByType<Actor>())
                if (a != null && a.actorId != null && a.actorId.StartsWith("tent_") && a.view != null && a.view.sr != null && a.view.sr.enabled && a.view.Current != "Sit") crowd.Add(a);
            crowd.Sort((x, y) => x.transform.position.x.CompareTo(y.transform.position.x));
            foreach (var a in crowd)
            {
                a.view.Face(-1);
                a.view.PlayHeld(a.view.HasState("Windup") ? "Windup" : "Guard");   // 머리 위로 든 채 멈춘다
                HoldStick(g, a, true);
                Sfx.Play("sfx_clatter", 0.4f, Random.Range(0.9f, 1.2f));
                yield return new WaitForSeconds(Mathf.Max(0.08f, time / Mathf.Max(1, crowd.Count)));
            }
        }

        static IEnumerator GrabThrow(Game g, Transform who, float time)
        {
            var pl = g.Player; if (pl == null) yield break;
            var ac = who.GetComponent<Actor>(); var v = ac != null ? ac.view : null;
            // 1. 뛰어간다
            int dir = pl.transform.position.x >= who.position.x ? 1 : -1;
            if (v != null) { v.Face(dir); v.Play(v.HasState("Dash") ? "Dash" : "Walk"); }
            Vector3 w0 = who.position, near = new Vector3(pl.transform.position.x - dir * 0.6f, w0.y, 0);
            float run = Mathf.Clamp(Mathf.Abs(near.x - w0.x) / 7f, 0.15f, 1.2f);
            SoundDirector.Fire("act:grabthrow:run");   // 2026-11-30 사운드 설정
            for (float k = 0; k < run && who != null; k += Time.deltaTime) { who.position = Vector3.Lerp(w0, near, k / run); yield return null; }
            if (who == null) yield break;
            // 2. 멱살을 잡아 들어 올린다
            if (v != null) { v.Face(1); v.Play(v.HasState("Grab") ? "Grab" : "Idle"); }
            SoundDirector.Fire("act:grabthrow:grab");
            Sfx.Play("sfx_gen_grab", 0.9f);
            pl.Frozen = true; pl.AnimOverride = pl.View.HasState("Lifted") ? "Lifted" : "HandsUp";
            Vector3 l0 = pl.transform.position, up = who.position + new Vector3(0.55f, 0.9f, 0);
            for (float k = 0; k < 0.25f; k += Time.deltaTime) { pl.transform.position = Vector3.Lerp(l0, up, k / 0.25f); yield return null; }
            for (float k = 0; k < 0.55f; k += Time.deltaTime) { pl.transform.position = up + Vector3.up * Mathf.Abs(Mathf.Sin(k * 14f)) * 0.05f; yield return null; }
            // 3. 오른쪽으로 던진다 -> 벽에 부딪혀 사라진다 (문 밖으로)
            if (v != null) v.Play(v.HasState("Throw") ? "Throw" : "Idle");
            if (!SoundDirector.FireIf("act:grabthrow:throw")) Sfx.Play("sfx_fall_whoosh", 0.9f);
            pl.AnimOverride = pl.View.HasState("Thrown") ? "Thrown" : "Hurt";
            var b = g.Map.bounds;
            Vector3 hit = new Vector3(b.xMax - 0.7f, up.y + 0.6f, 0);
            for (float k = 0; k < 0.4f; k += Time.deltaTime)
            {
                float u = k / 0.4f;
                pl.transform.position = Vector3.Lerp(up, hit, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.7f;
                pl.View.transform.localRotation = Quaternion.Euler(0, 0, -300f * u);
                yield return null;
            }
            pl.View.transform.localRotation = Quaternion.identity;
            if (!SoundDirector.FireIf("act:grabthrow:hit")) { Sfx.Play("sfx_hit_phys", 1f, 0.7f); Sfx.Play("sfx_door_bang", 0.9f); }
            Cutscene.Shake(0.3f, 0.45f);
            Fx.Spawn("Smoke", hit, false, 31, 1.2f);
            pl.View.SetVisible(false);   // 문 밖으로 사라진다 (연출이 끝나면 Cutscene 이 다시 보이게 한다)
            if (v != null) v.Play("Idle");
            yield return new WaitForSeconds(Mathf.Max(0.2f, time - run - 1.2f));
        }

        public static IEnumerator LeaveActor(Transform t, float dx, float time) => Leave(t, dx, time);

        /// <summary>
        /// 걸어서 퇴장 (2026-11-27 4차 4번: Cutscene.WalkOffScreen 으로 통일). dx 의 부호가 방향, time 은 걷는 속도를 정하는 대략의 시간.
        /// 화면 가장자리까지 거리 / time 으로 속도를 정하되 보통 걸음(2.2) 보다 느리지 않게 한다.
        /// </summary>
        static IEnumerator Leave(Transform t, float dx, float time)
        {
            if (t == null) yield break;
            var ac = t.GetComponent<Actor>();
            int dir = dx >= 0 ? 1 : -1;
            if (ac == null) { for (float k = 0; k < time && t != null; k += Time.deltaTime) { var p = t.position; p.x += dx / Mathf.Max(0.3f, time) * Time.deltaTime; t.position = p; yield return null; } yield break; }
            var rig = CameraRig.Main;
            float edge = rig != null ? (dir > 0 ? rig.Position.x + rig.HalfW + 1.2f : rig.Position.x - rig.HalfW - 1.2f) : t.position.x + dx;
            float speed = Mathf.Max(2.2f, Mathf.Abs(edge - t.position.x) / Mathf.Max(0.5f, time));
            var v = ac.view;
            yield return Cutscene.WalkOffScreen(Game.I, ac, dir, speed, v != null && v.HasState("Limp") && ac.actorId != null && ac.actorId.StartsWith("f_") ? "Limp" : null);
        }

        static IEnumerator Scan(Game g, Transform t, float time)
        {
            var go = new GameObject("ScanBeam");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = g.Config.pixel; sr.sortingOrder = 32; sr.color = new Color(1f, 0.25f, 0.25f, 0.55f);
            float s = sr.sprite != null ? sr.sprite.bounds.size.x : 0.125f;
            go.transform.localScale = new Vector3(2.2f / s, 0.08f / s, 1);
            SoundDirector.Fire("act:scan");   // 2026-11-30 사운드 설정: 스캔하는 동안만 (act:scan / act:scan_end)
            for (float k = 0; k < time && t != null; k += Time.deltaTime)
            {
                float y = Mathf.PingPong(k * 2.6f, 1.6f);
                go.transform.position = t.position + new Vector3(0, y, 0);
                yield return null;
            }
            Object.Destroy(go);
            SoundDirector.Fire("act:scan_end");
        }

        static IEnumerator FireLater(string trigger, float sec) { yield return new WaitForSeconds(sec); SoundDirector.Fire(trigger); }

        static IEnumerator Grab(Game g, Transform who, Transform target, float time)
        {
            var ac = who.GetComponent<Actor>();
            if (ac != null && ac.view != null) ac.view.Face(target.position.x >= who.position.x ? 1 : -1);
            Vector3 from = who.position;
            for (float k = 0; k < 0.35f && who != null && target != null; k += Time.deltaTime) { who.position = Vector3.Lerp(from, target.position + Vector3.left * 0.3f, k / 0.35f); yield return null; }
            var pl = g.Player;
            bool isLu = pl != null && target == pl.transform;
            if (isLu) { pl.Frozen = true; pl.AnimOverride = pl.View.HasState("Lifted") ? "Lifted" : "Hurt"; }
            if (ac != null && ac.view != null && ac.view.HasState("Catch")) ac.view.Play("Catch");
            try { for (float k = 0; k < time && who != null && target != null; k += Time.deltaTime) { target.position = who.position + new Vector3(0.25f, 0.7f, 0); yield return null; } }
            finally { if (isLu && pl != null) pl.Frozen = false; }   // 6차 0번: 건너뛰어도 루를 얼린 채 두지 않는다
        }

        static IEnumerator Hop(Transform t)
        {
            float y0 = t.localPosition.y;
            // 플레이어는 연출 중 중력이 계속 돌기 때문에 위치 대신 그림만 띄운다
            var view = t.GetComponentInChildren<CharacterView>();
            Transform body = view != null ? view.transform : t;
            Vector3 b0 = body.localPosition;
            Sfx.Play("sfx_land", 0.4f, 1.4f);
            for (float k = 0; k < 0.32f && body != null && t != null; k += Time.deltaTime)
            {
                body.localPosition = b0 + Vector3.up * Mathf.Sin(k / 0.32f * Mathf.PI) * 0.45f;
                yield return null;
            }
            if (body != null) body.localPosition = b0;
        }

        static IEnumerator Alarm(Game g, float time)
        {
            float a = 0.28f * GameSettings.Flash;
            for (float k = 0; k < Mathf.Max(0.6f, time); k += Time.unscaledDeltaTime)
            {
                Vfx.Tint(g, new Color(0.9f, 0.05f, 0.05f, a * (0.5f + 0.5f * Mathf.Sin(k * 9f))));
                yield return null;
            }
            Vfx.ClearTint();
        }

        static IEnumerator FadeDip(Game g, float time)
        {
            float h = Mathf.Max(0.2f, time * 0.4f);
            yield return g.UI.Fade(1f, h);
            yield return g.UI.Fade(0f, h);
        }
    }
}
