# 잠깨비 (Jamkkaebi)

**유물에 깃든 도깨비를 돌보는 수집형 힐링 모바일 게임**의 Unity 클라이언트입니다.

| 항목 | 링크 |
| --- | --- |
| 클라이언트 (Unity) | 이 저장소 |
| 서버 · 온디바이스 AI NPC | [SolyiPark/jamkkaebi-server](https://github.com/SolyiPark/jamkkaebi-server) |
| 게임 트레일러 | [Google Drive](https://drive.google.com/file/d/1Lqp20g-SRRA0IZbDEU7Ff9S_ZqsOZAKp/view?usp=drive_link) |
| Android APK | [Google Drive](https://drive.google.com/file/d/15SY-zeKm9p-QLfUkWjFTZetqwgSPXgQ/view?usp=drive_link) |

## 프로젝트 개요

| 항목 | 내용 |
| --- | --- |
| 개발 기간 | 2026.08 ~ 2026.12 |
| 개발 인원 | 3인 |
| 장르 | 수집형 힐링 모바일 게임 |
| 플랫폼 | Android |

## 게임 소개

잠깨비는 삼국·고려·조선 시대의 한국 유물에 깃든 도깨비를 깨우고 돌보는 수집형 힐링 게임입니다.

매일 상자에서 잠든 도깨비를 발견하고, 정화 미니게임으로 깨워 7×7 아이소메트릭 전시관에 배치합니다. 도깨비들은 기기 안에서 도는 AI로 각자의 페르소나와 유저의 플레이 이력에 기반해 말을 걸고, 친구의 전시관을 방문해 서로의 도깨비를 만날 수도 있습니다. 하루 3분의 가벼운 플레이로 유물과 자연스럽게 친해지는 것을 목표로 했습니다.

## 팀 구성 및 역할

| 이름 | 담당 | 주요 수행 내용 |
| --- | --- | --- |
| 박솔이 | 기획 · 아트 · 클라이언트 | 게임 기획, 도깨비·UI 아트 제작, 정화 미니게임 엔진·연출, 정화·유물·작업대 도메인 로직과 화면, 건물 강화, 사운드·진동·튜토리얼, 1~4차 빌드 QA |
| 엄태형 | 클라이언트 아키텍처 · 서버 연동 · 실기기 테스트 | 멀티 씬 셸, 7×7 홈·하우징, 도감, 친구 방문, OAuth 로그인·Keystore, 전체 서버 연동, 실기기 테스트, 최종 보고서 작성 |
| 조은솔 | 백엔드 서버 · 온디바이스 AI NPC | Spring Boot API 서버(14개 컨트롤러)·MySQL·Docker·AWS EC2 배포, 온디바이스 AI NPC 패키지(v0.11.0)와 속도·품질 최적화 |

## 기술 스택

| 영역 | 사용 기술 |
| --- | --- |
| 클라이언트 | Unity 6000.3.23f1 LTS, URP 2D, C#, Android(세로 고정) |
| 백엔드 | Java 21, Spring Boot 4.1.1, Spring Security OAuth2(구글·카카오), JJWT, Spring Data JPA, MySQL 8.4 |
| 온디바이스 AI | `com.jamkkaebi.npc` v0.11.0, LLMUnity 3.0.3, Kanana 1.5 2.1B(Q4_K_M GGUF) |
| 인프라 | AWS EC2(서울), Docker Compose, nginx + Let's Encrypt |

백엔드와 AI NPC 패키지는 [서버 저장소](https://github.com/SolyiPark/jamkkaebi-server)에 있습니다.

## 클라이언트 구조

모든 게임 자산과 코드는 `Assets/Jamkkaebi/` 아래에 있습니다. 게임 규칙과 화면 표현을 나누기 위해 어셈블리 의존 방향을 `Jamkkaebi.UI → Jamkkaebi.Gameplay → Jamkkaebi.Npc` 한 방향으로 유지했습니다.

| 경로 | 어셈블리 | 내용 |
| --- | --- | --- |
| `Scripts/Gameplay/` | `Jamkkaebi.Gameplay` | 미니게임 규칙(`Minigame/`), 난이도·유물 데이터(`Data/`), 도감 진행(`Collection/`), 정화 정산(`Purification/`), 보유 유물(`Relic/`), NPC 규약·대사·기억(`Npc/`) |
| `Scripts/UI/` | `Jamkkaebi.UI` | 셸·로딩·로그인(`Shell/`), 서버 클라이언트·세션·공용 로딩 화면(`Common/`), 탭별 화면(`Exhibition/`·`Workbench/`·`Minigame/`·`Collection/`·`Friends/`) |
| `Editor/` | Assembly-CSharp-Editor | 임포터, 인스펙터, 씬 검증, 데이터 동기화 도구 |
| `Editor/Build/` | `Jamkkaebi.Editor.Build` | 빌드 단계(서버 주소 넣기, Android 딥링크 매니페스트) |
| `Editor/TextTables/` | `Jamkkaebi.Editor.TextTables` | 도감 텍스트 CSV 임포트 |
| `Tests/EditMode/` | `Jamkkaebi.Gameplay.EditMode` | 게임 규칙 테스트 |
| `Tests/UI/` | `Jamkkaebi.UI.EditMode`, `Jamkkaebi.UI.PlayMode`, `Jamkkaebi.UI.TestSupport` | UI 계약 테스트, 씬을 띄우는 PlayMode 테스트, 테스트 대역 |

- `Jamkkaebi.Npc`(대사 생성·검증 런타임)는 `Packages/manifest.json`이 서버 저장소의 `tools/unity-npc-generator`를 Git 태그(`npc-v0.11.0`)로 참조하는 읽기 전용 패키지입니다.
- 빌드 씬은 8개입니다: `Loading`, `Login`, `UIPrototype`(셸), `Home`, `Workbench`, `Collection`, `Friends`, `Minigame`. 셸이 공용 EventSystem·AudioListener·프로필 바를 갖고, 네 탭 씬을 Additive로 불러 각자의 카메라·렌더 텍스처에 그립니다. `Minigame`은 작업대가 정화 판마다 불러옵니다.
- 하단 탭은 홈·작업대·도감·친구이며 순서와 배경 실행 정책은 `Configuration/MainTabs.asset`에서 정합니다. 작업대는 탭을 떠나면 멈추고(Pause While Hidden), 나머지 탭은 숨겨져도 계속 돕니다.
- 코드 규칙은 [C# 규칙](Docs/csharp-convention.md), 소리 파일 연결 방법은 [사운드 시스템](Docs/sound-system.md)을 봅니다.

## 실행 방법

1. Git LFS를 설치하고 저장소 루트에서 `git lfs pull`을 실행합니다.
2. 라이선스가 있는 소리 파일은 비공개 저장소에 있고 `Assets/_Licensed`에 git submodule로 붙어 있습니다. 권한이 있으면 `git submodule update --init`으로 받습니다. 권한이 없어도 컴파일과 실행은 되며 배경음·효과음만 나지 않습니다.
3. Unity Hub에 이 저장소 루트를 추가하고 Unity **6000.3.23f1**로 엽니다.
4. `Assets/Jamkkaebi/Scenes/UIPrototype.unity`(셸)를 열고 Play합니다. `Prototype > Open UI Prototype` 메뉴로 세로형 Game 뷰를 맞출 수 있습니다. 로그인 흐름부터 보려면 `Loading.unity`에서 Play합니다.

### Android 빌드

- 빌드는 `Loading.unity`에서 시작합니다.
- 프로젝트 경로에 한글이 있으면 빌드가 실패하므로 영문 경로의 사본에서 빌드합니다.
- 출시 빌드는 라이선스 소리 저장소 권한이 있는 곳에서 만듭니다.
- 온디바이스 대사 모델 파일(약 1.5GB)은 APK와 저장소에 넣지 않고, 로딩 화면에서 동의를 받아 내려받습니다. 모델이 없거나 제때 답하지 못하면 기본 대사를 씁니다.
