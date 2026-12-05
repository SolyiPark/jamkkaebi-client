# 통합 씬 연결 규격

프로젝트 루트는 이 저장소입니다. Unity 6000.3.23f1, URP, uGUI, Both 입력 설정을 기준으로 합니다.

- 시작 씬: `Assets/Jamkkaebi/Scenes/UIPrototype.unity`. (2026-12-01부터 **빌드의 첫 씬은 `Loading.unity`**이고, 로딩 화면이 셸인 `UIPrototype.unity`를 읽어 넘어간다. 에디터에서 Play할 때와 테스트는 지금처럼 셸 씬을 직접 연다. 아래 "2026-12-01 로딩 씬" 단락.)
- 탭 설정: `Assets/Jamkkaebi/Configuration/MainTabs.asset`.
- 홈·작업대·도감·친구: `Assets/Jamkkaebi/Scenes` 안의 각 씬.
- 기존 게임 코드: `Jamkkaebi.Scripts.*`, UI 연결 코드: `Jamkkaebi.Scripts.UI`.

콘텐츠는 최상위 `MirrorSceneRoot` 아래에 두고 전용 orthographic Camera를 연결합니다. UI Canvas는 Screen Space - Camera를 사용하고 같은 카메라를 지정합니다. EventSystem과 AudioListener는 공통 셸에만 둡니다. 화면 전체를 가리는 추가 UI 셸이나 전역 부트스트랩을 콘텐츠에 만들지 않습니다.

탭은 별도 Physics2D 씬으로 Additive 로드됩니다. 층 8~31은 탭별 카메라 격리에 예약되어 있습니다. 런타임 생성 오브젝트는 해당 콘텐츠 씬 및 부모 레이어를 따라야 합니다. 2D 입력에는 Collider2D와 포인터 인터페이스를 사용합니다. 중앙 RawImage의 `MirrorInput`만 선택된 탭에 입력을 전달합니다. 장식 UI는 Raycast Target을 끕니다.

작업대는 Pause While Hidden, 나머지 탭은 Continue Running으로 설정되어 있습니다. 작업대를 떠나면 게임 입력이 중단되고 돌아오면 상태를 유지하며 재개합니다. Pause While Hidden은 루트 비활성화 방식이므로 구독 및 코루틴 수명 처리를 구현해야 합니다. Restart On Return은 씬을 다시 로드합니다. 전역 timeScale을 바꾸어 특정 탭만 멈추지 않습니다.

씬을 추가하면 `Prototype > Sync Build Scenes From Catalog`를 실행합니다. GUID와 .meta를 보존하고 Library/Temp/Builds/Logs를 소스에 추가하지 않습니다. 공통 셸, 패키지, 입력 설정, 빌드 목록을 변경하면 전체 탭 검증을 수행합니다.

씬·입력·UI 동작은 에디터 Play와 관련 EditMode 테스트로 확인합니다. Windows Player 통합 검증(`IntegratedVerification`)은 2026-11-22에 제거했습니다.

도감은 기존 `Collection.unity` 안에서 시대 목록·시대 상세·유물 상세를 전환합니다. 공통 프로필은 `MainTabs.asset`의 도감 `showProfile`로 표시하고 내부 셸이나 프로필 바를 복제하지 않습니다. 세로 스크롤은 `CollectionScrollRect`가 소유하며 가로 드래그는 카드 클릭만 취소하고 탭을 바꾸지 않습니다. 도감 등록은 최종 복원 완료한 유물 종류 기준이고 현재 작업대 연결과 저장은 더미입니다. 실제 연결 계층의 계약은 `collection-integration.md`를 따릅니다.

친구는 기존 `Friends.unity`의 `FriendsPresenter`가 목록·요청함·추천·코드 추가·전시 방문·차단 목록을 생성합니다. 입력은 동일한 `MirrorInput`과 `CollectionScrollRect`를 사용하고 로컬 샘플 상태는 Play 세션 동안 유지합니다. 전시 방문은 `IExhibitionBackend`의 모의 응답 패키지로 재현하고 방문 전용 이동 상태를 사용합니다. 실제 서버 연결, 전시 객체 확정과 공유 URL은 후속 작업입니다. 화면 범위는 `friends-frontend.md`, 모의 조회와 예외 검토는 `friends-snapshot-integration.md`를 참고합니다.

2026-10-11 후속 변경: 친구 탭은 주소 미설정 시 모의 모드, `ConnectServer` 또는 실행 환경의 서버 주소 설정 시 HTTP 모드를 사용합니다. 실제 모드에서는 인증된 API 응답으로 목록을 교체하고 요청·보상·선물·차단을 서버에 보냅니다. 통신 실패 시 모의 모드로 돌아가지 않습니다. 실제 로그인 UI·딥링크 복귀와 7×7 클라이언트/20×20 서버 격자 합의는 남아 있습니다. 연결 범위와 검증 근거는 `friends-server-verification.md`를 참고합니다.

2026-11-19 후속 변경: 작업대 탭은 기존 미니게임 대신 작업대 화면(진행 중 유물 슬롯, 신규 유물 등록, 정령/건물 탭, 유물 상세, 정령 상세)을 띄운다. 씬 파일은 바꾸지 않고 `WorkbenchPresenter`가 `Awake`에서 미니게임 보드와 HUD를 숨기고 `WorkbenchScreenController`를 붙여 실행 중에 캔버스를 만든다(Inspector의 `Show Legacy Minigame`으로 되돌릴 수 있다). 실행 중 UI는 다시 그릴 때마다 콘텐츠 레이어를 입힌다. 데이터는 `IWorkbenchBackend`의 모의 구현이며 Play 세션 동안만 유지된다. 정화 중·결과·재전송 화면에서는 `SetNavigationLocked`로 탭 이동을 막고, 숨김 일시정지 뒤에는 보던 홈·상세를 다시 조회하며 숨기기 전 요청의 늦은 응답은 버린다. 미니게임은 4단계에서 Minigame 씬 추가 로드로 연결한다.

2026-12-04 후속 변경: 작업대 화면의 정령/건물 탭에서 건물 탭을 없앴습니다. 건물 강화가 기획에서 빠져 채울 내용이 없고, 건물 상세는 홈에 놓인 건물을 눌러 엽니다(`exhibition-design.md`의 "건물 상세 화면과 좌우 뒤집기"). 목록 위에는 누를 수 없는 제목만 남습니다.

2026-11-19 후속 변경: 좌우 스와이프 탭 전환을 제거했습니다. 탭은 하단 탭 버튼으로만 바꾸며, 버튼 전환은 기존처럼 수평 이동 연출(`TabTransition.Play`)과 홈 배경 시차를 씁니다. 공통 뷰포트는 프로필 영역까지 포함한 고정 크기이고, 프로필 바를 표시하는 탭(`showProfile`)은 화면 이미지만 위쪽을 `headerHeight`만큼 비웁니다. 렌더 텍스처는 탭마다 자기 표시 영역 크기로 한 번 만들고, 화면 크기나 탭 잠금으로 영역이 바뀔 때만 다시 만듭니다. 예전에는 프로필 표시가 다른 탭으로 옮길 때마다 뷰포트 높이가 바뀌어 모든 탭의 텍스처를 다시 만들었고, 이것이 전환 직후 끊김의 원인이었습니다. `MirrorInput`은 뷰포트가 아니라 활성 탭 이미지(`TabHost.DisplayRect`) 기준으로 좌표를 변환하며, 프로필 영역의 누름은 콘텐츠에 전달하지 않습니다. 같은 날 작업대 탭도 `showProfile`을 켜서 홈·작업대·도감이 공통 프로필 바(닉네임)를 표시하고, 친구만 끕니다. 정화 중 탭 잠금은 하단 바만 숨기고 프로필 바는 유지합니다.

2026-11-29 후속: 홈의 도깨비 상세 화면도 열려 있는 동안 같은 탭 잠금(`SetNavigationLocked`)을 겁니다. 콘텐츠가 잠금을 풀자마자 다른 탭으로 넘어가야 할 때는 `TabHost.SelectTab`이 아니라 `TabHost.SelectTabWhenUnlocked`를 씁니다. 잠금 해제는 다음 `LateUpdate`에서 하단 바와 렌더 텍스처 크기에 반영되는데, 그 전에 전환을 시작하면 전환이 끝날 때까지 `LateUpdate`가 배치를 갱신하지 않아 하단 바가 숨겨진 채 전환이 재생되기 때문입니다. 탭 씬끼리는 서로를 모르므로, 한 탭이 다른 탭의 특정 화면을 열어 달라고 할 때는 셸의 `ShellNavigator`를 거칩니다(지금은 작업대의 유물 상세 하나).

## 2026-12-01 로딩 씬

- 빌드 씬은 7개가 됐다: `Loading`, `UIPrototype`(셸), 탭 넷, `Minigame`. 빌드는 목록의 첫 씬 `Loading.unity`에서 시작한다.
- `Loading.unity`에는 화면을 지우는 카메라(AudioListener 포함)와 `LoadingScreen` 하나만 있다. `LoadingScreen`이 오버레이 Canvas를 실행 중에 만들고, 셸 씬을 `LoadSceneMode.Single`로 뒤에서 읽은 뒤 넘어간다. 넘어가면 로딩 씬은 통째로 내려가므로 셸의 공용 EventSystem·AudioListener·Overlay Canvas와 겹치지 않는다. 로딩 화면에는 EventSystem이 없고 입력을 받지 않는다.
- 셸은 로딩 화면이 있었는지 알지 못한다. 셸 씬을 직접 열어 Play하거나 테스트가 셸을 직접 읽어도 동작이 같다.
- 씬은 `LoadingSetup.Apply`(메뉴 `Jamkkaebi > Loading > Build Scene`)가 만든다. 씬 전체를 새로 만들어 덮어쓰므로 다시 돌려도 되지만, 씬에 손으로 넣은 것은 사라진다. `PrototypeSetup.SyncBuildScenes`는 로딩 씬이 있으면 목록의 맨 앞에, 셸을 그다음에 둔다.

## 2026-12-03 로그인 씬

- 빌드 씬은 8개가 됐다: `Loading`, `Login`, `UIPrototype`(셸), 탭 넷, `Minigame`. 순서는 `PrototypeSetup.SyncBuildScenes`가 맞춘다.
- 로딩 화면이 다음 씬을 정한다(`LoadingScreen.DecideNextScene`). 서버 주소가 없으면 모의 모드로 셸, 서버 주소와 토큰이 있으면 셸, **서버 주소는 있는데 토큰이 없으면 `Login.unity`**다. 로그아웃해 로딩 씬을 다시 불렀을 때도 이 길이다. 로딩 화면은 서버 세션에 클라이언트가 없으면 여기서 만들어 넣고(`ServerConnection.Create`), 셸은 세션의 것을 그대로 쓴다. 로딩 화면도 셸과 같은 순서(Inspector 주소, 환경 변수, 빌드에 넣은 주소)로 주소를 찾는다. Inspector 주소를 쓸 때는 `LoadingScreen`과 `SharedRecords`의 서버 기본 주소에 **같은 값**을 넣는다(다르면 로딩 화면이 로그인을 건너뛰거나 셸과 다른 서버를 본다. 두 씬의 값이 같은지는 `LoginBuildTests`가 본다).
- `Login.unity`도 화면을 지우는 카메라와 `LoginScreen` 하나만 있다. 바탕(캔버스, 전시관 배경, 제목)은 로딩 화면과 같은 `LoadingBackdrop`으로 실행 중에 짓는다. 씬은 `LoadingSetup.ApplyLogin`(메뉴 `Jamkkaebi > Loading > Build Login Scene`)이 로딩 씬과 같은 코드로 만든다.
- `LoginScreen`은 `LoginFlow`의 상태를 그리고 구글·카카오 버튼과 돌아온 주소를 넘긴다. 끝나면 셸을 `LoadSceneMode.Single`로 읽는다. 실패하면 사유별 안내(`LoginMessages`)를 보이고 버튼을 다시 누르면 처음부터 다시 한다. 스스로 되풀이하지 않고 모의 모드로 가지 않는다. 버튼과 문구는 임시다.
- 돌아온 주소는 `DeepLinkListener`가 듣는다(`Application.deepLinkActivated`, 켜질 때는 `Application.absoluteURL`). 한 번 넘긴 주소는 켜질 때의 주소로 다시 넘기지 않는다(로그아웃 뒤 로그인 화면에 돌아와도 앞의 주소를 다시 쓰지 않는다).
- 새로 가입한 계정(교환 응답의 `newUser`)은 셸로 가기 전에 같은 씬에서 닉네임을 정한다(2026-12-03). 제공자 버튼 자리에 입력 칸과 확인 버튼이 뜨고 서버가 붙여 준 이름이 먼저 들어 있다. 그대로 시작하면 서버에 보내지 않고, 바꿨으면 `PATCH /api/users/me/nickname`을 한 번 보낸다. 길이(2~10자, 코드포인트)와 글자(제어 문자·꺾쇠 금지)는 `NicknameRule`이 보내기 전에 보고, 금칙어는 서버가 거절하며 응답의 `errors`에 적은 사유를 그대로 보인다. 실패하면 그 단계에 머물고 스스로 다시 보내지 않는다. 정하는 사이 토큰이 폐기되면 로그인 버튼으로 돌아간다. 이 단계는 가입한 그 로그인에서만 뜬다(정하기 전에 앱을 끄면 다음 로그인은 서버가 붙인 이름으로 들어간다). 입력 칸과 문구는 임시다.
- 로그인을 기기에 남긴다(2026-12-03). 서버 세션의 보관소(`ServerSession.Secrets`)는 Android 기기에서 `AndroidKeystoreSecretStore`다. Android Keystore 안에서 만든 키(AES-GCM)로 암호화한 글만 이 앱 전용 SharedPreferences 파일(`jamkkaebi.secrets`)에 두고, 평문은 어디에도 쓰지 않는다. PlayerPrefs 파일은 쓰지 않는다. 에디터와 그 밖의 플랫폼은 메모리에만 둔다.
  - 남기는 것은 refresh 토큰(그 토큰을 준 서버 주소와 함께)과 로그인 도중의 값(verifier)뿐이다. access 토큰은 남기지 않는다. 토큰이 바뀔 때마다(로그인, 재발급) 남긴 것을 맞추고, 로그아웃하거나 토큰이 폐기되면(A003·A005) 지운다.
  - 로딩 화면은 토큰이 없으면 남긴 refresh 토큰으로 재발급을 한 번 해 본다(`ServerSession.Resume`). 되면 로그인 화면 없이 셸로 간다. 서버가 거절하면 남긴 것을 지우고 로그인 씬으로 간다. 다른 서버 주소로 남긴 토큰은 보내지 않고 지운다.
  - 서버에 닿지 못하면 로딩 화면에 머물며 안내와 "다시 시도" 버튼을 보인다. 스스로 되풀이하지 않고, 모의 모드나 로그인 화면으로 넘기지 않는다. 남긴 것은 그대로 둔다.
  - 로그인 도중의 값이 기기에 남으므로, Android 기기에서는 브라우저에 가 있는 동안 앱이 꺼져도 돌아온 주소로 교환을 이어 간다.
  - **Keystore 구현은 기기에서 확인하지 않았다.** 에디터에서는 컴파일만 되고 실행되지 않는다. 앱을 껐다 켰을 때 이어지는지, 덮어 설치한 뒤에도 남는지, 다른 기기로 복원한 파일을 읽지 못해 지우는지는 기기에서 봐야 한다.
- **셸에 있는 동안 로그인이 풀리면 로그인 화면으로 돌아간다(2026-12-04).** 서버가 토큰을 거절해(A003, A005, 재발급이 거절된 A004) 클라이언트가 토큰을 지우면, 셸(`TabHost`)이 붙인 `SessionExpiryWatcher`가 다음 프레임에 로딩 씬을 `LoadSceneMode.Single`로 다시 부른다. 기기에 남긴 로그인도 같은 때 지워지므로 로딩 화면은 로그인 씬으로 보낸다.
  - 로그인 화면은 그때 한 번 "로그인이 풀렸어요. 다시 로그인해 주세요."를 보인다(`LoginScreen.EntryNotice`, `LoginMessages.SignedOutByServer`). 로그인을 시작하면 치운다. 문구는 임시다.
  - 로그인돼 있다가 풀린 때만 움직인다. 서버에 닿지 못한 것은 토큰을 지우지 않아 해당하지 않고, 재발급에 성공하면 머문다. 처음부터 토큰 없이 뜬 셸과 모의 모드는 건드리지 않는다.
  - 계정 창의 로그아웃은 전처럼 그 창이 로딩 씬을 다시 부른다. 로그아웃을 보내는 동안에는 감시 쪽이 부르지 않고 안내도 남기지 않는다.
  - 하던 일을 기다리지 않는다. 정화 중이었다면 보고하지 못한 결과는 씬과 함께 사라진다(그 판의 토큰이 메모리에만 있다). 못 보낸 정산을 다시 보내는 길은 따로 만들 일이다.
  - 실제 서버에서 본 것(2026-12-04, 로컬 서버): 이미 쓴 refresh 토큰을 다시 보내면 서버가 그 계정의 토큰을 모두 폐기해, 그 뒤의 요청에서 로그인이 풀린다. 이 경우도 위의 길로 돌아간다.
  - 확인한 것은 에디터의 테스트다. `SessionExpiryWatcherTests`는 전송을 바꿔 끼우고 씬 전환을 대체해 언제 움직이는지를 보고, `SessionExpiryShellFlowTests`는 서버 모드의 실제 셸 씬에서 토큰이 거절되면 실제로 로딩 씬을 거쳐 로그인 씬으로 넘어가는지를 본다(셸·탭 씬·추가로 읽은 미니게임 씬이 모두 내려가는지, 셸이 보내 둔 요청의 늦은 응답이 넘어오지 않는지, 예외가 없는지, 안내가 한 번만 보이는지). 같은 파일의 두 번째 테스트는 작업대에서 정화를 실제로 시작해(유물 상세 → 정화 버튼 → `MinigameLauncher`가 띄운 판) 판이 도는 중에 토큰이 거절되는 경우를 본다: 미니게임 씬·판·런처가 내려가고 전환 중 오류 기록이 없는지, 세션과 클라이언트의 알림에 내려간 오브젝트의 구독이 남지 않는지, 로그인 화면에서 다시 로그인하면 같은 클라이언트로 셸이 다시 뜨고 정화가 다시 열리는지. 가짜 응답의 모양은 로컬 서버(2026-12-04)가 준 것을 옮겼다. 구독 검사는 대리자의 대상이 Unity 오브젝트인 것만 보며 람다로 감싼 구독은 보지 못한다. 실제 서버의 거절과 기기에서의 동작은 확인하지 않았다.
- Android 빌드는 Unity가 만든 매니페스트의 앱을 여는 activity에 `jamkkaebi://auth`의 intent-filter를 더한다(`Editor/Build/AndroidDeepLinkManifest`, Gradle 프로젝트를 만든 직후). 매니페스트를 통째로 저장소에 두지 않는다(Custom Main Manifest는 꺼 둔다).
- 빌드가 바라볼 서버 주소는 빌드할 때 넣는다. 빌드하는 쪽의 환경 변수 `JAMKKAEBI_SERVER_URL`을 `Editor/Build/ServerAddressBuildStep`이 `Assets/Jamkkaebi/Resources/JamkkaebiServerAddress.txt`로 썼다가 빌드가 끝나면 지운다(git이 무시하는 자리). `ServerConnection`은 Inspector 주소, 환경 변수 다음에 이것을 읽고, 에디터에서는 읽지 않는다. 환경 변수 없이 빌드하면 모의 모드 빌드다.
- 확인한 것은 에디터의 테스트뿐이다(전송과 브라우저를 바꿔 끼움). 실제 Android 빌드에 intent-filter와 주소가 들어가는지, 기기에서 브라우저가 앱으로 돌아오는지, 실제 구글·카카오 로그인은 확인하지 않았다.

## 2026-12-05 계정 창의 닉네임·프로필 도깨비 바꾸기

- 계정 창(`AccountPanel`, 런타임 생성, 씬 변경 없음)에 "이름 바꾸기"와 "프로필 도깨비 바꾸기"가 생겼다. 복사와 로그아웃이 둘 다 되는 서버 로그인 상태(`AccountPanelData.CanEdit`)에서만 보이고, 모의 모드·토큰 없는 상태에서는 보이지 않는다. 편집 중에 그 상태를 잃으면 정보 화면으로 거둔다.
- 요청은 `ProfileEditFlow`가 `ServerSession.ChangeProfile`로 한 번만 보낸다(`PATCH /api/users/me/nickname`, `PATCH /api/users/me/avatar`; 아바타의 `spiritId`가 null이면 기본 그림). 지금 값과 같으면 보내지 않는다. 닉네임은 보내기 전에 `NicknameRule`로 먼저 거른다. 실패하면 다시 보내지 않고 안내만 띄우며(서버가 거절한 것과 닿지 않은 것을 구분), 다시 누르는 것은 사용자다. 보내는 동안에는 창을 닫지 못한다.
- 고를 수 있는 도깨비는 창을 열 때마다 작업대 조회(`SharedRecords.LoadAvatarChoices`)의 도깨비 목록으로 채우고 맨 앞에 "기본"을 둔다. 조회에 실패하면 모의 목록으로 바꾸지 않고 안내만 띄운다. 창을 닫거나 다시 연 뒤에 온 늦은 목록은 세대 검사로 버린다. 깨우지 않은 도깨비를 서버가 거절하면(U002) 그 안내를 그대로 보여 준다.
- 닉네임의 원본은 여전히 세션의 지금 계정 하나다. 응답의 프로필은 `ChangeProfile`이 세션에 넣고 `AccountChanged`로 화면에 퍼진다. 바꾸는 요청과 겹친 프로필 조회의 답은 옛 값일 수 있어 버리고 `ProfileStale`로 다시 조회하게 한다. 전시관 조회처럼 내 닉네임이 실려 오는 다른 응답은 요청을 보낼 때의 `ServerSession.ProfileRevision`을 `ObserveNickname`에 함께 주며, 그사이 프로필을 바꿨으면 그 닉네임을 세션에 넣지 않는다.
- 알려진 한계: 바꾸는 요청의 응답을 잃으면(서버에는 반영됨) 다음 프로필 조회 전까지 화면은 옛 값이다. 프로필 조회를 돌리던 오브젝트가 답을 받기 전에 사라지면 겹침 계수가 남아 그 뒤의 변경마다 조회를 한 번 더 한다.
- 확인한 것은 에디터 테스트뿐이다(`ProfileEditFlowTests`, `AccountPanelEditTests`; 전송을 바꿔 끼움). 실제 서버의 거절 문구와 기기에서의 입력(한글 키보드, 화면을 가리는 키보드)은 확인하지 않았다.
