using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>2026-11-27 5차 4번: 바이너리 분석기 탈출 설정. 값을 바꾸려면 여기만 고친다.</summary>
    public static class CircuitEscapeSettings
    {
        /// <summary>보안 프로그램이 자폭할 때까지 (초). 기본 12.</summary>
        public static float Seconds = 12f;
        /// <summary>틀린 회로를 누르면 입력을 막는 시간 (초).</summary>
        public static float WrongLockSeconds = 1f;
        /// <summary>정답 회로 표식.</summary>
        public const string Correct = "5F TOP";
        /// <summary>누를 수 있는 회로 표식 (정답 하나와 헷갈리는 오답들). 위치는 CircuitEscape.Build 가 격자에 놓는다.</summary>
        public static readonly string[] Labels =
        {
            "B1", "1F", "2F", "3F", "B2", "4F", "5F",
            "1F-A", "B1 PIPE", "3F LAB", "2F-B", "4F HALL", "5F-B", "4F TOP",
            "B3", "2F TOP", "3F-C", "1F GATE", "5F WEST", "3F TOP", "5F TOP",
        };
    }

    /// <summary>
    /// 2026-11-27 5차 4번: 바이너리 분석기 탈출. 예전에는 출구 네모칸(m40_exit, NetworkGate)까지 가서 스페이스바로 조사했다. 이제:
    /// 보안 프로그램(루를 공격하던 네모 상자)이 자폭하려고 에너지를 모으며 반짝이는 동안 (충전 게이지, 점점 빨라지는 깜빡임),
    /// 배경 가득한 전기 회로 노드 중 표식이 "5F TOP" 인 회로를 상호작용 키로 누른다.
    /// - 오답: 짧은 감전 반응, WrongLockSeconds 동안 입력 불가, 진행은 계속 (제한 시간도 계속 흐른다)
    /// - 시간 초과: 자폭 연출 뒤 이 단계 처음 자리에서 다시 (몇 번이든)
    /// - 정답: 루 "이건... 5층 꼭대기 방 회로...! 가자!" -> 전기가 회로를 따라 파바박 퍼지며 탈출 (StoryEvents.AnalyzerExit)
    /// 노드는 색 블록 임시 그림 (그림 목록: 회로 노드, 회로 선, 자폭 충전 상자).
    /// </summary>
    public class CircuitEscape : MonoBehaviour
    {
        public static CircuitEscape I { get; private set; }
        public readonly List<CircuitNode> Nodes = new List<CircuitNode>();
        public int Attempts, WrongPresses, Explosions;
        public bool Solved;
        public float Left;
        public float LockedUntil;
        public Vector2 RetryPos;
        public CircuitNode CorrectNode;
        public System.Func<Game, IEnumerator> OnSolved;
        Transform box; SpriteRenderer boxSr, gaugeFill; float boxBase = 1.4f;
        Game g;

        public bool Locked => Time.time < LockedUntil;
        public float Progress => Mathf.Clamp01(1f - Left / Mathf.Max(0.1f, CircuitEscapeSettings.Seconds));

        public static CircuitEscape Begin(Game g, Vector2 boxAt, System.Func<Game, IEnumerator> onSolved)
        {
            if (I != null) Destroy(I.gameObject);
            var go = new GameObject("CircuitEscape");
            var ce = go.AddComponent<CircuitEscape>();
            I = ce; ce.g = g; ce.OnSolved = onSolved;
            ce.RetryPos = g.Player != null ? (Vector2)g.Player.transform.position : Vector2.zero;
            ce.Build(boxAt);
            ce.StartCoroutine(ce.Run());
            return ce;
        }

        void OnDestroy() { if (I == this) I = null; if (g != null && g.UI != null) g.UI.hud.SetHint(""); }

        // ------------------------------------------------------------ 만들기
        void Build(Vector2 boxAt)
        {
            var px = g.Config.pixel; float s = px != null ? px.bounds.size.x : 0.125f;
            // 배경의 작은 회로 점과 선 (누를 수 없는 장식, 아주 많이)
            var rnd = new System.Random(4040);
            for (int i = 0; i < 90; i++)
            {
                var d = new GameObject("CircuitDot"); d.transform.SetParent(transform, false);
                d.transform.position = new Vector3(1.3f + (float)rnd.NextDouble() * 17.4f, 1.4f + (float)rnd.NextDouble() * 9.4f, 0);
                var sr = d.AddComponent<SpriteRenderer>(); sr.sprite = px; sr.sortingOrder = -30; sr.color = new Color(0.45f, 0.75f, 0.9f, 0.18f + 0.15f * (float)rnd.NextDouble());
                float z = 0.06f + 0.08f * (float)rnd.NextDouble(); d.transform.localScale = new Vector3(z / s, z / s, 1);
            }
            // 누를 수 있는 회로 노드 (7 x 3 격자, 조금씩 어긋나게). 정답은 오른쪽 위 (5층 꼭대기)
            var labels = CircuitEscapeSettings.Labels;
            int cols = 7;
            for (int i = 0; i < labels.Length; i++)
            {
                int cx = i % cols, cy = i / cols;
                var pos = new Vector2(2.4f + cx * 2.5f + ((cy % 2) * 0.6f), 3.0f + cy * 3.1f + ((cx % 2) * 0.45f));
                var n = CircuitNode.Create(this, labels[i], pos, labels[i] == CircuitEscapeSettings.Correct, px);
                Nodes.Add(n);
                if (n.correct) CorrectNode = n;
            }
            // 이웃 노드를 잇는 회로 선
            for (int i = 0; i < Nodes.Count; i++)
                for (int j = i + 1; j < Nodes.Count; j++)
                {
                    float dd = Vector2.Distance(Nodes[i].transform.position, Nodes[j].transform.position);
                    if (dd > 3.3f) continue;
                    var ln = new GameObject("CircuitWire"); ln.transform.SetParent(transform, false);
                    var lr = ln.AddComponent<LineRenderer>();
                    lr.positionCount = 3; lr.useWorldSpace = true; lr.startWidth = lr.endWidth = 0.05f;
                    Vector3 a = Nodes[i].transform.position, b = Nodes[j].transform.position;
                    lr.SetPositions(new[] { a, new Vector3(b.x, a.y, 0), b });   // 꺾인 배선
                    lr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
                    lr.startColor = lr.endColor = new Color(0.35f, 0.65f, 0.85f, 0.35f);
                    lr.sortingOrder = -25;
                }
            // 자폭 충전 상자 (보안 프로그램 자리) 와 충전 게이지
            var bx = new GameObject("SelfDestructBox"); bx.transform.SetParent(transform, false); bx.transform.position = boxAt;
            boxSr = bx.AddComponent<SpriteRenderer>(); boxSr.sprite = px; boxSr.sortingOrder = 20; boxSr.color = new Color(0.95f, 0.25f, 0.3f);
            bx.transform.localScale = new Vector3(boxBase / s, boxBase / s, 1);
            box = bx.transform;
            var gb = new GameObject("ChargeGaugeBack"); gb.transform.SetParent(transform, false); gb.transform.position = boxAt + new Vector2(0, 1.25f);
            var gbs = gb.AddComponent<SpriteRenderer>(); gbs.sprite = px; gbs.sortingOrder = 21; gbs.color = new Color(0.1f, 0.05f, 0.06f, 0.9f);
            gb.transform.localScale = new Vector3(2.2f / s, 0.22f / s, 1);
            var gf = new GameObject("ChargeGaugeFill"); gf.transform.SetParent(transform, false); gf.transform.position = boxAt + new Vector2(-1.05f, 1.25f);
            gaugeFill = gf.AddComponent<SpriteRenderer>(); gaugeFill.sprite = px; gaugeFill.sortingOrder = 22; gaugeFill.color = new Color(1f, 0.85f, 0.3f);
            gf.transform.localScale = new Vector3(0.01f / s, 0.16f / s, 1);
        }

        // ------------------------------------------------------------ 진행
        IEnumerator Run()
        {
            while (!Solved)
            {
                Attempts++;
                Left = CircuitEscapeSettings.Seconds;
                SoundDirector.Fire("code:circuit_timer_start");   // 2026-11-30 사운드 설정: 바이너리 분석기 타이머
                while (Left > 0 && !Solved)
                {
                    // 정답을 누른 뒤 탈출 연출 중에는 멈춘다. 틀린 회로의 감전(이벤트) 동안에도 시간은 흐른다.
                    Left -= Time.deltaTime;
                    Show();
                    yield return null;
                }
                if (Solved) break;
                yield return Explode();
            }
            if (g != null && g.UI != null) g.UI.hud.SetHint("");
        }

        void Show()
        {
            float k = Progress;
            float freq = Mathf.Lerp(1.5f, 16f, k * k);
            bool on = Mathf.Repeat(Time.time * freq, 1f) < 0.5f;
            if (boxSr != null) boxSr.color = on ? Color.Lerp(new Color(0.95f, 0.25f, 0.3f), Color.white, 0.4f + 0.5f * k) : new Color(0.95f, 0.25f, 0.3f);
            float s = g.Config.pixel != null ? g.Config.pixel.bounds.size.x : 0.125f;
            if (box != null) { float pulse = boxBase * (1f + 0.12f * k * Mathf.Sin(Time.time * freq * 2f)); box.localScale = new Vector3(pulse / s, pulse / s, 1); }
            if (gaugeFill != null)
            {
                float w = 2.1f * k;
                gaugeFill.transform.localScale = new Vector3(Mathf.Max(0.01f, w) / s, 0.16f / s, 1);
                gaugeFill.transform.position = (Vector2)box.position + new Vector2(-1.05f + w / 2f, 1.25f);
                gaugeFill.color = Color.Lerp(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.2f, 0.15f), k);
            }
            if (Random.value < 0.05f + 0.4f * k && box != null) Fx.Spawn("Spark", (Vector2)box.position + Random.insideUnitCircle * 0.9f, false, 31, 0.4f + 0.3f * k);
            g.UI.hud.SetHint("보안 프로그램 자폭까지 " + Mathf.Max(0, Left).ToString("0.0") + "초  5층 꼭대기 방 회로를 찾아 누른다");
        }

        /// <summary>시간 초과: 자폭. 흰 번쩍임, 스파크, 흔들림. 루가 쓰러졌다가 이 단계 처음 자리에서 다시.</summary>
        IEnumerator Explode()
        {
            Explosions++;
            if (!SoundDirector.FireIf("code:circuit_fail")) Sfx.Play("sfx_discharge_big", 1f, 0.8f);   // 타이머 끝날 때: 포식자 쾅
            Cutscene.Shake(0.4f, 0.8f);
            if (box != null) for (int i = 0; i < 30; i++) Fx.Spawn("Spark", (Vector2)box.position + Random.insideUnitCircle * 3f, false, 31, 0.9f);
            g.StartCoroutine(g.UI.Flash(Color.white, 0.9f, 0.4f));
            var p = g.Player;
            g.Block("circuit_boom");
            if (p != null) { p.Frozen = true; p.AnimOverride = p.View.HasState("Down") ? "Down" : "Hurt"; }
            for (float t = 0; t < 0.9f; t += Time.deltaTime) yield return null;
            yield return g.UI.Fade(1f, 0.25f);
            if (p != null) { p.Teleport(RetryPos); p.Frozen = false; p.AnimOverride = null; }
            LockedUntil = 0;
            yield return g.UI.Fade(0f, 0.25f);
            g.Unblock("circuit_boom");
        }

        // ------------------------------------------------------------ 누르기
        public IEnumerator Press(Game game, CircuitNode n)
        {
            if (Solved || Locked || n == null) yield break;
            if (n.correct)
            {
                Solved = true;
                SoundDirector.Fire("code:circuit_ok");   // 올바른 회로: 바이너리 분석기 회로 확인
                g.UI.hud.SetHint("");
                if (OnSolved != null) yield return OnSolved(game);
                yield break;
            }
            // 오답: 짧은 감전, 잠깐 입력 불가 (이 이벤트가 끝날 때까지 다른 조작이 막힌다)
            WrongPresses++;
            LockedUntil = Time.time + CircuitEscapeSettings.WrongLockSeconds;
            var p = game.Player;
            if (!SoundDirector.FireIf("code:circuit_wrong")) { Sfx.Play("sfx_gen_crackle", 0.8f); Sfx.Play("sfx_zap_shot", 0.6f, 1.3f); }   // 잘못된 회로: 루 q키
            n.Flash(new Color(1f, 0.3f, 0.3f));
            if (p != null)
            {
                p.Frozen = true; p.AnimOverride = p.View.HasState("Hurt") ? "Hurt" : "Idle";
                for (int i = 0; i < 6; i++) Fx.Spawn("Spark", p.Chest + Random.insideUnitCircle * 0.5f, false, 31, 0.5f);
            }
            Cutscene.Shake(0.06f, 0.2f);
            while (Locked) yield return null;
            if (p != null) { p.Frozen = false; p.AnimOverride = null; }
        }

        /// <summary>정답 뒤: 전기가 정답 노드에서 회로 선을 따라 다른 노드로 파바박 퍼진다.</summary>
        public IEnumerator SpreadFrom(CircuitNode start)
        {
            if (start == null) yield break;
            Sfx.Play("sfx_gen_crackle", 1f); Sfx.Play("sfx_wire_arc", 0.9f);
            var order = new List<CircuitNode>(Nodes);
            order.Sort((a, b) => Vector2.Distance(a.transform.position, start.transform.position).CompareTo(Vector2.Distance(b.transform.position, start.transform.position)));
            for (int i = 0; i < order.Count; i++)
            {
                var a = i == 0 ? start : order[i - 1]; var b = order[i];
                for (int k = 0; k < 4; k++) Fx.Spawn("Spark", Vector2.Lerp(a.transform.position, b.transform.position, k / 3f), false, 31, 0.6f);
                b.Flash(new Color(0.7f, 0.95f, 1f));
                if (i % 3 == 0) yield return null;
            }
            Cutscene.Shake(0.15f, 0.4f);
            for (float t = 0; t < 0.4f; t += Time.deltaTime) yield return null;
        }
    }
}
