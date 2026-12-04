# 작업대 서버 연결

2026-11-27 기록이다. 작업대가 모의 백엔드 대신 Spring 서버와 통신하는 구조와 검증 방법을 적는다. 서버 계약 기준은 jamkkaebi-server `main`이다. 처음에는 `feat/clarity-step-restore`(c3642b6) 브랜치 모양에 맞춰 만들었고, 이 브랜치는 2026-11-28 서버 PR #33으로 `main`에 머지됐다. 그 전의 서버 `main`(`lastClearedPhase`·`resealAt`을 쓰는 옛 복구 모양)과는 맞지 않는다.

## 구조

| 위치 | 역할 |
| --- | --- |
| `Scripts/UI/Common/JamkkaebiApiClient.cs`, `ServerApiResult.cs` | 공용 HTTP 클라이언트(Bearer·A004 재발급·회전 refresh). 친구 탭 폴더에서 옮겼다. 친구 코드 경로 인코딩은 `FriendsServerMapper.CodePath`로 옮겼다. |
| `Scripts/UI/Common/ServerConnection.cs` | 서버 주소·토큰을 찾아 클라이언트를 만든다. 주소가 없으면 null(모의 모드). |
| `Scripts/UI/Shell/SharedRecords.cs` | 셸이 클라이언트 하나와 작업대 백엔드를 만든다. 주소가 있으면 `ServerWorkbenchBackend`, 없으면 `MockWorkbenchBackend`. |
| `Scripts/UI/Workbench/Backend/WorkbenchServerMapper.cs` | 서버 JSON ↔ 응답 그릇·요청 본문 변환. HTTP는 모른다. |
| `Scripts/UI/Workbench/Backend/ServerWorkbenchBackend.cs` | `IWorkbenchBackend`의 HTTP 구현. |
| `Scripts/Gameplay/Minigame/Core/PurificationBoardParameters.cs` | 정화 시작 응답의 `board` → `MinigameBoardConfig`. `PlaySetup.Board`로 미니게임에 넘긴다. |

서버 주소는 `SharedRecords._serverBaseUrl`(Inspector, 비움이 기본) → 환경 변수 `JAMKKAEBI_SERVER_URL` 순으로 찾는다. 토큰은 환경 변수 `JAMKKAEBI_ACCESS_TOKEN`·`JAMKKAEBI_REFRESH_TOKEN`으로만 받는다(로그인 화면은 범위 밖). 에디터에서는 둘 다 없을 때 `UserSettings/ServerContract/workbench-session.json`(아래 검증 서버가 만드는 파일)을 읽는다. 환경 변수 `JAMKKAEBI_WORKBENCH_CONTRACT`에 경로를 넣으면 그 파일을 읽는다(계약 테스트와 Play 공통). 이 경로는 `#if UNITY_EDITOR`라 빌드에는 들어가지 않는다.

## 지킨 계약

- **클라이언트 하나**: 친구 탭은 셸이 있으면 `SharedRecords.Current.Api`를 쓴다. 탭마다 클라이언트를 만들면 회전 refresh 토큰을 서로 소비해 두 번째 재발급이 A005로 실패한다. 친구 씬만 단독으로 열면 예전처럼 직접 만든다.
- **HTTP 코루틴 소유**: 작업대 요청은 꺼지지 않는 `SharedRecords`에서 돈다. 작업대는 `PauseWhileHidden`이라 탭 코루틴에서 돌리면 재발급이 중간에 끊길 수 있다. 늦은 응답은 작업대 화면의 수명·화면 세대 검사가 버린다(기존 방식 그대로).
- **재시도 없음·모의 전환 없음**: 변경 요청(상자 열기·정화 시작·결과 보고·이름 변경)은 한 번만 보내고 실패하면 서버 메시지로 알린다. 다시 보내기는 사용자가 고른다.
  - 상자: 결과를 못 받으면 요청 번호와 경로를 남기고 다음 확인에 같은 번호·같은 경로를 쓴다. 서버는 같은 번호면 다시 뽑지 않는다. 2026-12-04부터 이 기억은 작업대 화면이 아니라 셸의 상자 창구(`BoxDesk`)가 든다(아래 "상자 입구를 전시관으로").
  - 결과 보고: 기존 재전송 화면이 같은 토큰·같은 결과로 보낸다. 서버는 이미 정산한 판이면 같은 결과를 돌려준다.
  - 못 보낸 결과(2026-12-04): 결과를 보낼 때 판과 결과를 정적 `UnsentReports`에 맡기고 정산을 받으면 치운다. 정산을 받지 못한 채 화면이 내려가도(재전송 화면에서 홈으로, 탭 숨김, 로그인이 풀려 셸이 내려감) 작업대 홈이 슬롯 아래에 안내와 "다시 보내기"·"버리기"를 보인다. 스스로 보내지 않는다. 다시 보내기는 새 셸의 `ServerWorkbenchBackend.Resume`으로 그 판을 넘겨받아 같은 토큰·같은 결과로 보낸다. 맡긴 것이 있는 동안에는 새 정화를 시작하지 않는다(시작하면 서버가 보고하지 않은 앞의 판을 대체한다). 서버가 더 받지 않는 판(만료 30분, 대체)은 사용자가 버린다. 주인은 서버 모드면 계정(친구 코드)이라 세션의 계정이 다른 계정으로 바뀌는 순간 버리고(화면이 묻기를 기다리지 않는다. 로그아웃으로 계정이 비는 것은 버리지 않는다), 모의 모드면 그 백엔드라 셸을 다시 불러오면 버린다. 홈의 슬롯 줄과 기존 안내는 한 덩어리로, 안내 상자가 뜨면 그 높이만큼 줄어든 영역에 맞춰 자리를 다시 잡고 영역이 덩어리보다 낮으면 줄여 넣는다. 영역의 크기가 바뀔 때마다(`RectChangeNotifier`) 다시 계산한다. 판의 토큰이 들어 있어 메모리에만 두며 앱을 끄면 사라진다. 판이 도는 중에 로그인이 풀린 경우는 결과가 없어 남는 것이 없다. 확인은 에디터 테스트뿐이다(`UnsentReportsTests`, `ServerWorkbenchBackendTests`의 Resume, `WorkbenchHomeViewTests`, 가짜 전송을 쓴 `SessionExpiryShellFlowTests`의 두 테스트). 실제 서버와 기기에서는 확인하지 않았다.
- **기록**: 실패 경고에는 오류 코드와 HTTP 상태만 남긴다. 결과 보고 경로의 세션 토큰은 `{sessionToken}`으로 지운다.
- **`OwnedRelic`·`CareCount`**: 서버 응답은 응답 그릇(`WorkbenchSpirit.CareCount`, `RelicDetail.CareCount`)으로만 바꾸고 `OwnedRelic`의 필드는 바꾸지 않았다.

## 변환 규칙

- 열거형: 서버 표기(`CONTINUE_RESTORE`)와 정확히 같을 때만 받는다. 숫자 문자열은 거부한다.
- 시각: 서버는 오프셋 없는 한국 시간(`LocalDateTime`, Asia/Seoul)을 보낸다. UTC로 바꿔 담는다(클라이언트 시계가 UTC).
- 유물 상세: 최초 정화 중이면 서버가 계산해 보낸 `clarity`도 버린다(정령 공개 전). 재봉인이면 선명도 변화 시각이 없다.
- 정산: 서버 결과에는 진입 경로·난이도가 없어 시작한 판에서 채운다. 실패(`RETRY`)는 서버가 페이즈를 주지 않아 이번 판 페이즈로 채운다. 결과 화면은 다음 계획의 페이즈·선명도만 쓰고, 다음 판은 상세를 다시 조회해 서버 `nextPlay`를 쓴다.
- 정산 보상(2026-12-04): 정산 응답의 `rewards.jeongseong`·`perfect`·`perfectStreak`를 `SettlementReward`로 읽어 작업대 결과 화면의 다음 행동 줄 뒤에 적는다("정성 +N", 완벽한 정화, 2회부터 연속 완벽). 정성이 0이면 줄을 만들지 않고, 보상 묶음이 없는 응답과 모의 백엔드는 모르는 값(null)이라 적지 않는다. 클라이언트는 보상을 계산하지 않는다. 다시 보낸 정산도 서버가 처음 값을 그대로 주므로 같게 보인다. 미니게임 결과 팝업의 숫자는 보고 전의 값이라 캔 보너스 타일 수이고, 문구를 "정성 타일 N개"로 바꿨다. 지급된 건물(`buildingAwarded`)은 결과 화면에 넣지 않는다. 별도 알림으로 다루기로 했고(사용자 결정) 같은 날 뒤에 붙였다(아래 "건물 획득 알림"). 확인은 EditMode 테스트뿐이며 실제 서버에서는 확인하지 않았다(계약 테스트에 단언만 추가).
- 작업대 응답의 `buildings`, 슬롯·정령의 카드 필드(시대·별칭)는 아직 쓰지 않는다.

## 상자 입구를 전시관으로 (2026-12-04)

- 상자는 작업대에서 열지 않는다. 입구는 홈(전시관)의 보물상자 아이콘과 가챠 창 하나다(`Docs/exhibition-design.md`의 같은 날짜 단락). 작업대 홈의 빈칸(`Register`)은 "전시관의 상자에서 유물 얻기" 안내이고, 누르면 `ShellNavigator.OpenHomeGacha`로 홈에 넘어가 가챠 창을 연다. 셸이 없으면(작업대 씬만 열었을 때) 안내 글만 보인다.
- 백엔드에 `GetBoxStatus`(`GET /api/box`)를 더했다. `BoxStatus`는 무료(가능 여부·다음 시각), 선물권 보유, 구매(가격·오늘 횟수·하루 상한), 작업대 가득 참, 다음 초기화 시각이다. 서버가 null인 값의 키를 빼고 보내므로 없는 키는 "모름·닫힘·상한 없음"으로 읽는다. 상자 열기 응답의 `box`도 같은 모델로 읽어 `BoxOpenOutcome.Status`에 싣고, 그 값을 읽지 못해도 연 결과는 그대로 받는다.
- 작업대 화면은 떠 있는 동안 상자 창구의 완료 알림(`BoxDesk.Opened`)을 듣고, 홈을 보고 있으면 다시 조회한다. 전시관에서 누르고 바로 넘어와 작업대 조회가 상자 응답보다 먼저 끝난 경우에도 새 유물이 보인다(앞선 조회의 늦은 응답은 화면 번호로 버린다).
- 모의 백엔드의 상자 상태는 세 경로를 모두 열어 두고 작업대가 가득 찼는지만 실제 값이다(하루 제한·선물권·잔액이 없다).
- 선물·구매 경로로 여는 것은 가챠 창에서만 한다. 구매 뒤의 정성 잔액은 상자 열기 응답을 받은 자리의 프로필 재조회로 따라 바뀐다.
- 확인은 전송·백엔드를 바꿔 끼운 EditMode 테스트와 모의 모드의 PlayMode 테스트뿐이다. 실제 서버의 `GET /api/box`와 선물·구매 열기는 확인하지 않았다(계약 테스트에 상태 단언만 추가, 세션 파일이 없으면 생략).

## 검증

| 검사 | 서버 필요 | 무엇을 보장하나 |
| --- | --- | --- |
| `WorkbenchServerMapperTests` | 아니오 | JSON 샘플 → 응답 그릇 변환 |
| `ServerWorkbenchBackendTests` | 아니오 | 경로·본문, 실패 시 재전송 없음, 기록에 토큰 없음(전송 경계 교체) |
| `WorkbenchServerContractTests` | **예** | 실제 HTTP로 상자·멱등 재전송·정화 시작·보고·이름 변경·관리 실패 |

`WorkbenchServerContractTests`는 세션 파일이 없으면 생략(Ignore)된다. 일반 EditMode 통과를 서버 검증으로 보고하지 않는다.

### 로컬 검증 서버 (macOS·Linux, Windows는 Git Bash)

```bash
Tools/serve-workbench-contract.sh ~/path/to/jamkkaebi-server
```

- 서버 체크아웃에 `Tools/UnityWorkbenchHarnessTest.java`를 잠시 복사해 `gradlew test`로 H2 로컬 서버를 연다(실제 시계, 최소 플레이 시간 1초). 끝내면(Ctrl+C, 또는 서버 체크아웃에 `workbench-stop` 파일을 만들면) 복사한 파일과 세션 파일을 지운다. 세션 파일은 `UserSettings/ServerContract/`에 둔다. 2026-12-02까지는 `Temp/ServerContract/`였는데, Unity가 시작할 때 `Temp/`를 비워 서버를 띄운 뒤에 배치 모드로 연 에디터에서는 계약 테스트가 생략됐다. 로그는 `Logs/ServerContract/Workbench-*/spring.log`.
- 사용자 셋: box(유물 없음)·spirit(선명한 5번 정령)은 HTTP 테스트용, play(최초 정화 중 3번 + 선명 2·흐려짐 8·재봉인 9번)는 에디터 Play용이다.
- HTTP 테스트는 box·spirit 사용자의 상태를 바꾸므로 서버를 새로 띄운 뒤 한 번 돌린다.
- Unity 에디터가 열려 있어도 된다. 서버가 뜬 뒤 Test Runner에서 `WorkbenchServerContractTests`를 돌리거나 `UIPrototype` 씬을 Play한다.
- 친구 탭용 Windows 검증 스크립트(`Tools/VerifyServerContract.ps1`)와 그 HTTP 테스트는 현재 서버에서 컴파일되지 않아 2026-11-28 삭제됐다(PR #45). 지금 실제 서버 HTTP 검증은 이 작업대 검증 서버뿐이다.

### 2026-11-27 실행 결과

- Unity 밖(mono)에서 변환 테스트 40개 통과. `ServerWorkbenchBackendTests`는 `UnityWebRequest` 모듈 때문에 Unity 밖에서 돌릴 수 없어 Test Runner 확인이 필요하다.
- 로컬 검증 서버(c3642b6)에 같은 변환기로 직접 요청을 보내 확인: 작업대·상세 4종(진행 중·선명·흐려짐·재봉인), 상자 열기와 같은 번호 재전송(같은 유물, 한 번만 뽑음), 최초 정화 3페이즈(서버 보드로 클라이언트 판 생성 포함), 관리 플레이 실패·성공, 이름 변경·되돌리기, 없는 유물 오류. Unity 안의 HTTP 테스트·Play 확인과는 별개다.
- Unity Test Runner(macOS 에디터, 로컬 검증 서버 c3642b6): EditMode 전체 통과. `WorkbenchServerContractTests` 3개는 실제 HTTP로 통과했고, 친구 탭 HTTP 테스트 3개는 Windows 검증 스크립트 전용이라 생략됐다. 처음 실행에서 상자 테스트 사용자 분리, 정산 뒤 재보고 거절 버그를 찾아 고쳤다.
- 에디터 Play(같은 검증 서버): 작업대 홈 → 상자 → 정화 → 미니게임 → 보고 → 결과, 정령 이름 변경을 사용자가 확인했다. 모바일·OAuth·배포 서버는 확인하지 않았다.
- 서버 동작 메모: 최초 정화의 마지막 페이즈(오염 관리) 성공에도 `revealed`가 `NAMED`로 다시 왔다(서버 주석은 "새로 도달한 단계"). 서버는 jamkkaebi-server PR #30(`fix/first-guard-revealed`, `main` 기준)으로, 모의 백엔드는 이 브랜치에서 새로 오른 단계만 알리도록 고쳤다. c3642b6 검증 서버는 아직 옛 동작이며 클라이언트는 어느 쪽이든 그대로 표시한다.
- 2026-11-28: 서버 PR #30(`revealed` 수정)과 PR #31(최소 플레이 시간을 성공 보고에만 적용)이 서버 `main`에 머지됐다. PR #31 전 서버에서는 시작 5초 안에 포기하면 보고가 거절돼 재전송 화면이 나온다. 클라이언트는 바꾸지 않았다.
- 2026-11-28: 서버 PR #33(`feat/clarity-step-restore`)이 `main`에 머지됐다. 클라이언트 PR #44도 `main`에 머지됐다. 이제 로컬 검증 서버는 서버 `main` 체크아웃으로 띄운다. 머지한 결과로 서버 테스트 259개가 통과했다. Unity 쪽 HTTP 테스트를 머지된 서버 `main`으로 다시 돌리지는 않았다.
- 배포 DB에는 서버의 `db/manual/2026-11-25_clarity_step_restore.sql`을 한 번 실행해야 한다(`clarity_anchor_at` 추가·이관, 옛 복구 컬럼 삭제).

## 서버 세션과 프로필 바 (2026-12-03)

- **세션**: `Scripts/UI/Common/ServerSession.cs`(정적)가 프로세스가 켜져 있는 동안 공용 API 클라이언트 하나와 지금 계정(`AccountIdentity`: 친구 코드, 닉네임, 프로필 그림으로 고른 도깨비의 유물 번호)을 든다. 씬에 속하지 않는다. `SharedRecords.Awake`는 세션에 클라이언트가 있으면 그것을 쓰고, 없을 때만 `ServerConnection.Create`로 만들어 세션에 넣는다. 그래서 셸 씬을 다시 불러와도 토큰과 계정이 남는다. "클라이언트 하나" 계약은 그대로다. 모의 모드에는 클라이언트도 계정도 없다. 에디터에서 도메인을 다시 올리지 않고 Play에 들어가도 앞 실행의 세션을 쓰지 않도록 Play 진입 때(`SubsystemRegistration`) 비운다.
- **계정**: 계정은 토큰의 `sub`(친구 코드)로만 가르고 서버 주소는 보지 않는다. 서명은 검증하지 않는다(`ServerAccount`).
- **토큰 변경 알림**: `JamkkaebiApiClient.TokensChanged`가 메모리의 토큰이 실제로 바뀐 직후에 한 번 알린다(재발급, 교환, 로그아웃, A003·A004·A005로 지워짐). 토큰 값은 싣지 않는다. 지금은 세션만 듣고, 토큰의 계정이 달라졌을 때 지금 계정을 갈아 끼운다(같은 계정의 재발급이면 닉네임을 그대로 둔다). 토큰을 기기에 남기지는 않는다.
- **프로필 바**: 서버 모드의 셸은 `Start`에서 `GET /api/users/me`를 한 번 보내 세션의 지금 계정에 넣고(`ServerSession.LoadProfile`), 계정이 바뀔 때마다 `ProfileDataSource.SetProfile`로 닉네임과 그림을 넣는다(`AccountProfile.Create`, 셸 씬의 `SharedRecords._profile`). 실패하면 씬의 글자를 그대로 두고 다시 보내지 않으며 모의 값으로 바꾸지 않는다. 응답의 친구 코드가 토큰의 계정과 다르면 넣지 않고 경고를 남긴다. 모의 모드는 씬의 더미 값("닉네임", 12일)을 그대로 둔다. 연속 일수는 아래 단락을 따른다.
- **연속 일수 (2026-12-03 후속)**: 프로필 응답과 정화 정산 응답의 `successStreak { days, bestDays, succeededToday }`(접속이 아니라 정화에 성공한 날이 연달아 며칠인지, 서버가 그날 기준으로 계산)를 `SuccessStreak.Read`로 읽어 지금 계정에 둔다. 프로필 바는 `days`를 그리고 오늘 아직 성공하지 않았으면 그 글자를 흐리게 한다(임시 표시). 계정 창은 `bestDays`를 "최고 연속" 줄에 보인다. 정산 응답의 값은 `ServerWorkbenchBackend`가 `ServerSession.ObserveSuccessStreak`으로 응답을 받는 자리(셸에서 도는 전송)에서 알려, 화면이 응답 전에 꺼지거나 응답을 버려도 프로필 바가 바뀐다. 프로필 조회가 나가 있는 사이 정산이 기록을 알렸으면 그 조회의 연속 기록은 정산 전에 읽은 값일 수 있어 넣지 않는다(닉네임과 그림은 넣는다). 프로필 조회가 겹쳐 나가 있으면 나중에 내보낸 조회의 응답을 넣은 뒤에 온 앞 조회의 응답은 넣지 않는다. 요청을 보낸 날과 다른 날에 도착한 정산 응답의 기록은 어제 기준일 수 있어 넣지 않고 프로필을 새로 묻는다(`ServerWorkbenchBackend.SettledOnAnotherDay`, `GameClock.SentOnAnotherDay`). 클라이언트는 날짜를 따져 값을 고치지 않고, 게임 일자가 바뀌면 프로필을 한 번 다시 묻는다(`SharedRecords.Update`, 실패해도 그날에는 다시 묻지 않음. 기록을 아직 모르면 날짜를 넘기지 않아 첫 응답이 날이 바뀐 뒤에 와도 그때 다시 묻는다). 응답에 그 값이 없으면(그 값을 주기 전의 서버) 모르는 것으로 두어 씬의 값을 그대로 그리고 최고 기록 줄을 감추며 다시 묻지도 않는다. 모의 모드는 더미 값 그대로다.
- **정성 잔액 (2026-12-04)**: 프로필 응답의 `jeongseong`(가진 정성, 서버 PR #54)을 지금 계정에 두고(`AccountIdentity.Jeongseong`) 프로필 바가 연속 일수와 같은 줄의 오른쪽에 "정성 N"으로 그린다. 글자는 씬에 없고 `ProfileBar`가 연속 일수 글자를 본떠 처음 그릴 때 만든다(임시 표시). 값이 없거나 0 이상의 정수가 아니면(그 값을 주기 전의 서버), 모의 모드, 로그아웃 뒤에는 모르는 값이라 그리지 않는다. 잔액의 출처는 프로필 응답 하나다. 정성이 바뀌는 응답(정화 정산, 상자 열기, 방문 보상)을 받은 자리에서 `ServerSession.MarkProfileStale`로 알리면 셸의 `SharedRecords`가 프로필을 한 번 다시 조회한다. 받은 양을 클라이언트가 더하거나 빼서 맞추지 않고, 다시 조회가 실패하면 앞의 값이 남으며 다시 보내지 않는다. 셸 없이 친구 씬만 연 경우에는 다시 조회하는 쪽이 없다. 시대의 결정 잔액은 프로필에 없어(건물 상세·강화 응답의 `balance`) 그리지 않는다. 확인은 전송을 바꿔 끼운 EditMode·PlayMode 테스트뿐이고 실제 서버에서는 확인하지 않았다.
- **프로필 그림**: 응답의 `spiritId`는 프로필 그림으로 고른 도깨비의 유물 번호다(서버 `PATCH /api/users/me/avatar`, 최초 정화를 마친 도깨비만 고를 수 있고 null이면 기본 그림). 고르지 않았으면 값이 null이거나 키가 없고, 둘 다 "기본 그림"으로 읽는다. 번호는 `WorkbenchRelicSeed`로 도감 종류 ID로 바꿔 `CollectionCatalog.asset`의 도깨비 그림(`SpiritIllustration`)을 찾는다. **지금 카탈로그의 9종은 모두 도깨비 그림이 비어 있어**, 도깨비를 골라 둔 계정도 그림이 들어올 때까지 기본 그림으로 보인다.
- **닉네임의 원본**: 세션의 지금 계정 하나다. 전시관 응답의 닉네임은 `ExhibitionServerSync`가 세션에 알리고(`ServerSession.ObserveNickname`) 게임 시계에는 세션의 값을 넣는다. 게임 시계가 묵은 응답으로 보고 받지 않은 응답과, 요청을 보낸 뒤 계정이 바뀐 응답의 닉네임은 세션에 넣지 않는다. 토큰이 지워져 계정이 없어지면 프로필 바는 씬의 값으로 돌아가고, 그 뒤에 도착한 프로필 응답은 계정을 다시 채우지 않는다. 셸은 계정이 바뀔 때 `GameClock.SetNickname`으로 대사가 부르는 이름을 같은 값으로 맞춘다. 셸의 공용 클라이언트가 아닌 클라이언트(홈 씬만 열었을 때, 테스트)의 응답은 세션을 건드리지 않는다.
- **자동 재발급의 겹침(코드로 확인)**: A004를 받은 요청들은 클라이언트 하나의 `_refreshing` 표시로 재발급을 한 번만 내보내고, 그 사이 A004를 받은 요청은 기다렸다가 새 토큰으로 다시 보낸다. 재발급이 끝난 뒤에 도착한 옛 토큰의 A004는 다시 재발급하지 않는다. 막혀 있지 않은 곳: 재발급을 내보낸 코루틴이 응답 전에 멈추면(탭이 꺼지거나 씬이 내려감) 서버는 이미 토큰을 돌렸는데 클라이언트는 옛 refresh 토큰을 들고 있어 다음 재발급이 재사용으로 거절될 수 있고, `StopCoroutine`으로 멈춘 코루틴의 `finally`가 도는지는 확인하지 않았다. 클라이언트가 씬보다 오래 살게 됐으므로 로그인 흐름을 넣을 때 재발급을 꺼지지 않는 주체에서 돌리도록 고쳐야 한다. 이번에는 고치지 않았다.
- 검증(Unity 6000.3.23f1 배치 실행, 서버 없음): `ServerSessionTests`(EditMode)와 `ServerSessionShellTests`(PlayMode)가 전송을 바꿔 끼운 클라이언트와 지어낸 토큰으로 위 규칙을 본다. 실제 서버의 `GET /api/users/me`와 재발급은 이 PC에서 확인하지 않았다.

## 건물 획득 알림 (2026-12-04)

한 시대의 마지막 유물을 깨우면 서버가 그 시대의 건물을 준다. 작업대가 이를 별도 알림 창으로 알린다. 씬 파일은 바꾸지 않았다.

- 읽는 값: 정산 응답의 `buildingAwarded`에서 번호와 이름만(`SettlementResult.AwardedBuilding`), 작업대 조회의 `buildings[]`에서 번호와 이름만(`WorkbenchSnapshot.Buildings`. 목록이 없는 응답은 null). 레벨은 읽지 않는다. 건물을 놓을 수 있게 하는 보유 목록은 여전히 전시관 조회가 채운다.
- 알릴 차례는 `BuildingAwardNotices.Shared`가 기억한다(셸의 `SharedRecords.BuildingNotices`로 꺼낸다). 씬보다 오래 사는 하나이고 실행 중에만 남는다. 정산이 알린 건물을 보기 전에 로그인이 풀려 셸이 다시 떠도 알림이 남는다(그 판은 이미 정산돼 다시 보낼 것이 없기 때문). 같은 계정으로 돌아오면 가진 건물의 기준도 그대로라, 그사이 정산 응답 없이 생긴 건물을 다음 목록에서 찾아 알린다. 다른 계정이 로그인하면 모두 버린다(`ClaimFor`). 셸이 떴는데 계정을 아직 모르면(토큰만 있고 프로필이 오기 전) 주인이 정해질 때까지 알림을 보여 주지 않고 그사이 들어온 정산의 건물과 건물 목록은 쥐고만 있다가 들어온 차례대로 반영하고(`AwaitOwner`), 그렇게 알림이 생기면 홈을 보고 있는 작업대는 다시 조회해 바로 띄우고 상세를 보고 있으면 그 자리에서 알린 뒤 상세로 돌아온다(`BecameAvailable`). 작업대가 숨겨진 사이에 생긴 알림은 돌아왔을 때 띄운다. 로그아웃되면 다음 계정이 확인될 때까지 다시 보류한다. 프로필을 끝내 받지 못하면 그 실행에서는 알림이 뜨지 않는다. 에디터에서 Play를 다시 시작하면 비운다. 모의 모드는 셸이 뜰 때마다 비운다.
  - 정산이 알린 건물은 줄에 세운다(`Award`).
  - 작업대 조회의 건물 목록은 처음 받은 것을 기준으로만 삼고, 그 뒤 목록에 처음 나타난 건물을 줄에 세운다(`SyncOwned`). 정산 응답을 잃고 홈으로 나온 경우가 이것으로 채워진다(도감의 정령 목록 보충과 같은 자리).
  - 같은 건물은 한 번만 세운다. 목록이 먼저 알렸으면 그 판을 다시 보내 받은 정산은 알리지 않고, 정산이 먼저 알렸으면 목록은 알리지 않는다.
  - 정산 응답을 잃고 앱까지 다시 켠 경우, 첫 목록에 이미 그 건물이 있어 목록으로는 알리지 못한다. 그 판을 다시 보내 정산을 받으면 알린다(알린 적이 없는 건물이므로). 다시 보내지 않고 버리면 알림은 뜨지 않는다.
- 띄우는 때(`WorkbenchScreenController`, 화면 `Page.BuildingNotice`): 결과 화면의 확인을 누른 뒤, 또는 작업대 홈을 그리기 직전. 건물 이름과 "○○의 유물을 모두 깨워 건물을 얻었어요", 배치 안내를 보이고 확인을 누르면 다음 알림이나 원래 가려던 화면(유물·정령 상세, 홈)으로 넘어간다. 홈은 다시 조회해 그린다. 떠 있는 동안 탭 이동을 잠근다.
- 이름은 백엔드가 준 것, 없으면 도감 카탈로그의 건물 이름, 그것도 없으면 "건물"이다.
- 모의 백엔드도 같은 조건으로 준다(시대의 유물을 모두 깨운 판의 정산과 작업대 조회의 건물 목록. 이름은 주지 않는다). 건물 번호는 유물 목록에 시대가 처음 나오는 순서다.
- 검증(2026-12-04, 이 PC, Unity 6000.3.23f1 batch): EditMode 1628개 중 1625 통과·3 생략(서버 세션 파일이 필요한 `WorkbenchServerContractTests`), PlayMode 104개 통과. 새 테스트는 `BuildingAwardNoticeTests`(EditMode)와 `SessionExpiryShellFlowTests`의 다섯 흐름(PlayMode: 계정 확인을 기다린 알림이 홈과 상세에서 바로 뜸, 보지 못한 알림이 다시 뜬 셸로 넘어옴, 로그인이 풀린 사이 생긴 건물을 다시 로그인한 뒤 목록으로 알림, 결과를 확인한 뒤 알림이 뜨고 탭이 잠기며 그 뒤 조회로 다시 뜨지 않음, 조회 목록에만 보인 건물을 홈보다 먼저 알림)이다. 실제 서버 HTTP와 기기 화면에서는 확인하지 않았다. 서버 응답은 바꿔 끼운 것이다.

## 남은 일

- 로그인 화면이 없어 토큰은 환경 변수와 에디터 세션 파일로만 받는다. 빌드에서는 서버 주소·토큰이 없어 모의 모드로 동작한다.
- 배포 서버 주소(`SharedRecords._serverBaseUrl`)는 비어 있다. 모바일·OAuth·배포 서버에서는 확인하지 않았다.
- 작업대 응답의 `buildings`는 건물 획득 알림에만 쓰고(번호와 이름), 카드의 시대·별칭 필드는 화면에 쓰지 않는다.
