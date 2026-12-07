using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Friends
{
    /// <summary>친구 전시 조회와 방문 전용 표현물·이동·입력 잠금의 수명을 소유합니다.</summary>
    public sealed class FriendExhibitionRebuilder : MonoBehaviour
    {
        [SerializeField] private MirrorSceneRoot _root;
        [SerializeField] private GameObject _stage;
        [SerializeField] private ExhibitionSurface _surface;
        [SerializeField] private Transform _content;
        [SerializeField] private ExhibitionLayer[] _layers;
        [SerializeField] private ExhibitionVisualCatalog _catalog;
        [SerializeField] private Material _material;
        [SerializeField] private ExhibitionCameraController _cameraController;
        [SerializeField] private ExhibitionBehaviorPolicy _policy;
        [SerializeField] private ExhibitionSelectionController _selectionController;
        private ExhibitionSelectionController _subscribedSelection;
        private bool _navigationWasLocked;
        private readonly Dictionary<VisitObject, GameObject> _views = new Dictionary<VisitObject, GameObject>();
        private readonly Dictionary<VisitObject, Vector3> _starts = new Dictionary<VisitObject, Vector3>();
        private readonly Dictionary<VisitObject, DokkaebiVisualView> _rigs = new Dictionary<VisitObject, DokkaebiVisualView>();
        // 받침대의 터치 영역. 그린 그림의 크기로 정해지므로 그릴 때 적어 둔다.
        private readonly Dictionary<VisitObject, Rect> _relicTouchRects = new Dictionary<VisitObject, Rect>();
        private Coroutine _request;
        private ExhibitionDummyVisuals _dummy;
        private bool _visiting;
        private bool _moving;
        private float _moveStarted;
        private float _nextWalk;
        private int _walkStep;
        private int _requestGeneration;
        private const float WalkDuration = .85f;
        private const float WalkPause = .7f;
        public ExhibitionVisitSession Session { get; } = new ExhibitionVisitSession();
        public ExhibitionSurface Surface => _surface;
        public ExhibitionCameraController CameraController => _cameraController;
        public ExhibitionSelectionController SelectionController => _selectionController;
        public ExhibitionBehaviorPolicy Policy => _policy;
        public bool StageActive => _stage && _stage.activeSelf;
        public IReadOnlyDictionary<VisitObject, GameObject> Views => _views;
        public event Action Changed;
        public event Action<VisitObject> ObjectSelected;

        /// <summary>일회성 씬 이관에서 방문 스테이지와 공용 표시 자산을 연결합니다.</summary>
        public void Configure(MirrorSceneRoot root, GameObject stage, ExhibitionSurface surface,
            Transform content, ExhibitionLayer[] layers, ExhibitionVisualCatalog catalog, Material material)
        {
            _root = root; _stage = stage; _surface = surface; _content = content;
            _layers = layers; _catalog = catalog; _material = material;
        }

        /// <summary>이전 요청을 무효화하고 새 방문을 로드합니다. 오류일 때도 나가기 전까지 잠금을 유지합니다.</summary>
        public void Visit(string code, IExhibitionBackend backend)
        {
            if (!_cameraController) _cameraController = GetComponent<ExhibitionCameraController>();
            if (!_cameraController) _cameraController = gameObject.AddComponent<ExhibitionCameraController>();
            _cameraController.Configure(_root.sceneCamera);
            if (!_selectionController) _selectionController = GetComponent<ExhibitionSelectionController>();
            if (!_selectionController) _selectionController = gameObject.AddComponent<ExhibitionSelectionController>();
            _selectionController.Configure(_policy, _cameraController);
            if (_subscribedSelection != _selectionController)
            {
                if (_subscribedSelection) _subscribedSelection.SelectionChanged -= OnSelectionChanged;
                _subscribedSelection = _selectionController;
                _subscribedSelection.SelectionChanged += OnSelectionChanged;
            }
            _selectionController.Clear();
            if (_request != null) StopCoroutine(_request);
            if (!_visiting)
            {
                _cameraController.CaptureView();
                _navigationWasLocked = _root.NavigationLocked;
            }
            _cameraController.ResetView();
            _visiting = true; _root.SetNavigationLocked(_navigationWasLocked || !_policy || _policy.LockNavigationDuringVisit);
            int revision = Session.Begin(code);
            if (Session.Scene == null) ClearViews();
            Changed?.Invoke();
            _request = StartCoroutine(Load(code, backend, revision, ++_requestGeneration));
        }

        private IEnumerator Load(string code, IExhibitionBackend backend, int revision, int generation)
        {
            yield return backend.GetExhibition(code, snapshot =>
            {
                if (generation != _requestGeneration) return;
                if (Session.Complete(revision, snapshot, _catalog.IsKnown)) { ClearViews(); BuildViews(); }
                Changed?.Invoke();
            }, error => { if (generation != _requestGeneration) return; Session.Fail(revision, error); Changed?.Invoke(); });
            if (generation == _requestGeneration) _request = null;
        }

        private void BuildViews()
        {
            _dummy ??= new ExhibitionDummyVisuals(_material);
            _stage.SetActive(true);
            _walkStep = 0; _moving = false; _nextWalk = Time.unscaledTime + WalkPause;
            foreach (var obj in Session.Scene.Objects)
            {
                var view = new GameObject("Visit " + obj.Placement.Key);
                view.transform.SetParent(_content, false);
                view.transform.position = WorldPosition(obj);
                view.AddComponent<ExhibitionDepth>().Configure(_surface, view.transform);
                var visual = new GameObject("Visual"); visual.transform.SetParent(view.transform, false);
                if (obj.Placement.IsBuilding) BuildBuilding(obj.Placement, visual.transform);
                else if (obj.Placement.IsRelic) _relicTouchRects.Add(obj, BuildRelic(obj.Placement, visual.transform));
                else if (_catalog.TryGet(false, obj.Placement.Id, out var definition) && definition.Prefab)
                {
                    // 홈과 같은 표현을 쓴다. 앞·뒤 그림을 함께 만들고 걷는 방향에 따라 바꾼다.
                    var rig = visual.AddComponent<DokkaebiVisualView>();
                    rig.Build(definition, _material);
                    _rigs.Add(obj, rig);
                }
                else _dummy.Dokkaebi(visual.transform);
                if (obj.Unknown)
                    foreach (var renderer in visual.GetComponentsInChildren<SpriteRenderer>(true)) renderer.color = new Color(.85f, .65f, .35f);
                MirrorSceneRoot.SetLayer(view.transform, _root.gameObject.layer);
                _views.Add(obj, view);
            }
        }

        /// <summary>
        /// 건물 그림을 내 홈과 같은 방식으로 세운다. 프리팹이 있으면 그 배율·바닥 접점으로, 없으면 임시 그림으로 그리고
        /// 뒤집어 놓은 건물은 그림 뿌리를 좌우로 뒤집는다(원점이 차지하는 칸의 한가운데라 자리는 그대로다).
        /// </summary>
        private void BuildBuilding(SnapshotPlacement placement, Transform visual)
        {
            if (_catalog.TryGet(true, placement.Id, out var definition) && definition.Prefab)
            {
                var art = Instantiate(definition.Prefab, visual, false);
                art.transform.localScale = definition.Scale;
                art.transform.localPosition = definition.FootOffset;
            }
            else _dummy.Building(visual);
            if (placement.Flipped) visual.localScale = new Vector3(-1, 1, 1);
        }

        /// <summary>
        /// 받침대를 내 홈과 같은 그림(<see cref="ExhibitionRelicVisual"/>)으로 세운다. 카탈로그에 그림 묶음이 없으면 임시 전시대로 그린다.
        /// 뒤집어 놓은 받침대는 그림 뿌리를 좌우로 뒤집는다.
        /// </summary>
        /// <returns>터치 영역(원점 기준). 뒤집었으면 좌우를 뒤집은 영역이다.</returns>
        private Rect BuildRelic(SnapshotPlacement placement, Transform visual)
        {
            var drawn = ExhibitionRelicVisual.Build(visual, _catalog ? _catalog.PedestalArt : null, placement.Id,
                ExhibitionRelicVisual.CellWidth(_surface, _content), _material);
            if (!drawn.HasValue) _dummy.ExhibitionStand(visual);
            var rect = drawn ?? ExhibitionRelicVisual.StandTouchRect;
            if (!placement.Flipped) return rect;
            visual.localScale = new Vector3(-1, 1, 1);
            return new Rect(-rect.xMax, rect.y, rect.width, rect.height);
        }

        /// <summary>방문 객체가 서는 자리. 건물은 차지하는 칸의 한가운데, 도깨비와 받침대는 지금 선 칸의 가운데다.</summary>
        private Vector3 WorldPosition(VisitObject obj) => obj.Placement.IsBuilding
            ? _surface.FootprintWorldPosition(obj.Cell, obj.Placement.Size)
            : _surface.CellWorldPosition(obj.Cell);

        /// <summary>
        /// 방문 객체의 터치 영역(그 객체의 원점 기준). 건물은 내 홈과 같은 영역을 쓰고 뒤집어 놓았으면 좌우를 뒤집는다.
        /// </summary>
        /// <param name="catalog">표현 카탈로그. 없으면 기본 영역을 쓴다.</param>
        public static Rect TouchRect(SnapshotPlacement placement, ExhibitionVisualCatalog catalog)
        {
            ExhibitionVisualDefinition definition = null;
            bool listed = catalog && catalog.TryGet(placement.IsBuilding, placement.Id, out definition);
            if (!placement.IsBuilding) return listed ? definition.TouchRect : new Rect(-.18f, 0, .36f, .48f);
            var rect = listed && definition.Prefab ? definition.TouchRect : ExhibitionDummyVisuals.BuildingTouchRect;
            return placement.Flipped ? new Rect(-rect.xMax, rect.y, rect.width, rect.height) : rect;
        }

        private void LateUpdate()
        {
            if (!_visiting || !_stage.activeSelf) return;
            UpdateMovement();
            _cameraController.Apply();
            foreach (var layer in _layers) layer.Apply(100, 0, _root.sceneCamera);
        }

        private void UpdateMovement()
        {
            if (_policy && !_policy.EnableAmbientMovement)
            {
                _moveStarted += Time.unscaledDeltaTime; _nextWalk += Time.unscaledDeltaTime;
                foreach (var rig in _rigs.Values) rig.SetMoving(false);
                return;
            }
            if (!_moving && Time.unscaledTime >= _nextWalk && Session.Scene != null && !Session.Loading)
            {
                _starts.Clear();
                foreach (var pair in _views) _starts.Add(pair.Key, pair.Value.transform.localPosition);
                Session.Scene.Walk(_walkStep++);
                FaceDestinations();
                _moving = true; _moveStarted = Time.unscaledTime;
            }
            if (!_moving) return;
            float t = Mathf.Clamp01((Time.unscaledTime - _moveStarted) / WalkDuration);
            foreach (var pair in _views)
            {
                Vector3 destination = _content.InverseTransformPoint(WorldPosition(pair.Key));
                bool walking = (_starts[pair.Key] - destination).sqrMagnitude > .000001f && t < 1;
                pair.Value.transform.localPosition = Vector3.Lerp(_starts[pair.Key], destination, t);
                if (_rigs.TryGetValue(pair.Key, out var rig)) rig.SetMoving(walking);
            }
            if (t >= 1) { _moving = false; _nextWalk = Time.unscaledTime + WalkPause; }
        }

        /// <summary>이번 걸음의 출발점에서 목적 칸으로 향하도록 리깅 도깨비를 돌려 세웁니다. 제자리면 방향을 유지합니다.</summary>
        private void FaceDestinations()
        {
            foreach (var pair in _rigs)
            {
                if (!_starts.TryGetValue(pair.Key, out var start)) continue;
                Vector3 destination = _content.InverseTransformPoint(_surface.CellWorldPosition(pair.Key.Cell));
                // 콘텐츠 로컬 이동량을 플랫폼 로컬로 옮겨 잰다. 홈의 도깨비와 같은 기준이다.
                var delta = _surface.transform.InverseTransformVector(_content.TransformVector(destination - start));
                pair.Value.SetFacing(DokkaebiFacing.FromStep(delta, pair.Value.Facing));
            }
        }

        /// <summary>이미 RT 픽셀로 변환된 좌표로 앞쪽 표현물을 선택합니다.</summary>
        public bool SelectAtTexturePoint(Vector2 texturePoint)
        {
            if (!_visiting || Session.Loading || !_stage.activeSelf || !_selectionController || !_selectionController.CanSelect) return false;
            var ray = _root.sceneCamera.ScreenPointToRay(texturePoint);
            var plane = new Plane(_surface.transform.forward, _surface.transform.position);
            if (!plane.Raycast(ray, out float distance)) { _selectionController.Clear(); return false; }
            Vector3 point = _content.InverseTransformPoint(ray.GetPoint(distance));
            VisitObject selected = null; int best = int.MinValue;
            foreach (var pair in _views)
            {
                var rect = _relicTouchRects.TryGetValue(pair.Key, out var relicRect) ? relicRect : TouchRect(pair.Key.Placement, _catalog);
                if (!rect.Contains((Vector2)(point - pair.Value.transform.localPosition))) continue;
                int order = ExhibitionDepth.OrderFor(pair.Value.transform.localPosition.y);
                if (order >= best) { best = order; selected = pair.Key; }
            }
            if (selected == null) { _selectionController.Clear(); return false; }
            return _selectionController.Select(new ExhibitionSelectionTarget(selected.Placement.Key, _views[selected].transform));
        }

        private void OnSelectionChanged(ExhibitionSelectionTarget target)
        {
            VisitObject selected = null;
            if (target != null)
                foreach (var pair in _views)
                    if (pair.Value && pair.Value.transform == target.Root) { selected = pair.Key; break; }
            ObjectSelected?.Invoke(selected);
        }

        /// <summary>진행 중인 응답을 무효화하고 방문 객체·카메라·입력을 복원합니다.</summary>
        public void Leave()
        {
            ++_requestGeneration;
            if (_request != null) StopCoroutine(_request);
            _request = null; Session.Leave();
            ClearViews();
            if (_root)
            {
                if (_visiting) _root.SetNavigationLocked(_navigationWasLocked);
                if (_visiting && _root.sceneCamera)
                { _cameraController.RestoreView(); }
            }
            _visiting = false;
        }

        private void ClearViews()
        {
            if (_selectionController) _selectionController.Clear();
            foreach (var view in _views.Values) if (view) { view.SetActive(false); Destroy(view); }
            _views.Clear(); _starts.Clear(); _rigs.Clear(); _relicTouchRects.Clear(); _moving = false;
            if (_stage) _stage.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_subscribedSelection) _subscribedSelection.SelectionChanged -= OnSelectionChanged;
            Leave(); _dummy?.Dispose();
        }
    }
}
