# 렌더링 전용 VFX 교체안

## 아우렐리우스 포획 손

- 기존 구현은 `Assets/Game/Scripts/Runtime/Rebuild/Vfx.cs`의 `BlackHands`다. 호출은 `StoryEventsRebuildB.CaptureBody`에 있으며, 각 손을 장식용 `SpriteRenderer`로 생성한다. 그림의 원본은 `Generated/AureliusShadowHand.png`, 35×128 기준 출력은 `Preview/AureliusShadowHand_DRAFT.png`다.
- 새 Unity 리소스는 `Assets/Game/Resources/EW/Vfx/AureliusShadowHand.png`로 가져올 수 있다. Single, Full Rect, Point, no mipmap, 중앙 Pivot과 32 PPU를 사용한다. `Resources.Load<Sprite>("EW/Vfx/AureliusShadowHand")`를 코루틴 시작 시 한 번 호출한다.
- 포획 손은 두 개, 정렬 44, 중심 간격 1.10, 월드 외곽 1.10×4.00, 기존 `Mathf.Lerp` 구간과 0.8초 이동, `Cutscene.Temp`, 사운드 및 흔들림을 그대로 사용한다. `SpriteRenderer.flipX`로 양 손을 거울 대칭으로 표시할 수 있다. 가져오기 실패 시 기존 검은 사각형 경로를 유지한다.
- 전후 비교는 포획 이벤트 직전과 0.20초·0.60초·마지막 프레임에서 각각 한다. 두 손이 동일한 월드 위치와 높이에서 등장하는지 화면과 Transform 로그를 비교한다. 기존 `Collider2D` 수, 캡처 상태 플래그, 선택 타이밍 및 사운드 시작 시점은 동일해야 한다. 경로를 찾는 데 쓰는 강제 프리셋 증거는 일반 플레이 결과와 구분한다.

## 관제 영상 얼룩

- `Vfx.BloodSplatter` 및 `Vfx.ReplayBlood`는 Canvas의 `Image`를 사용해 기존 얼룩을 표시한다. 새 칠을 흰색 알파로 가져오고 현재 붉은 Tint를 유지한다. `Image.sprite`만 할당하며 anchors, 재생 대기, 난수 호출 순서, 레이캐스트 비활성 및 효과음을 유지한다.
- 화면 전역과 감시 영상 안의 표현을 각각 캡처한다. 캡처에서 각 얼룩이 기존 사각형 영역을 벗어나지 않는지, 영상 콘텐츠와 시스템 입력이 가려지거나 차단되는지 확인한다.
- 코드 연결은 이 문서에 제시한 변경안이다. Unity 프로젝트에 연결하기 전에는 DRAFT다.

## Scene 폴더의 등록 FX 8개

- `FX_Smoke`는 P01 원경의 스크롤 연기 기둥과 전투·컷신에 공유된다. `FX_FireBig`는 P01의 지붕 및 중경 불에 공유된다. `FX_Glow`와 `FX_GlowSoft`는 `EWSceneBuilder.Glow`를 통해 맵 조명에 공용된다. 배경·맵 장식 보존을 위해 공유 파일 직접 교체는 보류한다.
- `FX_Fire`는 P01과 연결된 독립 Flipbook 불 스프라이트다. `FX_Ember`, `FX_Ash`, `FX_Dust`는 `AmbientParticles`가 직접 참조하는 2×2 정적 스프라이트다. 해당 세 텍스처를 같은 2×2로 교체해 의미 있는 개별 연출을 추가할 여지는 제한적이다.
- `Registered_FX_Sets.csv`에서 위 스프라이트를 포함한 22개 등록 세트를, `Runtime_Effect_Inventory.csv`에서 호출 지점·기존 PNG 사용·공통 렌더러·개별 스킬 사용을 구분했다.

## 체크포인트 이후 대기 중인 빔 시안

- SonicRibbon, AureliusEmberBeam, AnalyzerPulse, LacrimosaScream 투명 스프라이트는 Preview 폴더에서 검토할 수 있다. 현재 Unity 실행 및 QA 스냅샷의 파일 변경을 피하기 위해 연결하지 않았다.
- 각 시안은 원래 색 구분, 공격 사각형, 예고선, 실제 피해 시간 및 형태를 유지하는 장식층 적용 후보로만 기록한다.


## 후속 텍스처 매핑

`Render_Only_Handoff.csv`에서 레이저 드론 접촉점(M27), 포식자 몸통과 발(M50), 바이너리 분석기 보안 프로그램(M40), 루 전송 입자, 라크리모사 빔의 정확한 적용 지점과 테스트 조건을 확인할 수 있다. 대체 Sprite 가운데 M27·M50·M40용 네 PNG는 원본 Tile_Pixel과 동일한 0.125×0.125 월드 사이즈가 되도록 PPU를 설정했다. PNG와 .meta는 `RenderOnlyReady`에 있으며, 이전 빌드에 이미 포함된 적용분은 다시 덮어쓰지 않는다.

소형 지면 불 `ReadyScene/FX_Fire.png`는 96×24 원본의 16×24 셀 여섯 개에 맞췄다. P01을 구성하는 별도 지면 연출이라 기존 Scene과 배경 파일을 고칠 필요는 없지만, 공유 경로이므로 적용 전 전체 맵 배경 보존 범위와 맞는지 확인한다. 지붕과 원경에 붙는 연기·불은 기존 파일을 유지했다.
