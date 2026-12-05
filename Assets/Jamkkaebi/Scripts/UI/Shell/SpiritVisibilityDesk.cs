using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using Newtonsoft.Json.Linq;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 도깨비를 친구에게 숨기거나 다시 보이는 하나의 창구. 숨김 여부를 서버에서 읽고(GET /api/relics/{relicId}),
    /// 바꾸는 요청(PATCH /api/exhibition/spirits/{relicId}/visibility)을 한 번만 보낸다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>숨김은 친구의 방문 화면에서만 빠지게 한다. 내 홈의 배치는 그대로이고 배치 송신도 숨긴 도깨비를 지우지 않는다.</item>
    /// <item>바꾸는 요청은 실패해도 다시 보내지 않는다. 서버에 닿았는지 알 수 없으면(연결 실패, 5xx, 읽지 못한 응답)
    /// 아는 값을 버리고, 사용자가 다시 확인(읽기)을 고르게 한다.</item>
    /// <item>바꾸기 전에 나간 읽기의 답은 옛 값일 수 있어 버린다. 계정이 바뀌면(<see cref="Reset"/>) 앞 계정의 값과 늦은 답을 모두 버린다.</item>
    /// <item>요청은 꺼지지 않는 셸에서 돈다. 도감 탭을 숨겨도 끊기지 않는다.</item>
    /// <item>모의 모드(클라이언트 없음)는 실행 중 메모리에서만 바꾼다.</item>
    /// </list>
    /// </remarks>
    public sealed class SpiritVisibilityDesk
    {
        /// <summary>읽지 못했을 때의 안내.</summary>
        public const string LoadFailedNotice = "숨김 상태를 확인하지 못했어요.";

        /// <summary>바꾸는 요청이 서버에 닿았는지 알 수 없을 때의 안내.</summary>
        public const string UncertainNotice = "서버에 닿지 못했어요. 바뀌었는지 다시 확인해 주세요.";

        // 답은 왔지만 읽지 못했다(200이어도). 서버에는 반영됐을 수 있다.
        private const string UnreadableResponseCode = "INVALID_RESPONSE";

        private sealed class Entry
        {
            public bool? Hidden;
            public bool Loading;
            public bool Changing;
            public string Failure;
            // 바꾸는 요청의 답을 받을 때마다 오른다. 읽기가 나갈 때의 값과 다르면 그 답은 바꾸기 전의 것일 수 있다.
            public int Revision;
        }

        private readonly JamkkaebiApiClient _api;
        private readonly Action<IEnumerator> _run;
        private readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();
        // Reset마다 오른다. 앞 계정에서 나간 요청의 답을 버린다.
        private int _epoch;

        /// <summary>아는 값이나 진행 상태가 바뀌었을 때.</summary>
        public event Action Changed;

        /// <param name="api">공용 서버 API 클라이언트. 모의 모드면 null.</param>
        /// <param name="run">요청 코루틴을 돌릴 곳(셸).</param>
        /// <exception cref="ArgumentNullException">run이 null인 경우.</exception>
        public SpiritVisibilityDesk(JamkkaebiApiClient api, Action<IEnumerator> run)
        {
            _api = api;
            _run = run ?? throw new ArgumentNullException(nameof(run));
        }

        /// <summary>GET /api/relics/{relicId}</summary>
        public static string RelicPath(int relicId) => "/api/relics/" + relicId;

        /// <summary>PATCH /api/exhibition/spirits/{relicId}/visibility</summary>
        public static string VisibilityPath(int relicId) => "/api/exhibition/spirits/" + relicId + "/visibility";

        /// <summary>도감 종류 ID를 서버 relicId로 바꾼다.</summary>
        /// <returns>유물 목록에 있으면 true.</returns>
        /// <exception cref="ArgumentNullException">relics가 null인 경우.</exception>
        public static bool TryFindRelicId(IWorkbenchRelicCatalog relics, string collectionId, out int relicId)
        {
            if (relics == null) throw new ArgumentNullException(nameof(relics));
            // 서버 relicId는 1부터 이어진다. 유물 수가 적어 차례로 찾는다.
            for (int id = 1; id <= relics.Count; id++)
            {
                if (relics.TryFind(id, out WorkbenchRelicInfo info)
                    && string.Equals(info.CollectionId, collectionId, StringComparison.Ordinal))
                {
                    relicId = id;
                    return true;
                }
            }
            relicId = 0;
            return false;
        }

        /// <summary>그 도깨비에 대해 지금 아는 것.</summary>
        public SpiritVisibility Get(int relicId) =>
            _entries.TryGetValue(relicId, out Entry entry)
                ? new SpiritVisibility(entry.Hidden, entry.Loading, entry.Changing, entry.Failure)
                : default;

        /// <summary>
        /// 숨김 여부를 서버에서 다시 읽는다. 읽기 요청이라 부를 때마다 보내되, 이미 읽는 중이거나 바꾸는 중이면 보내지 않는다.
        /// 로그인하지 않았으면 아무 일도 하지 않는다. 실패해도 알던 값은 남긴다.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        public void Load(int relicId)
        {
            Entry entry = EntryFor(relicId);
            if (entry.Loading || entry.Changing) return;
            if (_api == null)
            {
                // 모의 모드는 숨긴 적이 없으면 보이는 것이다.
                if (entry.Hidden.HasValue && entry.Failure == null) return;
                entry.Hidden ??= false;
                entry.Failure = null;
                Changed?.Invoke();
                return;
            }
            if (!_api.Authenticated) return;
            entry.Loading = true;
            entry.Failure = null;
            Changed?.Invoke();
            int epoch = _epoch;
            int revision = entry.Revision;
            _run(_api.Send("GET", RelicPath(relicId), null, result =>
            {
                if (epoch != _epoch) return;
                entry.Loading = false;
                // 읽는 사이에 바꿨으면 이 답은 바꾸기 전의 값일 수 있다.
                if (revision == entry.Revision)
                {
                    if (result != null && result.Success && result.Data is JObject data && data["hidden"]?.Type == JTokenType.Boolean)
                        entry.Hidden = (bool)data["hidden"];
                    else if (!entry.Hidden.HasValue)
                        entry.Failure = LoadFailedNotice;
                }
                Changed?.Invoke();
            }));
        }

        /// <summary>
        /// 숨기거나 다시 보인다. 한 번만 보내고 실패해도 다시 보내지 않는다. 숨김 여부를 모르거나, 이미 그 값이거나,
        /// 앞 요청의 답을 기다리는 중이면 아무 일도 하지 않는다.
        /// </summary>
        /// <param name="hidden">true면 친구에게 숨긴다.</param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        public void Change(int relicId, bool hidden)
        {
            Entry entry = EntryFor(relicId);
            if (entry.Changing || !entry.Hidden.HasValue || entry.Hidden.Value == hidden) return;
            if (_api == null)
            {
                entry.Hidden = hidden;
                entry.Failure = null;
                Changed?.Invoke();
                return;
            }
            entry.Changing = true;
            entry.Failure = null;
            Changed?.Invoke();
            int epoch = _epoch;
            _run(_api.Send("PATCH", VisibilityPath(relicId), new JObject { ["hidden"] = hidden }, result =>
            {
                if (epoch != _epoch) return;
                entry.Changing = false;
                // 받은 것이 무엇이든, 이 요청보다 먼저 나간 읽기의 답은 믿지 않는다.
                entry.Revision++;
                if (result != null && result.Success)
                {
                    entry.Hidden = result.Data is JObject data && data["hidden"]?.Type == JTokenType.Boolean ? (bool)data["hidden"] : hidden;
                }
                else if (Uncertain(result))
                {
                    entry.Hidden = null;
                    entry.Failure = UncertainNotice;
                }
                else
                {
                    entry.Failure = string.IsNullOrEmpty(result.Message) ? result.Code : result.Message;
                }
                Changed?.Invoke();
            }));
        }

        /// <summary>아는 값을 모두 버리고, 나가 있는 요청의 답도 버린다. 계정이 바뀌거나 로그아웃했을 때 부른다.</summary>
        public void Reset()
        {
            _epoch++;
            if (_entries.Count == 0) return;
            _entries.Clear();
            Changed?.Invoke();
        }

        private Entry EntryFor(int relicId)
        {
            if (relicId < 1) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (!_entries.TryGetValue(relicId, out Entry entry)) _entries.Add(relicId, entry = new Entry());
            return entry;
        }

        private static bool Uncertain(ServerApiResult result) =>
            result == null || result.Code == "NETWORK_ERROR" || result.Code == UnreadableResponseCode || result.Status >= 500;
    }
}
