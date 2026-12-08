# 사운드 시스템

효과음·배경음을 내는 구조와, 소리 파일이 오면 연결하는 순서를 정리한다. 필요한 소리 목록은 팀의 사운드 에셋 시트에 있고, 시트의 ID가 코드의 이름(`SoundEffect`·`MusicTrack`)과 같다. 코드는 `Assets/Jamkkaebi/Scripts/UI/Common/Audio/`에 있다.

## 한눈에 보기

| 구성 | 위치 | 하는 일 |
| --- | --- | --- |
| `SoundEffect`, `MusicTrack` | `Scripts/UI/Common/Audio/` | 효과음·배경음 **이름**(enum). 코드는 이 이름으로 부른다. |
| `SoundLibrary` | `Audio/Resources/SoundLibrary.asset` | 이름마다 실제 소리 파일·크기를 잇는 에셋. 이름마다 한 줄이 저절로 생긴다. 클라이언트 저장소에 있다. |
| 라이선스 소리 파일 | `Assets/_Licensed/Audio/` | 비공개 저장소를 git submodule로 붙인 폴더. 아래 [라이선스 소리 파일](#라이선스-소리-파일비공개-submodule)을 본다. |
| `SoundManager` | 씬에 두지 않음 | 처음 부를 때 스스로 생겨 씬이 바뀌어도 남는다. 설정창 음량을 따른다. |
| `ButtonSound` | 버튼에 붙이는 컴포넌트 | 누를 때 효과음. |
| `SceneMusic` | 화면 뿌리에 붙이는 컴포넌트 | 켜지면 그 화면의 배경음으로 바꾼다. |
| `SoundImportRules` | `Editor/` | 소리 폴더(`Jamkkaebi/Audio`·`_Licensed/Audio`의 Music·Effects)에 처음 넣은 파일의 가져오기 설정을 모바일에 맞춘다. |
| `SceneMusicSetup` | `Editor/` | 메뉴 **Jamkkaebi/Audio/Setup Scene Music**. 탭 씬·미니게임 씬의 뿌리에 그 화면의 `SceneMusic`을 붙인다. |

음량은 설정창(`GameSettings`)을 따른다.

- 전체 음량·전체 끄기는 `AudioListener`가 곱한다.
- 효과음은 낼 때의 효과음 음량(`EffectsOutput`)을 쓴다.
- 배경음은 매 프레임 배경음 음량(`MusicOutput`)을 쓴다. 그래서 설정창에서 끄거나 줄이면 바로 따르고, 다시 켜면 이어서 들린다.

## 소리 파일 연결하기

1. 소리 파일을 넣는다.
   - 받거나 산 소리(라이선스가 있는 것)는 비공개 submodule에 넣는다: 배경음 `Assets/_Licensed/Audio/Music/`, 효과음 `Assets/_Licensed/Audio/Effects/`.
     **공개 저장소(클라이언트)의 다른 폴더에 넣지 않는다.**
   - 팀이 직접 만들어 공개해도 되는 소리만 `Assets/Jamkkaebi/Audio/Music/`·`Assets/Jamkkaebi/Audio/Effects/`에 넣는다.
   - 파일 이름은 코드의 이름으로 짓는다. 변형이 여럿이면 번호를 붙인다. 예: `MainTheme.wav`, `DigTile_01.wav`.
   - 처음 가져올 때 설정이 저절로 맞춰진다(두 곳 모두, 아래 폴더도 같다).
     - 배경음: Streaming, Vorbis
     - 효과음: Decompress On Load, ADPCM, 모노
   - 인스펙터에서 바꾼 설정은 다시 덮지 않는다.
   - wav·mp3·ogg는 Git LFS로 올라간다(클라이언트와 비공개 저장소 각각의 `.gitattributes`).
2. `Audio/Resources/SoundLibrary`를 연다.
3. 이름(`UiTap`, `MainTheme` …) 칸에 파일을 끌어다 놓는다.
   - 효과음은 파일을 여러 개 넣으면 부를 때마다 하나를 골라 단조롭지 않게 한다.
   - `Volume`: 그 소리의 크기
   - `Pitch Jitter`: 높낮이 흔들림
   - `Min Interval`: 같은 소리를 다시 낼 수 있는 가장 짧은 간격
4. 끝. 그 이름을 부르는 곳에서 소리가 난다.

파일을 넣지 않은 이름은 불러도 조용하다. 그래서 코드에 부르는 줄을 먼저 넣어 두고, 파일은 나중에 채워도 된다.

라이브러리나 폴더가 없으면 메뉴 **Jamkkaebi/Audio/Setup Sound Library**를 실행한다. 여러 번 실행해도 넣어 둔 파일은 그대로다. submodule을 받지 않은 클론에서는 `_Licensed` 아래 폴더를 만들지 않는다(빈 폴더에 `.meta`가 생기지 않게).

## 라이선스 소리 파일(비공개 submodule)

클라이언트 저장소(`SolyiPark/jamkkaebi-client`)는 공개라서 라이선스가 있는 소리 파일을 직접 넣지 않는다. 비공개 저장소 `SolyiPark/jamkkaebi-licensed-assets`를 `Assets/_Licensed`에 git submodule로 붙인다.

| 무엇 | 어느 저장소 |
| --- | --- |
| 소리 파일과 짝이 되는 `.meta`, `_Licensed` 안의 폴더 `.meta`, LFS 설정(`.gitattributes`), 출처·라이선스 기록(`README.md`) | 비공개 `jamkkaebi-licensed-assets` |
| `.gitmodules`, submodule이 가리키는 커밋, 폴더 자체의 `Assets/_Licensed.meta`, `SoundLibrary.asset` | 공개 `jamkkaebi-client` |

- `SoundLibrary.asset`은 소리 파일을 `.meta`의 GUID로 가리킨다. 소리 파일을 커밋할 때 `.meta`를 **반드시 함께** 비공개 저장소에 커밋한다. 빠지면 다른 사람의 컴퓨터에서 연결이 끊긴다.
- 비공개 저장소 권한이 없는 클론에서는 `Assets/_Licensed`가 빈 폴더로 남는다. 그래도 컴파일과 실행은 되고, 라이브러리가 파일을 찾지 못한 이름만 조용하다(오류 없음). 라이브러리를 열거나 Setup 메뉴를 실행해도 빠진 파일의 GUID는 지워지지 않는다(인스펙터에 Missing으로 보인다).
- **출시 빌드는 비공개 저장소 권한이 있는 곳에서만 만든다.** 권한 없는 클론에서 빌드하면 배경음·효과음이 빠진 채로 빌드된다.

### GitHub Desktop으로 받기

1. 비공개 저장소에 초대받아 권한을 받는다.
2. 처음 받을 때는 GitHub Desktop의 **File > Clone repository**로 클라이언트를 클론한다. submodule도 함께 받는다.
   - 권한이 없으면 submodule을 받지 못했다는 오류가 날 수 있다. 클라이언트는 그대로 쓸 수 있고 `Assets/_Licensed`만 빈다.
3. 이미 클론해 둔 저장소에서 submodule이 추가된 커밋을 받았거나, Pull·브랜치 전환 뒤 `Assets/_Licensed`가 비어 있거나 소리가 옛것이면
   **Repository > Open in Terminal**(Windows는 Open in Command Prompt)에서 아래를 한 번 실행한다.

   ```bash
   git submodule update --init
   ```

4. 비공개 저장소의 LFS 파일이 포인터(작은 글 파일)로만 보이면 `Assets/_Licensed`에서 `git lfs pull`을 실행한다.

### 소리 파일을 바꿀 때: 커밋이 두 단계

1. **비공개 저장소에 먼저.** GitHub Desktop의 **File > Add local repository**로 `Assets/_Licensed` 폴더를 한 번 추가해 둔다. 그 저장소로 바꿔 소리 파일과 `.meta`를 커밋하고 **Push**한다. 출처·라이선스는 그 저장소의 `README.md` 표에 적는다.
2. **그다음 클라이언트에.** 클라이언트 저장소로 돌아오면 바뀐 것에 `Assets/_Licensed`(submodule이 가리키는 커밋)가 보인다. 라이브러리를 고쳤다면 `SoundLibrary.asset`과 함께 커밋하고 Push한다.

1을 Push하지 않고 2만 Push하면, 다른 사람은 클라이언트가 가리키는 비공개 커밋을 받을 수 없다. 클라이언트에 커밋하기 전에 `_Licensed` 아래 파일(소리, `.meta`)이 바뀐 목록에 따로 보이지 않는지도 확인한다. 보인다면 submodule이 풀린 것이다.

## 코드에서 부르기

```csharp
using Jamkkaebi.Scripts.UI.Common.Audio;

SoundManager.Play(SoundEffect.UiTap);            // 효과음 한 번
SoundManager.PlayMusic(MusicTrack.MainTheme);    // 배경음 바꾸기(0.6초 동안 바뀜)
SoundManager.PlayMusic(MusicTrack.Minigame, 0f); // 바로 바꾸기
SoundManager.StopMusic();                        // 배경음 끄기
int loop = SoundManager.StartLoop(SoundEffect.DokkaebiDrag); // 멈출 때까지 되풀이
SoundManager.StopLoop(loop);
```

- 코드로 짓는 버튼에는 `ButtonSound.Attach(button)`, 또는 `ButtonSound.Attach(button, SoundEffect.UiBack)`.
- 씬·프리팹의 버튼에는 `ButtonSound` 컴포넌트를 붙이고 소리를 고른다.
- 탭 씬이나 화면 뿌리에 `SceneMusic`을 붙이고 배경음을 고르면, 그 화면이 켜질 때 바뀐다.
  - 셸의 탭 씬은 숨어도 켜진 채 남거나 미리 읽히므로, 켜질 때가 아니라 탭이 실제로 보일 때(`TabHost.Show`) 셸이 튼다.

`SoundManager`는 `Jamkkaebi.UI` 어셈블리에 있다. `Jamkkaebi.Gameplay`(발굴 규칙 등)는 UI를 참조하지 않으므로 직접 부르지 못한다. 미니게임처럼 규칙 쪽에서 생기는 일은 어댑터 이벤트를 받는 UI 쪽(`MinigameSounds`, 진동의 `MinigameHaptics`와 같은 방식)에서 부른다.

## 효과음이 나는 곳

모든 효과음이 연결되어 있다(2026-12-07). 소리를 옮기거나 더할 때 이 표를 함께 고친다.

| 소리 | 나는 때 | 부르는 곳 |
| --- | --- | --- |
| `UiTap` | 거의 모든 버튼을 누를 때 | `DesignUI.Button`이 짓는 버튼 전부(`ButtonSound.Attach`). 따로 짓는 버튼은 각 화면에서 붙인다: 탭 줄(`TabHost`), 타이틀 누르기(`TitleView`), 로그인(`LoginScreen`), 프로필 바, 홈 HUD, 도감 버튼, 씬·프리팹 버튼(미니게임 HUD·도움말·결과 팝업) |
| `UiBack` | 뒤로 가기·나가기·취소 | 작업대 상세의 돌아가기와 다시 보내기 화면의 홈으로, 설정 확인 창 취소, 뒤로 가기 종료 확인 창(`QuitPrompt`) 취소, 계정 편집 취소, 친구 받은 요청 거절·보낸 요청 취소와 확인 창 그만두기, 선물상자 구매 확인의 그만두기, 도감 뒤로, 배치 모드 나가기와 취소, 도깨비 상세 나가기, 스크린샷 모드 닫기, 뽑기 결과 닫기, 미니게임 포기 |
| `PopupOpen` | 팝업이 열릴 때 | `CommonPopup.Open`, `UIPopup.Open`(미니게임 도움말), 설정 창. `UIPopup`은 `OpenSound`를 덮어 다른 소리로 열 수 있다(미니게임 결과 창). 선물상자 창(`GachaView`)과 작업대 건물 강화 팝업(`WorkbenchDetailView.RenderBuilding`, 다시 그릴 때마다 열림)은 `openSound: false`로 열어 누른 버튼 소리만 낸다. 미리 지어 감춰 두는 계정 창(`AccountPanel.Open`)과 닉네임 창(`LoginScreen.SetStep`)은 지을 때 소리를 끄고, 감춰져 있다가 보일 때 `PopupOpen`을 낸다 |
| `PopupClose` | X나 바깥을 눌러 팝업을 닫을 때 | `CommonPopup`의 X·바깥(바깥으로 닫지 않는 팝업은 소리 없음), 설정 창 X·바깥, 친구 관리 창 바깥, 사진 팝업 X, 미니게임 도움말 닫기 |
| `Error` | 할 수 없는 동작 | 미니게임에서 도구를 못 씀(어댑터 `TileActionRejected`), 배치 모드의 "놓을 수 없어요"·빈자리 없음 |
| `DigTile`, `DigFound`, `DigBonus` | 타일이 깨질 때 | `MinigameSounds`(어댑터 `TileBroken`). 내용물로 고른다(`MinigameSounds.ForBreak`). 강화만 벗겨져도, 도움 타일도 `DigTile`. 위협 타일은 깨질 때 소리가 없다(아래 `DigDamage`가 그 소리). 판이 끝난 뒤 정답 공개로 남은 칸이 0.04초 간격으로 열릴 때는 내용물과 상관없이 `DigTile`이 드르륵 이어진다. 판 중보다 성기고 작게 낸다(`MinigameSounds`의 `_revealSoundInterval` 0.12초, `_revealSoundVolume` 0.45) |
| `DigHelper` | 도움 타일 연쇄 시작 | `MinigameSounds`(어댑터 `HelperChainStarted`) |
| `DigScout`, `ToolSelect`, `DigDamage` | 정찰, 도구 바꾸기, 손상도 오름 | `MinigameSounds`(어댑터 `ScoutRevealed`·`ToolSelectionChanged`·`DamageTaken`). 도구 버튼에는 누르는 소리를 따로 붙이지 않는다 |
| `MinigameStart` | 판 시작 | `MinigameSounds`(어댑터 `SessionBegan`) |
| `MinigameClear`, `MinigameFail` | 정답 공개 뒤 결과 창이 열릴 때(성공·실패) | `ResultPopup.OpenSound`. 팝업 소리 대신 이 소리로 연다. 판이 끝난 순간에는 내지 않는다 |
| `ScrollRollup` | 페이즈 연출에서 족자가 말려 두 족자봉이 맞닿을 때 | `PhaseIntroPanel`의 말기 끝. 소리의 가장 큰 곳이 맞닿는 순간과 맞도록 `_rollupSoundLead`(기본 0.03초)만큼 먼저 튼다 |
| `PurifyDone` | 정화 성공 화면이 뜰 때 | `WorkbenchScreenController`. 최초 정화를 마쳐 도감에 처음 오를 때도 같다 |
| `BuildingUpgrade` | 건물 강화 연출이 시작될 때 | `WorkbenchDetailView.PlayLevelUp`. 별이 내려오기 시작할 때(0.1초 뒤) `PurifyStamp`도 함께 낸다 |
| `PurifyStamp` | 정화 성공 연출에서 매듭에 도장이 찍힐 때(찍힐 때마다), 건물 강화의 별이 찍힐 때 | `WorkbenchDetailView.PlayStampSound`·`AnimateLevelUp`. 소리의 쿵이 내려찍는 시간(0.25초) 뒤에 가장 크므로 도장이 내려오기 시작할 때 튼다. 눌러서 끝 모습으로 건너뛰면 내지 않는다 |
| `CollectionCardFlip` | 도감 유물 상세의 카드를 눌러 뒤집을 때 | `CollectionCatalogView`의 카드 버튼(`ButtonSound`로 `UiTap` 대신). 소리가 0.14초쯤 가장 커서 카드가 다 접혀 면이 바뀌는 순간(0.12초)과 맞는다 |
| `GachaStart`, `GachaReveal` | 상자가 열리기 시작할 때, 결과가 드러날 때 | `GachaReveal`의 단계(Opening·Result) |
| `GachaShake` | 누르기를 기다리는 닫힌 상자가 크게 덜컹이기 시작할 때(등장 뒤 0.45초부터 2.6초마다) | `GachaReveal.Tick`(`RattleStarts`). 덜컹임 0.5초와 소리 길이가 같아 시작에 맞춘다 |
| `JeongseongGain` | 정성 "+N"이 떠오를 때 | `JeongseongGainFloat.Apply`(작업대 정화 성공, 뽑기 결과) |
| `HousingPickUp` | 배치 모드에서 이미 놓인 건물·유물을 격자 위에서 눌러 집을 때 | `ArrangeMode.Edit`. 배치 모드의 버튼(서랍 카드·확인·회수·회전)은 모두 버튼 소리(`UiTap`)이고, 취소·나가기는 `UiBack`이다 |
| `HousingPlace`, `HousingRotate` | (지금은 부르는 곳 없음) | 2026-12-08 배치 모드 버튼을 버튼 소리로 바꾸며 뺐다. 이름과 파일은 남아 있다 |
| `CollectionRegister` | (지금은 부르는 곳 없음) | 새로 등록된 것이 있을 때 도감에 들어가면 띄울 팝업(계획)에서 낸다. 2026-12-08 작업대 정화 완료에서 뺐다 |
| `DokkaebiTap`, `DokkaebiTalk` | 도깨비를 눌러 상세가 열릴 때, 선택지 버튼(상태 묻기·이야기 듣기)을 눌러 대사가 바뀔 때. 친구 전시관에서는 열린 도깨비를 다시 눌러 인사가 바뀔 때 | `DokkaebiDetailScreen`, `FriendDokkaebiDetailScreen`. 열 때의 첫 대사와 말없음은 말소리가 없고, 누름 소리는 열 때만 낸다 |
| `DokkaebiSad` | 흐려지거나 재봉인된 도깨비가 관리(정화)를 부탁하는 대사를 할 때(시무룩 동작과 함께) | `DokkaebiDetailScreen.LineSound`. `AsksForCare` 대사는 열 때의 첫 대사여도 내고, 그 대사에서는 `DokkaebiTalk` 대신 이 소리만 낸다 |
| `DokkaebiDrag` | 전시관에서 도깨비를 집어 든 동안(버둥거림) 되풀이 | `DokkaebiWanderer.SetPaused`가 `SoundManager.StartLoop`으로 시작하고(막 집어 들 때 `DokkaebiTap`도 그 도깨비 피치로 한 번 낸다), 내려놓거나 꺼지거나 지워지면 `StopLoop`으로 멈춘다 |
| `ScreenshotShutter` | 셔터를 누를 때 | 스크린샷 모드 셔터 버튼 |

도깨비 목소리 세 가지(`DokkaebiTap`·`DokkaebiTalk`·`DokkaebiSad`)는 도깨비마다 피치를 조금 바꿔 낸다(`DokkaebiDetailScreen.VoicePitch`, `SoundManager.Play`의 `pitchScale`). 여자(거북이 1.08, 향산이 1.11, 밤바다 1.14, 묘작이 1.17, 봉이 1.20)는 높게, 남자(개굴이 0.92, 석류동이 0.88, 구름결 0.84, 말발굽 0.80)는 낮게, 1에서 ±20% 안에서만 나눈다. 피치를 바꾸면 길이도 같은 비율로 바뀐다.

- 팝업을 여는·닫는 버튼, 누른 일을 할 수 없는 버튼은 버튼 소리와 `PopupOpen`·`PopupClose`·`Error`가 같은 프레임에 온다. `SoundManager`가 이때 뒤의 것만 낸다(먼저 난 버튼 소리는 끊고, 나중에 온 버튼 소리는 내지 않는다). 그래서 그런 버튼마다 소리를 따로 뺄 필요가 없다.
- `MinigameSounds`는 Minigame 씬에서 `MinigameHaptics`와 같은 오브젝트에 있다. 메뉴 **Jamkkaebi/Minigame/Setup Sounds**가 붙인다(씬을 열지 않아도 되고 여러 번 실행해도 같다). **Build HUD**도 함께 붙인다.
- 작업대 탭 안의 옛 프로토타입(`Workbench.unity`의 `WorkbenchPresenter` 도구·재시작 버튼)은 소리를 붙이지 않았다.

## 배경음

| 곡 | 흐르는 곳 | 부르는 곳 |
| --- | --- | --- |
| `MainTheme` | 따로 곡이 없는 곳 전부: 타이틀(로딩·로그인), 홈 탭, 친구 탭, 친구 전시관 방문, 뽑기 | `LoadingScreen`·`LoginScreen`의 Start, Home·Friends 탭 씬 뿌리의 `SceneMusic` |
| `Workbench` | 작업대 탭 | Workbench 탭 씬 뿌리의 `SceneMusic` |
| `Collection` | 도감 탭 | Collection 탭 씬 뿌리의 `SceneMusic` |
| `Minigame` | 발굴 미니게임 한 판 동안 | Minigame 씬 뿌리(어댑터가 있는 `Minigame`)의 `SceneMusic` |

- 씬의 `SceneMusic`은 메뉴 **Jamkkaebi/Audio/Setup Scene Music**이 붙인다(여러 번 실행해도 같다). 곡을 바꾸려면 `SceneMusicSetup`의 표를 고치고 메뉴를 다시 실행한다. 모두 Stop On Disable은 꺼져 있다.
- 탭 씬의 `SceneMusic`은 탭이 보일 때 셸이 튼다(`TabHost.Show`).
- 미니게임 씬은 셸의 탭 밖이라 씬이 켜질 때 미니게임 곡으로 바뀐다. 판을 내리면 `MinigameLauncher`가 작업대 탭의 곡으로 되돌린다.
- 같은 곡을 다시 부르면 처음부터 틀지 않는다. 그래서 타이틀 → 로그인 → 홈, 홈 ↔ 친구 탭은 끊기지 않고 이어진다.
  - 작업대나 도감에 갔다가 홈·친구로 돌아오면 `MainTheme`은 처음부터 다시 시작한다(멈춘 곳을 기억하지 않는다).

### 타이틀에서 홈으로 이어지는 대표곡

- 타이틀 화면(`LoadingScreen`)이 Start에서 `SoundManager.PlayMusic(MusicTrack.MainTheme)`을 부르고, 홈 탭 씬의 `SceneMusic`도 `MainTheme`이다.
- `SoundManager`는 씬이 바뀌어도 남고, 같은 곡을 다시 부르면 처음부터 틀지 않으므로 홈에 와도 그대로 흐른다.
- 그러려면 둘 사이에서 곡을 끊지 않는다: 타이틀 쪽에는 `StopMusic`을 부르지 않고, `SceneMusic`을 붙인다면 Stop On Disable을 끈다. 그 사이 화면에 다른 배경음을 두지 않는다.
- 로그아웃 등으로 타이틀에 돌아오면 그때 흐르던 곡에서 `MainTheme`으로 바뀐다.

## 이름 덧붙이기

1. `SoundEffect` 또는 `MusicTrack`에 이름을 덧붙인다. 숫자는 **비어 있는 값**으로 정한다.
   - 이미 쓴 숫자를 바꾸거나 다시 쓰면, 에셋에 넣어 둔 파일이 다른 이름에 붙는다.
   - 효과음 숫자는 무리별로 나눠 두었다: 화면 공통 1~, 발굴 20~, 작업대·도감 40~, 뽑기·보상 60~, 전시관 70~, 기타 80~.
2. 라이브러리를 열거나 Setup 메뉴를 실행하면 줄이 생긴다.

코드에서 지운 이름의 줄은 파일이 들어 있으면 잃지 않게 맨 아래에 "(없는 이름 n)"으로 남으니, 필요 없으면 손으로 지운다. 파일이 없는 줄은 저절로 지워진다. 지운 이름의 숫자는 다시 쓰지 않는다.

- 지운 숫자: 효과음 3·6·26·27(DigThreat, 2026-12-08 위협 타일은 `DigDamage`만 내기로 해 지움)·30·40·44·61, 배경음 1(Title)·5(Friends, 2026-12-07 친구 탭이 대표곡을 쓰기로 해 지움)·7·8.
- 이름을 덧붙이거나 지우면 팀 사운드 시트(SFX·BGM 탭)도 함께 맞춘다.

## 동작 규칙

- 효과음은 소리통 8개(`SoundManager.EffectVoices`)를 돌려 쓴다. 모두 차면 가장 먼저 낸 것을 끊는다.
- 배경음은 소리통 둘을 번갈아 쓴다. 앞의 것이 잦아드는 동안 새 것이 커지고, 시간은 timeScale과 상관없이 흐른다.
- 같은 배경음을 다시 부르면 처음부터 다시 틀지 않는다. 파일이 없는 배경음을 부르면 흐르던 것만 잦아든다.
- 모든 소리는 2D(자리와 상관없음)다.
- Play 중이 아니면(에디터 편집, EditMode 테스트) 아무 일도 하지 않는다.

## 검증

- EditMode `SoundLibraryTests`: 이름마다 줄 맞추기, 겹친 줄·없는 이름 처리(파일 없는 줄은 지움), 파일 고르기
- EditMode `SceneMusicSceneTests`: 탭 씬·미니게임 씬의 뿌리에 그 화면의 곡이 붙어 있는지(Stop On Disable 꺼짐)
- EditMode `MinigameSoundsTests`: 미니게임에서 타일 내용물·판 끝마다 고르는 소리
- PlayMode `SoundManagerTests`: 효과음 크기와 끄기, 연속 호출 막기, 같은 프레임의 버튼·팝업(·오류) 소리 겹침 막기, 되풀이 소리(시작·음량 따르기·멈추기), 배경음 바꾸기·잦아들기·설정 따르기·멈추기, 같은 곡 이어 듣기, `ButtonSound`·`SceneMusic`
- 소리가 실제로 들리는지는 테스트가 보지 않는다. 배치 실행에는 소리 장치가 없을 수 있어서, 소리통에 실린 파일과 크기만 본다. 실제로 들리는지는 파일을 넣은 뒤 에디터 Play와 기기에서 확인한다.
