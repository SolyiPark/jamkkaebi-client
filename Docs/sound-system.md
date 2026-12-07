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
```

- 코드로 짓는 버튼에는 `ButtonSound.Attach(button)`, 또는 `ButtonSound.Attach(button, SoundEffect.UiBack)`.
- 씬·프리팹의 버튼에는 `ButtonSound` 컴포넌트를 붙이고 소리를 고른다.
- 탭 씬이나 화면 뿌리에 `SceneMusic`을 붙이고 배경음을 고르면, 그 화면이 켜질 때 바뀐다.
  - 셸의 탭 씬은 숨어도 켜진 채 남거나 미리 읽히므로, 켜질 때가 아니라 탭이 실제로 보일 때(`TabHost.Show`) 셸이 튼다.

`SoundManager`는 `Jamkkaebi.UI` 어셈블리에 있다. `Jamkkaebi.Gameplay`(발굴 규칙 등)는 UI를 참조하지 않으므로 직접 부르지 못한다. 미니게임처럼 규칙 쪽에서 생기는 일은 지금처럼 어댑터 이벤트를 받는 UI 쪽(예: `ScreenEdgeFlash.OnDamageTaken`)에서 부른다.

## 연결하기 좋은 자리

배경음은 연결되어 있다(아래 [배경음](#배경음)). 효과음은 아직 어느 곳도 부르지 않는다. 파일이 오면 아래 자리에 한 줄씩 넣으면 된다.

| 소리 | 넣을 자리 |
| --- | --- |
| `UiTap` (거의 모든 버튼) | `DesignUI.Button`: 런타임에 짓는 버튼이 모두 거친다. 한 곳에 넣으면 대부분의 버튼이 소리를 낸다. 따로 소리를 낼 버튼은 그 뒤에 `ButtonSound.Attach`로 바꾼다. |
| `PopupOpen`, `PopupClose` | `CommonPopup.Open`과 그 닫기 |
| `DigDamage` | `ScreenEdgeFlash.OnDamageTaken` (진동과 같은 자리) |
| `DigTile`, `DigFound`, `DigThreat`, `DigBonus` | 어댑터 `TileBroken`. 깨진 칸의 내용물로 고른다(`MinigameHaptics.ForBreak`과 같은 갈래). 강화만 벗겨진 부분 깨짐도 `DigTile` |
| `DigHelper` | 어댑터 `HelperChainStarted` |
| `DigScout`, `ToolSelect` | 어댑터 `ScoutRevealed`, `ToolSelectionChanged` |
| `MinigameStart`, `MinigameClear`, `MinigameFail` | 어댑터 `SessionBegan`, `SessionEnded`(성공·실패) |
| `PurifyDone`, `BuildingUpgrade` | 작업대 화면(`WorkbenchScreenController`)의 정화 결과, 건물 강화 |
| `CollectionRegister` | 도감 등록(`CollectionRecorder`) |
| `GachaStart`, `GachaReveal`, `JeongseongGain` | 뽑기 화면(`GachaScreen`·`GachaReveal`), 정성 숫자(`JeongseongGainFloat`) |
| `HousingPickUp`, `HousingPlace`, `HousingRotate`, `DokkaebiTap` | 전시관 배치(`ExhibitionHousing`)와 도깨비 누르기 |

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

- 지운 숫자: 효과음 3·6·26·30·40·44·61, 배경음 1(Title)·5(Friends, 2026-12-07 친구 탭이 대표곡을 쓰기로 해 지움)·7·8.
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
- PlayMode `SoundManagerTests`: 효과음 크기와 끄기, 연속 호출 막기, 배경음 바꾸기·잦아들기·설정 따르기·멈추기, 같은 곡 이어 듣기, `ButtonSound`·`SceneMusic`
- 소리가 실제로 들리는지는 테스트가 보지 않는다. 배치 실행에는 소리 장치가 없을 수 있어서, 소리통에 실린 파일과 크기만 본다. 실제로 들리는지는 파일을 넣은 뒤 에디터 Play와 기기에서 확인한다.
