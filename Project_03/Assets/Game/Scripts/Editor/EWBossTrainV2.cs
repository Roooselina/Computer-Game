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
    /// 2026-11-28 7차 5번: 보스 AI v2 학습 (EW/Train Boss AI v2). 진화 전략(EsTrainer, 순수 C#)을 백그라운드 스레드에서 돌린다 (에디터가 멈추지 않는다).
    /// 보스마다 시드 3개(trainV2.seeds)를 차례로, 시간 예산 trainV2.minutesPerBoss 를 시드 수로 나눠 쓰고, 일찍 수렴하면 조기 종료한다.
    /// 체크포인트(trainV2.checkpointEvery 세대마다): Output/BOSS_AI_TRAIN/checkpoints/&lt;보스&gt;_s&lt;시드&gt;.json, 학습 로그 CSV: Output/BOSS_AI_TRAIN/&lt;보스&gt;_s&lt;시드&gt;.csv.
    /// 끝나면 (메인 스레드) 검증 120판으로 시드를 고르고 Assets/Game/Data/BossAI/&lt;보스&gt;_policy_v2.json 과 실행용 사본 Resources/EW/BossAI 에 쓴다.
    /// "이어서 학습" 은 체크포인트에서 세대, 파라미터, Adam 상태, 최선 대응 플레이어 풀을 되살려 남은 예산만큼 더 돈다.
    /// 같은 코드를 에디터 밖(dotnet 실행기)에서도 돌릴 수 있다. 7차 학습 결과는 그 실행기로 만들었다 (BOSS_AI.md 참고).
    /// </summary>
    public static class EWBossTrainV2
    {
        public const string Out = "Output/BOSS_AI_TRAIN", DataDir = "Assets/Game/Data/BossAI", RuntimeDir = "Assets/Game/Resources/EW/BossAI", ConfigPath = "Assets/Game/Resources/EW/boss_ai.json";
        static Thread worker; static volatile bool cancel; static string error;
        static readonly List<(string boss, int seed, EsTrainer tr)> done = new List<(string, int, EsTrainer)>();
        static readonly Queue<string> logs = new Queue<string>();
        static string outDir = Out; static bool writePolicies = true;
        public static bool Running => worker != null;

        [MenuItem("EW/Train Boss AI v2/All Bosses")] static void All() => Start(null, false);
        [MenuItem("EW/Train Boss AI v2/Resume All (from checkpoints)")] static void ResumeAll() => Start(null, true);
        [MenuItem("EW/Train Boss AI v2/Meilin")] static void M() => Start("meilin", false);
        [MenuItem("EW/Train Boss AI v2/Lacrimosa")] static void L() => Start("lacrimosa", false);
        [MenuItem("EW/Train Boss AI v2/Aurelius Phase 1")] static void A1() => Start("aurelius1", false);
        [MenuItem("EW/Train Boss AI v2/Aurelius Phase 2")] static void A2() => Start("aurelius2", false);
        [MenuItem("EW/Train Boss AI v2/Aurelius Phase 3")] static void A3() => Start("aurelius3", false);
        [MenuItem("EW/Train Boss AI v2/Security Program")] static void S() => Start("security", false);
        [MenuItem("EW/Train Boss AI v2/Cancel")] static void Cancel() { cancel = true; }

        static BossAIConfig Load()
        {
            var cfg = BossAIConfigLoader.Parse(File.ReadAllText(ConfigPath));
            if (cfg == null) return null;
            var bad = cfg.Validate();
            if (bad.Count > 0) { Debug.LogError("[EW] boss_ai.json 검증 실패: " + string.Join("; ", bad)); return null; }
            return cfg;
        }

        static string Ck(string boss, int seed) => Path.Combine(outDir, "checkpoints", boss + "_s" + seed + ".json");

        /// <summary>학습 시작 (백그라운드). only 가 null 이면 모든 보스. minutes 가 0 보다 크면 보스당 시간 예산을 그 값으로.</summary>
        public static void Start(string only, bool resume, float minutes = -1f, string dir = null, bool policies = true)
        {
            if (Running) { Debug.LogWarning("[EW] 보스 AI v2 학습이 이미 진행 중입니다."); return; }
            var cfg = Load(); if (cfg == null) return;
            outDir = dir ?? Out; writePolicies = policies;
            Directory.CreateDirectory(Path.Combine(outDir, "checkpoints"));
            cancel = false; error = null; done.Clear();
            float perBoss = minutes > 0 ? minutes : cfg.trainV2.minutesPerBoss;
            foreach (var b in cfg.bosses) ComboVerifier.Get(b, cfg);   // 검증은 메인 스레드에서 미리 (결과는 데이터마다 같다)
            worker = new Thread(() =>
            {
                try
                {
                    foreach (var b in cfg.bosses)
                    {
                        if (only != null && b.id != only) continue;
                        double budget = perBoss * 60.0 / Math.Max(1, cfg.trainV2.seeds.Length);
                        foreach (var seed in cfg.trainV2.seeds)
                        {
                            if (cancel) break;
                            var tr = new EsTrainer(b, cfg, seed) { cancel = () => cancel };
                            string ck = Ck(b.id, seed);
                            if (resume && File.Exists(ck)) { tr.FromCheckpoint(JsonUtility.FromJson<EsCheckpoint>(File.ReadAllText(ck))); lock (logs) logs.Enqueue(b.id + " 시드 " + seed + ": " + tr.generation + " 세대부터 이어서"); }
                            tr.onCheckpoint = t =>
                            {
                                File.WriteAllText(ck, JsonUtility.ToJson(t.ToCheckpoint()));
                                File.WriteAllText(Path.Combine(outDir, b.id + "_s" + seed + ".csv"), t.Csv.ToString());
                                if (t.last != null) lock (logs) logs.Enqueue(b.id + " 시드 " + seed + " " + t.last);
                            };
                            tr.Train(budget);
                            lock (done) done.Add((b.id, seed, tr));
                        }
                    }
                }
                catch (Exception e) { error = e.ToString(); }
            }) { IsBackground = true, Name = "EW boss AI v2 training" };
            worker.Start();
            EditorApplication.update += Poll;
            Debug.Log("[EW] 보스 AI v2 학습 시작 (" + (only ?? "전체") + (resume ? ", 이어서" : "") + ", 보스당 " + perBoss + "분, 스레드 " + Math.Max(1, Environment.ProcessorCount - 2) + ")");
        }

        static void Poll()
        {
            lock (logs) while (logs.Count > 0) Debug.Log("[EW] v2 학습: " + logs.Dequeue());
            if (worker == null) { EditorApplication.update -= Poll; return; }
            if (worker.IsAlive) return;
            EditorApplication.update -= Poll;
            worker = null;
            if (error != null) { Debug.LogError("[EW] 보스 AI v2 학습 실패: " + error); return; }
            Finish();
        }

        /// <summary>보스마다 시드 중 검증 120판에서 목표 구간 안이고 적합도가 가장 높은 것을 고른다 (메인 스레드).</summary>
        static void Finish()
        {
            var sum = new StringBuilder();
            var byBoss = new Dictionary<string, List<(int seed, EsTrainer tr)>>();
            lock (done) foreach (var d in done) { if (!byBoss.TryGetValue(d.boss, out var l)) byBoss[d.boss] = l = new List<(int, EsTrainer)>(); l.Add((d.seed, d.tr)); }
            foreach (var kv in byBoss)
            {
                EsTrainer pick = null; EsTrainer.ValStats pickStats = null; float[] pickW = null;
                foreach (var (seed, tr) in kv.Value)
                {
                    var w = tr.best ?? tr.theta; var st = tr.Validate(w, 120);
                    sum.AppendLine(kv.Key + " 시드 " + seed + ": " + tr.Status + ", 검증 " + st);
                    bool better = pick == null || (st.inBand && !pickStats.inBand) || (st.inBand == pickStats.inBand && st.fitness > pickStats.fitness);
                    if (better) { pick = tr; pickStats = st; pickW = w; }
                }
                if (pick == null) continue;
                var pol = pick.ToPolicy(pickW, DateTime.Now.ToString("yyyy-MM-dd HH:mm"), "OpenAI-ES (대칭 샘플링, 순위 정규화, Adam), MLP " + pick.inputs + "-" + pick.Hidden1 + "-" + pick.Hidden2 + "-" + pick.outputs, pickStats);
                var json = JsonUtility.ToJson(pol);
                if (writePolicies)
                {
                    Directory.CreateDirectory(DataDir); Directory.CreateDirectory(RuntimeDir);
                    File.WriteAllText(Path.Combine(DataDir, kv.Key + "_policy_v2.json"), json);
                    File.WriteAllText(Path.Combine(RuntimeDir, kv.Key + "_policy_v2.json"), json);
                }
                else File.WriteAllText(Path.Combine(outDir, kv.Key + "_policy_v2.json"), json);
                sum.AppendLine(kv.Key + " 채택 시드 " + pick.seed);
            }
            File.WriteAllText(Path.Combine(outDir, "editor_train_summary.txt"), sum.ToString());
            if (writePolicies) AssetDatabase.Refresh();
            Debug.Log("[EW] 보스 AI v2 학습 끝\n" + sum);
        }

        /// <summary>개발 다리 call 용 짧은 시험: 메이린 0.3분 (시드 3개), 결과는 Temp/EWBossTrainV2Smoke (정책 파일을 덮어쓰지 않는다). 그 뒤 같은 폴더에서 이어서 0.15분.</summary>
        public static void SmokeTest()
        {
            string dir = "Temp/EWBossTrainV2Smoke";
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Start("meilin", false, 0.3f, dir, false);
            EditorApplication.update += SmokeResume;
        }
        static void SmokeResume()
        {
            if (Running) return;
            EditorApplication.update -= SmokeResume;
            Start("meilin", true, 0.15f, "Temp/EWBossTrainV2Smoke", false);
        }
    }
}
