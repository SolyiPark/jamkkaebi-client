# 잠깨비 (Jamkkaebi)

**유물에 깃든 도깨비를 돌보는 수집형 힐링 모바일 게임**의 Unity 클라이언트입니다.

중앙대학교 소프트웨어학부 캡스톤디자인 2026, 08분반 1조의 프로젝트입니다. 2026년 8월 30일부터 12월 중순까지 16주 동안 개발했습니다.

| | |
| --- | --- |
| 클라이언트 (Unity) | 이 저장소 |
| 서버 · 온디바이스 AI NPC | [SolyiPark/jamkkaebi-server](https://github.com/SolyiPark/jamkkaebi-server) |
| 게임 트레일러 | [Google Drive](https://drive.google.com/file/d/1Lqp20g-SRRA0IZbDEU7Ff9S_ZqsOZAKp/view?usp=drive_link) |
| Android APK | [Google Drive](https://drive.google.com/file/d/15SY-zeKm9p-QLfUkWjFTZetqwgSPXgQ/view?usp=drive_link) |

## 프로젝트 개요

최근 한국 유물에 대한 대중의 관심이 크게 높아졌지만, 이런 관심은 한 번의 화제로 끝나기 쉽습니다. 기존 K-컬처 콘텐츠도 한국적인 분위기와 서사를 배경으로 빌려 올 뿐, 유물 자체를 주인공으로 다루지는 않습니다.

잠깨비는 **유물이 주인공이 되는 콘텐츠**를 목표로 합니다. 교과서처럼 한 방향으로 가르치지 않고, 일상 속에서 유물을 꾸준히 만나는 접점을 만들고자 했습니다. 그래서 다음 이유로 수집형 힐링 모바일 게임을 골랐습니다.

- **상호작용 매체(게임)**: 책·영상과 달리 플레이어의 행동에 바로 반응하고 직접 돌볼 수 있어 애착이 생기기 쉽습니다.
- **캐릭터화(수집형)**: 유물 원형만으로는 처음 관심을 끌기 어려워, 일제강점기 이전의 친근하고 장난스러운 한국 도깨비 설화를 바탕으로 유물을 캐릭터로 만들었습니다.
- **모바일 · 힐링**: 매일 앱을 여는 습관은 짧고 가벼운 이용에서 생기므로, 경쟁과 스트레스 없이 오래 머무는 힐링 게임으로 설계했습니다.
- **검증된 장르 구조**: '수집 + 하우징 + 미니게임'을 결합한 구조는 이미 여러 모바일 게임에서 효과가 확인되었습니다.

## 게임 소개

삼국·고려·조선 시대의 한국 유물에 깃든 도깨비를 상자에서 발견하고, 작업대에서 정화 미니게임으로 깨워, 7×7 아이소메트릭 전시관(홈)에 배치하고 교감하며, 친구의 전시관을 방문하는 Android 게임입니다.

**하루 3분 플레이 루프**: 일일 무료 뽑기 → 정화 미니게임 → 도깨비 관리

### 핵심 기능

1. **무과금 일일 상자 수집**: 유료 결제 없이 게임 재화 '정성'만 씁니다. 24시간마다 무료 1회(정성 20으로 추가 개봉), 신규 70 : 중복 30 가중치와 7회 천장으로 유물 9종을 모두 모을 수 있습니다.
2. **폴리오미노 정화 미니게임**: 지뢰찾기와 발굴 퍼즐을 합친 격자 미니게임입니다. 안전(곡괭이)·공격(망치)·정찰(돋보기) 도구, 위협 3회 허용, 3단계 정화로 이루어지며 한 판은 약 30초입니다.
3. **꾸준한 접점 설계**: 일일 무료 뽑기, 방치하면 흐려지고 다시 봉인되는 도깨비(3일 흐림 / 6일 재봉인, 시대 건물 Lv.3이면 각 +1일. 사라지지 않고 정화로 되살림), 접속·정화 연속 기록으로 매일 들어올 이유를 만듭니다.
4. **아이소메트릭 전시관(홈)**: 7×7 논리 격자에 도깨비(1×1)와 시대별 건물(2×2, 좌우 반전·강화)을 놓습니다. 친밀도, 별명 짓기, 도감 완성(3시대 9유물), 전시관 스크린샷 공유를 제공합니다.
5. **온디바이스 AI NPC 교감**: 모든 도깨비가 기기 안의 소형 언어 모델(Kanana 1.5 2.1B) 하나를 함께 써서 성격·상태·시간대·대화 기억을 반영한 대사를 만듭니다. 유물 실화는 사실 왜곡을 막기 위해 검수된 고정 대사로 들려줍니다.
6. **친구 전시관 방문**: 친구 코드로 친구를 맺고 친구의 전시관을 읽기 전용으로 방문합니다. 하루 1회 방문 보상(정성 3)과 상자 선물을 주고받고, 방문 기록(첫 방문, 단골, 같은 날 재방문)에 따라 친구의 도깨비가 말풍선으로 반응합니다.

### 유물과 도깨비

세 시대마다 '유명한 것', '사연 있는 것', '유명하지 않지만 매력적인 것'을 하나씩 골라 9종을 정했습니다. 각 유물의 생김새와 사연을 도깨비 캐릭터와 고유 말씨(모두 친근한 반말)에 담았습니다.

| 시대 | 도깨비 | 모티브 유물 | 말씨 |
| --- | --- | --- | --- |
| 삼국 | 거북이 | 고구려 거북 모양 연적 | 느긋하고 정겨운 할머니 말씨 |
| 삼국 | 향산이 | 백제 금동대향로 | 느릿하고 다정한, 소녀 같은 할머니 말씨 |
| 삼국 | 개굴이 | 신라 개구리 모양 토우 | 씩씩하고 신난 초등학생 말씨 |
| 고려 | 석류동이 | 고려 청자 석류 모양 연적 | 능청스럽고 장난기 많은 말씨 |
| 고려 | 구름결 | 고려 상감 청자 매병 | 조곤조곤 부드럽고 수줍은 말씨 |
| 고려 | 밤바다 | 고려 나전칠기 | 짧고 무뚝뚝한 츤데레 말씨 |
| 조선 | 봉이 | 조선 봉 뒤꽂이 | 새침하고 도도한 아가씨 말씨 |
| 조선 | 말발굽 | 조선 마패 | 으스대는 허당 꼬마 순찰대장 말씨 |
| 조선 | 묘작이 | 조선 묘작도 | 통통 튀는 장난스러운 말씨 |

## 팀 구성 및 역할

| 이름 | 담당 | 주요 수행 내용 |
| --- | --- | --- |
| 박솔이 | 기획 · 아트 · 미니게임 · 클라이언트 UI | 게임 기획, 도깨비·유물·UI 아트 제작, 정화 미니게임 엔진·연출, 작업대·건물 강화, 사운드·진동·튜토리얼, 1~4차 빌드 QA |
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

### 모의 모드와 서버 모드

- 서버 주소가 없으면 **모의 모드**로 돕니다. 로그인 없이 들어가고, 가짜 게임 데이터는 Play 세션 동안만 유지됩니다.
- 서버 주소는 Inspector(`LoadingScreen`·`SharedRecords`의 서버 기본 주소) → 환경 변수 `JAMKKAEBI_SERVER_URL` → 빌드할 때 넣은 주소(`Jamkkaebi > Build > Server Address…`) 순으로 찾습니다. 저장소의 씬과 자산에는 주소가 들어 있지 않습니다.
- 로그인은 구글·카카오이며 시스템 브라우저를 거쳐 `jamkkaebi://auth` 딥링크로 돌아옵니다. access 토큰은 메모리에만 두고, refresh 토큰은 Android Keystore(iOS는 Keychain)로 암호화해 저장합니다.
- 서버 요청이 실패해도 모의 데이터로 바꾸지 않으며, 사용자가 누른 변경 요청은 자동으로 다시 보내지 않습니다.

### Android 빌드

- 빌드는 `Loading.unity`에서 시작합니다.
- 프로젝트 경로에 한글이 있으면 빌드가 실패하므로 영문 경로의 사본에서 빌드합니다.
- 출시 빌드는 라이선스 소리 저장소 권한이 있는 곳에서 만듭니다.
- 온디바이스 대사 모델 파일(약 1.5GB)은 APK와 저장소에 넣지 않고, 로딩 화면에서 동의를 받아 내려받습니다. 모델이 없거나 제때 답하지 못하면 기본 대사를 씁니다.

### 남아 있는 에디터 메뉴

| 메뉴 | 하는 일 |
| --- | --- |
| `Prototype > Open UI Prototype` | 셸 씬을 열고 세로형 Game 뷰를 맞춥니다 |
| `Prototype > Sync Build Scenes From Catalog` | 탭 카탈로그에 맞춰 빌드 씬 순서를 맞춥니다 |
| `Jamkkaebi > Collection > Import Text CSV` | 도감 구조와 텍스트 CSV를 카탈로그 자산에 반영합니다 |
| `Jamkkaebi > Exhibition > Sync Dokkaebi Visuals` / `Sync Building Visuals` | 도깨비·건물 그림을 카탈로그에 맞춥니다 |
| `Jamkkaebi > Fonts > Bake Static Font Atlases` | 정적 TMP 폰트 아틀라스를 다시 굽습니다(새 글자를 쓸 때) |
| `Jamkkaebi > Audio > Setup Sound Library` | 소리 폴더와 사운드 라이브러리 줄을 맞춥니다 |
| `Jamkkaebi > NPC > Register Device Model` | 기기용 대사 모델을 LLMUnity 모델 목록에 등록합니다 |
| `Jamkkaebi > Build > Server Address…` | 빌드에 넣을 서버 주소를 정합니다 |
| `Jamkkaebi > Workbench > Mock Backend Console` | 모의 작업대 백엔드를 Play 없이 직접 돌려 보는 개발용 창입니다 |

## 검증 결과

최종 보고서 작성 시점의 결과입니다.

| 영역 | 방법 | 결과 |
| --- | --- | --- |
| 클라이언트 EditMode | Unity Test Framework 배치 실행(게임 규칙·UI 계약) | 2,273개 중 2,270개 통과(로컬 서버 계약 테스트 3개 생략) |
| 클라이언트 PlayMode | 실제 씬 로드·입력·튜토리얼·전시관·서버 대역 통합 | 177개 전체 통과 |
| 백엔드 | JUnit 5 + Spring Security Test + H2 + 스키마 가드 | 392개 전체 통과 |
| AI 패키지 · 실기기 | 콘솔 검증기, 1~4차 APK QA, Galaxy S22·S25 FE | 사전 생성 대사 0.07초 응답, 검사 82개 전체 통과 |

화면 없이 테스트를 돌릴 때는 다음을 씁니다(`PlayMode`도 같은 방식).

```bash
Unity -batchmode -projectPath <저장소 루트> -runTests -testPlatform EditMode -testResults <결과.xml> -logFile <로그>
```
