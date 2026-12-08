# Jamkkaebi

잠깨비의 Unity 클라이언트입니다. 상자에서 얻은 유물을 작업대에서 정화해 도깨비로 깨우고, 도깨비와 건물을 홈(전시관)에 놓고, 친구의 홈을 방문합니다. 대상 플랫폼은 Android입니다.

이 문서는 2026-12-05의 `main` 기준입니다. 세부 계약은 아래에 연결한 `Docs/` 문서와 코드가 기준이며, `Docs/`의 문서는 날짜별 후속 단락이 쌓인 기록이므로 뒤의 단락까지 함께 읽습니다.

## 실행

1. Git LFS를 설치하고 저장소 루트에서 `git lfs pull`을 실행합니다.
2. 라이선스가 있는 소리 파일은 비공개 저장소 `SolyiPark/jamkkaebi-licensed-assets`에 있고, `Assets/_Licensed`에 git submodule로 붙어 있습니다.
   - 권한이 있으면 GitHub Desktop으로 클론할 때 함께 받습니다. 이미 클론한 저장소에서는 **Repository > Open in Terminal**에서 `git submodule update --init`을 한 번 실행합니다.
   - 권한이 없으면 이 폴더가 비고 배경음·효과음만 나지 않습니다. 컴파일과 실행은 됩니다.
   - **출시 빌드는 비공개 저장소 권한이 있는 곳에서만 만듭니다.**
   - 소리 파일을 바꿀 때는 비공개 저장소와 클라이언트에 두 번 커밋합니다. 자세한 순서는 [사운드 시스템](Docs/sound-system.md)을 봅니다.
3. Unity Hub에 **이 저장소 루트**를 추가하고 Unity **6000.3.23f1**로 엽니다.
4. `Assets/Jamkkaebi/Scenes/UIPrototype.unity`(셸)를 열고 Play를 실행합니다.
   `Prototype > Open UI Prototype` 메뉴로 세로형 Game 뷰도 설정할 수 있습니다.

서버 주소를 주지 않으면 **모의 모드**로 돕니다. 로그인 화면을 거치지 않고, 유물·도감·배치·친구 같은 가짜 게임 데이터는 Play 세션 동안만 유지됩니다. 도깨비와의 대화 기억만은 모의 모드에서도 기기 파일(`Application.persistentDataPath`의 `npc_memory.json`)에 남아 다음 실행으로 이어집니다.

셸을 직접 열면 로딩 화면이 하는 일(로그인 화면으로 보내기, 기기에 남긴 로그인 잇기)을 건너뜁니다. 서버 주소만 주고 셸을 직접 열면 로그인되지 않은 채로 뜹니다. 에디터에서 로그인 흐름을 보려면 `Assets/Jamkkaebi/Scenes/Loading.unity`를 열고 Play합니다.

### 서버 모드

서버 주소는 Inspector(`LoadingScreen`과 `SharedRecords`의 서버 기본 주소, 두 값은 같아야 함) → 환경 변수 `JAMKKAEBI_SERVER_URL` → 빌드할 때 넣은 주소 순으로 찾습니다. 저장소의 씬과 자산에는 주소가 들어 있지 않습니다.

- 빌드는 `Loading.unity`에서 시작합니다. 로딩 화면이 서버 주소와 로그인 상태를 보고 셸이나 `Login.unity`로 넘깁니다.
- 로그인은 구글·카카오이며 시스템 브라우저를 다녀와 `jamkkaebi://auth` 주소로 돌아옵니다. 새 계정은 닉네임을 정한 뒤 들어갑니다.
- access 토큰은 메모리에만 있습니다. Android 기기에서는 refresh 토큰만 Android Keystore로 암호화해, iOS 기기에서는 Keychain에 남기고 다음 실행에서 그것으로 로그인을 잇습니다(에디터와 다른 플랫폼은 남기지 않습니다). 토큰을 자산·PlayerPrefs·로그·문서에 적지 않습니다.
- 에디터 검증용 토큰은 환경 변수 `JAMKKAEBI_ACCESS_TOKEN`·`JAMKKAEBI_REFRESH_TOKEN`으로 받습니다. 에디터에서 Inspector 주소와 `JAMKKAEBI_SERVER_URL`이 모두 비어 있을 때만 로컬 검증 서버가 만드는 세션 파일(`UserSettings/ServerContract/workbench-session.json`, 경로는 `JAMKKAEBI_WORKBENCH_CONTRACT`로 바꿀 수 있음)에서 주소와 토큰을 함께 읽습니다. 주소를 따로 주면 이 파일은 읽지 않습니다.
- 서버 요청이 실패해도 모의 데이터로 바꾸지 않습니다. 사용자가 누른 변경 요청(상자 열기, 정화 시작·결과 보고, 이름·프로필 바꾸기, 숨기기, 친구 요청·삭제·보상·선물 등)은 한 번만 보내고, 실패했을 때 다시 보낼지는 사용자가 고릅니다.
- 스스로 다시 보내는 것은 둘입니다. access 토큰이 만료돼 거절되면 토큰을 다시 발급받고 그 요청을 한 번 다시 보냅니다. 홈 배치는 사용자가 누르는 요청이 아니라 주기적으로(그리고 앱이 뒤로 내려갈 때) 지금 배치를 통째로 보내는 것이어서, 실패한 뒤에도 다음 차례에 다시 보냅니다.

씬 흐름과 로그인의 계약은 [씬 연결 규격](Docs/mobile-ui-scene-contract.md)의 2026-12-01·2026-12-03 단락에 있습니다.

## 화면

하단 탭은 홈·작업대·도감·친구 넷이고 하단 버튼으로만 바꿉니다(좌우 스와이프 전환은 없습니다). 탭의 순서와 배경 실행 정책은 `Assets/Jamkkaebi/Configuration/MainTabs.asset`에서 정합니다. 위쪽 프로필 바에는 닉네임·프로필 도깨비·정성·연속 정화 일수가 보이고, 누르면 계정 창(닉네임·프로필 도깨비 바꾸기, 로그아웃)이 열립니다.

| 탭 | 하는 일 | 먼저 볼 문서 |
| --- | --- | --- |
| 홈 | 10장의 배경을 합성한 아이소메트릭 전시관. 보유한 도깨비(1×1)와 건물(2×2, 좌우 뒤집기)을 7×7 바닥에 놓고 옮기고 회수합니다. 도깨비는 걸어 다니고 누르면 말을 건넵니다. 상자는 홈의 보물상자 아이콘으로 여는 가챠 창에서 엽니다 | [전시관 설계 기록](Docs/exhibition-design.md), [배치 송신](Docs/exhibition-layout-transmission.md) |
| 작업대 | 진행 중인 유물 슬롯과 도깨비 목록, 유물·도깨비 상세. 정화를 시작하면 `Minigame.unity`를 추가로 불러 한 판을 돌리고 결과를 서버에 보고합니다 | [작업대 서버 연결](Docs/workbench-server-integration.md) |
| 도감 | 시대·유물 목록과 상세. 유물을 끝까지 정화하면(전체 최종 복원) 등록됩니다. 유물 상세에서 도깨비를 친구에게 숨길 수 있습니다 | [도감 연결](Docs/collection-integration.md) |
| 친구 | 친구 코드로 맺기, 요청·추천·차단·삭제, 친구 홈 방문(읽기 전용)과 방문 보상·선물 | [친구 서버 검증](Docs/friends-server-verification.md), [친구 상호작용 검토](Docs/friends-interaction-review.md) |

작업대는 `Pause While Hidden`이라 탭을 떠나면 멈추고 돌아오면 이어집니다. 나머지 탭은 숨겨져도 계속 실행됩니다. 전역 `timeScale`로 특정 탭을 멈추지 않습니다.

홈의 5번 아트워크 상판은 **화면에 선을 표시하지 않는 7×7 논리 격자**입니다. 원점·두 축·범위는 `Assets/Jamkkaebi/Configuration/ExhibitionGrid.asset`에 있습니다. 게임을 켠 뒤 홈을 처음 보일 때의 등장 연출과 탭을 오갈 때의 배경 시차는 서로 다른 연출입니다.

도깨비의 대사는 `com.jamkkaebi.npc` 패키지가 만듭니다. **지금 씬 그대로는 규칙 기반 기본 대사만 나옵니다.** 기기에서 도는 언어 모델(LLMUnity)로 대사를 만드는 코드와 로딩 화면에서 모델을 받을지 묻는 코드가 있지만, 두 스위치(`Loading.unity`의 `LoadingScreen._offerModelDownload`, `UIPrototype.unity`의 `SharedRecords._deviceSlmEnabled`)가 모두 꺼져 있습니다. 둘은 함께 켜야 하고, 켜도 조건을 채운 Android 기기에서만 움직입니다. 모델 파일은 저장소에 없으며, 모델이 없거나 제때 답하지 못하면 기본 대사를 씁니다. 구조는 [NPC AI 구조](Docs/npc-ai-architecture.md)를 봅니다.

## 구조

모든 게임 자산과 코드는 `Assets/Jamkkaebi/` 아래에 있습니다.

| 경로 | 어셈블리 | 네임스페이스 | 내용 |
| --- | --- | --- | --- |
| `Scripts/Gameplay/` | `Jamkkaebi.Gameplay` | `Jamkkaebi.Scripts.Gameplay.*` | 미니게임 규칙(`Minigame/`), 난이도·유물 데이터(`Data/`), 도감 진행(`Collection/`), 정화 정산(`Purification/`), 보유 유물(`Relic/`), NPC 규약·대사·기억(`Npc/`) |
| `Scripts/UI/` | `Jamkkaebi.UI` | `Jamkkaebi.Scripts.UI.*` | 셸·로딩·로그인(`Shell/`), 서버 클라이언트와 세션·공용 로딩 화면(`Common/`), 탭별 화면(`Exhibition/`·`Workbench/`·`Minigame/`·`Collection/`·`Friends/`) |
| `Editor/` | Assembly-CSharp-Editor | 전역 | 씬 이관·검증·인스펙터 도구 |
| `Editor/Build/` | `Jamkkaebi.Editor.Build` | | 빌드 단계(서버 주소 넣기, Android 딥링크 매니페스트) |
| `Editor/TextTables/` | `Jamkkaebi.Editor.TextTables` | | 도감 텍스트 CSV 임포트 |
| `Tests/EditMode/` | `Jamkkaebi.Gameplay.EditMode` | `Jamkkaebi.Tests.EditMode` | 게임 규칙 테스트 |
| `Tests/UI/` | `Jamkkaebi.UI.EditMode`, `Jamkkaebi.UI.PlayMode`, `Jamkkaebi.UI.TestSupport` | `Jamkkaebi.Tests.UI.*` | UI 계약 테스트, 씬을 띄우는 PlayMode 테스트, 테스트 대역 |

- 의존 방향은 `Jamkkaebi.UI → Jamkkaebi.Gameplay → Jamkkaebi.Npc`입니다. 게임 규칙 코드에서 UI를 참조하지 않습니다.
- `Jamkkaebi.Npc`(대사 생성·검증 런타임)는 `Assets/`에 없습니다. `Packages/manifest.json`이 서버 저장소의 `tools/unity-npc-generator`를 태그로 참조하는 읽기 전용 패키지 `com.jamkkaebi.npc`입니다. 고칠 것은 서버 저장소에 넣고 태그를 올린 뒤 manifest의 태그를 바꿉니다.
- 서버 통신 코드(`JamkkaebiApiClient`, `ServerSession`, `ServerConnection`)는 `Scripts/UI/Common/`에 있습니다. API 클라이언트는 씬보다 오래 사는 정적 `ServerSession`이 하나만 들고 모든 탭이 함께 씁니다.
- `Art/`, `Configuration/`, `Fonts/`, `Materials/`, `Prefabs/`, `Scenes/`, `ScriptableObjects/`: 자산 폴더.
- `Packages/`, `ProjectSettings/`: 프로젝트 전체에서 한 벌만 사용합니다. 기존 URP 설정을 유지합니다. 입력 설정(Active Input Handling)은 Input Manager (Old)입니다. Android 빌드가 Both를 지원하지 않아 2026-12-07에 바꿨고, 씬의 EventSystem은 `StandaloneInputModule`을 씁니다.

### 코드 폴더와 어셈블리 규칙

`Scripts/`의 최상위 폴더는 각자 자기 asmdef를 가지며, `Scripts/` 루트에는 asmdef를 두지 않습니다. 지금 있는 폴더는 `Gameplay/`와 `UI/`입니다. 새 최상위 폴더는 **asmdef와 함께** 만듭니다. asmdef 없이 폴더를 만들면 그 코드는 `Assembly-CSharp`에 들어가고, asmdef 어셈블리에서는 `Assembly-CSharp`를 참조할 수 없어 "타입을 찾을 수 없음" 오류가 납니다.

코드·커밋·브랜치 규칙은 [C# 규칙](Docs/csharp-convention.md)을 따릅니다.

### 씬

빌드 씬은 8개입니다: `Loading`, `Login`, `UIPrototype`(셸), `Home`, `Workbench`, `Collection`, `Friends`, `Minigame`. 순서는 `Prototype > Sync Build Scenes From Catalog`가 맞춥니다. 탭 씬은 셸이 추가로 불러 렌더 텍스처에 그리고, 공용 EventSystem·AudioListener는 셸에만 있습니다. `Minigame`은 탭이 아니라 작업대가 정화 판마다 추가로 부릅니다.

`IntegratedSetup.Prepare`, `ExhibitionSetup.Prepare`, `CollectionSetup.Apply`, `FriendsSetup.Apply`는 씬을 교체하는 일회성 이관입니다. 씬을 편집한 뒤에는 다시 실행하지 마세요.

## 검증

- 규칙과 화면 데이터는 EditMode 테스트로, 씬·입력·생명주기는 PlayMode 테스트와 에디터 Play로 확인합니다.
- 화면 없이 돌릴 때는 `Unity -batchmode -projectPath <루트> -runTests -testPlatform EditMode -testResults <결과.xml> -logFile <로그>`를 씁니다(`PlayMode`도 같은 방식). 종료 코드와 함께 결과 XML의 통과·실패·생략 수를 봅니다.
- 실제 서버 HTTP 검증은 작업대뿐입니다. `Tools/serve-workbench-contract.sh <서버 체크아웃>`(macOS·Linux)이 로컬 서버를 띄우고 세션 파일을 만듭니다. 세션 파일이 없으면 `WorkbenchServerContractTests` 3개는 생략됩니다. 일반 테스트 통과를 실제 서버 검증으로 읽지 않습니다.
- Android 빌드는 프로젝트 경로에 한글이 있으면 실패합니다. 영문 경로의 사본에서 빌드합니다.
