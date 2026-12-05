using System;
using System.Collections;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈에 놓인 건물을 탭하면 그 건물로 확대하고 상세 화면을 띄운다. 시대·획득일·이야기·함께 지내는 도깨비를 보이고,
    /// 배치(자리 옮기기)와 회전(좌우 뒤집기)을 여기서 한다. 나가는 길은 닫기 버튼과 배치 버튼이다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>열려 있는 동안 홈의 선택·길게 누르기·목록·끌기를 잠그고 하단 탭 줄을 숨긴다. 도깨비는 계속 돌아다닌다.</item>
    /// <item>이름·획득일·이야기는 셸의 API 클라이언트로 건물 상세(GET /api/buildings/{id})를 한 번 조회해 채운다.
    /// 클라이언트를 따로 만들지 않는다. 실패하면 다시 묻지 않고 모르는 값으로 둔다. 서버가 없으면(모의 모드) 조회하지 않는다.</item>
    /// <item>응답의 레벨·정성 잔액·강화 정보는 쓰지 않는다. 건물 강화는 기획에서 뺐고 이 화면은 강화 요청을 보내지 않는다.</item>
    /// <item>시대와 함께 지내는 도깨비는 도감 카탈로그에서 읽는다(<see cref="BuildingDetailDataBuilder"/>).</item>
    /// <item>회전은 홈의 배치만 바꾼다. 서버에는 전시관 배치의 다음 송신(<see cref="ExhibitionServerSync"/>)에 실려 간다.</item>
    /// <item>닫은 뒤에 온 상세 조회는 버린다. 컴포넌트만 꺼져도 코루틴이 계속 돌므로 닫을 때 직접 멈춘다.</item>
    /// </list>
    /// </remarks>
    public sealed class BuildingDetailScreen : MonoBehaviour
    {
        /// <summary>건물의 원점(차지하는 칸의 한가운데)이 놓이는 높이. 창(셸의 바가 덮지 않는 안전 영역) 위에서부터의 비율이다. 판(44%~)보다 위다.</summary>
        public const float OriginFromTop = .34f;

        /// <summary>건물이 차지할 세로 길이. 창 높이에 대한 비율이다.</summary>
        public const float BodyHeightFraction = .22f;

        private const float MinimumFocusZoom = 1.2f;
        private const float MaximumFocusZoom = 6f;
        private const float DefaultBodyHeight = .61f;
        private const float DefaultAspect = 9f / 16f;
        private const float RevealSeconds = .15f;

        private ExhibitionHousing _housing;
        private MirrorSceneRoot _root;
        private BuildingDetailView _view;
        private Func<int, Action<ServerApiResult>, IEnumerator> _fetch;
        private bool _fetchReplaced;
        private CollectionCatalog _catalog;
        private ExhibitionBuilding _target;
        private BuildingDetail _detail;
        private bool _loading;
        // 화면을 열고 닫을 때마다 올린다. 앞선 화면의 늦은 상세 조회를 가려낸다.
        private int _session;
        private Coroutine _detailRoutine;
        private float _openedAt;

        public bool IsOpen { get; private set; }

        /// <summary>열려 있는 건물의 buildingId. 닫혀 있으면 0.</summary>
        public int BuildingId { get; private set; }

        /// <summary>상세 조회의 답을 기다리는 중인지.</summary>
        public bool Loading => _loading;

        public BuildingDetailView View => _view;

        /// <summary>하우징이 화면을 만들 때 한 번 부른다.</summary>
        /// <exception cref="ArgumentNullException">housing이나 canvas가 null인 경우.</exception>
        public void Configure(ExhibitionHousing housing, RectTransform canvas, Font font)
        {
            if (!housing) throw new ArgumentNullException(nameof(housing));
            if (!canvas) throw new ArgumentNullException(nameof(canvas));
            if (_view != null) return;
            _housing = housing;
            _root = housing.GetComponent<MirrorSceneRoot>();
            _view = new BuildingDetailView(canvas, font);
            _view.CloseClicked += Close;
            _view.MoveClicked += Move;
            _view.FlipClicked += Flip;
        }

        /// <summary>
        /// 검증용. 셸의 API 클라이언트와 도감 카탈로그 대신 쓸 것을 넣는다. fetch가 null이면 서버가 없는 것(모의 모드)으로 다룬다.
        /// </summary>
        internal void SetSource(Func<int, Action<ServerApiResult>, IEnumerator> fetch, CollectionCatalog catalog)
        {
            _fetch = fetch;
            _fetchReplaced = true;
            _catalog = catalog;
        }

        /// <summary>그 건물의 상세 화면을 연다. 이미 열려 있거나 홈의 입력이 잠겨 있으면(다른 화면이 열려 있음) 아무 일도 하지 않는다.</summary>
        /// <returns>열었으면 true.</returns>
        /// <exception cref="ArgumentNullException">building이 null인 경우.</exception>
        public bool Open(ExhibitionBuilding building)
        {
            if (!building) throw new ArgumentNullException(nameof(building));
            // 꺼져 있으면 열지 않는다. Update가 돌지 않아 화면이 투명한 채 남고, 꺼질 때의 닫기도 다시 오지 않아 잠금이 남는다.
            if (IsOpen || _view == null || building.BuildingId <= 0 || !isActiveAndEnabled || _housing.InteractionLocked) return false;

            _session++;
            IsOpen = true;
            _target = building;
            BuildingId = building.BuildingId;
            _detail = null;

            // 잠금이 선택을 해제하며 포커스도 지운다. 포커스는 그 뒤에 건다.
            _housing.SetInteractionLocked(true);
            ApplyFocus();
            if (_root) _root.SetNavigationLocked(true);

            _loading = FetchDetail();
            Render();
            _openedAt = Time.unscaledTime;
            _view.SetReveal(Application.isPlaying ? 0 : 1);
            return true;
        }

        /// <summary>상세 화면을 닫고 시점·입력 잠금·탭 줄을 되돌린다. 진행 중이던 상세 조회는 버린다.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            BuildingId = 0;
            _session++;
            _loading = false;
            if (_detailRoutine != null) StopCoroutine(_detailRoutine);
            _detailRoutine = null;

            var camera = CameraController;
            if (camera) camera.ClearFocus();
            _target = null;
            _detail = null;
            if (_housing) _housing.SetInteractionLocked(false);
            if (_root) _root.SetNavigationLocked(false);
            _view.Hide();
        }

        private ExhibitionCameraController CameraController => _housing ? _housing.GetComponent<ExhibitionCameraController>() : null;

        private bool CanEdit
        {
            get
            {
                var policy = _housing ? _housing.BehaviorPolicy : null;
                return !policy || policy.AllowLayoutEditing;
            }
        }

        /// <summary>회전 버튼. 건물을 좌우로 뒤집는다. 화면은 그대로 열어 두어 뒤집힌 모습을 바로 보게 한다.</summary>
        private void Flip()
        {
            if (!IsOpen || !_housing) return;
            _housing.TryFlipBuilding(BuildingId);
        }

        /// <summary>배치 버튼. 화면을 닫고 그 건물을 집어 옮길 자리를 고르게 한다.</summary>
        private void Move()
        {
            if (!IsOpen || !_housing) return;
            int buildingId = BuildingId;
            // 잠금이 걸려 있으면 편집을 시작할 수 없다. 먼저 닫아 잠금을 푼다.
            Close();
            _housing.BeginBuildingMove(buildingId);
        }

        /// <summary>건물이 판 위의 빈 곳에 서도록 카메라를 맞춘다. 탭 줄이 숨겨지며 화면 비율이 바뀌므로 열려 있는 동안 계속 맞춘다.</summary>
        private void ApplyFocus()
        {
            var controller = CameraController;
            if (!controller || !_target) return;
            var sceneCamera = controller.SceneCamera;
            float aspect = sceneCamera ? sceneCamera.aspect : DefaultAspect;
            // 창은 셸의 바가 덮지 않는 안전 영역 안에 있다. 비율도 그 영역 기준이라 카메라 화면 전체의 비율로 바꿔 맞춘다.
            float share = _housing ? _housing.SafeAreaHeight : 1;
            float zoom = Mathf.Clamp(ExhibitionCameraController.ZoomToFit(aspect, BodyHeight(_target), BodyHeightFraction * share),
                MinimumFocusZoom, MaximumFocusZoom);
            var origin = new Vector2(.5f, 1 - OriginFromTop);
            controller.SetFocus(_target.transform, zoom, _housing ? _housing.SafeAreaToViewport(origin) : origin);
        }

        /// <summary>터치 영역의 세로 길이. 터치 영역이 없으면 더미 건물의 값.</summary>
        private static float BodyHeight(ExhibitionBuilding building)
        {
            var hitArea = building.GetComponent<BoxCollider2D>();
            if (!hitArea) return DefaultBodyHeight;
            float height = hitArea.size.y * Mathf.Abs(building.transform.lossyScale.y);
            return height > .01f ? height : DefaultBodyHeight;
        }

        private void Render()
        {
            var catalog = _catalog ? _catalog : SharedRecords.Current?.Collection?.Catalog;
            _view.Render(BuildingDetailDataBuilder.Build(BuildingId, _target ? _target.DisplayName : null, _detail, _loading,
                catalog, WorkbenchRelicSeed.Instance, _housing.SpiritNameOf, CanEdit));
        }

        /// <summary>건물 상세를 조회한다.</summary>
        /// <returns>조회를 보냈고 아직 답이 오지 않았으면 true. 서버가 없어 보내지 않았거나 답이 그 자리에서 왔으면 false.</returns>
        private bool FetchDetail()
        {
            var fetch = _fetchReplaced ? _fetch : ServerFetch();
            if (fetch == null) return false;
            int session = _session;
            int buildingId = BuildingId;
            bool answered = false;
            IEnumerator routine = fetch(buildingId, result =>
            {
                answered = true;
                if (session != _session) return;
                _loading = false;
                _detailRoutine = null;
                // 실패하면 모의 값으로 바꾸지 않고 다시 묻지도 않는다. 획득일은 모르는 값으로 남는다.
                if (result != null && result.Success)
                {
                    try { _detail = BuildingDetail.Parse(result.Data, buildingId); }
                    catch (FormatException error) { Debug.LogWarning($"건물 상세 응답을 읽지 못했습니다. {error.Message}", this); }
                }
                if (IsOpen && _view.IsVisible) Render();
            });
            // Play가 아니면(에디터 테스트) Unity가 코루틴을 이어 돌리지 않으므로 첫 구간만 그 자리에서 돌린다.
            if (Application.isPlaying) _detailRoutine = StartCoroutine(routine);
            else routine.MoveNext();
            if (answered) _detailRoutine = null;
            return !answered;
        }

        /// <summary>셸의 API 클라이언트로 건물 상세를 묻는 조회. 서버가 없으면(모의 모드, 홈 씬만 연 경우) null.</summary>
        private static Func<int, Action<ServerApiResult>, IEnumerator> ServerFetch()
        {
            JamkkaebiApiClient client = SharedRecords.Current ? SharedRecords.Current.Api : null;
            if (client == null) return null;
            return (buildingId, completed) => client.Send("GET", "/api/buildings/" + buildingId, null, completed);
        }

        private void Update()
        {
            if (!IsOpen) return;
            // 서 있던 건물이 사라지면(씬 다시 로드 등) 화면도 닫는다.
            if (!_target || !_target.gameObject.activeInHierarchy) { Close(); return; }
            ApplyFocus();
            _view.SetReveal((Time.unscaledTime - _openedAt) / RevealSeconds);
        }

        private void OnDisable() => Close();

        private void OnDestroy()
        {
            Close();
            if (_view == null) return;
            _view.CloseClicked -= Close;
            _view.MoveClicked -= Move;
            _view.FlipClicked -= Flip;
            _view.Destroy();
        }
    }
}
