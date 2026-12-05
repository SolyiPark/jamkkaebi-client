using System;
using System.Collections;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Common;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 작업대 백엔드의 HTTP 구현. 요청·응답 변환은 <see cref="WorkbenchServerMapper"/>가 맡는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>변경 요청(상자 열기·정화 시작·결과 보고·이름 변경·건물 강화)은 한 번만 보낸다. 네트워크 실패를 이유로 스스로 다시 보내지 않고
    /// 실패 콜백으로 알린다. 다시 보내기는 사용자가 고른다(상자는 같은 requestId, 보고는 같은 토큰·같은 결과라 서버가 한 번만 처리한다).</item>
    /// <item>서버 실패를 모의 백엔드로 바꿔 처리하지 않는다.</item>
    /// <item>HTTP 코루틴은 <c>host</c>(셸의 SharedRecords)에서 돈다. 작업대는 숨기면 꺼지는 탭이라 거기서 돌리면
    /// 공유 클라이언트의 토큰 재발급이 중간에 끊길 수 있다. 호출한 쪽 코루틴은 끝날 때까지 기다리기만 하고,
    /// 늦은 응답을 버릴지는 호출한 쪽(작업대 화면의 수명 검사)이 정한다.</item>
    /// </list>
    /// </remarks>
    public sealed class ServerWorkbenchBackend : IWorkbenchBackend, IBoxOpenRefusal
    {
        private readonly JamkkaebiApiClient _client;
        private readonly MonoBehaviour _host;
        private readonly Action<string> _log;

        // 결과 응답에 없는 진입 경로·난이도를 채우려고 시작한 판을 기억한다.
        // 서버는 새 판을 시작하면 보고하지 않은 이전 판을 대체하므로 마지막 판 하나만 둔다.
        private PurificationSession _current;

        /// <summary>
        /// 정산 응답이 그 요청을 보낸 날과 다른 날에 도착했는지 가린다. 셸이 게임 시계의 것을 넣는다. 없으면 늘 같은 날로 본다.
        /// </summary>
        /// <remarks>
        /// 자정을 사이에 둔 정산 응답의 연속 기록("오늘 성공함")은 어제 기준일 수 있다. 그런 응답의 기록은 세션에 알리지 않고
        /// 프로필을 새로 물어 지금 날짜의 값을 받는다.
        /// </remarks>
        public Func<ServerApiResult, bool> SettledOnAnotherDay { get; set; }

        /// <param name="client">인증 API 클라이언트. 셸이 하나만 만들어 친구 탭과 함께 쓴다.</param>
        /// <param name="host">HTTP 코루틴을 돌릴 오브젝트. null이면 호출한 코루틴 안에서 바로 돌린다(테스트).</param>
        public ServerWorkbenchBackend(JamkkaebiApiClient client, MonoBehaviour host = null)
            : this(client, host, Debug.LogWarning)
        {
        }

        /// <summary>검증용. 경고 기록을 바꿔 끼운다(Unity 밖에서 돌리거나 기록 내용을 확인할 때).</summary>
        internal ServerWorkbenchBackend(JamkkaebiApiClient client, MonoBehaviour host, Action<string> log)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _host = host;
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public IEnumerator GetWorkbench(Action<WorkbenchSnapshot> completed, Action<string> failed)
        {
            return Call("GET", "/api/workbench", null, WorkbenchServerMapper.Snapshot, completed, failed);
        }

        public IEnumerator GetRelicDetail(int relicId, Action<RelicDetail> completed, Action<string> failed)
        {
            return Call("GET", RelicPath(relicId), null, WorkbenchServerMapper.Detail, completed, failed);
        }

        /// <inheritdoc/>
        public bool LastOpenBoxRefused { get; private set; }

        public IEnumerator GetBoxStatus(Action<BoxStatus> completed, Action<string> failed)
        {
            return Call("GET", "/api/box", null, WorkbenchServerMapper.BoxStatusOf, completed, failed);
        }

        public IEnumerator OpenBox(BoxSource source, string requestId, Action<BoxOpenOutcome> completed,
            Action<string> failed)
        {
            // 상자는 정성을 쓰거나(구매) 준다(중복 환전). 잔액은 프로필에서만 오므로 다시 조회하게 한다.
            return Call("POST", "/api/box/open", WorkbenchServerMapper.BoxOpenBody(source, requestId),
                WorkbenchServerMapper.BoxOutcome, completed, failed,
                result =>
                {
                    // 4xx는 서버가 요청을 읽고 거절한 것이라 뽑히지 않았다. 다만 인증(401)·시간 초과(408)·요청 과다(429)는
                    // 상자 규칙의 거절이 아니므로 같은 요청 번호로 다시 보낼 수 있게 거절로 치지 않는다.
                    LastOpenBoxRefused = !result.Success && result.Status >= 400 && result.Status < 500
                        && result.Status != 401 && result.Status != 408 && result.Status != 429;
                    if (result.Success) ServerSession.MarkProfileStale(_client);
                });
        }

        public IEnumerator StartPurification(int relicId, MinigameDifficulty? difficulty,
            Action<PurificationSession> completed, Action<string> failed)
        {
            return Call("POST", "/api/purifications", WorkbenchServerMapper.StartBody(relicId, difficulty),
                data => WorkbenchServerMapper.Session(data, relicId),
                session =>
                {
                    _current = session;
                    completed(session);
                }, failed);
        }

        /// <summary>
        /// 앞서 시작한 판을 이 백엔드가 다시 보고할 수 있게 넘겨받는다. 판을 시작한 백엔드가 내려간 뒤(셸을 다시 불러옴)
        /// 못 보낸 결과를 다시 보낼 때 쓴다. 서버에 묻지 않는다(서버 API가 아니라 경계 인터페이스에는 없다).
        /// 이 백엔드가 그 뒤에 다른 판을 시작했으면 서버가 앞의 판을 대체했으므로 받지 않고 false다.
        /// </summary>
        /// <exception cref="ArgumentNullException">session이 null인 경우.</exception>
        public bool Resume(PurificationSession session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (_current != null && _current.SessionToken != session.SessionToken) return false;
            _current = session;
            return true;
        }

        public IEnumerator ReportPurification(string sessionToken, PlayReport report,
            Action<SettlementResult> completed, Action<string> failed)
        {
            if (string.IsNullOrEmpty(sessionToken)) throw new ArgumentException("sessionToken이 비어 있습니다.", nameof(sessionToken));
            if (report == null) throw new ArgumentNullException(nameof(report));
            return Report(sessionToken, report, completed, failed);
        }

        public IEnumerator RenameSpirit(int relicId, string name, Action<string> completed, Action<string> failed)
        {
            // 길이 규칙은 보내기 전에 거른다(금칙어는 서버만 검사한다).
            if (!SpiritNameRule.TryNormalize(name, out string normalized, out string error))
                return Fail(error, failed);
            return Call("PATCH", RelicPath(relicId) + "/spirit-name", WorkbenchServerMapper.RenameBody(normalized),
                WorkbenchServerMapper.SpiritName, completed, failed);
        }

        public IEnumerator GetBuilding(int buildingId, Action<BuildingLevelInfo> completed, Action<string> failed)
        {
            return Call("GET", BuildingPath(buildingId), null, WorkbenchServerMapper.BuildingLevelInfoOf, completed, failed);
        }

        public IEnumerator LevelUpBuilding(int buildingId, int targetLevel, Action<BuildingLevelUpResult> completed,
            Action<string> failed)
        {
            // 같은 목표 레벨로 다시 보내도 서버는 한 번만 정성을 쓴다. 그래도 실패를 이유로 스스로 다시 보내지 않는다.
            // 정성을 썼으니 성공하면 프로필(가진 정성)을 다시 받게 한다.
            return Call("POST", BuildingPath(buildingId) + "/level-up", WorkbenchServerMapper.LevelUpBody(targetLevel),
                WorkbenchServerMapper.LevelUpResult, completed, failed,
                result => { if (result.Success) ServerSession.MarkProfileStale(_client); });
        }

        private IEnumerator Report(string sessionToken, PlayReport report, Action<SettlementResult> completed,
            Action<string> failed)
        {
            PurificationSession session = _current;
            if (session == null || session.SessionToken != sessionToken)
            {
                failed("시작하지 않았거나 이미 대체된 정화 판이에요.");
                yield break;
            }

            // 정산한 뒤에도 판을 지우지 않는다. 응답을 화면이 버렸을 때(탭 숨김 등) 같은 토큰·같은 결과로 다시 보고하면
            // 서버가 처음 정산을 그대로 돌려준다. 판은 다음 정화 시작 때만 바뀐다.
            // 정산 응답에는 정산 뒤의 연속 기록이 실려 온다. 요청을 보낼 때의 계정을 기억해 두었다가, 그 계정이 그대로일 때만 세션에 알린다.
            string account = ServerSession.Account?.FriendCode;
            yield return Call("POST", "/api/purifications/" + Uri.EscapeDataString(sessionToken) + "/result",
                WorkbenchServerMapper.ReportBody(report),
                data => WorkbenchServerMapper.Settlement(data, session),
                completed, failed,
                // 응답을 받는 자리에서 알린다. 부른 쪽 코루틴(작업대 화면)이 응답 전에 꺼져도 프로필 바는 바뀐다.
                result =>
                {
                    if (!result.Success) return;
                    SuccessStreak streak = SuccessStreak.Read(result.Data);
                    if (streak == null || SettledOnAnotherDay == null || !SettledOnAnotherDay(result))
                    {
                        if (streak != null) ServerSession.ObserveSuccessStreak(_client, account, streak);
                        // 정산은 정성을 준다. 잔액은 프로필에서만 오므로 받은 양을 더하지 않고 다시 조회하게 한다.
                        ServerSession.MarkProfileStale(_client);
                        return;
                    }
                    // 날짜를 넘긴 응답이다. 어제 기준일 수 있는 값을 넣지 않고 지금 날짜의 프로필을 묻는다. 실패하면 앞의 값이 남는다.
                    // 이 조회가 정산 뒤의 잔액도 함께 가져온다.
                    if (_host != null && _host.isActiveAndEnabled && ReferenceEquals(_client, ServerSession.Api))
                        _host.StartCoroutine(ServerSession.LoadProfile());
                });
        }

        private static string RelicPath(int relicId)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            return "/api/relics/" + relicId;
        }

        private static string BuildingPath(int buildingId)
        {
            if (buildingId <= 0) throw new ArgumentOutOfRangeException(nameof(buildingId), "buildingId는 1부터 시작합니다.");
            return "/api/buildings/" + buildingId;
        }

        private static IEnumerator Fail(string error, Action<string> failed)
        {
            failed(error);
            yield break;
        }

        /// <param name="received">
        /// 응답을 받은 자리에서 바로 부른다. 전송과 같은 코루틴(host)에서 돌아, 부른 쪽 코루틴이 멈춰도 불린다.
        /// </param>
        private IEnumerator Call<T>(string method, string path, JObject body, Func<JToken, T> map,
            Action<T> completed, Action<string> failed, Action<ServerApiResult> received = null)
        {
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            if (failed == null) throw new ArgumentNullException(nameof(failed));

            ServerApiResult result = null;
            if (_host == null)
            {
                yield return _client.Send(method, path, body, value =>
                {
                    result = value;
                    received?.Invoke(value);
                });
            }
            else
            {
                bool done = false;
                _host.StartCoroutine(_client.Send(method, path, body, value =>
                {
                    result = value;
                    done = true;
                    received?.Invoke(value);
                }));
                while (!done) yield return null;
            }

            // 결과 보고 경로의 세션 토큰은 기록하지 않는다.
            string logPath = path.StartsWith("/api/purifications/", StringComparison.Ordinal)
                ? "/api/purifications/{sessionToken}/result" : path;
            if (!result.Success)
            {
                // 코드만 남긴다. 토큰이나 요청 본문은 기록하지 않는다.
                _log($"[Workbench] {method} {logPath} 실패: {result.Code} (HTTP {result.Status})");
                failed(string.IsNullOrEmpty(result.Message) ? result.Code : result.Message);
                yield break;
            }

            T value;
            try
            {
                value = map(result.Data);
            }
            catch (FormatException error)
            {
                _log($"[Workbench] {method} {logPath} 응답 형식 오류: {error.Message}");
                failed("서버 응답을 읽을 수 없어요.");
                yield break;
            }
            completed(value);
        }
    }
}
