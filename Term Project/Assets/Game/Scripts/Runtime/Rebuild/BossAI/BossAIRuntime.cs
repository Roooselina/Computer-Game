using System;
using UnityEngine;

namespace EW.BossAI
{
    /// <summary>
    /// boss_ai.json (7차 v2 데이터) 와 boss_ai_v1.json (6차 데이터) 읽기 (Unity 쪽). 시뮬레이션은 순수 C# 이라 이 파일을 쓰지 않는다.
    /// </summary>
    public static class BossAIConfigLoader
    {
        static BossAIConfig cached, cachedV1;
        /// <summary>7차 데이터 (Learned_v2 가 쓴다).</summary>
        public static BossAIConfig I => cached ?? (cached = LoadRes("EW/boss_ai"));
        /// <summary>6차 데이터 (Scripted, Learned(v1) 가 쓴다: 6차와 같은 템포와 수치).</summary>
        public static BossAIConfig V1 => cachedV1 ?? (cachedV1 = LoadRes("EW/boss_ai_v1") ?? I);
        static BossAIConfig LoadRes(string path)
        {
            var ta = Resources.Load<TextAsset>(path);
            var c = ta != null ? Parse(ta.text) : null;
            if (c == null && path == "EW/boss_ai") { Debug.LogWarning("[EW] boss_ai.json 이 없어 기본값을 씁니다."); c = new BossAIConfig(); c.Clamp(); }
            return c;
        }
        public static BossAIConfig Parse(string json)
        {
            try { var c = JsonUtility.FromJson<BossAIConfig>(json); c.Clamp(); return c; }
            catch (Exception e) { Debug.LogError("[EW] boss_ai 읽기 실패: " + e.Message); return null; }
        }
        public static void Reload() { cached = null; cachedV1 = null; ComboVerifier.Clear(); }
    }

    /// <summary>
    /// 실행 중 쓰는 두뇌 고르기. 모드는 보스별 (action_tuning.json bossAIModes) 이 먼저, 없으면 전체 bossAIMode.
    /// Learned_v2: 7차 데이터 + MLP 정책 Resources/EW/BossAI/&lt;보스&gt;_policy_v2. 파일이 없거나 형식이 안 맞으면 v1 로.
    /// Learned (= Learned_v1): 6차 데이터 + 표 기반 정책 Resources/EW/BossAI/&lt;보스&gt;_policy_v1. 없거나 안 맞으면 Scripted 로.
    /// Scripted: 6차 데이터 + 규칙 기반 두뇌. Scripted_v2: 7차 데이터 + 규칙 기반 두뇌 (시험용).
    /// </summary>
    public static class BrainFactory
    {
        public static string ModeOverride;   // 테스트용 (모든 보스)
        public static string ModeFor(string bossId)
        {
            if (!string.IsNullOrEmpty(ModeOverride)) return ModeOverride;
            var t = ActionTuning.I;
            if (t.bossAIModes != null) foreach (var m in t.bossAIModes) if (m != null && m.boss == bossId && !string.IsNullOrEmpty(m.mode)) return m.mode;
            return string.IsNullOrEmpty(t.bossAIMode) ? "Scripted" : t.bossAIMode;
        }
        /// <summary>6차 호환: 전체 모드.</summary>
        public static string Mode => !string.IsNullOrEmpty(ModeOverride) ? ModeOverride : string.IsNullOrEmpty(ActionTuning.I.bossAIMode) ? "Scripted" : ActionTuning.I.bossAIMode;

        public struct Made { public BossDef def; public IBossPolicy policy; public BossAgent agent; public string mode; }

        public static Made Create(string bossId, out string note)
        {
            string mode = ModeFor(bossId);
            note = "";
            if (mode == "Scripted_v2")
            {
                // 7차 데이터(템포, 연계 데이터, 보스별 공정성) + 규칙 기반 두뇌: 학습 정책 없이 새 템포를 시험할 때
                var cfg2 = BossAIConfigLoader.I; var def2 = cfg2.Boss(bossId);
                if (def2 != null) { note = "규칙 기반 (7차 데이터)"; return new Made { def = def2, policy = new V1Policy(new ScriptedBrain()), agent = new BossAgent(def2, cfg2), mode = mode }; }
                mode = "Scripted";
            }
            if (mode == "Learned_v2")
            {
                var cfg = BossAIConfigLoader.I; var def = cfg.Boss(bossId);
                string why = null;
                if (def == null) why = "7차 데이터에 보스 없음";
                else
                {
                    try
                    {
                        var ta = Resources.Load<TextAsset>("EW/BossAI/" + bossId + "_policy_v2");
                        if (ta == null) why = "v2 정책 파일 없음";
                        else
                        {
                            var f = JsonUtility.FromJson<PolicyV2File>(ta.text);
                            var agent = new BossAgent(def, cfg);
                            var pol = LearnedV2Policy.From(f, agent, out why);
                            if (pol != null) { note = "학습 정책 v2 (" + f.algorithm + ", " + f.generations + " 세대, 시드 " + f.seed + ")"; return new Made { def = def, policy = pol, agent = agent, mode = mode }; }
                        }
                    }
                    catch (Exception e) { why = "v2 정책 읽기 오류 (" + e.Message + ")"; }
                }
                note = why + ": v1 으로 대체. ";
                mode = "Learned";
            }
            var c1 = BossAIConfigLoader.V1; var d1 = c1.Boss(bossId);
            if (d1 == null) { note += "데이터에 보스 없음"; return new Made(); }
            if (mode == "Learned" || mode == "Learned_v1")
            {
                try
                {
                    var ta = Resources.Load<TextAsset>("EW/BossAI/" + bossId + "_policy_v1");
                    if (ta == null) note += "v1 정책 파일 없음: 규칙 기반으로 대체";
                    else
                    {
                        var p = JsonUtility.FromJson<PolicyFile>(ta.text);
                        var lb = new LearnedBrain(p, d1, c1.learnedMix);
                        if (lb.Valid) { note += "학습 정책 v1 (" + p.episodes + " 에피소드)"; return new Made { def = d1, policy = new V1Policy(lb), agent = new BossAgent(d1, c1), mode = "Learned" }; }
                        note += "v1 정책 행동이 데이터와 다름: 규칙 기반으로 대체";
                    }
                }
                catch (Exception e) { note += "v1 정책 읽기 오류 (" + e.Message + "): 규칙 기반으로 대체"; }
            }
            else note += "규칙 기반";
            return new Made { def = d1, policy = new V1Policy(new ScriptedBrain()), agent = new BossAgent(d1, c1), mode = "Scripted" };
        }
    }
}
