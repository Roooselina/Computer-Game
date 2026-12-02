using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEngine;
using EW.BossAI;

namespace EW.EditorTools
{
    /// <summary>
    /// 2026-11-28 6차 8-2: 보스 AI 학습 (EW/Train Boss AI). 순수 C# 시뮬레이션의 표 기반 Q 학습을 백그라운드 스레드에서 돌리고
    /// (에디터가 멈추지 않는다), 끝나면 메인 스레드에서 결과를 쓴다:
    /// Assets/Game/Data/BossAI/&lt;보스&gt;_policy.json (상태 -> 행동 가치표), &lt;보스&gt;_train.csv (에피소드별 보상 곡선),
    /// 실행용 사본 Assets/Game/Resources/EW/BossAI/&lt;보스&gt;_policy.json, 요약 Docs/기획/BOSS_AI.md 의 학습 결과 부분.
    /// 배치 모드(다른 Unity 프로세스)를 쓰지 않으므로 열려 있는 프로젝트와 충돌하지 않는다. 시드 고정으로 같은 결과가 나온다.
    /// </summary>
    public static class EWBossTrain
    {
        public const string DataDir = "Assets/Game/Data/BossAI", RuntimeDir = "Assets/Game/Resources/EW/BossAI", Doc = "Docs/기획/BOSS_AI.md";
        public const string ReportFile = "Temp/EWBridge/boss_train.txt";
        static Thread worker; static List<QTrainer> trainers; static Dictionary<string, Dictionary<PlayerPolicy, (SimStats scripted, SimStats learned)>> evals;
        static string error; static float startedAt;
        public static bool Running => worker != null;

        [MenuItem("EW/Train Boss AI v1 (6차 표 기반)")]
        public static void Menu()
        {
            if (Running) { Debug.LogWarning("[EW] 보스 AI 학습이 이미 진행 중입니다."); return; }
            var cfg = LoadConfig();
            if (cfg == null) return;
            trainers = new List<QTrainer>(); evals = new Dictionary<string, Dictionary<PlayerPolicy, (SimStats, SimStats)>>(); error = null;
            foreach (var b in cfg.bosses) trainers.Add(new QTrainer(b, cfg));
            startedAt = (float)EditorApplication.timeSinceStartup;
            worker = new Thread(() =>
            {
                try { foreach (var t in trainers) { t.Train(); evals[t.def.id] = t.Evaluate(); } }
                catch (Exception e) { error = e.ToString(); }
            }) { IsBackground = true, Name = "EW boss AI training" };
            worker.Start();
            EditorApplication.update += Poll;
            Debug.Log("[EW] 보스 AI 학습 시작 (" + trainers.Count + " 개, 백그라운드)");
        }

        /// <summary>개발 다리 call 용: 끝날 때까지 기다린다 (몇 초).</summary>
        public static void TrainBlocking()
        {
            var cfg = LoadConfig(); if (cfg == null) return;
            trainers = new List<QTrainer>(); evals = new Dictionary<string, Dictionary<PlayerPolicy, (SimStats, SimStats)>>(); error = null;
            startedAt = (float)EditorApplication.timeSinceStartup;
            foreach (var b in cfg.bosses) { var t = new QTrainer(b, cfg); t.Train(); evals[b.id] = t.Evaluate(); trainers.Add(t); }
            Finish(cfg);
        }

        static BossAIConfig LoadConfig()
        {
            var path = "Assets/Game/Resources/EW/boss_ai_v1.json";   // 7차: 6차 데이터로만 학습한다 (v2 는 EW/Train Boss AI v2)
            if (!File.Exists(path)) { Debug.LogError("[EW] " + path + " 없음"); return null; }
            var cfg = BossAIConfigLoader.Parse(File.ReadAllText(path));
            if (cfg == null) return null;
            var bad = cfg.Validate();
            if (bad.Count > 0) { Debug.LogError("[EW] boss_ai.json 검증 실패: " + string.Join("; ", bad)); return null; }
            return cfg;
        }

        static void Poll()
        {
            if (worker == null) { EditorApplication.update -= Poll; return; }
            if (worker.IsAlive) return;
            EditorApplication.update -= Poll;
            worker = null;
            if (error != null) { Debug.LogError("[EW] 보스 AI 학습 실패: " + error); return; }
            Finish(LoadConfig());
        }

        static string F(double v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        static void Finish(BossAIConfig cfg)
        {
            Directory.CreateDirectory(DataDir); Directory.CreateDirectory(RuntimeDir); Directory.CreateDirectory("Temp/EWBridge");
            string when = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            var md = new StringBuilder();
            md.AppendLine("<!-- train:begin (EW/Train Boss AI 가 덮어쓴다) -->");
            md.AppendLine("### 학습 결과 (" + when + ", 시드 " + cfg.train.seed + ", 에피소드 " + cfg.train.episodes + ", 학습률 " + cfg.train.learningRate + ", 탐험 " + cfg.train.epsilonStart + " -> " + cfg.train.epsilonEnd + ")");
            md.AppendLine();
            md.AppendLine("시뮬레이션 결과이며 실제 게임 플레이가 아니다. 숙련자 승률 목표 구간 " + F(cfg.sim.skilledWinLow) + " ~ " + F(cfg.sim.skilledWinHigh) + ".");
            md.AppendLine();
            var rep = new StringBuilder();
            bool allIn = true;
            foreach (var t in trainers)
            {
                var pol = t.ToPolicy(when);
                var json = JsonUtility.ToJson(pol, false);
                File.WriteAllText(Path.Combine(DataDir, t.def.id + "_policy_v1.json"), json);
                File.WriteAllText(Path.Combine(RuntimeDir, t.def.id + "_policy_v1.json"), json);
                File.WriteAllText(Path.Combine(DataDir, t.def.id + "_train_v1.csv"), t.Csv.ToString());
                var ev = evals[t.def.id];
                var sk = ev[PlayerPolicy.Skilled];
                bool inBand = sk.learned.WinRate >= cfg.sim.skilledWinLow && sk.learned.WinRate <= cfg.sim.skilledWinHigh;
                allIn &= inBand;
                md.AppendLine("#### " + t.def.name + " (" + t.def.id + "): 상태 " + t.Q.Count + "개, " + t.Status);
                md.AppendLine();
                md.AppendLine("| 플레이어 정책 | 학습 전 (규칙 기반) 플레이어 승률 | 학습 전 피해/판 | 학습 전 헛스윙 | 학습 후 플레이어 승률 | 학습 후 피해/판 | 학습 후 헛스윙 |");
                md.AppendLine("|---|---|---|---|---|---|---|");
                foreach (var kv in ev)
                    md.AppendLine("| " + kv.Key + " | " + F(kv.Value.scripted.WinRate) + " | " + kv.Value.scripted.AvgDmg.ToString("0.0") + " | " + F(kv.Value.scripted.WhiffRate) + " | " + F(kv.Value.learned.WinRate) + " | " + kv.Value.learned.AvgDmg.ToString("0.0") + " | " + F(kv.Value.learned.WhiffRate) + " |");
                md.AppendLine();
                var ho = t.HoldoutSkilled();
                md.AppendLine("숙련자 승률: 학습 전 " + F(sk.scripted.WinRate) + ", 학습 후 " + F(sk.learned.WinRate) + (inBand ? " (목표 구간 안)" : " (목표 구간 밖)") + ". 가치표를 고를 때 쓴 판과 같은 판이므로, 다른 시드 120판 검증: 학습 후 " + F(ho.learned) + ", 학습 전 " + F(ho.scripted));
                md.AppendLine();
                rep.AppendLine(t.def.id + " states=" + t.Q.Count + " " + t.Status + " skilled scripted=" + F(sk.scripted.WinRate) + " learned=" + F(sk.learned.WinRate) + (inBand ? " IN" : " OUT") + " holdout learned=" + F(ho.learned) + " scripted=" + F(ho.scripted));
                foreach (var kv in ev) rep.AppendLine("  " + kv.Key + " scripted win=" + F(kv.Value.scripted.WinRate) + " dmg=" + kv.Value.scripted.AvgDmg.ToString("0.0") + " whiff=" + F(kv.Value.scripted.WhiffRate) + " | learned win=" + F(kv.Value.learned.WinRate) + " dmg=" + kv.Value.learned.AvgDmg.ToString("0.0") + " whiff=" + F(kv.Value.learned.WhiffRate));
            }
            float secs = (float)EditorApplication.timeSinceStartup - startedAt;
            md.AppendLine("전체 학습 시간 " + secs.ToString("0.0") + "초. 모든 보스의 학습 후 숙련자 승률이 목표 구간 안: " + (allIn ? "예" : "아니요"));
            md.AppendLine("<!-- train:end -->");
            rep.AppendLine("ALL_IN_BAND=" + allIn + " seconds=" + secs.ToString("0.0"));
            File.WriteAllText(ReportFile, rep.ToString());
            if (File.Exists(Doc))
            {
                var doc = File.ReadAllText(Doc);
                int a = doc.IndexOf("<!-- train:begin"), b = doc.IndexOf("<!-- train:end -->");
                doc = a >= 0 && b > a ? doc.Substring(0, a) + md + doc.Substring(b + "<!-- train:end -->".Length) : doc + "\n" + md;
                File.WriteAllText(Doc, doc);
            }
            AssetDatabase.Refresh();
            Debug.Log("[EW] 보스 AI 학습 끝 (" + secs.ToString("0.0") + "초). 결과: " + DataDir + ", 요약: " + Doc);
        }
    }
}
