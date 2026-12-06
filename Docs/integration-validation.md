# 로컬 통합 검증 결과

2026-10-09 도감 이미지 교체 슬롯 확장 후 검증: Unity 6000.3.23f1에서 EditMode **64개**, Windows Development Player **183개** 통과. 최종 빌드·Player 종료 코드 0, GPU 버퍼 종료 오류 패턴 0개. 시대·유물·정령·건물·잠금과 공통 UI 그림 교체, 빈 슬롯 대체, 원본 색·9-slice·입력 유지, 동기화 후 그림 참조 보존을 검사했다. 작업대 연결은 구현하지 않았다. 상세 범위와 실제 로그·화면 경로는 [collection-validation.md](collection-validation.md), 후속 작업대 연결 계약과 이미지 교체 안내는 [collection-integration.md](collection-integration.md)를 참고한다. 같은 날 초기 화면 구현은 60개/156개, 확정 데이터 반영은 63개/162개였으며 아래 2026-09-21 기록은 당시 실행 결과다.

검증일: 2026-09-21. Unity 6000.3.23f1 / Windows x64 Development Player / 기본 D3D12 렌더링.

| 검증 | 결과 |
|---|---|
| 스크립트 컴파일 | 통과 |
| 기존 EditMode 미니게임 규칙 테스트 | 20 / 20 통과, 실패·건너뜀 0 |
| 빌드 씬 6개의 Missing Script / 끊어진 오브젝트 참조 | 검사 통과 |
| Windows 개발용 실행 파일 빌드 | 성공, 종료 코드 0 |
| 실제 실행 파일 통합 검사 | 49 / 49 통과, 종료 코드 0 |
| 자산 GUID 중복 / .meta 누락 | 0 / 0 |
| 기존 미니게임 Core·Data 및 패키지·Unity 버전 | 원본 main과 동일 |

통합 검사는 셸과 콘텐츠 씬 로드, 공용 EventSystem/AudioListener 단일성, 프로필 갱신, 홈 버튼·드래그, 하단 탭 선택, 탭별 카메라 격리, URP 출력, 56개 발굴 타일 생성, 타일 클릭 1회당 도구 1회 소비, 모델 및 스프라이트 갱신, 정찰과 피드백, 전역 일시정지 입력 차단, 숨겨진 작업대의 타이머 동결 및 입력 차단, 숨김 일시정지·복귀·씬 재시작, 새 발굴, 화면 비율 변경을 포함합니다.

검사 화면 크기는 540×960, 480×1040, 768×1024입니다. GPU 출력에서 내용이 그려지고 오류 셰이더 색상이 없는지 검사했고, 저장된 화면도 시각적으로 확인했습니다.

## 화면

![통합 작업대](IntegrationScreenshots/02_Workshop.png)

[홈](IntegrationScreenshots/01_Home.png) · [긴 세로 화면](IntegrationScreenshots/Workshop_480x1040.png) · [넓은 세로 화면](IntegrationScreenshots/Workshop_768x1024.png)

## 한계 및 남은 확인

- 검증 중 앱 오류 로그는 없었습니다. 종료 단계에는 ComputeBuffer 해제 및 D3D12 리소스 정리 관련 경고가 남았습니다. 종료 코드는 0이며, 경고의 원인을 이 작업에서 확정하지는 않았습니다.
- 마우스/터치의 포인터 이벤트 전달을 자동 검사했습니다. 실제 Android/iOS 손가락 입력, 노치, 발열·메모리, 백그라운드 복귀 및 스토어 배포 빌드는 별도 확인이 필요합니다.
- 홈·도감·친구는 더미 콘텐츠입니다. 미니게임은 저장소의 기존 테스트 유물 데이터를 사용하며 보상·계정·서버 연동은 없습니다.
- 초기 검증에서는 숨겨서 시작한 창의 비동기 스크린샷 저장이 실패했습니다. 검증 시작 시 화면 크기를 확정하고 동기 캡처로 바꾼 뒤 49개 검사와 여섯 장 캡처가 모두 성공했습니다.
- Unity가 저장/빌드 과정에서 URP 재질 프로필 기본값과 셰이더 사전 필터링/런타임 설정을 갱신한 파일도 포함됩니다. URP 자체를 교체하거나 패키지 버전을 변경하지 않았습니다.

## 재현 및 로그

Unity Editor를 닫고 저장소 루트에서 실행합니다.

```powershell
.\Tools\VerifyIntegration.ps1 -EditorPath 'D:\UnityEditors\6000.3.23f1\Editor\Unity.exe'
```

`Logs/Integration/EditMode.xml`, `Logs/Integration/build-pause.log`, `Logs/Integration/Player-Pause-20260921-191319/verification.txt`가 이번 로컬 실행의 증거입니다. 로그와 빌드 산출물은 Git에서 제외되며, 재검증하면 새 실행 폴더가 생성됩니다.

일반 실행 파일: `Builds/Integrated/Jamkkaebi.exe`. 검증 옵션 없이 실행하면 자동 테스트 없이 조작할 수 있습니다.

이 결과는 위 범위의 통합 검증 통과를 뜻하며 모든 기기에서 무결함을 보장하지 않습니다. 이 검증을 마친 시점에는 통합 작업을 로컬에만 보관했습니다. 이후 사용자 요청으로 2026-09-21에 `feat/mobile-2d-ui-prototype` 브랜치와 PR #3에 통합본을 반영했으며, main 병합은 수행하지 않았습니다.

## 작업대 동결 기본값 적용

작업대의 Background Policy를 Pause While Hidden으로 변경한 후 Windows 실행 파일을 다시 빌드했습니다. 기본 설정 그대로 작업대를 떠났을 때 남은 시간이 변하지 않고, 복귀 시 도구 사용 횟수와 진행 상태를 유지한 채 재개하는 검사를 포함하여 통합 검사 49개가 모두 통과했습니다. 정책은 MainTabs Inspector에서 계속 변경할 수 있습니다.

## 2026-11-05 홈·방문 공용 동작 검증

화면 정책·공용 카메라·공용 선택과 홈/방문 어댑터·씬 연결 후 단계별 검사와 전체 검증을 수행했다. 일반 실행은 EditMode 288 통과/HTTP 3 생략·Player 377 통과, 가장자리 종이 배경 덮임 보강 후 최종 실제 HTTP 실행은 EditMode 291 통과·생략 0/Player 402 통과·빌드와 Player 종료 0·GPU 종료 오류/Exception 0이다. 단계별 디버깅, 캡처, 정확한 증거와 미검증 범위는 [공용 동작 검증](exhibition-shared-behavior-validation.md)을 확인한다. 선택 포커스 기본값은 꺼짐이며 Android/iOS·운영 OAuth 검증을 포함하지 않는다.

## 2026-12-06 PlayMode 게임 화면 크기

- 화면을 보는 PlayMode 테스트(`BuildingDetailShellTests`, `DokkaebiDetailShellTests`, `GachaShellTests`, `LoadingScreenFlowTests`)는 시안 크기 1080×2400 세로에서 돈다. 전에는 1080×1920이었다(처음 만든 로딩 테스트의 값을 뒤의 테스트가 따라 썼다).
- 크기는 실행 전체에 한 번 맞춘다. `Tests/UI/PlayMode/TestScreenSize.cs`(`IPrebuildSetup`·`IPostBuildCleanup`)가 플레이 모드에 들어가기 전에 고르고, 실행이 끝난 뒤 원래 고른 항목으로 되돌린다. 위 클래스가 하나라도 실행에 들어 있으면 그 실행의 모든 테스트가 같은 크기다. 전에는 각 클래스가 테스트마다 크기를 바꿨다 되돌려서, Game 뷰가 Free Aspect인 채 전체를 돌리면 나머지 테스트는 창 크기로 돌고 실행 도중 화면 크기가 계속 바뀌었다(사용자 지적). 그 무렵 `DokkaebiDetailShellTests.ClarityChangesTheChoices`가 한 번 정령 9를 누르지 못하고 실패했다. 다시 돌리면 통과해 원인을 하나로 짚지는 못했다.
- 같은 크기의 사용자 항목(예: 「1080x2400 Portrait」)이 있으면 그것을 고르고, 없을 때만 「Jamkkaebi PlayMode test」 항목을 잠시 더했다가 지운다. 예전 테스트가 되돌릴 때마다 남긴 항목(「Gacha portrait」, 「… previous」 등)도 함께 지운다. 항목을 고르고 지우는 공개 API가 없어 에디터 내부 형식을 리플렉션으로 쓰며, 찾지 못하면 로그만 남긴다.
- 크기 항목 목록은 사용자 설정(`~/Library/Preferences/Unity/Editor-5.x/GameViewSizes.asset`)이라 같은 PC의 모든 프로젝트·편집기가 함께 쓴다. 이 정리 코드가 없는 브랜치나 클론에서 테스트를 돌리면 옛 항목이 다시 생긴다(확인 중에 다른 클론의 배치 실행이 옛 항목을 다시 써 넣었고, 이 에디터의 다음 실행이 지웠다).
- 확인(2026-12-06, 이 PC, Unity 6000.3.23f1 에디터, Game 뷰가 Free Aspect인 상태에서 임시 TestRunnerApi 스크립트로 PlayMode 전체): 127개 통과. 준비·정리가 실행 전후 한 번씩 돌았고(로그 `Executing IPrebuildSetup for: Jamkkaebi.Tests.UI.PlayMode.TestScreenSize.`), 도깨비 상세 테스트가 화면 1080×2400을 기록했다. 끝난 뒤 Game 뷰는 Free Aspect로 돌아오고 크기 목록에는 사용자 항목만 남았다.
- `ResponsiveLayoutTests`(같은 날 추가)는 예외로 테스트 안에서 화면 크기를 여러 번 바꾼다(화면 비율 대응 회귀). 테스트마다 정리에서 1080×2400으로 되돌려, 뒤에 도는 테스트는 실행 기본 크기에서 돈다. 크기 항목은 `TestScreenSize.EntryName` 하나만 쓰고 실행이 끝나면 지워진다.
- **확인하지 않은 것:** 명령줄 배치 실행(`-batchmode -runTests`). 그때는 Game 뷰가 없어 항목을 고르지 않고 크기만 맞추는데, 그 경로는 실행해 보지 않았다. 이 테스트 클래스들을 뺀 실행은 Game 뷰의 크기를 바꾸지 않는다.

## 2026-12-06 타이틀 화면

- 확인(2026-12-06, 이 PC, Unity 6000.3.23f1 배치 실행, 필터로 관련 테스트만): EditMode `LoadingScreenTests`·`ExhibitionCameraTests`·`LoginBuildTests`·`ModelDownloadTests`·`LoginFlowTests`·`ServerSessionResumeTests`·`WorkbenchSpiritDetailLayoutTests`·`DokkaebiDetailViewTests` 181개 통과. PlayMode `LoadingScreenFlowTests`·`LoginScreenTests`·`SessionExpiryShellFlowTests` 29개 통과(모의 모드의 빈 홈, 1080×2400). 타이틀 시작·홈이 비친 모습·걷은 뒤·모델 묻기 화면을 찍어(`Logs/Loading/shots/`) 눈으로 보았다.
- **확인하지 않은 것:** 도깨비·유물이 놓인 홈에서 구멍으로 다가가는 장면(모의 모드 홈에는 놓인 것이 없다), 서버 모드의 실제 배치 읽기와 10초 제한, 노치 기기·다른 화면 비율, 기기 빌드와 OAuth 로그인 뒤 타이틀로 돌아오는 길, 필터 밖의 테스트.
- 위 확인 뒤에 덮는 동안 홈 아이콘·보물상자 아이콘을 숨기고, 모의 모드 홈에 봉이 하나를 세워 두었다. `LoadingScreenFlowTests`가 구멍이 그 도깨비를 비추고 아이콘이 숨었다가 돌아오는지 본다. 같은 날 로컬 체크아웃에서 다시 확인했다(배치 실행):
  - EditMode `LoadingScreenTests`·`ExhibitionCameraTests`·`ArrangeModeTests`·`HousingSpiritDragTests`·`LoginBuildTests`·`DokkaebiDetailScreenTests` 159개 중 158개 통과. 실패 1개는 `DokkaebiDetailScreenTests.FocusPutsTheSpiritAboveThePanelAndZoomsPastTheViewLimit`(판 위치가 0으로 잡힘)로, 이번 변경이 건드리지 않은 상세 화면 배치를 본다. `main`(c9f1d49)에서도 같은 값(0)으로 실패해 이번 변경 전부터 있던 실패다(`DokkaebiDetailScreenTests` 54개 중 이것만 실패).
  - PlayMode `LoadingScreenFlowTests`·`DokkaebiDetailShellTests`·`ArrangeModeShellTests`·`GachaShellTests`·`ScreenshotModeShellTests`·`LoginScreenTests` 35개 통과(타이틀 테스트의 단언 순서를 한 번 고친 뒤 `LoadingScreenFlowTests` 4개를 다시 돌림). `title-focus.png`에서 봉이가 구멍 안에 서고 아이콘이 숨은 것을 눈으로 보았다.
- 2026-12-07: 로딩이 끝나면 저절로 걷지 않고 "화면을 터치하세요"를 띄워 누를 때 걷게 바꿨다(0.5초 머물기는 없앰). 다운로드 안내 문구는 "추가 파일은 뒤에서 받고, 다음 실행부터 적용돼요."로 바꿨다. 확인(배치 실행): EditMode `LoadingScreenTests` 14개, PlayMode `LoadingScreenFlowTests` 4개 통과, `LoginScreenTests`·`SessionExpiryShellFlowTests`는 바꾸지 않았고 같은 실행에서 통과했다. `title-focus.png`에서 막대 자리에 "화면을 터치하세요"가 뜬 것을 보았다. 실제 기기에서 손가락으로 누르는 것은 확인하지 않았다(테스트는 클릭 이벤트를 흉내 낸다).
- 같은 날 "화면을 터치하세요"를 Pretendard Medium 36pt로 바꾸고 다른 화면의 터치 안내처럼 깜빡이게 했다. 확인(배치 실행): EditMode `LoadingScreenTests` 15개, PlayMode `LoadingScreenFlowTests` 4개 통과. 프레임마다 찍은 영상(`Logs/Loading/title-tap-after-5s.mp4`, 5초 기다린 뒤 터치)에서 나타남·흐려짐·또렷해짐을 보았다.
- 같은 날 문구를 다른 화면과 같은 "화면을 터치하세요"(`WorkbenchText.TapHint`)로 맞췄다.
