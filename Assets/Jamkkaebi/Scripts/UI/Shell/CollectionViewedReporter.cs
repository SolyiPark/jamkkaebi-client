using System;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 도감 상세를 열어 신규(N) 표시가 풀린 유물을 서버에 알린다(PUT /api/codex/relics/{relicId}/viewed).
    /// 서버가 "아직 안 본 것"을 기억하므로, 알려야 다른 기기와 다음 실행에서 다시 신규로 뜨지 않는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>표시가 풀릴 때 한 번만 보낸다. 실패해도 다시 보내지 않고 화면의 표시도 되돌리지 않는다.
    /// 서버에 남은 "안 봄"은 다음에 켤 때 다시 신규로 보이고, 그때 열면 다시 보낸다.</item>
    /// <item>요청은 꺼지지 않는 셸 오브젝트(<c>host</c>)에서 돈다. 도감 탭을 숨겨도 끊기지 않는다.</item>
    /// <item>로그인하지 않았으면 보내지 않는다. 응답의 내용은 쓰지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class CollectionViewedReporter : IDisposable
    {
        private readonly CollectionProgress _progress;
        private readonly IWorkbenchRelicCatalog _relics;
        private readonly JamkkaebiApiClient _api;
        private readonly MonoBehaviour _host;
        private readonly Action<string> _log;

        /// <param name="progress">셸의 공유 도감 기록.</param>
        /// <param name="relics">도감 종류 ID를 서버 relicId로 바꿀 유물 목록.</param>
        /// <param name="api">공용 서버 API 클라이언트.</param>
        /// <param name="host">요청 코루틴을 돌릴 오브젝트(셸의 SharedRecords).</param>
        public CollectionViewedReporter(CollectionProgress progress, IWorkbenchRelicCatalog relics, JamkkaebiApiClient api,
            MonoBehaviour host)
            : this(progress, relics, api, host, Debug.LogWarning)
        {
        }

        /// <summary>검증용. 경고 기록을 바꿔 끼운다.</summary>
        internal CollectionViewedReporter(CollectionProgress progress, IWorkbenchRelicCatalog relics, JamkkaebiApiClient api,
            MonoBehaviour host, Action<string> log)
        {
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _relics = relics ?? throw new ArgumentNullException(nameof(relics));
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _host = host ? host : throw new ArgumentNullException(nameof(host));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _progress.Viewed += Report;
        }

        /// <summary>도감 기록을 더 듣지 않는다. 이미 보낸 요청은 그대로 둔다.</summary>
        public void Dispose() => _progress.Viewed -= Report;

        private void Report(string collectionId)
        {
            if (!TryFindRelicId(collectionId, out int relicId)) return;
            if (!_api.Authenticated || !_host || !_host.isActiveAndEnabled) return;
            _host.StartCoroutine(_api.Send("PUT", "/api/codex/relics/" + relicId + "/viewed", null, result =>
            {
                // 코드만 남긴다. 실패해도 다시 보내지 않는다.
                if (result == null || !result.Success)
                    _log($"[Collection] PUT /api/codex/relics/{relicId}/viewed 실패: {result?.Code} (HTTP {result?.Status})");
            }));
        }

        private bool TryFindRelicId(string collectionId, out int relicId)
        {
            // 서버 relicId는 1부터 이어진다. 유물 수가 적어 차례로 찾는다.
            for (int id = 1; id <= _relics.Count; id++)
            {
                if (_relics.TryFind(id, out WorkbenchRelicInfo info)
                    && string.Equals(info.CollectionId, collectionId, StringComparison.Ordinal))
                {
                    relicId = id;
                    return true;
                }
            }

            relicId = 0;
            return false;
        }
    }
}
