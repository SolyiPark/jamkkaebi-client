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
        // 상세 화면이 붙잡아 세운 도깨비. 붙잡은 동안은 아무도 새로 걷지 않는다(놓으면 다시 걷는다).
        private VisitObject _held;
        // 이번 걸음 동안 제자리에 두는 도깨비들. 걷던 중에 붙잡으면 그 걸음이 끝날 때까지 남은 길을 걷지 않는다.
        // 걸음 중간에 놓아도 남은 길을 한 번에 건너뛰지 않도록 그 걸음이 끝날 때까지 둔다.
        // 같은 걸음에서 놓고 다른 도깨비를 붙잡을 수 있으므로 여럿을 둔다.
        private readonly HashSet<VisitObject> _stillThisStep = new HashSet<VisitObject>();
        // 내 홈의 배회와 같은 걸음(한 칸에 여덟 걸음)과 같은 쉼 기준이다. 모두 함께 출발하므로 걷기 시작부터 지난 시간으로 걸음 리듬을 맞춘다.
        private const float WalkDuration = DokkaebiWanderPlan.SecondsPerCell;
        private const float WalkPause = DokkaebiWanderPlan.RestSeconds;
        public ExhibitionVisitSession Session { get; } = new ExhibitionVisitSession();
        public ExhibitionSurface Surface => _surface;
        public ExhibitionCameraController CameraController => _cameraController;
        public ExhibitionSelectionController SelectionController => _selectionController;
        public ExhibitionBehaviorPolicy Policy => _policy;
        public bool StageActive => _stage && _stage.activeSelf;
        public IReadOnlyDictionary<VisitObject, GameObject> Views => _views;
        /// <summary>서버 ID와 방문 표현을 잇는 대응표. 받침대 그림 묶음(배치 모드 그림)도 여기서 꺼낸다.</summary>
        public ExhibitionVisualCatalog Catalog => _catalog;
        /// <summary>상세 화면이 붙잡아 세운 도깨비. 없으면 null.</summary>
        public VisitObject Held => _held;
        public event Action Changed;
        /// <summary>방문 표현을 탭해 고르거나 고른 것이 풀렸을 때. 풀렸으면 null이다.</summary>
        public event Action<VisitObject> ObjectSelected;
        /// <summary>붙잡은 도깨비(<see cref="Hold"/>)를 눌렀을 때. 붙잡은 동안 다른 곳을 누르면 오지 않는다. 상세 화면이 손님 인사를 다시 청한다.</summary>
        public event Action<VisitObject> HeldTapped;
        /// <summary>
        /// 방문 표현을 지우기 직전. 방문을 그만두거나 다시 받거나 씬이 내려갈 때 온다. 붙잡은 도깨비를 보던 화면이 이때 닫는다.
        /// 방문이 잠가 둔 탭 이동을 되돌리기 전에 오므로, 그 화면이 잠금을 되돌린 뒤에 방문이 처음 값으로 되돌린다.
        /// </summary>
        public event Action ViewsClearing;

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
            // 붙잡은 도깨비가 있으면 새 걸음을 떼지 않는다. 걸음은 모든 도깨비를 함께 옮기므로, 붙잡은 도깨비만 빼면
            // 그 도깨비가 실제로 선 자리(걸음 중간)와 칸이 어긋나 다른 도깨비가 그 위로 걸어 들어올 수 있다.
            if (!_moving && _held == null && Time.unscaledTime >= _nextWalk && Session.Scene != null && !Session.Loading)
            {
                _starts.Clear();
                foreach (var pair in _views) _starts.Add(pair.Key, pair.Value.transform.localPosition);
                Session.Scene.Walk(_walkStep++);
                FaceDestinations();
                _moving = true; _moveStarted = Time.unscaledTime;
            }
            if (!_moving) return;
            float t = DokkaebiWanderPlan.PacedProgress(Time.unscaledTime - _moveStarted, WalkDuration, DokkaebiWanderPlan.StepSway);
            foreach (var pair in _views)
            {
                bool still = _stillThisStep.Contains(pair.Key);
                Vector3 destination = _content.InverseTransformPoint(WorldPosition(pair.Key));
                bool walking = !still && (_starts[pair.Key] - destination).sqrMagnitude > .000001f && t < 1;
                if (!still) pair.Value.transform.localPosition = Vector3.Lerp(_starts[pair.Key], destination, t);
                if (_rigs.TryGetValue(pair.Key, out var rig)) rig.SetMoving(walking);
            }
            if (t >= 1)
            {
                _moving = false; _nextWalk = Time.unscaledTime + WalkPause;
                _stillThisStep.Clear();
                if (_held != null) _stillThisStep.Add(_held);
            }
        }

        /// <summary>
        /// 도깨비를 그 자리에 붙잡아 세우고 얼굴이 보이게 돌린다. 상세 화면이 열 때 부른다. 고른 것을 풀고, 놓을 때까지 다른 것을 고르지 못한다.
        /// 그동안 그 도깨비를 누르면 <see cref="HeldTapped"/>로 알린다. 걷던 중이면 그 자리에서 멈춘다. 놓으면(<see cref="Release"/>) 지금 선 자리에서 다시 걷는다.
        /// </summary>
        /// <returns>붙잡았으면 true. 방문 중이 아니거나, 지금 그려진 도깨비가 아니거나, 이미 다른 것을 붙잡고 있으면 false.</returns>
        public bool Hold(VisitObject target)
        {
            if (!_visiting || target == null || !target.Placement.IsSpirit || _held != null || !_views.ContainsKey(target)) return false;
            _held = target;
            _stillThisStep.Add(target);
            // 잠그기 전에 풀어 둔다. 푸는 알림(null)이 붙잡은 화면을 닫는 것으로 읽히지 않게, 화면은 열린 동안의 해제를 무시한다.
            if (_selectionController) _selectionController.Clear();
            if (_rigs.TryGetValue(target, out var rig))
            {
                rig.SetMoving(false);
                // 상세 화면은 도깨비를 확대해 말을 건네므로 얼굴이 보이게 돌려 세운다(내 홈과 같다).
                rig.SetFacing(rig.Facing.TowardViewer());
            }
            return true;
        }

        /// <summary>붙잡은 도깨비를 놓는다. 붙잡은 것이 없으면 아무 일도 하지 않는다.</summary>
        public void Release()
        {
            _held = null;
            // 걸음 중이 아니면 바로 다음 걸음부터 함께 걷는다. 걸음 중이면 그 걸음이 끝날 때 풀린다.
            if (!_moving) _stillThisStep.Clear();
        }

        /// <summary>방문 표현의 뿌리. 그 표현이 지금 없으면 null.</summary>
        public Transform ViewOf(VisitObject target) =>
            target != null && _views.TryGetValue(target, out var view) && view ? view.transform : null;

        /// <summary>
        /// 도깨비의 바닥 접점에서 터치 영역 위쪽 끝까지의 월드 길이. 상세 화면이 확대 배율을 정한다. 내 홈의 도깨비와 같은 기준이다.
        /// </summary>
        /// <param name="fallback">그 표현이 지금 없거나 길이가 거의 0일 때 쓸 값.</param>
        public float BodyHeightOf(VisitObject target, float fallback)
        {
            var view = ViewOf(target);
            if (!view) return fallback;
            float height = TouchRect(target.Placement, _catalog).yMax * Mathf.Abs(view.lossyScale.y);
            return height > .01f ? height : fallback;
        }

        /// <summary>도깨비의 반응 동작을 재생한다. 리깅한 도깨비이고 애니메이터에 그 트리거가 있을 때만 재생한다.</summary>
        /// <returns>재생했으면 true.</returns>
        public bool TryPlayReaction(VisitObject target, string trigger) =>
            target != null && _rigs.TryGetValue(target, out var rig) && rig && rig.TryTrigger(trigger);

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
        /// <returns>무언가를 골랐거나 붙잡은 도깨비를 눌렀으면 true.</returns>
        public bool SelectAtTexturePoint(Vector2 texturePoint)
        {
            if (!_visiting || Session.Loading || !_stage.activeSelf) return false;
            // 상세 화면이 도깨비를 붙잡고 있는 동안에는 뒤의 전시를 고르지 않는다(내 홈의 상세 화면과 같다). 붙잡은 도깨비를 누른 것만 알린다.
            if (_held != null)
            {
                if (!TryContentPoint(texturePoint, out Vector3 heldPoint) || !Touches(_held, heldPoint)) return false;
                HeldTapped?.Invoke(_held);
                return true;
            }
            if (!_selectionController || !_selectionController.CanSelect) return false;
            if (!TryContentPoint(texturePoint, out Vector3 point)) { _selectionController.Clear(); return false; }
            VisitObject selected = null; int best = int.MinValue;
            foreach (var pair in _views)
            {
                if (!Touches(pair.Key, point)) continue;
                int order = ExhibitionDepth.OrderFor(pair.Value.transform.localPosition.y);
                if (order >= best) { best = order; selected = pair.Key; }
            }
            if (selected == null) { _selectionController.Clear(); return false; }
            return _selectionController.Select(new ExhibitionSelectionTarget(selected.Placement.Key, _views[selected].transform));
        }

        /// <summary>RT 좌표를 바닥 판 위의 전시 내용 좌표로 바꾼다. 시선이 바닥과 만나지 않으면 false.</summary>
        private bool TryContentPoint(Vector2 texturePoint, out Vector3 point)
        {
            point = default;
            var ray = _root.sceneCamera.ScreenPointToRay(texturePoint);
            var plane = new Plane(_surface.transform.forward, _surface.transform.position);
            if (!plane.Raycast(ray, out float distance)) return false;
            point = _content.InverseTransformPoint(ray.GetPoint(distance));
            return true;
        }

        /// <summary>전시 내용 좌표가 그 표현물의 터치 영역 안인지.</summary>
        private bool Touches(VisitObject target, Vector3 point)
        {
            if (!_views.TryGetValue(target, out var view) || !view) return false;
            var rect = _relicTouchRects.TryGetValue(target, out var relicRect) ? relicRect : TouchRect(target.Placement, _catalog);
            return rect.Contains((Vector2)(point - view.transform.localPosition));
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
            if (_views.Count > 0) ViewsClearing?.Invoke();
            _held = null; _stillThisStep.Clear();
            if (_selectionController) _selectionController.Clear();
            foreach (var view in _views.Values) if (view) { view.SetActive(false); Discard(view); }
            _views.Clear(); _starts.Clear(); _rigs.Clear(); _relicTouchRects.Clear(); _moving = false;
            if (_stage) _stage.SetActive(false);
        }

        // 에디터 테스트에서는 Destroy를 쓸 수 없다.
        private static void Discard(GameObject obj)
        {
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void OnDestroy()
        {
            if (_subscribedSelection) _subscribedSelection.SelectionChanged -= OnSelectionChanged;
            Leave(); _dummy?.Dispose();
        }
    }
}
