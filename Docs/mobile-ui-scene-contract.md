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

2026-11-19 후속 변경: 좌우 스와이프 탭 전환을 제거했습니다. 탭은 하단 탭 버튼으로만 바꾸며, 버튼 전환은 기존처럼 수평 이동 연출(`TabTransition.Play`)과 홈 배경 시차를 씁니다. 공통 뷰포트는 프로필 영역까지 포함한 고정 크기이고, 프로필 바를 표시하는 탭(`showProfile`)은 화면 이미지만 위쪽을 `headerHeight`만큼 비웁니다. 렌더 텍스처는 탭마다 자기 표시 영역 크기로 한 번 만들고, 화면 크기나 탭 잠금으로 영역이 바뀔 때만 다시 만듭니다. 예전에는 프로필 표시가 다른 탭으로 옮길 때마다 뷰포트 높이가 바뀌어 모든 탭의 텍스처를 다시 만들었고, 이것이 전환 직후 끊김의 원인이었습니다. `MirrorInput`은 뷰포트가 아니라 활성 탭 이미지(`TabHost.DisplayRect`) 기준으로 좌표를 변환하며, 프로필 영역의 누름은 콘텐츠에 전달하지 않습니다. 같은 날 작업대 탭도 `showProfile`을 켜서 홈·작업대·도감이 공통 프로필 바(닉네임)를 표시하고, 친구만 끕니다. 정화 중 탭 잠금은 하단 바만 숨기고 프로필 바는 유지합니다.

2026-11-29 후속: 홈의 도깨비 상세 화면도 열려 있는 동안 같은 탭 잠금(`SetNavigationLocked`)을 겁니다. 콘텐츠가 잠금을 풀자마자 다른 탭으로 넘어가야 할 때는 `TabHost.SelectTab`이 아니라 `TabHost.SelectTabWhenUnlocked`를 씁니다. 잠금 해제는 다음 `LateUpdate`에서 하단 바와 렌더 텍스처 크기에 반영되는데, 그 전에 전환을 시작하면 전환이 끝날 때까지 `LateUpdate`가 배치를 갱신하지 않아 하단 바가 숨겨진 채 전환이 재생되기 때문입니다. 탭 씬끼리는 서로를 모르므로, 한 탭이 다른 탭의 특정 화면을 열어 달라고 할 때는 셸의 `ShellNavigator`를 거칩니다(지금은 작업대의 유물 상세 하나).

## 2026-12-01 로딩 씬

- 빌드 씬은 7개가 됐다: `Loading`, `UIPrototype`(셸), 탭 넷, `Minigame`. 빌드는 목록의 첫 씬 `Loading.unity`에서 시작한다.
- `Loading.unity`에는 화면을 지우는 카메라(AudioListener 포함)와 `LoadingScreen` 하나만 있다. `LoadingScreen`이 오버레이 Canvas를 실행 중에 만들고, 셸 씬을 `LoadSceneMode.Single`로 뒤에서 읽은 뒤 넘어간다. 넘어가면 로딩 씬은 통째로 내려가므로 셸의 공용 EventSystem·AudioListener·Overlay Canvas와 겹치지 않는다. 로딩 화면에는 EventSystem이 없고 입력을 받지 않는다.
- 셸은 로딩 화면이 있었는지 알지 못한다. 셸 씬을 직접 열어 Play하거나 테스트가 셸을 직접 읽어도 동작이 같다.
- 씬은 `LoadingSetup.Apply`(메뉴 `Jamkkaebi > Loading > Build Scene`)가 만든다. 씬 전체를 새로 만들어 덮어쓰므로 다시 돌려도 되지만, 씬에 손으로 넣은 것은 사라진다. `PrototypeSetup.SyncBuildScenes`는 로딩 씬이 있으면 목록의 맨 앞에, 셸을 그다음에 둔다.

## 2026-12-03 셸 바 시안과 작업대 홈

시안 `Workbench.psd`·`Workbench0.psd`에 맞춰 공용 상단 바·하단 탭 줄과 작업대 홈을 다시 만들었다. 셸 캔버스는 너비 1080 기준이라 시안 픽셀이 곧 캔버스 단위다.

- **바 크기:** 상단 프로필 바 `headerHeight` 250, 하단 탭 줄 `toolbarHeight` 264. 탭 버튼은 글자 없이 `TabDefinition.icon`만 보이고 크기는 `TabHost.iconScale`(기본 0.85)로 줄인다. 아이콘 가운데는 시안의 x 160·413·667·920이다(`TabHost.TabCenter`·`TabSlotWidth`).
- **바 겹치기(`TabDefinition.overlayBars`):**
  - 켠 탭은 화면을 뷰포트 전체에 그리고, 바가 그 위에 겹친다.
  - 바가 덮는 높이는 화면 높이에 대한 비율로 `MirrorSceneRoot.SetShellInsets`가 콘텐츠에 넘긴다. 콘텐츠는 `TopInset`·`BottomInset`과 `InsetsChanged`로 받는다. 탭 잠금으로 하단 바를 숨기면 아래 비율은 0이다.
  - 끈 탭은 예전처럼 바 자리를 뺀 영역에 그린다. 지금은 작업대만 켜져 있고, 홈·도감·친구는 바가 커진 만큼 화면이 줄었다.
- **바 아래 터치:** 두 바의 바탕은 투명한 Raycast Target 이미지라 바 아래의 누름이 `MirrorInput`으로 가지 않는다.
- **탭 줄 그라데이션(`TabDefinition.toolbarGradient`):** 켠 탭에서만 `TabHost.toolbarShade`를 보인다. 탭을 바꾸는 동안 `TabTransition`이 두 탭 사이에서 투명도를 섞는다. 탭마다 켤지는 디자인에서 정한다.
- **프로필 바(`ProfileBar`):**
  - 글자는 TMP다: 닉네임(세종학당체 Bold, 외곽선), 연속 출석 일수(불꽃 그림 옆이라 숫자만), 정성.
  - 정성은 아직 `ProfileData.jeongseong`의 샘플 값이고 서버 값은 연결하지 않았다.
  - 프로필 그림은 물결무늬 원판 안의 원(159×159)으로 자른다. 그림 뒤에는 고른 도깨비의 봉인 매개체 타일(`SealMediumData.TileSprite`)을 깐다. `AccountProfile`이 `SharedRecords`의 `SealMediumCatalog`에서 찾는다. 도깨비를 고르지 않았거나 그림·타일을 찾지 못하면 씬에 넣어 둔 바탕(시안의 안개 타일)을 둔다.
  - 설정 버튼은 설정 화면이 생기기 전까지 계정 창을 연다(`ProfileBar.Clicked`).
- **에디터 메뉴:**
  - `Jamkkaebi > Shell > Build Top Bar And Tabs`는 셸 씬의 두 바 자식을 지우고 새로 짓는다. `ProfileBar.source`와 TabHost의 다른 연결은 그대로 둔다. `MainTabs.asset`의 탭 아이콘을 채우고, 어느 탭도 겹치기·그라데이션을 켜지 않았을 때만 작업대에 둘 다 켠다. 다시 실행해도 된다.
  - `Jamkkaebi > Workbench > Build Home Art`는 `Configuration/WorkbenchHomeArt.asset`을 채우고 작업대 씬의 `WorkbenchPresenter`에 연결한다. 도깨비 그림마다 원본 PNG에서 발 자리와 발 너비를 재어 넣고, 미니게임의 `PhaseCatalog`를 연결한다. 그림이 Git LFS 포인터라 읽지 못하면 경고하고 그 그림은 크기대로 놓는다. 다시 실행해도 된다.
  - 두 메뉴 모두 고칠 씬이 열려 있으면 고치고 저장하지 않은 채 두고, 닫혀 있으면 열어 고친 뒤 저장한다(`EditorSceneAccess`).
- **그림 가져오기:** `Art/Shell`과 `Art/Workbench`의 PNG는 `UiArtTextureImporter`가 UI 스프라이트로 가져온다. 패널 그림은 9분할 경계를 쓴다.
- **작업대 홈:**
  - 홈은 캔버스 전체에 그린다. 1080×2400 시안 영역을 아래쪽 가운데에 붙이고, 남는 위쪽은 벽 색으로 채운다.
  - 정령 상세, 정화 중, 결과 화면은 바가 덮지 않는 영역(`Page Content`)에 그린다. 최초 정화 중인 유물 상세는 아래 단락처럼 캔버스 전체(`Relic Content`)에 그린다.
  - 아래 목록 패널을 위로 끌거나 꺾쇠를 누르면 패널이 250 올라가고, 책상과 그 위의 슬롯(`Stage`)은 최대 292 올라간다. 말풍선이 상단 바 밑으로 들어가지 않을 만큼만 올라간다.
  - 벽·창문·아래쪽 그림자(`Shade`)는 배경이라 움직이지 않는다. 그림자까지 올리면 그 아래에 벽만 남아 빈 칸처럼 보였다.
  - 접혀 있는 동안에는 목록 스크롤을 꺼서, 목록 위의 끌기도 패널로 가게 한다.
  - 정령 카드 바탕은 봉인 매개체 그림이고, 띠 색은 시대를 따르며, 선명도는 왼쪽 위 칩으로 보인다.
    - 선명도 칩은 시대 칩 그림을 선명도 색으로 칠한 `WorkbenchClarityChip{Clear,Faded,Resealed}`다. 안쪽은 선명 #3d736c·흐려짐 #ffb600·재봉인 #9e4447이고 테두리는 그 색을 20% 어둡게 했다. 123×50을 높이 44로 줄여 너비는 고정이고, 그림이 없으면 예전처럼 알약을 물들인다.
  - 카드 바탕은 선명도를 정화 페이즈처럼 보인다. 재봉인은 페이즈 1(봉인된 배경을 어둡게), 흐려짐은 페이즈 2(깨어난 배경을 반쯤 섞음), 선명은 페이즈 3(깨어난 배경)이다. 값은 미니게임과 같은 `PhaseData`를 쓰고, 카탈로그가 없으면 같은 기본값을 쓴다.
  - 카드 도깨비는 선명이면 그대로, 흐려짐이면 조금 투명하게(불투명도 0.6), 재봉인이면 조금 투명한 흑백으로 그린다.
  - 도깨비 위·시대 띠 아래에 선명도별 가장자리 연출을 얹는다. 흐려짐은 비네트(불투명도 0.6), 재봉인은 검은 반투명 오버레이(0.4) 위에 더 진한 비네트(0.85)다. 띠·이름·선명도 칩은 어둡게 하지 않는다.
    - 비네트는 `Build Home Art`가 `Art/Workbench/WorkbenchCardVignette.png`(256×256, 검은색, 가운데 반지름 0.5 안은 투명, 바깥으로 smoothstep)로 굽는다. 그림이 없으면 재봉인 오버레이만 깐다.
  - 도깨비 그림은 크기가 저마다 달라도 몸통은 같다. 발 자리(`WorkbenchHomeArt.Portrait.feet`·`feetWidth`)를 기준으로 몸통을 같은 크기로 놓는다(`WorkbenchHomeView.PortraitRect`).
    - 카드: 시안처럼 0.96배(발 너비 98)로, 발 가운데를 카드 가로 가운데·카드 위에서 258에 둔다. 카드 밖으로 나간 장식은 카드 모양에 잘린다.
    - 슬롯: 원래 크기(발 너비 102)로, 발 가운데를 슬롯 가로 가운데·슬롯 위에서 441에 둔다.
  - 정령 이름(세종학당체 Bold 33)은 줄 높이가 44를 조금 넘는다. 한 줄 글자 상자가 줄 높이보다 낮으면 TMP가 글자를 모두 줄임표로 지우므로 상자 높이를 52로 잡았다.
  - 진행 중 유물 위의 말풍선은 제자리에서 천천히 오르내린다(`WorkbenchFloat`). 말풍선 제목(유물 별칭)은 세종학당체 Bold(`titleFont`)로 쓰고, 굵은 글꼴이 없으면 Regular(`bubbleFont`)로 대신한다.
  - 빈 슬롯은 보여 주기만 한다. 신규 유물 뽑기는 홈(전시관)에서 할 예정이라 작업대의 등록 버튼을 없앴다. 홈의 뽑기를 만들기 전까지는 화면에서 새 유물을 얻을 길이 없다.

## 2026-12-04 최초 정화 유물 상세

시안 `WorkbenchDetail_intergrated.psd`대로 `WorkbenchDetailView.RenderRelic`을 다시 만들었다. 정령 상세·정화 중·결과·재전송 화면은 예전 모습 그대로다.

- **자리:** 홈처럼 1080×2400 시안 영역을 캔버스 아래쪽 가운데에 붙이고(`Relic Content`, 캔버스 전체) 셸의 바가 위에 겹친다. 좌표는 시안 그대로다.
  - 배경은 홈의 벽·그림자와 상세용으로 크게 확대된 창문(`WorkbenchDetailWindow`)·책상(`WorkbenchDetailDesk`)이다.
  - 단계 패널(시안 y 369)은 화면이 짧아 상단 바 밑으로 들어가면 바 아래 16으로 내린다(`SetInsets`).
- **패널:** 시대 칩, 제목 띠, 세 단계 매듭, 안내 문구가 있다.
  - 시대 칩은 시안 칩(고려 띠 색)을 삼국·고려·조선 띠의 두 색으로 칠한 `WorkbenchEraChip*`다.
  - 完 도장(`WorkbenchStampDone`, 512px)은 65 크기로 줄여 그리므로 밉맵·Trilinear로 가져온다(`UiArtTextureImporter`). 밉맵이 없으면 가는 테두리 선이 끊겨 보인다.
  - 매듭은 마친 단계(옅은 매듭에 `WorkbenchStampDone` 도장), 이번 단계(크고 진한 매듭, 134×134), 잠긴 단계(회색 매듭)다. 사이 선은 다다른 쪽이면 #a16060, 잠긴 쪽이면 #d3d1d1이다.
  - 안내 문구는 `WorkbenchText.CompleteAllToDisplay`(「모든 단계를 완료하면 유물과 도깨비를 전시관에 배치할 수 있어요」)다.
- **도깨비:** 발 너비 178로 발 가운데를 (540, 1541)에 둔다. 봉인 해제 전에는 검은 실루엣에 흰 빛(불투명도 0.6)을 두르고, 봉인을 풀면 흑백, 기억을 되찾으면 원래 색이다.
  - 흰 빛은 `Build Home Art`가 도깨비 그림마다 윤곽을 흐려(표준편차 약 10px) `Art/Workbench/PortraitGlow`에 만든다. 시안 drop-shadow(흰색 60%)를 따른 것이다.
  - 검은 실루엣은 원본을 그대로 검게 칠하지 않고 `Build Home Art`가 만든 `Art/Workbench/PortraitSilhouette` 그림을 쓴다(홈 슬롯도 같다). 파츠 사이의 반투명 이음매·안쪽 구멍으로 뒤의 흰 빛이 비치지 않게, 불투명한 부분을 2px 닫고(팽창 후 침식) 바깥과 이어지지 않은 빈 곳을 채워 불투명하게 한다. 바깥에서 2px 안의 윤곽은 원래 알파를 지킨다. 흰 빛도 이 실루엣에서 번지게 한다.
- **버튼:** 「유물 정화하기」와 「닫기」다. 닫기는 `BackClicked`를 알린다(버튼 이름 `Close`). 시안에 없는 뒤로 버튼은 없앴다. 요청 결과 문장은 닫기 아래의 반투명 알약에 보인다.
- **글자:** TMP 글자는 시안 글자의 기준선(Photoshop 글자 원점)을 상자 가운데에 두고 `Baseline` 정렬한다. 상자 높이는 글자 크기의 3배다.
  - 단계 이름은 세종학당체 Bold(이번 단계 33.3pt #a16060, 나머지 25pt #706969)에 흰 외곽선, 「유물 정화하기」는 62.5pt 흰색에 #3d736c 외곽선이다.
  - 외곽선 재질(`KingSejongInstitute-Bold SDF Outline Step`·`Outline Purify`)은 굵기 표 값을 0으로 두고 두께 = 키움으로 맞춰 글자 면 크기를 지킨다.
  - 세종학당체 아틀라스(32pt, 여백 4)는 글자 밖으로 4텍셀까지만 외곽선을 그린다. 시안의 흰 4px는 33.3pt에서는 맞지만 25pt에서는 약 3.1px가 한도다. 정화 버튼의 녹색 7px는 맞는다.
