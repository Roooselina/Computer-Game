using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace EW.EditorTools
{
    /// <summary>
    /// 2026-11-30 최종 정리: 사용자 음원과 사운드 설정을 게임에 넣는다.
    /// 1) Tools/sound_import.py 가 SourceAssets/Sound 의 음원을 Assets/Game/Audio/Story/&lt;id&gt; 로 복사한다 (원본은 그대로).
    /// 2) 이 메뉴가 가져오기 설정(긴 음악은 스트리밍)을 맞추고 SoundBank 에셋(Resources/EW/Audio/SoundBank)을 만든다.
    ///    음원 목록은 Tools/sound_ids.json, 신호 목록(사운드 설정 문서의 지시)은 Tools/sound_cues.json 에서 읽는다.
    /// 이미 있는 항목은 덮어쓰지 않는다 (사용자가 인스펙터에서 고친 값을 지킨다). "덮어쓰기" 메뉴만 json 값으로 되돌린다.
    /// </summary>
    public static class EWSoundSetup
    {
        public const string AudioDir = "Assets/Game/Audio/Story", BankPath = "Assets/Game/Resources/EW/Audio/SoundBank.asset";
        const string IdsJson = "Tools/sound_ids.json", CuesJson = "Tools/sound_cues.json";

        [Serializable] class IdRow { public string file, id, bus; public float volume = 1f, loopStart, loopEnd; }
        [Serializable] class IdList { public List<IdRow> items = new List<IdRow>(); }
        [Serializable] class CueFile { public string defaultAmbience; public float defaultAmbienceVolume = 1f; public List<string> noDefaultAmbienceMaps = new List<string>(); public List<SoundCue> cues = new List<SoundCue>(); public List<SoundReplace> replace = new List<SoundReplace>(); public List<VolRow> volumes = new List<VolRow>(); public List<HeightFade> heightFades = new List<HeightFade>(); }
        [Serializable] class VolRow { public string id; public float volume = 1f; public float loopStart = -1f, loopEnd = -1f; }

        [MenuItem("EW/Sound/Build Sound Bank (keep edits)")] public static void Build() => Run(false);
        [MenuItem("EW/Sound/Rebuild Sound Bank (overwrite from Tools json)")] public static void Rebuild() => Run(true);

        public static void Run(bool overwrite)
        {
            ImportSettings();
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            if (bank == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(BankPath));
                bank = ScriptableObject.CreateInstance<SoundBank>();
                AssetDatabase.CreateAsset(bank, BankPath);
            }
            var ids = JsonUtility.FromJson<IdList>("{\"items\":" + File.ReadAllText(IdsJson) + "}");
            int addS = 0, addC = 0, upd = 0;
            foreach (var r in ids.items)
            {
                var e = bank.sounds.Find(s => s.id == r.id);
                bool isNew = e == null;
                if (isNew) { e = new SoundEntry { id = r.id }; bank.sounds.Add(e); addS++; }
                if (isNew || overwrite || e.clip == null)
                {
                    e.displayName = Path.GetFileNameWithoutExtension(r.file);
                    e.clip = FindClip(r.id);
                    e.bus = r.bus == "Bgm" ? SoundBus.Bgm : r.bus == "Ambience" ? SoundBus.Ambience : r.bus == "Ui" ? SoundBus.Ui : SoundBus.Sfx;
                    if (isNew || overwrite) { e.volume = r.volume <= 0 ? 1f : r.volume; e.loopStart = r.loopStart; e.loopEnd = r.loopEnd; }
                    if (!isNew) upd++;
                }
            }
            if (File.Exists(CuesJson))
            {
                var cf = JsonUtility.FromJson<CueFile>(File.ReadAllText(CuesJson));
                if (overwrite || string.IsNullOrEmpty(bank.defaultAmbience)) { bank.defaultAmbience = cf.defaultAmbience; bank.defaultAmbienceVolume = cf.defaultAmbienceVolume; bank.noDefaultAmbienceMaps = new List<string>(cf.noDefaultAmbienceMaps); bank.heightFades = new List<HeightFade>(cf.heightFades); }
                foreach (var c in cf.cues)
                {
                    int i = bank.cues.FindIndex(x => x.id == c.id);
                    if (i < 0) { bank.cues.Add(c); addC++; }
                    else if (overwrite) bank.cues[i] = c;
                }
                foreach (var r in cf.replace)
                {
                    int i = bank.replace.FindIndex(x => x.legacy == r.legacy);
                    if (i < 0) bank.replace.Add(r); else if (overwrite) bank.replace[i] = r;
                }
                foreach (var v in cf.volumes)
                {
                    var e = bank.sounds.Find(s => s.id == v.id); if (e == null) continue;
                    if (overwrite || addS > 0) { e.volume = v.volume; if (v.loopStart >= 0) e.loopStart = v.loopStart; if (v.loopEnd >= 0) e.loopEnd = v.loopEnd; }
                }
            }
            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();
            SoundBank.ReloadForTests();
            string msg = "[EW] SoundBank: 음원 " + bank.sounds.Count + " (새로 " + addS + ", 고침 " + upd + "), 신호 " + bank.cues.Count + " (새로 " + addC + "), 바꾸기 " + bank.replace.Count + (overwrite ? " (덮어쓰기)" : "");
            Debug.Log(msg);
            File.WriteAllText("Temp/EWBridge/sound_bank.txt", msg + "\n" + Check(bank));
        }

        static AudioClip FindClip(string id)
        {
            foreach (var ext in new[] { ".ogg", ".mp3", ".wav" })
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/" + id + ext);
                if (c != null) return c;
            }
            return null;
        }

        /// <summary>가져오기 설정: 20초가 넘는 음악은 스트리밍 (메모리), 짧은 효과음은 미리 풀어 둔다 (지연 없음). Vorbis 품질 0.6.</summary>
        public static void ImportSettings()
        {
            AssetDatabase.Refresh();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as AudioImporter; if (imp == null) continue;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                float len = clip != null ? clip.length : 0f;
                var s = imp.defaultSampleSettings;
                var want = len > 20f ? AudioClipLoadType.Streaming : len > 4f ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                bool changed = s.loadType != want || s.compressionFormat != AudioCompressionFormat.Vorbis || Mathf.Abs(s.quality - 0.6f) > 0.01f;
                if (!changed) continue;
                s.loadType = want; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.6f;
                s.preloadAudioData = want != AudioClipLoadType.Streaming;
                imp.defaultSampleSettings = s;
                imp.SaveAndReimport();
            }
        }

        /// <summary>점검: 음원 없음, 신호가 부르는 없는 소리, 반복 구간이 음원보다 긴 것.</summary>
        public static string Check(SoundBank b)
        {
            var bad = new List<string>();
            foreach (var s in b.sounds) { if (s.clip == null) bad.Add("음원 없음 " + s.id); else if (s.loopEnd > s.clip.length + 0.01f || s.loopStart >= s.clip.length) bad.Add("반복 구간이 음원 밖 " + s.id); }
            foreach (var c in b.cues) foreach (var a in c.actions) if (!string.IsNullOrEmpty(a.sound) && b.Get(a.sound) == null) bad.Add("신호 " + c.id + " 의 없는 소리 " + a.sound);
            foreach (var r in b.replace) if (!string.IsNullOrEmpty(r.sound) && b.Get(r.sound) == null) bad.Add("바꾸기 " + r.legacy + " 의 없는 소리 " + r.sound);
            return bad.Count == 0 ? "점검 문제 없음" : string.Join("\n", bad);
        }
    }
}
