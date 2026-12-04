# 사운드 조정 안내서 (코드 없이)

이 문서는 BGM과 효과음의 음량, 시작 타이밍, 페이드, 반복, 피치 등을 **코드를 고치지 않고** Unity 에디터에서 바꾸는 방법을 단계별로 설명한다.
사운드 지시 원문은 `Docs/설정/사운드 설정.md`, 지시와 신호의 대응표는 `Output/Audio/Audio_Mapping.csv` 에 있다.

---

## 1. 한눈에 보기

모든 사운드 설정은 **한 파일**에 모여 있다.

```
Assets/Game/Resources/EW/Audio/SoundBank.asset
```

Unity 의 Project 창에서 이 파일을 클릭하면 Inspector 에 다음 묶음이 보인다.

| Inspector 묶음 | 하는 일 | 자주 바꾸는 값 |
|---|---|---|
| Use Bank | 켜면 새 사운드 체계, 끄면 예전 합성음으로 돌아간다 | 보통 켜 둔다 |
| Default Ambience / Volume | 모든 맵에 깔리는 기본 환경음 (3. 연구실 소리) | 음량 |
| No Default Ambience Maps | 기본 환경음을 깔지 않는 맵 목록 | 맵 추가, 삭제 |
| **Sounds** (92개) | 음원 하나하나의 기본값 | 음량, 피치, 반복 구간 |
| **Cues** (194개) | "언제 무엇을 어떻게 틀지" (장면별 지시) | 지연, 시작 위치, 페이드, 장면별 음량 |
| Replace | 예전 합성 효과음을 새 음원으로 바꿔 내기 | 바꿀 음원 |
| Height Fades | 맵 안에서 높이에 따라 음량 줄이기 (비상 계단 경고등) | 꼭대기 음량 |
| Tuning (게임 감각값) | 경비봇 소리 거리, 레이저 거리, 숨기 발소리 비율 등 | 거리, 비율 |

**Play 모드 중에 바꿔도 된다.** SoundBank 는 에셋(ScriptableObject)이라 Play 모드에서 바꾼 값이 Play 를 끈 뒤에도 남는다.
장면을 보면서 값을 조금씩 바꾸고, 마음에 들면 그대로 두면 된다. (반대로, 실수로 바꾼 값도 남으므로 git 으로 되돌릴 수 있게 커밋해 두는 것을 권한다.)

---

## 2. 소리 크기 바꾸기

### 2-1. 게임 전체에서 어떤 소리를 크게 / 작게 (가장 흔한 경우)

1. `SoundBank.asset` 선택
2. **Sounds** 목록을 펼친다. 각 줄의 이름은 음원 id 이다 (예: `lu_walk` = 루 걷는소리_default). 원본 파일 이름은 `Display Name` 칸에 있다.
3. 그 소리의 **Volume** 을 바꾼다. 1 이 원본 크기, 0.5 는 절반, 2 는 두 배 (최대 2).

이 값은 그 음원이 나오는 **모든 장면**에 곱해진다.

### 2-1-1. 처음 음량은 측정값으로 맞춰 두었다

`Output/Audio/Loudness_Check.csv` 에 음원 92개의 크기(가장 큰 0.4초 구간 RMS)를 재어 두었다. 같은 버스 안에서 중앙값과 6dB 넘게 차이 나는 34개는 **차이의 절반만큼** Sounds 의 Volume 을 맞췄다 (원래 균형을 다 지우지 않으려고 절반만). 루 걷는 소리는 일부러 작게 두었다.
이 값은 귀로 들은 결과가 아니라 측정값이므로, 들어 보고 Volume 을 고치면 된다.

**주의: Unity 의 소리 크기는 1 을 넘을 수 없다.** Volume 2 는 "플레이어 설정 음량이 낮을 때 덜 작아진다" 정도의 의미다. 원본 자체가 작은 음원(문 열리는 소리, 나뭇잎, 루 점프 등)을 더 크게 하려면 원본 파일을 키워서 다시 넣어야 한다 (5-3 순서).

### 2-2. 특정 장면에서만 크기를 바꾸기

예: "C02 에서 베넬을 만난 뒤 경고등 80%" 만 70% 로 바꾸고 싶다.

1. **Cues** 목록에서 그 장면의 신호를 찾는다. 각 신호의 `Spec` 칸에 사운드 설정 문서의 원문 지시가 적혀 있으니 Inspector 위쪽 검색이나 `Audio_Mapping.csv` 로 찾는다. (이 예에서는 id `c02_snap`)
2. 그 신호의 **Actions** 를 펼친다. `Loop` 동작(sound = alarm_light)의 **Volume** 을 0.8 에서 0.7 로 바꾼다.

장면별 Volume 은 음원 기본 Volume 에 곱해진다 (예: 음원 1.0 × 장면 0.7 = 0.7).

### 2-3. 이미 재생 중인 소리를 장면 중간에 줄이기

`SetVolume` 동작을 쓴다. 예: `m58_alarm_half` 신호는 맵 M58 에 들어오면 `alarm` 채널을 0.5 로 줄인다.
- **Volume**: 바꿀 크기
- **Fade In** 칸: SetVolume 에서는 "바뀌는 데 걸리는 시간(초)" 으로 쓴다

### 2-4. 플레이어 설정 화면의 음량 (버스)

게임 안 ESC → 설정에서 플레이어가 바꾸는 슬라이더다. 개발자가 따로 맞출 필요는 없다.

| 설정 화면 항목 | 버스 | 해당 음원 |
|---|---|---|
| 전체 음량 | Master | 모든 소리 |
| 음악 | BGM | `bgm_*`, `emergency_bass`, `predator_bass` |
| 환경음 | Ambience | 연구실 소리, 경고등, 낌새, 불타는 건물, 수용소 신음, 포식자 예열음, 포식자 작동음 |
| 효과음 | SFX | 나머지 효과음 |
| UI 소리 | UI | 아이콘 터치 소리, 메뉴 소리 |

음원이 어느 버스에 속하는지는 Sounds 의 **Bus** 칸에서 바꾼다.
(예: 경고등을 "음악" 슬라이더로 조절되게 하려면 alarm_light 의 Bus 를 Bgm 으로.)

---

## 3. 타이밍 바꾸기

### 3-1. 시작 지연(Delay)과 시작 위치(Offset)는 다르다

| 칸 | 뜻 | 예 |
|---|---|---|
| **Delay** | 신호가 온 뒤 **기다렸다가** 재생을 시작한다 (초) | 0.5 → 대사가 뜨고 0.5초 뒤에 소리 |
| **Offset** | 음원 파일의 **몇 초 지점부터** 재생한다 (초) | 0.45 → 폭발소리의 앞 0.45초를 건너뛰고 재생 |

예: 에너지 충전 미니게임에서 초록 칸을 맞히면 나는 폭발소리(신호 `charge_hit`)는 문서 지시대로 `Offset 0.45` 이다.

### 3-2. 소리를 중간에 끊기 (Cut After)

`PlayOnce` 동작의 **Cut After** 가 0 보다 크면 그 시간(초) 뒤에 0.15초 동안 줄이며 끊는다 (딱 끊기는 소리 방지).
여러 번 반복되는 큰 소리는 꼬리가 길어 겹쳐 쌓이므로 끊어 두었다: 포식자 추격의 쾅 1.4초, 라비엘 착지 1.6초, 승강기 통로 착지 1.2초, 라크리모사 광역 3초, 도트 공격의 에너지 빔 0.8초.
아우렐리우스 손(72초 음원)은 채널 `aur_hand` 로 틀어, 분석기로 넘어갈 때 "전부 페이드 아웃" 에서 함께 꺼진다. (StopAll 은 채널과 아직 울리는 한 번 재생 소리를 모두 줄인다.)
예: 아우렐리우스 푸른 바닥 공격의 예고 소리 `aurelius1_blue` 는 예고 시간 1.0초만큼만 난다 (`Cut After 1.0`).

### 3-3. 신호가 오는 순간 자체를 바꾸기

신호의 **Trigger** 칸이 "언제" 를 정한다. 대사 줄에 붙은 신호는 다른 줄로 옮길 수 있다.

| Trigger 형식 | 언제 | 예 |
|---|---|---|
| `line:대사id#번호` | 그 대사의 그 줄이 화면에 나올 때 (번호는 0부터) | `line:n_b_talk#4` = "너, 개조된 실험체 루... 맞지?" |
| `say:대사id` | 그 대사의 첫 줄이 나올 때 | `say:n_c_sil` |
| `text:글자` | 어떤 대사 줄에 그 글자가 들어 있을 때 | `text:쥐잡이` |
| `map:맵id` | 그 맵에 들어올 때 (다시 들어와도, 죽고 다시 시작해도) | `map:M20` |
| `leave:맵id` | 그 맵을 나갈 때 | `leave:M50` |
| `cut:연출id` / `cutend:연출id` | 연출이 시작될 때 / 끝날 때 | `cut:s_lockdown` |
| `choice:대사id#번호` | 선택지에서 그 번호를 골랐을 때 (0부터) | `choice:n_d_ask#0` = 도망치기 |
| `flag:플래그` | 진행 플래그가 새로 켜질 때 | `flag:lab_alarm` |
| `code:이름` | 게임 코드가 보내는 신호 (점프, 대시, 보스 스킬 등) | `code:lu_jump` |
| `act:이름` | 연출 동작 안의 순간 (던지기의 벽 충돌 등) | `act:wallthrow:wall` |

대사 id 와 줄 번호는 `Assets/Game/Data/Dialogue/dialogue_ko.json` 에서 찾는다 (`"id": "n_b_talk"` 의 `lines` 순서).
`code:` 와 `act:` 신호의 목록은 이 문서 끝의 **7. 신호 색인** 에 있다. 이 신호들은 코드가 보내므로 이름을 바꾸면 안 된다 (새 신호를 만들려면 코드가 필요하다).

### 3-4. 같은 장면을 다시 볼 때 소리를 다시 낼지 (Once)

신호의 **Once** 를 켜면 그 저장 데이터에서 한 번만 울린다. 기본은 꺼져 있다 (죽고 다시 시작하면 장면 소리도 다시 난다).

### 3-5. 진행 상황에 따라 켜고 끄기 (If Flags / Unless Flags)

같은 맵에 여러 번 들어오는 경우(분쇄기 홀 M50 등) 이야기 단계에 따라 다르게 틀 때 쓴다.
- **If Flags**: 적은 플래그가 **모두** 켜져 있을 때만 (쉼표로 여러 개)
- **Unless Flags**: 적은 플래그 중 **하나라도** 켜져 있으면 울리지 않는다

예: `m50_susp` (M50 배경 낌새 소리) 는 `Unless Flags = k_ready` → 008 에게 계획을 알린 뒤(유인 작전 단계)에는 낌새 소리를 깔지 않는다.

---

### 3-6. UI, 대화창, 피격 소리 (2026-11-30 추가)

| 신호 | 음원 | 순간 | 겹침 방지 (코드) |
|---|---|---|---|
| `ui_move` | ui.mp3 (0.35초에서 끊음) | 선택지에서 A/D 로 선택이 실제로 바뀔 때 | 누르고 있으면 0.15초에 한 번까지 |
| `ui_confirm` | ui.mp3 (끝까지) | 선택지 확정 | 확정할 때 한 번 |
| `dialogue_open` | 대화창.mp3 | 대화창이 열릴 때 | 빠르게 여닫아도 0.3초에 한 번 |
| `lu_hurt` | 루 다쳤을 때.mp3 | 루가 실제로 다쳤을 때 (무적이면 없음) | 0.35초에 한 번 (무적 시간 안의 공격은 다치지 않아 소리도 없다) |

글자가 나올 때의 소리는 기존 타이핑 소리(합성 `sfx_text`) 그대로다. 확정 전용 음원이 없어 확정과 이동은 같은 ui.mp3 를 쓴다 (확정은 끝까지, 이동은 짧게). 확정음을 따로 만들면 5-3 순서로 넣고 `ui_confirm` 의 Sound 만 바꾸면 된다.
겹침 방지 간격(0.15, 0.3, 0.35초)은 코드 상수다 (`ChoiceBar.MoveSoundGap`, `DialogueBox.OpenSoundGap`, `PlayerController.HurtSoundGap`).

## 4. 페이드, 반복, 피치, 공간감

### 4-1. 페이드 인 / 페이드 아웃

- **Fade In** (Loop, PlayChannel, PlayOnce): 0 에서 목표 크기까지 커지는 시간(초)
- **Fade Out** (Stop, StopAll): 지금 크기에서 0 까지 줄어드는 시간(초)

예: 포식자 추격 맵을 벗어나면 포식자 소리가 1.5초에 걸쳐 사라진다 = 신호 `m49_after_chase` 의 Stop 동작들 `Fade Out 1.5`.

### 4-2. 반복 (Loop) 과 반복 구간

동작 종류로 반복 여부를 정한다.

| 동작 (Op) | 뜻 |
|---|---|
| PlayOnce | 한 번 재생 (겹쳐 재생 가능, 채널 없음) |
| Loop | 채널에서 **반복** 재생. 같은 채널에 다른 소리가 오면 서로 교차 페이드 |
| PlayChannel | 채널에서 **한 번** 재생 (나중에 Stop 으로 끊을 수 있다) |
| Stop | 그 채널을 Fade Out 시간에 걸쳐 끈다 |
| SetVolume | 그 채널의 크기를 바꾼다 |
| StopAll | 모든 채널을 끈다 (장면 전환, 엔딩) |

**반복 구간**: 음원 전체가 아니라 일부만 반복하려면 Sounds 에서 그 음원의 **Loop Start / Loop End** (초) 를 적는다.
처음 한 번은 0초부터 재생하고, Loop End 에 닿으면 Loop Start 로 돌아간다. Loop End 가 0 이면 음원 끝까지.

| 음원 | 반복 구간 | 문서 지시 |
|---|---|---|
| bot_patrol (경비봇 돌아다니는 소리) | 0.5 ~ 1.0 초 | 0.5초에서 1초동안 무한반복 |
| predator_bass (포식자_bass) | 3 ~ 4 초 | 3초에서 4초 무한 재생 |
| predator_run (포식자 작동음) | 1.1 초 ~ 끝 | 1.1초 ~ 끝까지 무한재생 |

### 4-3. 채널

`Channel` 칸은 반복 소리를 담는 자리 이름이다 (예: `bgm`, `alarm`, `suspicion`, `pred_bass`). 같은 채널에 새 소리를 틀면 이전 소리가 교차 페이드로 바뀐다.
그래서 BGM 은 모두 `bgm` 채널을 쓰고, 다음 곡이 오면 자연스럽게 넘어간다. Stop 이나 SetVolume 은 채널 이름으로 대상을 가리킨다.

코드가 직접 다루는 채널 이름(바꾸면 안 됨): `lab`(기본 환경음), `lu_walk`(걷는 소리), `bot_patrol`, `bot_suspicion`, `lu_charge`(충전), `laser_warm`(레이저 예열음).

### 4-4. 피치 (Pitch)

- Sounds 의 **Pitch**: 그 음원의 기본 빠르기 (1 = 원본)
- 동작의 **Pitch**: 그 장면에서만 곱한다. 예: `lac_bots` (경비봇 달려드는 소리) 는 포식자 작동음을 **1.3배속**.

### 4-5. 공간감 (Spatial Blend)

Sounds 의 **Spatial Blend** 는 0 = 화면 전체에 고르게(2D), 1 = 위치에 따라(3D) 이다.
이 게임의 효과음은 모두 화면 소리로 재생하므로 **0 을 권장**한다. 1 로 올리면 소리가 작아지거나 한쪽으로 치우칠 수 있다.

---

## 5. 자주 하는 작업

### 5-1. 소리 하나 끄기
신호의 **Enabled** 를 끈다. 코드 신호(`code:`)의 경우 신호가 꺼져 있으면 예전 합성음이 대신 난다(있는 경우).
아예 무음으로 만들려면 신호를 켠 채 Actions 를 비운다.

### 5-2. 다른 음원으로 바꾸기
그 신호 동작의 **Sound** 칸을 다른 음원 id 로 바꾼다. 음원 id 목록은 Sounds 목록 또는 `Audio_Mapping.csv`.

### 5-3. 새 음원 넣기 (빠진 음원 2개 포함)
문서에 있지만 파일이 없는 지시 2개는 신호만 만들어 두었다 (`c01_discharge` "3. 전기 대폭발 소리", `analyzer_arrive` "바이너리 분석기 ost").

1. 음원 파일을 `SourceAssets/Sound` 에 넣는다.
2. `Tools/sound_ids.json` 에 한 줄 추가: `{"file": "파일이름.wav", "id": "새_id", "bus": "Sfx"}` (BGM 이면 `"Bgm"`)
3. 명령 창에서 `python Tools/sound_import.py` (WAV 는 OGG 로 바꿔 `Assets/Game/Audio/Story` 에 넣는다)
4. Unity 메뉴 **EW → Sound → Build Sound Bank (keep edits)** (Inspector 에서 고친 값은 그대로 두고 새 음원만 더한다)
5. 그 신호(예: `c01_discharge`)의 Actions 에 `PlayOnce`(BGM 이면 `Loop`, Channel `bgm`) 를 추가하고 Sound 칸에 새 id

### 5-4. 기본 환경음(3. 연구실 소리)을 어떤 맵에서 빼기
**No Default Ambience Maps** 에 맵 id 를 추가한다. 지금은 프롤로그 마을(P01, P02), 숲 회상(M54, M62, M55), 콘크리트 아래(M46) 가 빠져 있다.
문서는 "모든 맵은 디폴트로 3. 연구실 소리" 라고 했지만, 연구소 밖 장면(불타는 마을, 숲 회상, 무너진 건물 아래)에는 어울리지 않아 뺐다. 문서대로 모든 맵에 넣으려면 이 목록을 비운다.

### 5-5. 처음 상태로 되돌리기
- Inspector 에서 고친 값만 되돌리려면: git 에서 `SoundBank.asset` 을 되돌린다.
- 문서 기준 초기값으로 다시 만들려면: `python Tools/sound_cues_gen.py` → Unity 메뉴 **EW → Sound → Rebuild Sound Bank (overwrite from Tools json)**. **Inspector 에서 고친 값이 모두 덮어써진다.**

---

## 6. 소리가 안 날 때 확인 순서

1. SoundBank 의 **Use Bank** 가 켜져 있는가
2. 그 신호의 **Enabled** 가 켜져 있는가, **If Flags / Unless Flags** 조건에 막히지 않았는가
3. 그 음원의 Sounds **Volume**, 장면 동작의 **Volume** 이 0 이 아닌가
4. 게임 설정의 해당 버스 음량이 0 이 아닌가 (2-4 표)
5. 음원 점검: Unity 메뉴 **EW → Sound → Build Sound Bank** 를 누르면 `Temp/EWBridge/sound_bank.txt` 에 "음원 없음", "반복 구간이 음원 밖" 같은 문제가 적힌다 ("점검 문제 없음" 이 정상)
6. 신호 이름 점검: Test Runner 의 EditMode 시험 `SoundBankDataTests` 를 돌리면 대사 줄, 맵, 플래그, 코드 신호를 잘못 적은 신호를 모두 알려 준다
7. 실행 기록: Play 중 `[Audio]` 오브젝트의 SoundDirector 가 최근 400개의 실행 기록(`SoundDirector.Log`)을 가지고 있다. 시험 `FP_Sound_RouteTrace_AllRoutes` 는 세 갈래 전체의 실행 신호를 `Temp/EWBridge/sound_trace.txt` 에 남긴다

---

## 7. 설정 위치 색인

### 7-1. SoundBank (Assets/Game/Resources/EW/Audio/SoundBank.asset)

| 항목 | 위치 | 단위 / 범위 |
|---|---|---|
| 새 사운드 체계 켜기 | Use Bank | 켜기 / 끄기 |
| 기본 환경음 | Default Ambience, Default Ambience Volume | 음원 id, 0 ~ 1 |
| 기본 환경음 뺄 맵 | No Default Ambience Maps | 맵 id 목록 |
| 음원 기본 음량 | Sounds → Volume | 0 ~ 2 (1 = 원본) |
| 음원 기본 피치 | Sounds → Pitch | 0.25 ~ 3 |
| 반복 구간 | Sounds → Loop Start, Loop End | 초 |
| 공간감 | Sounds → Spatial Blend | 0 (권장) ~ 1 |
| 버스 | Sounds → Bus | Bgm, Ambience, Sfx, Ui |
| 장면 신호 켜기 | Cues → Enabled | |
| 언제 | Cues → Trigger | 3-3 표 |
| 한 번만 | Cues → Once | |
| 진행 조건 | Cues → If Flags, Unless Flags | 플래그 이름, 쉼표 |
| 무엇을 | Cues → Actions → Op, Sound, Channel | 4-2 표 |
| 시작 지연 | Actions → Delay | 초 |
| 시작 위치 | Actions → Offset | 초 |
| 페이드 인 / 바뀌는 시간 | Actions → Fade In | 초 |
| 페이드 아웃 | Actions → Fade Out | 초 |
| 장면별 음량 | Actions → Volume | 0 ~ 2 (음원 음량에 곱함) |
| 장면별 피치 | Actions → Pitch | 0.25 ~ 3 (곱함) |
| 중간에 끊기 | Actions → Cut After | 초, 0 = 끝까지 |
| 예전 합성음 바꾸기 | Replace → Legacy, Sound, Volume | 현재: 아이템 줍기 `sfx_pickup` → 아이템 픽업 |
| 높이 페이드 | Height Fades → Map, Channel, Top Scale, Bottom Pad, Top Pad | 현재: M23 비상 계단의 alarm 채널, 꼭대기 0 |
| 경비봇 소리 들리는 거리 | Tuning → Guard Hear Range | 유닛 (기본 12) |
| 의심 게이지 소리를 끄는 경비봇 수 | Tuning → Guard Susp Max | 대 (기본 3, 이보다 많이 오르면 소리 끔) |
| 레이저 예열음 들리는 거리 | Tuning → Laser Hear Range | 유닛 (기본 5) |
| 숨기·웅크리기 걷는 소리 비율 | Tuning → Crouch Step Scale | 0 ~ 1 (기본 0.3 = 30%) |
| 에너지 충전 소리 크기 범위 | Tuning → Charge Volume Min / Max | 0 ~ 1 (게이지 0 → 가득) |
| 에너지 충전 소리 피치 범위 | Tuning → Charge Pitch Min / Max | (게이지 0 → 가득) |
| C01 문 소리 뒤 연구원 등장까지 최대 대기 | Tuning → Lab Door Max Wait | 초 (기본 1.5) |
| 포식자 추격 쾅 간격 | Tuning → Predator Step Every | 초 (기본 1) |

### 7-2. 게임 설정 (플레이어용, PlayerPrefs)

ESC → 설정: 전체 음량, 음악, 환경음, 효과음, UI 소리. 저장 키 `master`, `music`, `amb`, `sfx`, `ui`.

### 7-3. 음원 파일

| 위치 | 내용 |
|---|---|
| `SourceAssets/Sound` | 원본 음원 92개 (사용자 제공, 고치지 않음) |
| `Assets/Game/Audio/Story` | 게임에 쓰는 사본 (WAV 는 OGG 로 변환, MP3 는 그대로). 가져오기 설정: 20초 넘는 곡은 Streaming, 4초 넘으면 Compressed In Memory, 그 밖은 Decompress On Load, Vorbis 품질 0.6 |
| `Tools/sound_ids.json` | 원본 파일 이름 ↔ 음원 id ↔ 버스 ↔ 반복 구간 |
| `Output/Audio/sound_files.csv` | 변환 결과 (길이, 채널, 샘플레이트, 크기) |

### 7-4. 코드 신호 색인 (이름을 바꾸면 안 되는 것)

| 신호 | 보내는 곳 | 순간 |
|---|---|---|
| `code:title` | 타이틀 화면 | 타이틀이 열릴 때 |
| `code:desktop_icon` | 컴퓨터 안(P03) 아이콘 | 인터넷, 안내서, 접속 기록 아이콘을 만질 때 |
| `code:pc_send` | 강제 전송 연출 | 창이 압축되며 끌려갈 때 |
| `code:c01_door` | 실험실 C01 | 연구원이 들어오기 직전 (소리 길이만큼 기다린 뒤 등장) |
| `code:c01_discharge` | 실험실 C01 | 전기 응축 시작 |
| `code:c01_alarm` | 실험실 C01 | 경고등 빨간불 |
| `code:c02_shake` `code:c02_snap` `code:c02_venelle_jump` `code:c02_venelle_land` | 격리 복도 C02 | 문 쾅 흔들림 / 손가락 튕김 / 베넬 점프 / 착지 |
| `code:venelle_fight_start` `code:venelle_defeated` | 베넬전 | 시작 / 쓰러진 뒤 |
| `code:venelle_dash` `code:venelle_attack` `code:venelle_pressure_mark` `code:venelle_pressure` `code:venelle_grab_dash` `code:venelle_throw_land` | 베넬 보스 | 대시 / 일반 공격 적중 / 압력 영역 표시 / 압력 폭발 / 잡기 돌진 / 루가 바닥에 던져짐 |
| `code:lu_walk` `code:lu_dash` `code:lu_jump` `code:lu_hurt` | 루 | 걷기 시작 / 대시 / 점프 / 실제로 다침 |
| `code:ui_move` `code:ui_confirm` `code:dialogue_open` | 선택지, 대화창 | 선택 바뀜 / 확정 / 대화창 열림 |
| `code:venelle_door` | 베넬 방 문 | 해킹 대사 뒤 문이 열리는 순간 |
| `code:skill_q` `code:skill_e` `code:skill_r` `code:skill_f` | 기술 | 그 슬롯의 기술을 썼을 때 |
| `code:bot_patrol` `code:bot_suspicion` `code:bot_attack` | 경비봇 | 가까운 봇이 움직이기 시작 / 의심 게이지가 오르기 시작 / 공격 |
| `code:laser_near` `code:laser_far` | 레이저 | 레이저에 가까워짐 / 멀어짐 |
| `code:chase_start:이름` `code:chase_end:이름` `code:chase_stall:이름` `code:chase_shot:이름` | 추격 | 시작 / 도착 / 파이프로 막음 / 탄 발사 (이름: RushMonsters, CorpsePredatorChase, LabWingGuards) |
| `code:predator_chase_step` | 포식자 추격 | Predator Step Every 초마다 |
| `code:predator_patrol_move` `code:predator_patrol_stop` | 분쇄기 홀 포식자 | 움직이기 시작 / 멈춤 |
| `code:lift_impact` | 승강기 추락 | 화면이 검게 될 때 |
| `code:gate_hack` | 음산한 입구 | 해킹 |
| `code:light_flicker_m20` `code:light_flicker_dark` | 불 켜기 | 지하 처리소 / 베넬이 쭈그린 어두운 방 |
| `code:hold_start` `code:hold_end` | 용액 뿌리기 미니게임 | Space 누름 / 뗌 |
| `code:grinder_charge` `code:grinder_hit` `code:grinder_end` | 에너지 충전 미니게임 | 채우기 시작 / 초록 칸 성공 / 끝 |
| `code:predator_shot_1` ~ `_3` `code:predator_collapse` `code:predator_collapse_end` | 분쇄기 앞 포식자 | 용액+방전 1~3번째 / 쓰러지기 시작 / 땅에 닿음 |
| `code:tree_interact` | 숲 회상 | 나무 흔들기 |
| `code:lu_knock` | 관찰실 계단 | 문 두드림 (한 번 칠 때마다) |
| `code:raviel_land` | 라비엘(괴물 토끼) | 뛰어서 바닥에 닿을 때 |
| `code:shaft_land` | 승강기 통로 오르기 | 한 번 뛰어올라 창살을 잡을 때마다 |
| `code:security_spawn` | 바이너리 분석기 | 보안 프로그램 생성 |
| `code:limit:대사id` | 한계 방출 연출 | n_v_limit1 (분석기 전기 공격), n_v_limit2 (탈출 차징), n_w_limit3 (아우렐리우스 1차 뒤) |
| `code:circuit_timer_start` `code:circuit_wrong` `code:circuit_fail` `code:circuit_ok` | 회로 탈출 | 타이머 시작 / 잘못된 회로 / 시간 초과 / 정답 |
| `code:boss_start:보스` `code:boss_end:보스` | 패턴 보스 | 전투(단계) 시작 / 체력 0 (보스: meilin, lacrimosa, security, aurelius1, aurelius2, aurelius3) |
| `code:boss:보스.스킬` | 패턴 보스 | 스킬 시작 (예고 표시 시작) |
| `code:bosshit:보스.스킬` | 패턴 보스 | 공격이 실제로 들어가는 순간 (맞든 안 맞든) |
| `code:final_boom` `code:m46_light` `code:m46_boom` `code:crash` | 엔딩 | 아우렐리우스 폭발 / 콘크리트 아래 불빛 시도 / 마지막 폭발 / 신호 없음 화면 |
| `act:reveal:이름` `act:reveal_end:이름` | 연출 동작 reveal | 실루엣이 걷기 시작 / 다 걸음 |
| `act:meilindrop:throw` `act:meilindrop:land` | 메이린 등장 | 베넬이 루를 던짐 / 루 착지 |
| `act:grabthrow:run` `:grab` `:throw` `:hit` | 베넬이 루를 문 밖으로 | 뛰어옴 / 잡음 / 던짐 / 벽에 부딪힘 |
| `act:wallthrow:wall` `act:wallthrow:floor` | 라비엘이 루를 벽에 | 벽에 닿음 / 바닥에 떨어짐 |
| `act:hurl:leap` `act:hurl:wall` | 라비엘이 라크리모사를 | 뛰어오름 / 벽에 맞음 |
| `act:pinraviel` | 경비봇이 라비엘을 덮침 | 라비엘이 쓰러짐 |
| `act:scan` `act:scan_end` | 분석기 스캔 | 스캔 시작 / 끝 |

보스 스킬 이름: 메이린 roller, needles, stab, floorNeedles, ceilingNeedles, skewer, feint / 라크리모사 shockwave, resonance, laser, scream, collapse / 보안 프로그램 ring, aimed, scan / 아우렐리우스 1·3단계 blackHand, floorElectric, barrage, 2단계 acid, spray, needles, ceiling, shockwave, laser.


## 2차 폴리싱 설정

캡슐 소환은 `pc_send`의 클립 내부 2.0초 지점에서 재생하고 0.65초 페이드 인한다. 베넬의 구두·착지, 쓰레기장 전용 발소리와 기본 OST, ESC, 노크, 관찰실 페이드, 라크리모사 전투 및 자폭 필드의 최신 값과 확인 경로는 [2차 조정표](Round2/Editable_Parameters.md)에 있다.

## 3차 폴리싱

INTRO 스킵, 라크리모사 전투 OST, 아웃트로 페이드의 현재 설정은 [3차 오디오 기록](Round3/Audio_Regression_Report.md)에 있다.


## 5차 오디오 조정

- M37 라크리모사 첫 대화는 `StoryEventsRebuildB.LacMeet`에서 전용 OST를 시작한다. SoundBank의 `lac_fight` 큐는 같은 `bgm_lacrimosa_ost`를 사용한다. 기본 페이드인은 0.45초다.
- 아우렐리우스 아웃트로는 `EndingScreens.CreditsDuration`의 실제 스크롤 길이를 사용한다. `StoryEvents.OutroFadeStart`는 0.5로 시작 배율 1을 유지한다. 진행률 1에서 0으로 종료하고 `FinalEnd`에서 채널을 정리한다.
- [음원 확인 및 수정 결과](Round5/Audio_Revision_Report.md)

## 6차 라크리모사 타이밍

SoundBank의 `lac_departure_line`은 `display:n_t_arrive#18`에서 재생한다. 대화 첫 글자가 나타날 때 낌새 채널과 전용 OST를 각각 0.65초로 교차 전환한다. `lac_fight`는 스킵과 체크포인트 복구용이며 같은 음원이 재생 중이면 이어간다. 전투 직후 `Capture`에서 전용 OST를 페이드아웃한다.
