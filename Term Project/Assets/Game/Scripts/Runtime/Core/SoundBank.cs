using System;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>소리 버스 (설정 메뉴의 음량 묶음).</summary>
    public enum SoundBus { Bgm, Ambience, Sfx, Ui }

    /// <summary>
    /// 2026-11-30 최종 정리: 음원 하나의 기본 설정. 인스펙터에서 바꾼다 (Assets/Game/Resources/EW/Audio/SoundBank.asset).
    /// 음원 안의 반복 구간(loopStart ~ loopEnd, 초)을 정하면 그 구간만 되풀이한다 ("3초에서 4초 무한 재생" 같은 지시).
    /// </summary>
    [Serializable]
    public class SoundEntry
    {
        [Tooltip("코드와 신호(cue)에서 부르는 이름 (영문)")] public string id;
        [Tooltip("사운드 설정 문서의 원래 파일 이름")] public string displayName;
        public AudioClip clip;
        public SoundBus bus = SoundBus.Sfx;
        [Range(0f, 2f)] public float volume = 1f;
        [Range(0.25f, 3f)] public float pitch = 1f;
        [Tooltip("반복 구간 시작 (초). loopEnd 가 0 이면 음원 끝까지")] public float loopStart;
        [Tooltip("반복 구간 끝 (초). 0 이면 음원 끝")] public float loopEnd;
        [Tooltip("0 = 2D (화면 어디서나 같은 크기), 1 = 3D")] [Range(0f, 1f)] public float spatialBlend;
        [TextArea(1, 3)] public string note;
    }

    /// <summary>신호(cue) 동작 종류.</summary>
    public enum CueOp
    {
        [Tooltip("한 번 재생 (효과음)")] PlayOnce,
        [Tooltip("채널에서 반복 재생 (배경음, 환경음, 반복 효과음)")] Loop,
        [Tooltip("채널에서 한 번 재생하고 끝나면 멈춤 (긴 음악을 반복 없이)")] PlayChannel,
        [Tooltip("채널 멈춤 (fadeOut 초에 걸쳐)")] Stop,
        [Tooltip("채널 음량만 바꿈 (volume 배율, fadeIn 초에 걸쳐)")] SetVolume,
        [Tooltip("모든 채널 멈춤 (fadeOut 초)")] StopAll,
    }

    /// <summary>
    /// 신호 하나가 하는 일 하나. 시작 지연(delay: 신호가 온 뒤 몇 초 기다렸다 재생)과 시작 위치(offset: 음원의 몇 초 지점부터 재생)는 다르다.
    /// </summary>
    [Serializable]
    public class CueAction
    {
        public CueOp op = CueOp.PlayOnce;
        [Tooltip("SoundEntry.id (Stop, SetVolume, StopAll 은 비워도 된다)")] public string sound;
        [Tooltip("반복, 멈춤, 음량 동작의 채널 이름 (예: bgm, lab, alarm, suspicion, predator_bass). 비우면 소리 id")] public string channel;
        [Tooltip("신호가 온 뒤 기다리는 시간 (초)")] public float delay;
        [Tooltip("음원 안의 시작 위치 (초)")] public float offset;
        [Tooltip("서서히 커지는 시간 (초). SetVolume 은 바뀌는 시간")] public float fadeIn;
        [Tooltip("멈출 때 서서히 작아지는 시간 (초)")] public float fadeOut;
        [Tooltip("이 동작의 음량 배율 (음원 기본 음량에 곱한다)")] [Range(0f, 2f)] public float volume = 1f;
        [Tooltip("재생 빠르기 배율 (음원 기본 피치에 곱한다)")] [Range(0.25f, 3f)] public float pitch = 1f;
        [Tooltip("PlayOnce 또는 PlayChannel 에서 이 시간(초) 뒤에 페이드아웃. 0 이면 끝까지")] public float cutAfter;
    }

    /// <summary>
    /// 신호: 언제(trigger) 무엇을(actions). trigger 형식
    ///  text:대사 일부        그 글이 들어 있는 대사 줄이 나올 때 (예: text:개조된 실험체 루)
    ///  say:대사id            그 대사 묶음이 시작될 때
    ///  line:대사id#번호      그 대사 묶음의 그 줄이 나올 때
    ///  map:맵id              그 맵에 들어갔을 때 (화면이 열린 뒤),  leave:맵id  그 맵을 떠날 때
    ///  cut:연출id / cutend:연출id   연출 시작, 끝
    ///  choice:대사id#선택번호        선택지를 골랐을 때
    ///  flag:플래그                    그 플래그가 켜질 때
    ///  code:이름              게임 코드가 직접 보내는 신호 (점프, 대시, 경비봇, 포식자 등. 목록은 Audio_Tuning_Guide.md)
    /// 같은 신호를 여러 번 받으면 매번 실행한다 (once 를 켜면 한 판에 한 번).
    /// </summary>
    [Serializable]
    public class SoundCue
    {
        public string id;
        public bool enabled = true;
        public string trigger;
        [Tooltip("켜면 저장 데이터마다 한 번만 (같은 장면을 다시 보면 다시 울리지 않는다)")] public bool once;
        [Tooltip("이 진행 플래그들이 모두 켜져 있을 때만 (쉼표로 여러 개). 비우면 조건 없음")] public string ifFlags;
        [Tooltip("이 진행 플래그 중 하나라도 켜져 있으면 울리지 않는다 (쉼표로 여러 개)")] public string unlessFlags;
        public List<CueAction> actions = new List<CueAction>();
        [TextArea(1, 4)] [Tooltip("사운드 설정 문서의 해당 지시")] public string spec;
    }

    /// <summary>맵 안에서 루가 위로 올라갈수록 채널 음량을 줄인다 (비상 계단의 경고등).</summary>
    [Serializable]
    public class HeightFade
    {
        public string map;
        public string channel;
        [Tooltip("맵 꼭대기에서의 음량 배율 (0 이면 꼭대기에서 안 들림)")] [Range(0f, 1f)] public float topScale = 0f;
        [Tooltip("맵 바닥에서 이만큼 위까지는 그대로 (유닛)")] public float bottomPad = 1f;
        [Tooltip("맵 꼭대기에서 이만큼 아래에서 topScale 이 된다 (유닛)")] public float topPad = 2f;
    }

    /// <summary>예전 합성 효과음 바꾸기: legacy (예: sfx_dash) 를 sound 로 (비우면 소리 없음).</summary>
    [Serializable] public class SoundReplace { public string legacy; public string sound; [Range(0f, 2f)] public float volume = 1f; [TextArea(1, 2)] public string note; }

    /// <summary>소리 설정 전체 (음원 목록 + 신호 목록 + 맵 기본 환경음). Resources/EW/Audio/SoundBank.</summary>
    [CreateAssetMenu(menuName = "EW/Sound Bank", fileName = "SoundBank")]
    public class SoundBank : ScriptableObject
    {
        [Tooltip("끄면 예전 합성 소리만 쓴다 (비교용)")] public bool useBank = true;

        [Header("게임 감각값 (코드 없이 조정)")]
        [Range(0.05f, 2f)] public float finalShakeAmplitude = 0.85f;
        [Min(0f)] public float finalShakeDuration = 1.6f;
        [Min(0f)] public float finalShakeFrequency = 18f;
        [Min(0.1f)] public float finalShakeFalloff = 1.7f;
        [Range(150f, 22000f)] public float finalLowPassCutoff = 750f;
        [Min(0f)] public float finalAudioRecovery = 2.2f;
        [Range(0f, 1f)] public float finalTinnitusVolume = 0.22f;
        [Min(0f)] public float finalTinnitusOffset;
        [Min(0f)] public float finalTinnitusDuration = 1.6f;
        [Min(0.02f)] public float finalTinnitusFadeOut = 0.45f;
        [Tooltip("이 거리(유닛) 안의 움직이는 경비봇만 돌아다니는 소리를 낸다")] public float guardHearRange = 12f;
        [Tooltip("의심 게이지가 오르는 경비봇이 이보다 많으면 게이지 소리를 내지 않는다 (문서: 수가 너무 많아지면 더 재생하지 마)")] public int guardSuspMax = 3;
        [Tooltip("이 거리(유닛) 안으로 레이저에 다가가면 포식자 예열음 (가까울수록 크게)")] public float laserHearRange = 5f;
        [Tooltip("숨기, 웅크려 걷기 때 걷는 소리 비율 (문서: 30%)")] [Range(0f, 1f)] public float crouchStepScale = 0.3f;
        [Tooltip("에너지 충전 소리: 게이지 0 일 때 크기")] [Range(0f, 1f)] public float chargeVolumeMin = 0.35f;
        [Tooltip("에너지 충전 소리: 게이지 가득일 때 크기")] [Range(0f, 1f)] public float chargeVolumeMax = 1f;
        [Tooltip("에너지 충전 소리: 게이지 0 일 때 피치")] [Range(0.25f, 3f)] public float chargePitchMin = 0.85f;
        [Tooltip("에너지 충전 소리: 게이지 가득일 때 피치")] [Range(0.25f, 3f)] public float chargePitchMax = 1.25f;
        [Tooltip("C01: 문 열리는 소리 뒤 연구원이 들어오기까지 최대 대기 (초). 소리가 더 짧으면 소리 길이만큼")] public float labDoorMaxWait = 1.5f;
        [Tooltip("포식자 추격(M22): 포식자 쾅 간격 (초)")] public float predatorStepEvery = 1f;
        [Tooltip("모든 맵의 기본 환경음 (사운드 설정: 모든 맵은 디폴트로 3. 연구실 소리)")] public string defaultAmbience = "lab_room";
        [Range(0f, 2f)] public float defaultAmbienceVolume = 1f;
        [Tooltip("기본 환경음을 틀지 않는 맵 (프롤로그 마을, 숲, 회상 등)")] public List<string> noDefaultAmbienceMaps = new List<string>();
        public List<SoundEntry> sounds = new List<SoundEntry>();
        public List<SoundCue> cues = new List<SoundCue>();
        [Tooltip("예전 합성 효과음(sfx_*)을 이 소리로 바꿔 낸다. sound 를 비우면 그 합성음을 끈다")] public List<SoundReplace> replace = new List<SoundReplace>();
        [Tooltip("맵 안에서 높이에 따라 채널 음량 줄이기 (예: 비상 계단 M23 의 경고등)")] public List<HeightFade> heightFades = new List<HeightFade>();

        public SoundReplace ReplaceFor(string legacyId) { foreach (var r in replace) if (r != null && r.legacy == legacyId) return r; return null; }

        [NonSerialized] Dictionary<string, SoundEntry> map;
        public SoundEntry Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (map == null || map.Count != sounds.Count) { map = new Dictionary<string, SoundEntry>(); foreach (var s in sounds) if (s != null && !string.IsNullOrEmpty(s.id)) map[s.id] = s; }
            return map.TryGetValue(id, out var e) ? e : null;
        }

        static SoundBank cached; static bool tried;
        public static SoundBank I
        {
            get
            {
                if (cached == null && !tried) { tried = true; cached = Resources.Load<SoundBank>("EW/Audio/SoundBank"); }
                return cached;
            }
        }
        public static void ReloadForTests() { cached = null; tried = false; }
    }
}
