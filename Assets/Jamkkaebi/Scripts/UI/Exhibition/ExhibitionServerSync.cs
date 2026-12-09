using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈의 도깨비·건물·유물 받침대 배치를 서버와 맞춘다. 홈을 열 때 서버 배치를 불러오고, 그 뒤로는 3분에 한 번
    /// 인터넷 연결이 확인되고 배치가 달라졌을 때 전체 배치를 보낸다. 앱이 뒤로 내려갈 때는 차례를 기다리지 않고
    /// 달라진 배치를 바로 보낸다. 서버 주소가 있을 때만 하우징이 붙인다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>API 클라이언트는 셸의 것을 받아 쓴다. 따로 만들지 않는다.</item>
    /// <item>실패해도 모의 데이터로 바꾸지 않고, 그 자리에서 다시 보내지도 않는다. 다음 차례에 그때의 배치로 다시 판단한다.</item>
    /// <item>서버 배치를 불러오기 전에는 보내지 않는다.</item>
    /// <item>건물도 도깨비처럼 홈이 다룬다. 불러올 때 서버의 자리에 세우고, 보낼 때는 홈의 자리를 보낸다.
    /// 보유했지만 홈에 놓여 있지 않은 건물은 회수로 나간다. 건물의 좌우 방향도 자리와 함께 불러오고 보낸다.</item>
    /// <item>유물 받침대도 건물처럼 다룬다(1×1, 좌우 방향). 서버 응답에 받침대 목록(<c>relics</c>)이 있을 때만 불러오고 보낸다.
    /// 목록을 주지 않는 옛 서버면 받침대는 기기에만 두고 배치 요약에서도 뺀다. 그래서 클라이언트와 서버의 배포 순서와 무관하게 저장이 막히지 않는다.</item>
    /// <item>꺼졌다 켜지면 앞선 요청의 늦은 응답을 버린다.</item>
    /// <item>뒤로 내려갈 때의 송신은 이 컴포넌트가 직접 한다. 홈 탭은 다른 탭을 보는 동안에도 계속 도는 설정
    /// (<c>ContinueRunning</c>)이라 그때도 켜져 있다. 홈이 꺼져 있으면(설정을 바꾼 경우) 보내지 않는다.</item>
    /// <item>뒤로 내려간 뒤에는 조회 응답을 받아 저장을 내보낼 프레임이 돌지 않을 수 있다. 그때 저장은 앱이 돌아온 뒤에 나가고,
    /// 그 전에 앱이 꺼지면 나가지 않는다. 그래서 뒤로 내려가거나 꺼질 때 서버와 다른 배치를 기기 파일
    /// (<see cref="ExhibitionPendingFile"/>)에 남기고, 다음 실행에서 서버 배치를 불러온 직후 그 위에 세워 바로 보낸다.</item>
    /// <item>남긴 배치는 보낸 뒤에만 지운다. 보내지 못하면 두었다가 다음 실행에 다시 쓴다. 남긴 지 하루가 넘었거나
    /// 격자가 다르거나 보내기 전 검증에 걸리면 버린다. 하루는 서버 응답으로 맞춘 게임 시계로 잰다.</item>
    /// <item>전시관 응답을 받을 때마다 그 안의 서버 날짜·시각·닉네임으로 셸의 게임 시계를 맞춘다.</item>
    /// </list>
    /// </remarks>
    public sealed class ExhibitionServerSync : MonoBehaviour
    {
        // ExhibitionLayoutWrapper가 보내기 전 검증에 걸린 배치에 붙이는 코드.
        private const string LayoutRejectedCode = "LAYOUT_REJECTED";
        // JamkkaebiApiClient가 응답 본문을 읽지 못했을 때 붙이는 코드. HTTP 200이어도 이 코드가 나온다.
        private const string UnreadableResponseCode = "INVALID_RESPONSE";

        private ExhibitionHousing _housing;
        private JamkkaebiApiClient _client;
        private ExhibitionLayoutWrapper _wrapper;
        private ExhibitionSyncSchedule _schedule;
        private Func<bool> _reachable;
        private GameClock _clock;
        private readonly HashSet<int> _ownedRelicIds = new HashSet<int>();
        // 서버가 아는 보유 건물. 키는 홈 배치의 종류 ID(ExhibitionPlaceable.Key), 값은 buildingId다. 송신 때 그대로 바인딩으로 쓴다.
        private readonly Dictionary<string, int> _ownedBuildings = new Dictionary<string, int>();
        // 서버가 아는 받침대 유물의 relicId. 서버가 받침대 목록을 주지 않으면(옛 서버) _pedestalsKnown이 false다.
        private readonly HashSet<int> _ownedPedestals = new HashSet<int>();
        private bool _pedestalsKnown;
        private int _generation;
        private bool _busy;

        /// <summary>서버에 배치를 묻거나 보내는 요청이 나가 있는지. 배치 서랍을 열 때의 보유 목록 조회도 포함한다.</summary>
        public bool Busy => _busy;

        // 시계가 묵은 응답으로 보고 받지 않았다. 다음 Update에서 시각을 새로 묻는다.
        private bool _clockMissed;
        // 시각을 새로 묻는 조회가 나가 있다. 그 사이 꺼지면 응답을 버리게 되므로 다시 물어야 한다.
        private bool _refreshingClock;
        // 지금 나가 있는 요청을 보낼 때의 계정(친구 코드). 응답이 올 때 세션의 계정이 이것과 다르면 그 응답의 닉네임은 앞 계정의 것이다.
        private string _requestAccount;
        // 요청을 보낼 때 세션이 프로필을 바꾼 횟수. 응답이 오기 전에 닉네임을 바꿨으면 그 응답의 닉네임은 옛 이름일 수 있다.
        private int _requestProfileRevision;
        // 보내지 못한 배치를 남기는 기기 파일. 계정을 알 수 없거나 테스트면 null이고 그때는 남기지 않는다.
        private ExhibitionPendingFile _pending;
        // 저장(조회 뒤 PUT)이 나가 있다. 그 사이에는 배치가 마지막으로 맞춘 것과 같아도 서버가 곧 달라질 수 있다.
        private bool _sending;
        // 저장이 나가 있는 사이에 파일을 새로 남겼다. 그 저장이 성공해도 파일의 배치가 더 새것일 수 있다.
        private bool _keptDuringSend;

        /// <summary>서버 배치를 불러와 홈에 반영했는지.</summary>
        public bool Loaded => _schedule != null && _schedule.Loaded;

        /// <summary>서버와 마지막으로 맞춘 배치의 요약. 맞춘 적이 없으면 null.</summary>
        public string SyncedSignature => _schedule?.SyncedSignature;

        /// <summary>마지막 불러오기·보내기가 실패했으면 그 사유. 성공했으면 null.</summary>
        public string LastError { get; private set; }

        /// <summary>지금 인터넷 연결이 확인되는지. 설정 전에는 false.</summary>
        public bool Reachable => _reachable != null && _reachable();

        /// <summary>서버 배치를 불러왔거나 불러오기·보내기가 실패했을 때. 고르는 목록이 건물 탭의 안내를 다시 그리는 데 쓴다.</summary>
        public event Action StateChanged;

        /// <param name="reachable">인터넷 연결 확인. 생략하면 기기의 네트워크 상태를 본다.</param>
        /// <param name="intervalSeconds">판단 간격. 게임에서는 기본값(3분)을 쓰고, 테스트만 줄인다.</param>
        /// <param name="clock">전시관 응답의 날짜·시각·닉네임을 넣을 셸의 게임 시계. 생략하면 넣지 않는다.</param>
        /// <param name="pending">보내지 못한 배치를 남길 기기 파일. 생략하면 남기지 않는다.</param>
        /// <exception cref="ArgumentNullException">housing이나 client가 null인 경우.</exception>
        public void Configure(ExhibitionHousing housing, JamkkaebiApiClient client, Func<bool> reachable = null,
            float intervalSeconds = ExhibitionSyncSchedule.DefaultIntervalSeconds, GameClock clock = null,
            ExhibitionPendingFile pending = null)
        {
            _clock = clock;
            _pending = pending;
            _housing = housing ? housing : throw new ArgumentNullException(nameof(housing));
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _reachable = reachable ?? (() => Application.internetReachability != NetworkReachability.NotReachable);
            _wrapper = new ExhibitionLayoutWrapper(_client);
            _schedule = new ExhibitionSyncSchedule(Time.unscaledTime, intervalSeconds);
        }

        /// <summary>놓인 도깨비의 정령과 기준 자리를 정령 순으로 적은 요약. 배치가 같으면 같은 글이 나온다.</summary>
        public static string SignatureOf(IEnumerable<DokkaebiWanderer> wanderers)
        {
            if (wanderers == null) throw new ArgumentNullException(nameof(wanderers));
            var rows = new List<(int relicId, Vector2Int cell)>();
            foreach (var wanderer in wanderers)
                if (wanderer) rows.Add((wanderer.RelicId, wanderer.PlacementCell));
            return Signature(rows);
        }

        /// <summary>
        /// 서버가 알려 준 도깨비 자리(relicId → 칸)의 요약. 홈의 배치 요약과 같은 형식이라 그대로 비교한다.
        /// 서버와 맞춘 기준은 홈에 세운 결과가 아니라 이 값으로 잡는다. 자리를 보정했거나 세우지 못한 도깨비가 있으면
        /// 홈과 서버가 다르고, 그 차이를 다음 차례에 보내야 하기 때문이다.
        /// </summary>
        /// <exception cref="ArgumentNullException">cells가 null인 경우.</exception>
        public static string SignatureOf(IReadOnlyDictionary<int, Vector2Int> cells)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            var rows = new List<(int relicId, Vector2Int cell)>();
            foreach (var pair in cells) rows.Add((pair.Key, pair.Value));
            return Signature(rows);
        }

        /// <summary>
        /// 홈에 놓인 도깨비·건물·받침대의 요약. 건물과 받침대가 하나도 없으면 도깨비만의 요약과 같은 글이다.
        /// </summary>
        /// <param name="pedestalIds">서버와 맞추는 받침대의 relicId. 여기 있는 유물의 받침대만 요약에 넣는다. null이면 받침대를 넣지 않는다(옛 서버).</param>
        /// <exception cref="ArgumentNullException">housing이 null인 경우.</exception>
        public static string SignatureOf(ExhibitionHousing housing, ICollection<int> pedestalIds = null)
        {
            if (!housing) throw new ArgumentNullException(nameof(housing));
            var buildings = new List<(int id, Vector2Int cell, bool flipped)>();
            foreach (var building in housing.Buildings)
                if (building) buildings.Add((building.BuildingId, building.Cell, building.Flipped));
            var relics = new List<(int id, Vector2Int cell, bool flipped)>();
            if (pedestalIds != null)
                foreach (var relic in housing.Relics)
                    if (relic && pedestalIds.Contains(relic.RelicId)) relics.Add((relic.RelicId, relic.Cell, relic.Flipped));
            return SignatureOf(housing.Wanderers) + FacingSignature("|B:", buildings) + FacingSignature("|R:", relics);
        }

        /// <summary>
        /// 서버가 알려 준 도깨비와 건물 자리의 요약. 홈의 요약(<see cref="SignatureOf(ExhibitionHousing)"/>)과 같은 형식이라 그대로 비교한다.
        /// </summary>
        /// <exception cref="ArgumentNullException">snapshot이 null인 경우.</exception>
        public static string SignatureOf(ExhibitionServerSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            var buildings = new List<(int id, Vector2Int cell, bool flipped)>();
            foreach (var pair in snapshot.BuildingAnchors) buildings.Add((pair.Key, pair.Value, snapshot.IsBuildingFlipped(pair.Key)));
            var relics = new List<(int id, Vector2Int cell, bool flipped)>();
            foreach (var pair in snapshot.RelicCells) relics.Add((pair.Key, pair.Value, snapshot.IsRelicFlipped(pair.Key)));
            return SignatureOf(snapshot.SpiritCells) + FacingSignature("|B:", buildings) + FacingSignature("|R:", relics);
        }

        private static string Signature(List<(int relicId, Vector2Int cell)> rows)
        {
            rows.Sort((a, b) => a.relicId.CompareTo(b.relicId));
            var text = new StringBuilder();
            foreach (var row in rows) text.Append(row.relicId).Append('@').Append(row.cell.x).Append(',').Append(row.cell.y).Append(';');
            return text.ToString();
        }

        /// <summary>
        /// 건물(|B:)이나 받침대(|R:)의 자리와 좌우 방향의 요약. 도깨비 요약 뒤에 붙인다. 하나도 없으면 빈 글이다.
        /// 뒤집은 것에만 표시(f)를 붙여, 뒤집은 것이 없으면 방향이 생기기 전의 요약과 같은 글이다.
        /// </summary>
        private static string FacingSignature(string prefix, List<(int id, Vector2Int cell, bool flipped)> rows)
        {
            if (rows.Count == 0) return "";
            rows.Sort((a, b) => a.id.CompareTo(b.id));
            var text = new StringBuilder(prefix);
            foreach (var row in rows)
                text.Append(row.id).Append('@').Append(row.cell.x).Append(',').Append(row.cell.y).Append(row.flipped ? "f" : "").Append(';');
            return text.ToString();
        }

        private void Update()
        {
            if (_schedule == null || _busy || !_housing || _housing.Layout == null) return;
            // 앱이 뒤에 있던 동안 걸쳐 있던 응답은 시계가 받지 않는다. 돌아온 뒤에 한 번 새로 물어 맞춘다.
            if (_clockMissed)
            {
                if (_reachable()) StartCoroutine(RefreshClock());
                return;
            }
            // 차례가 아닐 때는 배치 요약을 만들지 않는다(매 프레임 불린다).
            if (!_schedule.IsDue(Time.unscaledTime)) return;
            switch (_schedule.Tick(Time.unscaledTime, _reachable(), HomeSignature()))
            {
                case ExhibitionSyncSchedule.Step.Load: StartCoroutine(Load()); break;
                case ExhibitionSyncSchedule.Step.Send: StartCoroutine(Send()); break;
            }
        }

        /// <summary>
        /// 차례를 기다리지 않고 지금 보낼 것이 있는지. 서버 배치를 불러온 뒤이고, 나가 있는 요청이 없고,
        /// 인터넷 연결이 확인되고, 배치가 마지막으로 맞춘 것과 다를 때만이다.
        /// </summary>
        internal bool HasUnsentChanges =>
            _schedule != null && !_busy && _housing && _housing.Layout != null && _schedule.Loaded && _reachable()
            && HomeSignature() != _schedule.SyncedSignature;

        /// <summary>서버와 견줄 홈의 배치 요약. 받침대는 서버가 아는 유물의 것만 넣고, 받침대를 모르는 서버면 넣지 않는다.</summary>
        private string HomeSignature() => SignatureOf(_housing, _pedestalsKnown ? _ownedPedestals : null);

        /// <summary>
        /// 달라진 배치가 있으면 3분 차례를 기다리지 않고 지금 보낸다. 앱이 뒤로 내려갈 때 부른다.
        /// 정기 차례는 건드리지 않는다. 실패해도 여기서 다시 보내지 않고, 다음 차례가 그때의 배치로 다시 판단한다.
        /// </summary>
        /// <returns>송신을 시작했으면 true. 보낼 것이 없거나 지금은 보낼 수 없으면 false.</returns>
        public bool Flush()
        {
            if (!isActiveAndEnabled || !HasUnsentChanges) return false;
            StartCoroutine(Send());
            return true;
        }

        /// <summary>
        /// 앱이 뒤로 내려가면 서버와 다른 배치를 먼저 기기에 남기고, 달라진 배치를 바로 보낸다.
        /// 3분 차례 전에 앱이 꺼져 잃는 변경을 줄인다. 보낸 것이 닿으면 남긴 것은 지워진다.
        /// </summary>
        private void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            KeepPending();
            Flush();
        }

        /// <summary>앱이 꺼질 때는 요청을 끝까지 보낼 수 없으므로 기기에 남기기만 한다.</summary>
        private void OnApplicationQuit() => KeepPending();

        /// <summary>
        /// 지금 배치가 서버와 마지막으로 맞춘 것과 다르면 기기에 남기고, 같으면 남긴 것을 지운다.
        /// 서버 배치를 불러오기 전에는 건드리지 않는다. 앞 실행이 남긴 것이 아직 쓰이지 않았기 때문이다.
        /// 저장이 나가 있는 동안에는 같아도 남긴다. 그 저장이 닿으면 서버는 보낸 배치가 되고, 지금 배치(되돌린 것)는 서버와 달라진다.
        /// </summary>
        internal void KeepPending()
        {
            if (_pending == null || _schedule == null || !_schedule.Loaded || !_housing || _housing.Layout == null) return;
            if (!_sending && HomeSignature() == _schedule.SyncedSignature) { _pending.Delete(); return; }
            if (WritePending()) _keptDuringSend = _sending;
        }

        // 받침대는 서버가 받침대를 알 때만 적는다. 옛 서버에서 남긴 파일에는 받침대가 없어, 다음 실행은 서버의 받침대 배치를 쓴다.
        private bool WritePending() =>
            _pending.Write(ExhibitionPendingLayout.Capture(GameNow(), _housing.Surface.Grid.Size, _housing.Wanderers, _housing.Buildings,
                _pedestalsKnown ? _housing.Relics : null));

        private DateTime GameNow() => _clock != null ? _clock.Now : GameClock.ToKorea(DateTime.UtcNow);

        /// <summary>서버 배치를 불러와 홈에 세운다. Update가 차례에 맞춰 돌린다(테스트는 직접 돌린다).</summary>
        internal IEnumerator Load()
        {
            _busy = true;
            int generation = _generation;
            ExhibitionServerSnapshot snapshot;
            for (int attempt = 0; ; attempt++)
            {
                _requestAccount = ServerSession.Account?.FriendCode; _requestProfileRevision = ServerSession.ProfileRevision;
                ServerApiResult result = null;
                yield return _client.Send("GET", "/api/exhibition", null, value => result = value);
                if (generation != _generation) yield break;
                if (result == null || !result.Success) { _busy = false; Fail("전시관 배치를 불러오지 못했습니다.", result); yield break; }
                if (!TryParse(result, out snapshot)) { _busy = false; yield break; }

                Remember(snapshot, result.Sent);
                // 남긴 배치가 있는데 시계가 이 응답을 받지 않았으면(기다리는 사이 앱이 뒤에 있었다) 응답의 시각은 지금이 아니다.
                // 그 시각으로 기한을 재면 하루가 넘은 배치를 되살려 보낼 수 있다. 한 번 더 물어 새 시각으로 잰다.
                if (_pending == null || _clock == null || !_clockMissed || !_pending.Exists) break;
                if (attempt == 0) continue;
                // 두 번째도 받지 못했으면 불러오기를 끝내지 않는다. 남긴 배치는 그대로 두고 다음 차례에 다시 불러온다.
                _busy = false;
                LastError = "서버 시각을 확인하지 못해 전시관 배치를 불러오지 않았습니다.";
                Debug.LogWarning(LastError, this);
                StateChanged?.Invoke();
                yield break;
            }
            _busy = false;

            bool restored = TakePending(snapshot, out var seats);
            Place(snapshot, seats);
            LastError = null;
            // 기준은 서버의 좌표다. 홈에 세우며 보정한 자리는 서버와 다르므로 다음 차례에 보내진다.
            _schedule.MarkLoaded(SignatureOf(snapshot));
            // 이제부터 건물을 놓을 수 있다. 열려 있는 목록이 건물 탭을 다시 그리게 한다.
            StateChanged?.Invoke();
            if (!restored) yield break;
            // 남긴 배치가 서버와 같으면(앞 실행의 저장은 닿았고 응답만 못 받음) 보낼 것이 없다.
            if (HomeSignature() == _schedule.SyncedSignature) { _pending.Delete(); yield break; }
            // 남긴 배치는 차례를 기다리지 않고 바로 보낸다. 실패하면 파일을 둔 채 다음 차례나 다음 실행이 다시 보낸다.
            if (_reachable()) yield return Send();
        }

        /// <summary>
        /// 홈에 세울 자리를 정한다. 앞 실행이 남긴 배치가 있으면 그 가운데 지금 서버가 아는 도깨비·건물·받침대의 자리를,
        /// 없으면 서버가 알려 준 자리를 돌려준다. 남긴 지 하루가 넘었거나 격자가 다르면 버린다.
        /// 건물이나 받침대를 적지 않은 옛 파일이면 그것은 서버의 자리와 방향을 쓴다. 방향은 자리와 같은 쪽의 것을 쓴다.
        /// </summary>
        /// <remarks>
        /// 하루는 이 응답에 적힌 서버 시각으로 잰다. 시계가 이 응답을 받지 않은 경우(기다리는 사이 앱이 뒤에 있었다)에는
        /// 불러오기가 여기까지 오지 않고 한 번 더 묻는다. 응답에 시각이 없을 때만 게임 시계를 쓴다.
        /// </remarks>
        /// <returns>남긴 배치를 썼으면 true.</returns>
        private bool TakePending(ExhibitionServerSnapshot snapshot, out Seats seats)
        {
            seats = new Seats(snapshot.SpiritCells, snapshot.BuildingAnchors, snapshot.IsBuildingFlipped,
                snapshot.RelicCells, snapshot.IsRelicFlipped);
            if (_pending == null || !_pending.TryRead(out var layout)) return false;
            if (layout.GridSize != _housing.Surface.Grid.Size || !layout.IsFresh(snapshot.Now ?? GameNow()))
            {
                _pending.Delete();
                return false;
            }
            var spiritCells = KnownCells(snapshot.Spirits, layout.Cells);
            var buildingCells = snapshot.BuildingAnchors;
            Func<int, bool> isBuildingFlipped = snapshot.IsBuildingFlipped;
            if (layout.BuildingCells != null)
            {
                buildingCells = KnownCells(snapshot.Buildings, layout.BuildingCells);
                isBuildingFlipped = layout.IsBuildingFlipped;
            }
            var relicCells = snapshot.RelicCells;
            Func<int, bool> isRelicFlipped = snapshot.IsRelicFlipped;
            if (layout.RelicCells != null && snapshot.Relics != null)
            {
                relicCells = KnownCells(snapshot.Relics, layout.RelicCells);
                isRelicFlipped = layout.IsRelicFlipped;
            }
            seats = new Seats(spiritCells, buildingCells, isBuildingFlipped, relicCells, isRelicFlipped);
            return true;
        }

        /// <summary>남긴 자리 가운데 지금 서버가 아는 것(owned)의 자리만 고른다.</summary>
        private static Dictionary<int, Vector2Int> KnownCells(IEnumerable<ExhibitionPlaceable> owned, IReadOnlyDictionary<int, Vector2Int> kept)
        {
            var cells = new Dictionary<int, Vector2Int>();
            foreach (var item in owned)
                if (kept.TryGetValue(item.ServerId, out var cell)) cells[item.ServerId] = cell;
            return cells;
        }

        /// <summary>홈에 세울 자리 묶음. 서버가 알려 준 자리이거나 앞 실행이 남긴 배치다.</summary>
        private sealed class Seats
        {
            public IReadOnlyDictionary<int, Vector2Int> Spirits { get; }
            public IReadOnlyDictionary<int, Vector2Int> Buildings { get; }
            public Func<int, bool> IsBuildingFlipped { get; }
            public IReadOnlyDictionary<int, Vector2Int> Relics { get; }
            public Func<int, bool> IsRelicFlipped { get; }

            public Seats(IReadOnlyDictionary<int, Vector2Int> spirits, IReadOnlyDictionary<int, Vector2Int> buildings,
                Func<int, bool> isBuildingFlipped, IReadOnlyDictionary<int, Vector2Int> relics, Func<int, bool> isRelicFlipped)
            {
                Spirits = spirits; Buildings = buildings; IsBuildingFlipped = isBuildingFlipped;
                Relics = relics; IsRelicFlipped = isRelicFlipped;
            }
        }

        /// <summary>지금 배치를 서버에 저장한다. Update가 차례에 맞춰 돌린다(테스트는 직접 돌린다).</summary>
        internal IEnumerator Send()
        {
            _busy = true;
            _requestAccount = ServerSession.Account?.FriendCode; _requestProfileRevision = ServerSession.ProfileRevision;
            int generation = _generation;
            string signature = null;
            ServerApiResult result = null;
            _keptDuringSend = false;
            _sending = true;
            yield return _wrapper.Save(exhibition =>
            {
                // 저장용 조회가 알려 준 최신 보유 목록을 먼저 읽는다. 그 사이 받은 건물이나 도깨비가 있으면 관리 대상에 들어간다.
                // 자리는 홈의 것을 보낸다. 다른 기기에서 옮긴 건물이나 도깨비의 자리는 이 저장이 덮어쓴다.
                Remember(ExhibitionServerSnapshot.Parse(exhibition, _housing.Surface.Grid.Size), _wrapper.LastQuery?.Sent);
                signature = HomeSignature();
                // 저장용 조회를 기다리는 사이에 남긴 파일은 지금 보내는 배치보다 오래됐을 수 있다. 보내는 배치로 다시 남겨,
                // 그 뒤에 남긴 파일만 "보낸 것보다 새것"으로 보호받게 한다.
                if (_keptDuringSend && _pending != null)
                {
                    WritePending();
                    _keptDuringSend = false;
                }
                // 서버가 아는 정령·건물·받침대 가운데 놓여 있지 않은 것은 회수한 것으로 보낸다. 받침대를 모르는 서버면 받침대는 보내지 않는다.
                return ExhibitionLayoutCapture.Capture(_housing, _ownedBuildings, _ownedRelicIds,
                    _pedestalsKnown ? _ownedPedestals : null);
            }, value => result = value);
            if (generation != _generation) yield break;
            _busy = false;
            _sending = false;
            if (result == null || !result.Success)
            {
                Fail("전시관 배치를 저장하지 못했습니다.", result);
                // 보내기 전 검증에 걸린 배치는 다음 실행에 다시 세워도 또 걸린다. 남긴 것을 버린다.
                if (result != null && result.Code == LayoutRejectedCode) _pending?.Delete();
                // 저장(PUT)을 내보냈는데 응답을 받지 못했거나(HTTP 상태 없음) 받은 응답을 읽지 못했으면 서버가 저장했는지
                // 알 수 없다. 맞춘 기준을 비워, 배치가 앞 기준과 같아도 다음 차례가 다시 보내고 그때까지 남긴 파일을 지우지 않게 한다.
                // 서버가 읽을 수 있는 오류로 답한 저장은 반영되지 않은 것으로 보고 기준을 그대로 둔다.
                else if (result != null && _wrapper.LastPackage != null
                         && (result.Status == 0 || result.Code == UnreadableResponseCode)) _schedule.MarkSent(null);
                yield break;
            }

            LastError = null;
            // 보낸 것이 닿았으니 남긴 것은 필요 없다. 다만 이 저장이 나가 있는 사이에 새로 남겼고 배치가 그 뒤로도
            // 보낸 것과 다르면, 파일의 배치가 더 새것이라 둔다.
            if (_pending != null && !(_keptDuringSend && HomeSignature() != signature)) _pending.Delete();
            // 저장 응답은 저장 뒤의 전시관이다. 읽히면 서버가 실제로 가진 자리를 기준으로 삼고, 읽지 못하면 보낸 배치를 기준으로 둔다.
            // 보유 목록도 새로 읽는다. 홈에 놓인 도깨비와 건물의 자리는 건드리지 않는다.
            if (TryParse(result, out var snapshot, report: false))
            {
                _schedule.MarkSent(SignatureOf(snapshot));
                Remember(snapshot, result.Sent);
            }
            else _schedule.MarkSent(signature);
        }

        /// <param name="report">false면 읽지 못해도 실패로 기록하지 않는다. 저장은 이미 성공했고 응답만 못 읽은 경우에 쓴다.</param>
        private bool TryParse(ServerApiResult result, out ExhibitionServerSnapshot snapshot, bool report = true)
        {
            snapshot = null;
            try
            {
                snapshot = ExhibitionServerSnapshot.Parse(result.Data, _housing.Surface.Grid.Size);
                return true;
            }
            catch (Exception error) when (error is FormatException || error is InvalidOperationException)
            {
                if (!report) return false;
                LastError = error.Message;
                Debug.LogWarning($"전시관 응답을 읽지 못했습니다. {error.Message}", this);
                StateChanged?.Invoke();
                return false;
            }
        }

        /// <summary>전시관 응답을 받는 세 곳(불러오기, 저장용 조회, 저장 응답)이 모두 여기를 거친다.</summary>
        /// <param name="requested">이 응답의 요청을 실제로 내보낸 때. 그 뒤로 앱이 뒤로 내려갔거나 기기가 잠들어 있었으면 시계가 이 응답의 시각을 받지 않는다.</param>
        private void Remember(ExhibitionServerSnapshot snapshot, GameClock.RequestMark? requested)
        {
            SyncClock(snapshot, requested);
            _ownedRelicIds.Clear();
            foreach (var spirit in snapshot.Spirits) _ownedRelicIds.Add(spirit.ServerId);
            _ownedBuildings.Clear();
            foreach (var building in snapshot.Buildings) _ownedBuildings[building.Key] = building.ServerId;
            _pedestalsKnown = snapshot.Relics != null;
            _ownedPedestals.Clear();
            if (_pedestalsKnown)
                foreach (var relic in snapshot.Relics) _ownedPedestals.Add(relic.ServerId);
            // 고르는 목록의 건물은 이 응답의 보유 건물이다. 도깨비는 작업대 조회가 채운다.
            if (_housing.Inventory) _housing.Inventory.SetBuildings(snapshot.Buildings);
        }

        /// <summary>
        /// 응답의 날짜·시각·닉네임으로 게임 시계를 맞춘다. 시계가 묵은 응답으로 보고 받지 않으면, 다음 Update가 시각만 새로 묻는다.
        /// </summary>
        private void SyncClock(ExhibitionServerSnapshot snapshot, GameClock.RequestMark? requested)
        {
            // 시각을 읽지 못한 응답으로는 시계를 건드리지 않는다. 앞서 맞춘 값이나 기기 시계가 그대로 쓰인다.
            if (_clock == null || !snapshot.Now.HasValue) return;
            // 맞췄으면 앞서 받지 않은 응답 때문에 예약해 둔 재조회도 필요 없다(저장용 조회는 묵었지만 저장 응답은 새것인 경우).
            _clockMissed = !_clock.Sync(snapshot.Today ?? snapshot.Now.Value.Date, snapshot.Now.Value, snapshot.Nickname, requested);
            // 시계가 묵은 응답으로 보고 받지 않았으면 그 응답의 닉네임도 쓰지 않는다.
            if (_clockMissed) return;
            // 닉네임의 원본은 서버 세션의 지금 계정이다. 응답의 닉네임을 세션에 알리고 시계에는 세션의 값을 넣는다.
            // 셸의 공용 클라이언트가 아니거나(테스트, 홈 씬만 연 경우) 요청을 보낸 뒤 계정이 바뀌었으면 세션을 건드리지 않는다.
            _clock.SetNickname(ServerSession.ObserveNickname(_client, _requestAccount, snapshot.Nickname, _requestProfileRevision));
        }

        /// <summary>
        /// 시계가 받지 않은 응답 대신 전시관을 한 번 더 조회해 시각만 맞춘다. 배치와 보유 목록은 건드리지 않는다.
        /// 조회가 실패하면 그 자리에서 다시 묻지 않는다. 다음 저장의 응답이 맞춘다.
        /// </summary>
        internal IEnumerator RefreshClock()
        {
            _busy = true;
            _requestAccount = ServerSession.Account?.FriendCode; _requestProfileRevision = ServerSession.ProfileRevision;
            _clockMissed = false;
            _refreshingClock = true;
            int generation = _generation;
            ServerApiResult result = null;
            yield return _client.Send("GET", "/api/exhibition", null, value => result = value);
            if (generation != _generation) yield break;
            _busy = false;
            _refreshingClock = false;
            if (result == null || !result.Success) yield break;
            if (TryParse(result, out var snapshot, report: false)) SyncClock(snapshot, result.Sent);
        }

        /// <summary>
        /// 보유 목록을 지금 새로 읽는다. 고르는 목록을 열 때 부른다. 방금 받은 건물이 다음 저장 차례까지 목록에 없는 일을 막는다.
        /// 서버 배치를 불러온 뒤이고 나가 있는 요청이 없고 인터넷 연결이 확인될 때만 한다.
        /// </summary>
        /// <remarks>
        /// 이 조회가 나가 있는 동안에는 다른 요청과 마찬가지로 뒤로 내려갈 때의 즉시 송신(<see cref="Flush"/>)이 나가지 않는다.
        /// 그때 달라진 배치는 기기 파일에 남고, 다음 차례나 다음 실행이 보낸다.
        /// </remarks>
        /// <returns>조회를 시작했으면 true.</returns>
        public bool RefreshOwned()
        {
            if (!isActiveAndEnabled || _schedule == null || _busy || !_schedule.Loaded || !_housing || !_reachable()) return false;
            StartCoroutine(ReloadOwned());
            return true;
        }

        /// <summary>
        /// 전시관을 한 번 조회해 보유 목록(과 시계)만 새로 맞춘다. 홈에 놓인 도깨비와 건물의 자리, 서버와 맞춘 기준은 건드리지 않는다.
        /// 실패하면 앞의 목록을 그대로 두고 다시 묻지 않는다.
        /// </summary>
        internal IEnumerator ReloadOwned()
        {
            _busy = true;
            _requestAccount = ServerSession.Account?.FriendCode; _requestProfileRevision = ServerSession.ProfileRevision;
            int generation = _generation;
            ServerApiResult result = null;
            yield return _client.Send("GET", "/api/exhibition", null, value => result = value);
            if (generation != _generation) yield break;
            _busy = false;
            if (result == null || !result.Success) yield break;
            if (TryParse(result, out var snapshot, report: false)) Remember(snapshot, result.Sent);
        }

        /// <param name="seats">
        /// 세울 자리. 서버가 알려 준 자리이거나, 앞 실행이 남긴 배치다. 여기 없는 도깨비·건물·받침대는 세우지 않는다.
        /// 좌우 방향은 자리와 같은 쪽(서버 또는 남긴 배치)의 값이다.
        /// </param>
        private void Place(ExhibitionServerSnapshot snapshot, Seats seats)
        {
            // 건물과 받침대를 먼저 세운다. 자리를 옮겨 줄 수 없으므로, 도깨비가 그것을 피해 서게 한다.
            foreach (var building in snapshot.Buildings)
            {
                if (!seats.Buildings.TryGetValue(building.ServerId, out var anchor) || _housing.IsBuildingPlaced(building.ServerId)) continue;
                // 플레이어는 불러오기가 끝나야 건물을 놓을 수 있어 보통은 자리가 비어 있다. 그래도 다른 배치물과 겹쳐
                // 세우지 못하면(남긴 파일의 자리가 서로 겹치는 경우 등) 다음 송신에서 회수로 나간다.
                if (!_housing.TryRestoreBuilding(building, anchor, seats.IsBuildingFlipped(building.ServerId)))
                    Debug.LogWarning($"건물 {building.ServerId}을(를) 저장된 자리에 세우지 못했습니다.", this);
            }
            if (snapshot.Relics != null)
                foreach (var relic in snapshot.Relics)
                {
                    if (!seats.Relics.TryGetValue(relic.ServerId, out var cell) || _housing.IsRelicPlaced(relic.ServerId)) continue;
                    // 세우지 못한 받침대는 건물과 같이 다음 송신에서 회수로 나간다.
                    if (!_housing.TryRestoreRelic(relic, cell, seats.IsRelicFlipped(relic.ServerId)))
                        Debug.LogWarning($"유물 {relic.ServerId}의 받침대를 저장된 자리에 세우지 못했습니다.", this);
                }
            foreach (var spirit in snapshot.Spirits)
            {
                if (!seats.Spirits.TryGetValue(spirit.ServerId, out var cell) || _housing.IsSpiritPlaced(spirit.ServerId)) continue;
                // 그 칸을 쓸 수 없으면(이미 놓은 도깨비, 막힌 칸) 가까운 칸에 세운다. 세우지 못하면 다음 송신에서 회수로 나간다.
                if (!_housing.TryAddSpiritNear(spirit, cell))
                    Debug.LogWarning($"도깨비 {spirit.ServerId}을(를) 세울 빈칸이 없습니다.", this);
            }
        }

        private void Fail(string summary, ServerApiResult result)
        {
            LastError = result == null ? summary : $"{summary} {result.Code} {result.Message}";
            Debug.LogWarning(LastError, this);
            StateChanged?.Invoke();
        }

        private void OnDisable()
        {
            // 오브젝트가 꺼지면 코루틴이 멈추지만 이 컴포넌트만 끄면 계속 돈다. 조회를 기다리던 저장이 꺼진 뒤에
            // 서버 저장까지 나가지 않도록 직접 멈춘다. 늦은 응답은 세대 검사로 버리고, 멈춘 저장이 남긴 진행 중 표시도 새로 만든다.
            StopAllCoroutines();
            _generation++;
            _busy = false;
            // 저장(PUT)을 내보낸 뒤에 끊겼으면 서버가 저장했는지 알 수 없다. 맞춘 기준을 비워 다시 켜진 뒤에 다시 보내게 한다.
            // 저장용 조회만 나가 있던 때는 서버가 그대로이므로 기준을 둔다.
            if (_sending && _wrapper != null && _wrapper.LastPackage != null) _schedule?.MarkSent(null);
            _sending = false;
            // 시각을 새로 묻던 조회가 끊겼으면 답을 받지 못한 것이다. 다시 켜진 뒤에 한 번 더 묻는다.
            if (_refreshingClock)
            {
                _refreshingClock = false;
                _clockMissed = true;
            }
            if (_client != null) _wrapper = new ExhibitionLayoutWrapper(_client);
        }
    }
}
