using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EW.Tests
{
    /// <summary>
    /// 2026-11-30 최종 정리 6항: 컷신 캐릭터 등장 시점 검사. 세 베넬 갈래를 연출을 건너뛰지 않고 진행하며, 연출마다
    /// 캐릭터(Actor)가 처음 화면에 보인 순간의 대사 줄과, 그 캐릭터가 처음 말하거나 지문 박자에서 움직이는 줄을 비교한다.
    /// 보인 줄이 처음 관여하는 줄보다 앞서면 "먼저 보임" 후보로 적는다 (어두운 실루엣은 의도된 예고라 따로 표시).
    /// 결과: Docs/FinalPolish/Animation/Character_Appearance_Audit.csv. 후보는 사람이 화면(프레임)으로 확인해 판정한다.
    /// </summary>
    public class FinalPolishCutsceneAuditTests
    {
        public class Rec { public string route, cut, map, actor, art, seenLine, firstRole; public int seenIdx, roleIdx; public bool atStart, silhouette; public float seenT; }

        class AuditMonitor : MonoBehaviour
        {
            public string Route;
            public readonly List<Rec> Recs = new List<Rec>();
            string cut; float cutT; readonly List<string> lines = new List<string>();
            readonly Dictionary<Actor, Rec> seen = new Dictionary<Actor, Rec>();
            readonly HashSet<Actor> startSet = new HashSet<Actor>();
            int frames;

            void LateUpdate()
            {
                var g = Game.I; if (g == null) return;
                string cur = Cutscene.Running ? Cutscene.CurrentId : null;
                if (cur != cut) { Close(); cut = cur; cutT = 0; lines.Clear(); seen.Clear(); startSet.Clear(); frames = 0; }
                if (cut == null) return;
                cutT += Time.unscaledDeltaTime; frames++;
                var ln = SoundDirector.LastLine;
                if (!string.IsNullOrEmpty(ln) && (lines.Count == 0 || lines[lines.Count - 1] != ln)) lines.Add(ln);
                var cam = Camera.main; if (cam == null) return;
                float h = cam.orthographicSize, w = h * cam.aspect; Vector2 c = cam.transform.position;
                foreach (var a in UnityEngine.Object.FindObjectsByType<Actor>(FindObjectsSortMode.None))
                {
                    if (a == null || a.view == null || a.view.sr == null || !a.isActiveAndEnabled) continue;
                    var sr = a.view.sr;
                    if (!sr.enabled || sr.color.a < 0.05f || sr.sprite == null) continue;
                    var b = sr.bounds;
                    if (b.max.x < c.x - w || b.min.x > c.x + w || b.max.y < c.y - h || b.min.y > c.y + h) continue;
                    if (frames <= 2) { startSet.Add(a); }
                    if (seen.ContainsKey(a)) continue;
                    float lum = sr.color.r * 0.3f + sr.color.g * 0.59f + sr.color.b * 0.11f;
                    seen[a] = new Rec { route = Route, cut = cut, map = g.CurrentMapId, actor = a.actorId, art = a.view.art != null ? a.view.art.id : "", seenLine = ln, seenIdx = lines.Count - 1, atStart = frames <= 2, silhouette = lum < 0.2f, seenT = cutT };
                }
            }

            void Close()
            {
                if (cut == null) return;
                var db = Game.I != null ? Game.I.Dialogue : null;
                foreach (var kv in seen)
                {
                    var r = kv.Value; r.roleIdx = -1;
                    for (int i = 0; i < lines.Count && db != null; i++)
                    {
                        var parts = lines[i].Split('#'); var e = db.Get(parts[0]); if (e == null || !int.TryParse(parts[1], out int n) || n >= e.lines.Length) continue;
                        var l = e.lines[n];
                        if (Involves(l, r.actor, r.art)) { r.roleIdx = i; r.firstRole = lines[i] + " " + (l.s ?? "") + ": " + Short(l.t) + (string.IsNullOrEmpty(l.act) ? "" : " [" + l.act + "]"); break; }
                    }
                    Recs.Add(r);
                }
            }

            static bool Involves(DLine l, string actor, string art)
            {
                string s = (l.s ?? "").ToLowerInvariant(), act = (l.act ?? "").ToLowerInvariant();
                string a = (actor ?? "").ToLowerInvariant(), t = (art ?? "").ToLowerInvariant();
                bool spk = s.Length > 0 && t.Length > 0 && (t.StartsWith(s) || s.StartsWith(t) || (s.StartsWith("ravi") && t.StartsWith("raviel")) || (s.StartsWith("survivor") && t.StartsWith("survivor")) || (s == "sv2" && t.StartsWith("survivor")));
                bool inAct = act.Length > 0 && ((t.Length > 0 && act.Contains(t)) || (a.Length > 0 && act.Contains(a)) || (t.StartsWith("raviel") && act.Contains("raviel")) || (t.StartsWith("survivor") && (act.Contains("survivor") || act.Contains("sv2"))));
                return spk || inAct;
            }

            public void Flush() { Close(); cut = null; }
        }

        static string Short(string t) { t = (t ?? "").Replace("\n", " "); return t.Length > 28 ? t.Substring(0, 28) + "…" : t; }

        [UnityTest, Timeout(5400000)]
        public IEnumerator FP_Cutscene_CharacterAppearanceAudit_AllRoutes()
        {
            var all = new List<Rec>(); var errors = new List<string>();
            foreach (var route in new[] { "ally", "flee", "kill" })
            {
                var rt = new RebuildRouteTests(); rt.SetUp();
                GameInput.Virtual.Skip = false; RebuildRouteTests.TimeoutScale = 6f;
                var mon = new GameObject("AuditMonitor").AddComponent<AuditMonitor>(); mon.Route = route;
                UnityEngine.Object.DontDestroyOnLoad(mon.gameObject);
                string err = null;
                var stack = new Stack<IEnumerator>(); stack.Push(rt.Route(route));
                while (stack.Count > 0)
                {
                    bool moved;
                    try { moved = stack.Peek().MoveNext(); }
                    catch (Exception ex) { err = ex.Message.Split('\n')[0]; break; }
                    if (!moved) { stack.Pop(); continue; }
                    var cur = stack.Peek().Current;
                    if (cur is IEnumerator ie) stack.Push(ie); else yield return cur;
                }
                mon.Flush(); all.AddRange(mon.Recs); UnityEngine.Object.Destroy(mon.gameObject);
                rt.TearDown(); RebuildRouteTests.TimeoutScale = 1f;
                if (err != null) errors.Add(route + ": " + err);
                yield return null;
            }
            Directory.CreateDirectory("Docs/FinalPolish/Animation");
            var rows = new List<string> { "갈래,연출,맵,캐릭터,그림,처음 보인 줄(연출 안 순서),처음 보인 대사,처음부터 보임,실루엣,처음 관여 줄(순서),처음 관여 대사,차이(줄),판정 후보" };
            int cand = 0;
            foreach (var r in all.OrderBy(x => x.cut).ThenBy(x => x.route))
            {
                string flag = "";
                if (r.roleIdx < 0) flag = r.atStart ? "관여 없음 (배경 인물)" : "관여 없이 등장";
                else if (r.seenIdx < r.roleIdx && !r.silhouette) { flag = r.atStart ? "처음부터 보이고 " + (r.roleIdx - r.seenIdx) + "줄 뒤 관여" : "먼저 보임 " + (r.roleIdx - r.seenIdx) + "줄"; if (!r.atStart) cand++; }
                rows.Add(string.Join(",", new[] { r.route, r.cut, r.map, r.actor, r.art, r.seenIdx.ToString(), Csv(r.seenLine), r.atStart ? "예" : "", r.silhouette ? "예" : "", r.roleIdx.ToString(), Csv(r.firstRole), r.roleIdx >= 0 ? (r.roleIdx - r.seenIdx).ToString() : "", Csv(flag) }));
            }
            File.WriteAllText("Docs/FinalPolish/Animation/Character_Appearance_Audit.csv", string.Join("\n", rows) + "\n", new System.Text.UTF8Encoding(true));
            FinalPolishTests.Report("등장 검사: 기록 " + all.Count + ", 중간에 먼저 보인 후보 " + cand);
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        static string Csv(string s) { s = s ?? ""; return "\"" + s.Replace("\"", "'") + "\""; }
    }
}
