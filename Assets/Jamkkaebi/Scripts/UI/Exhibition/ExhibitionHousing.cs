using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Friends;
using Jamkkaebi.Scripts.UI.Shell;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    public sealed class ExhibitionHousing : MonoBehaviour
    {
        [SerializeField] private ExhibitionSurface _surface;
        [SerializeField] private Transform _content;
        [SerializeField] private Font _font;
        [SerializeField] private Material _material;
        [SerializeField] private ExhibitionBehaviorPolicy _policy;
        [SerializeField] private ExhibitionSelectionController _selectionController;
        [Tooltip("relicId별 도깨비 표현. 친구 방문과 같은 자산을 쓴다. 비었거나 프리팹이 없는 정령은 더미 그림으로 그린다.")]
        [SerializeField] private ExhibitionVisualCatalog _visualCatalog;
        [Tooltip("홈 왼쪽 아래 아이콘 그림. 비면 반투명 판으로 그린다. 메뉴 Jamkkaebi/Home/Apply Home Design이 넣는다.")]
        [SerializeField] private HomeHudArt _hudArt;
        private MirrorSceneRoot _root;
        private ExhibitionDummyVisuals _visuals;
        private readonly Dictionary<int, GameObject> _objects = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, HousingItemDefinition> _definitions = new Dictionary<int, HousingItemDefinition>();
        // 놓인 도깨비. 키는 하우징 배치 인스턴스 ID이고 전시물의 배치 ID와 겹치지 않는다.
        private readonly Dictionary<int, DokkaebiWanderer> _wanderers = new Dictionary<int, DokkaebiWanderer>();
        // 놓인 건물. 키는 하우징 배치 인스턴스 ID다. 그림 오브젝트는 전시물과 함께 _objects에도 들어 있다.
        private readonly Dictionary<int, ExhibitionBuilding> _buildings = new Dictionary<int, ExhibitionBuilding>();
        // 놓인 유물(받침대). 키는 하우징 배치 인스턴스 ID다. 그림 오브젝트는 _objects에도 들어 있다. 서버로 보내지 않는다.
        private readonly Dictionary<int, ExhibitionRelic> _relics = new Dictionary<int, ExhibitionRelic>();
        // 놓을 때 받은 도깨비 이름. 키는 relicId다. 보유 목록을 아직 읽지 못했을 때 상세 화면이 쓴다.
        private readonly Dictionary<int, string> _spiritNames = new Dictionary<int, string>();
        private HousingItemDefinition _pendingItem;
        private ExhibitionPlaceable _pendingPlaceable;
        private int _selectedId;
        private int _draggedId;
        private bool _placing;
        private readonly Dictionary<SpriteRenderer, float> _editingAlphas = new Dictionary<SpriteRenderer, float>();
        public ExhibitionSurface Surface => _surface;
        public Camera SceneCamera => _root.sceneCamera;
        public HousingLayout Layout { get; private set; }

        /// <summary>놓인 도깨비 전부. 순서는 정하지 않는다.</summary>
        public IReadOnlyCollection<DokkaebiWanderer> Wanderers => _wanderers.Values;

        /// <summary>놓인 건물 전부. 순서는 정하지 않는다.</summary>
        public IReadOnlyCollection<ExhibitionBuilding> Buildings => _buildings.Values;
        /// <summary>놓인 유물. 서버 배치에 없는 클라이언트 전용 종류다.</summary>
        public IReadOnlyCollection<ExhibitionRelic> Relics => _relics.Values;

        public HousingRadialMenu Menu { get; private set; }

        /// <summary>놓을 수 있는 보유 객체 목록.</summary>
        public ExhibitionInventory Inventory { get; private set; }

        /// <summary>놓을 대상을 고르는 목록.</summary>
        public HousingPlacementPicker Picker { get; private set; }

        /// <summary>서버와 배치를 맞추는 컴포넌트. 서버 주소가 없으면(모의 모드) null.</summary>
        public ExhibitionServerSync ServerSync { get; private set; }

        public bool IsPlacing => _placing;

        /// <summary>홈 카메라의 시점(옮기기·확대). 손가락 제스처가 쓴다.</summary>
        public ExhibitionCameraController CameraController =>
            _cameraController ? _cameraController : _cameraController = GetComponent<ExhibitionCameraController>();
        private ExhibitionCameraController _cameraController;
        private bool _cameraOpenWhileLocked;

        /// <summary>
        /// 손가락으로 시점을 옮기거나 확대할 수 있는지. 등장 연출이 끝났고, 놓을 대상 목록이 닫혀 있고, 도깨비를 끌고 있지 않고,
        /// 입력이 잠기지 않았거나 잠근 쪽이 시점은 열어 둔 때(촬영 모드, <see cref="SetCameraOpenWhileLocked"/>)다.
        /// 상세 화면의 포커스 중에는 움직이지 않는다.
        /// </summary>
        public bool CanMoveCamera
        {
            get
            {
                var camera = CameraController;
                if (!camera || camera.HasFocus || IsPicking || IsDraggingSpirit) return false;
                if (InteractionLocked && !_cameraOpenWhileLocked) return false;
                var intro = GetComponent<ExhibitionIntro>();
                return !intro || intro.IsComplete;
            }
        }

        /// <summary>입력을 잠근 동안에도 시점 이동·확대는 열어 둘지. 촬영 모드가 켜고 끈다.</summary>
        public void SetCameraOpenWhileLocked(bool open) => _cameraOpenWhileLocked = open;
        public bool IsEditingCell => _placing || _selectedId != 0;
        /// <summary>도깨비를 끌고 있는지.</summary>
        public bool IsDraggingSpirit => _draggedId != 0;
        public bool IsPicking => Picker && Picker.IsVisible;
        /// <summary>
        /// 편집할 수 있는지. 화면 정책이 막았거나 도깨비 상세·건물 상세·가챠 창이 열려 있으면(<see cref="InteractionLocked"/>) false다.
        /// 저장된 배치의 복원은 이 값과 무관하게 한다.
        /// </summary>
        public bool CanEdit => !InteractionLocked && (!_policy || _policy.AllowLayoutEditing);

        /// <summary>도깨비 상세·건물 상세·가챠 창이 열려 있어 선택·길게 누르기·목록·끌기를 모두 받지 않는 상태인지.</summary>
        public bool InteractionLocked { get; private set; }

        /// <summary>도깨비 상세 화면. 홈의 도깨비를 탭하면 열린다.</summary>
        public DokkaebiDetailScreen DetailScreen { get; private set; }

        /// <summary>건물 상세 화면. 홈의 건물을 탭하면 열린다.</summary>
        public BuildingDetailScreen BuildingScreen { get; private set; }

        /// <summary>보물상자 아이콘과 가챠 창. 내 홈에서만 아이콘이 보인다.</summary>
        public GachaScreen Gacha { get; private set; }

        /// <summary>홈 왼쪽 아래의 도깨비 배치·유물/건물 배치·스크린샷 모드 아이콘.</summary>
        public HomeHud Hud { get; private set; }
        /// <summary>홈 촬영 모드. 홈 아이콘의 카메라로 켠다.</summary>
        public ScreenshotMode Screenshot { get; private set; }
        /// <summary>건물·유물 배치 모드. 홈 왼쪽 아래 유물/건물 배치 아이콘으로 켠다.</summary>
        public ArrangeMode Arrange { get; private set; }

        /// <summary>
        /// 셸의 상단 바·하단 탭이 덮지 않는 곳. 홈은 바 아래까지 화면 전체에 그리므로(탭 설정의 overlayBars)
        /// 배치 목록·도깨비 상세·건물 상세·가챠 창은 이 안에 둔다. 바가 덮는 높이(<see cref="MirrorSceneRoot.TopInset"/>·
        /// <see cref="MirrorSceneRoot.BottomInset"/>)가 바뀌면 따라 바뀐다. 셸 없이 열면 화면 전체다.
        /// </summary>
        public RectTransform SafeArea { get; private set; }
        public ExhibitionBehaviorPolicy BehaviorPolicy => _policy;
        public ExhibitionSelectionController SelectionController => _selectionController;
        // A catalog/inventory bridge chooses an item and then calls BeginPlacement(definition).
        public event Action PlacementRequested;
        public event Action<HousingPlacement> PlacementAdded;
        public event Action<HousingPlacement> PlacementRemoved;

        /// <summary>도깨비를 놓았을 때.</summary>
        public event Action<DokkaebiWanderer> SpiritPlaced;

        /// <summary>도깨비를 회수했을 때. 인자는 relicId.</summary>
        public event Action<int> SpiritRecalled;

        /// <summary>
        /// 도깨비 상세 화면이 열리고 닫힐 때 홈의 입력을 잠그거나 푼다. 잠그는 순간 진행 중이던 끌기는 놓지 않고 되돌리고,
        /// 선택·편집 대기·목록·길게 누르기 메뉴를 모두 닫는다. 잠긴 동안에는 끌기를 새로 시작할 수 없다.
        /// </summary>
        public void SetInteractionLocked(bool locked)
        {
            if (InteractionLocked == locked) return;
            if (locked)
            {
                // 잠근 뒤에는 편집 경로가 모두 막히므로 정리를 먼저 한다.
                CancelSpiritDrag();
                ClosePicker();
                if (Menu) ResetSelection();
                HideHoldMenu();
                if (_selectionController) _selectionController.Clear();
            }
            InteractionLocked = locked;
        }

        public void ShowHoldMenu(Vector2 texturePoint, int itemId)
        {
            if (!CanEdit) return;
            ClosePicker();
            if (_selectionController) _selectionController.Clear();
            bool floorMenu = itemId == 0;
            Menu.SetMessage(floorMenu ? "배치·취소 방향으로 밀어주세요." : "원하는 버튼 방향으로 밀어 선택하세요.");
            // 도깨비는 회전이 없어 이동·회수만 보인다. 건물의 회전은 좌우 뒤집기다.
            Menu.Show(texturePoint, floorMenu,
                floorMenu || _definitions.ContainsKey(itemId) || _buildings.ContainsKey(itemId) || _relics.ContainsKey(itemId));
        }

        public void HideHoldMenu()
        {
            if (Menu) Menu.Hide();
        }

        private void Start()
        {
            _root = GetComponent<MirrorSceneRoot>();
            if (!_selectionController) _selectionController = GetComponent<ExhibitionSelectionController>();
            if (!_selectionController) _selectionController = gameObject.AddComponent<ExhibitionSelectionController>();
            _selectionController.Configure(_policy, GetComponent<ExhibitionCameraController>());
            Layout = new HousingLayout(_surface.Grid);
            _visuals = new ExhibitionDummyVisuals(_material);
            // Keep the collider off the artwork renderer: its texture is intentionally non-readable.
            var floorInput = new GameObject("Housing Floor Input");
            _root.RegisterSpawnedObject(floorInput);
            floorInput.transform.SetParent(_surface.transform, false);
            var collider = floorInput.AddComponent<PolygonCollider2D>();
            var grid = _surface.Grid;
            collider.points = new[] { grid.ToLocal(Vector2.zero), grid.ToLocal(new Vector2(grid.Size.x, 0)),
                grid.ToLocal((Vector2)grid.Size), grid.ToLocal(new Vector2(0, grid.Size.y)) };
            // 놓을 칸을 고르거나 도깨비를 끄는 동안에만 상판에 흰 격자선을 그린다.
            gameObject.AddComponent<ExhibitionGridLines>().Configure(this, _material, _root.RenderLayer);
            // 빈 배경 클릭도 같은 루트 핸들러로 전달하며 스와이프 소유권은 셸에 남깁니다.
            var backgroundInput = new GameObject("Exhibition Selection Input", typeof(BoxCollider2D));
            _root.RegisterSpawnedObject(backgroundInput);
            backgroundInput.transform.SetParent(transform, false);
            backgroundInput.GetComponent<BoxCollider2D>().size = Vector2.one * 40;
            MirrorSceneRoot.SetLayer(backgroundInput.transform, _root.RenderLayer);
            gameObject.AddComponent<HousingSurfaceInput>().Configure(this);
            Inventory = gameObject.AddComponent<ExhibitionInventory>();
            Inventory.Changed += OnInventoryChanged;
            CreateControls();
            ResetSelection();
            // 도깨비는 처음부터 놓여 있지 않다. 플레이어가 목록에서 골라 놓는다.
            Inventory.Refresh();
            // 서버 주소가 있으면 저장된 배치를 불러오고 주기적으로 보낸다. 모의 모드에서는 Play 세션 동안만 남는다.
            var records = SharedRecords.Current;
            if (records != null && records.Api != null)
            {
                ServerSync = gameObject.AddComponent<ExhibitionServerSync>();
                ServerSync.Configure(this, records.Api, clock: records.GameClock, pending: ExhibitionPendingFile.For(records.Api));
                ServerSync.StateChanged += OnInventoryChanged;
            }
        }

        private GameObject ContentObject(string name)
        {
            var obj = new GameObject(name);
            _root.RegisterSpawnedObject(obj);
            obj.transform.SetParent(_content, false);
            obj.AddComponent<ExhibitionDepth>().Configure(_surface, obj.transform);
            return obj;
        }

        private bool TryAdd(HousingItemDefinition definition, Vector2Int cell)
        {
            if (!definition || !definition.IsValid || !Layout.TryPlace(definition.ItemId, cell, definition.Footprint, out var placement)) return false;
            var obj = ContentObject(definition.DisplayName + " " + placement.Id);
            if (definition.VisualPrefab) Instantiate(definition.VisualPrefab, obj.transform, false);
            else _visuals.ExhibitionStand(obj.transform);
            var hitArea = obj.AddComponent<BoxCollider2D>();
            hitArea.size = definition.HitSize; hitArea.offset = definition.HitOffset;
            MirrorSceneRoot.SetLayer(obj.transform, _root.RenderLayer);
            obj.transform.position = _surface.CellWorldPosition(cell);
            _objects.Add(placement.Id, obj);
            _definitions.Add(placement.Id, definition);
            UpdateFacing(placement);
            PlacementAdded?.Invoke(placement);
            return true;
        }

        /// <summary>이 건물이 전시관에 놓여 있는지.</summary>
        public bool IsBuildingPlaced(int buildingId) => FindBuilding(buildingId);

        /// <summary>이 buildingId의 놓인 건물. 없으면 null.</summary>
        public ExhibitionBuilding FindBuilding(int buildingId)
        {
            foreach (var building in _buildings.Values)
                if (building && building.BuildingId == buildingId) return building;
            return null;
        }

        /// <summary>
        /// 건물 한 채를 기준 칸(차지하는 2×2의 왼쪽 위 칸)에 놓는다. 같은 건물은 한 채만 놓을 수 있다.
        /// 차지할 칸에 다른 배치물이 있거나 도깨비가 서 있으면 놓지 못한다. 새로 놓은 건물은 기본 방향이다.
        /// </summary>
        /// <returns>편집할 수 없거나, 서버 배치를 불러오기 전이거나, 이미 놓였거나, 그 자리를 쓸 수 없으면 false이며 아무것도 만들지 않는다.</returns>
        /// <exception cref="ArgumentNullException">building이 null인 경우.</exception>
        /// <exception cref="ArgumentException">building이 건물이 아닌 경우.</exception>
        public bool TryAddBuilding(ExhibitionPlaceable building, Vector2Int cell)
        {
            RequireBuilding(building);
            return CanEdit && !BuildingsWaitForServer && AddBuilding(building, cell, false);
        }

        /// <summary>
        /// 서버 모드에서 서버 배치를 아직 불러오지 못했는지. 그동안에는 건물을 고르거나 놓지 못한다.
        /// 먼저 놓은 건물이 서버에 놓여 있던 다른 건물의 자리를 차지하면, 그 건물이 세워지지 못하고 다음 송신에서 회수로 나가기 때문이다.
        /// </summary>
        private bool BuildingsWaitForServer => ServerSync && !ServerSync.Loaded;

        /// <summary>
        /// 저장된 자리에 건물을 되살린다. 그 자리에 서 있는 도깨비는 가장 가까운 빈칸으로 비켜 세운다.
        /// 편집이 잠겨 있어도 세운다. 되살리지 못한 건물은 홈에 없는 것으로 남아 다음 송신에서 회수로 나간다.
        /// </summary>
        /// <param name="flipped">저장된 좌우 방향.</param>
        /// <returns>이미 놓였거나, 자리가 격자 밖이거나, 다른 배치물과 겹치거나, 도깨비를 비켜 세울 빈칸이 없으면 false.</returns>
        /// <exception cref="ArgumentNullException">building이 null인 경우.</exception>
        /// <exception cref="ArgumentException">building이 건물이 아닌 경우.</exception>
        public bool TryRestoreBuilding(ExhibitionPlaceable building, Vector2Int cell, bool flipped = false)
        {
            RequireBuilding(building);
            var size = building.Footprint;
            if (IsBuildingPlaced(building.ServerId) || !_surface.Grid.ContainsFootprint(cell, size)) return false;
            var cells = new List<Vector2Int>();
            for (int x = 0; x < size.x; x++)
                for (int y = 0; y < size.y; y++)
                {
                    var target = cell + new Vector2Int(x, y);
                    if (Layout.At(target) != null) return false;
                    cells.Add(target);
                }
            // 건물이 설 칸을 잠시 막아 그 위의 도깨비를 밖으로 옮긴 뒤 건물을 놓는다. 막힌 칸은 이때만 쓴다.
            Layout.SetBlockedCells(cells);
            MoveSpiritsOffBlockedCells();
            Layout.SetBlockedCells(Array.Empty<Vector2Int>());
            return AddBuilding(building, cell, flipped);
        }

        private static void RequireBuilding(ExhibitionPlaceable building)
        {
            if (building == null) throw new ArgumentNullException(nameof(building));
            if (!building.IsBuilding) throw new ArgumentException("건물만 놓을 수 있습니다: " + building.Key, nameof(building));
        }

        /// <summary>편집 가능 여부를 보지 않고 건물을 세운다.</summary>
        private bool AddBuilding(ExhibitionPlaceable building, Vector2Int cell, bool flipped)
        {
            if (IsBuildingPlaced(building.ServerId) ||
                !Layout.TryPlace(building.Key, cell, building.Footprint, out var placement)) return false;
            if (flipped) Layout.TryFlip(placement.Id);

            var obj = CreateBuildingObject(building, "", out var visual);
            obj.transform.position = _surface.FootprintWorldPosition(placement.Cell, placement.Size);

            var view = obj.AddComponent<ExhibitionBuilding>();
            view.Configure(building, placement, visual);
            _objects.Add(placement.Id, obj);
            _buildings.Add(placement.Id, view);
            PlacementAdded?.Invoke(placement);
            return true;
        }

        /// <summary>건물 그림과 터치 영역을 만든다. 격자에는 놓지 않는다(자리는 부르는 쪽이 정한다).</summary>
        private GameObject CreateBuildingObject(ExhibitionPlaceable building, string prefix, out Transform visual)
        {
            var obj = ContentObject(prefix + "Building " + building.ServerId);
            visual = new GameObject("Visual").transform;
            visual.SetParent(obj.transform, false);
            var touch = ExhibitionDummyVisuals.BuildingTouchRect;
            if (_visualCatalog && _visualCatalog.TryGet(true, building.ServerId, out var definition) && definition.Prefab)
            {
                var art = Instantiate(definition.Prefab, visual, false);
                art.transform.localScale = definition.Scale;
                art.transform.localPosition = definition.FootOffset;
                touch = definition.TouchRect;
            }
            else _visuals.Building(visual);
            var hitArea = obj.AddComponent<BoxCollider2D>();
            hitArea.size = touch.size; hitArea.offset = touch.center;
            MirrorSceneRoot.SetLayer(obj.transform, _root.RenderLayer);
            return obj;
        }

        /// <summary>이 relicId의 유물이 전시관에 놓여 있는지.</summary>
        public bool IsRelicPlaced(int relicId) => FindRelic(relicId);

        /// <summary>이 relicId의 놓인 유물. 없으면 null.</summary>
        public ExhibitionRelic FindRelic(int relicId)
        {
            foreach (var relic in _relics.Values)
                if (relic && relic.RelicId == relicId) return relic;
            return null;
        }

        /// <summary>격자 배치의 항목 ID(<see cref="ExhibitionPlaceable.Key"/>)가 유물인지. 서버로 보낼 배치에서 뺄 때 쓴다.</summary>
        public static bool IsRelicItem(string itemId) =>
            itemId != null && itemId.StartsWith(ExhibitionPlaceable.RelicType + ":", StringComparison.Ordinal);

        // 유물 그림 크기(한 칸 마름모 너비에 대한 비). 시안 HomeArrange.psd: 칸 185px에 받침대 너비 131px, 매병 71×121px.
        private const float PedestalWidth = .71f;
        private const float RelicMaxWidth = .6f;
        private const float RelicMaxHeight = .66f;
        // 칸 가운데에서 유물 밑단까지(칸 너비 비, 위로 +). 받침대 그림의 윗면 가운데가 그림 한가운데와 거의 같다.
        // 사용자가 준 배치 화면 시안(2026-12-06)에서 유물 밑단은 칸 가운데보다 칸 너비의 약 0.05 앞(화면 아래)에 놓인다.
        private const float RelicLift = -.05f;

        /// <summary>편집 가능 여부를 보지 않고 유물을 받침대에 올려 놓는다.</summary>
        private bool AddRelic(ExhibitionPlaceable relic, Vector2Int cell, bool flipped)
        {
            if (IsRelicPlaced(relic.ServerId) || !Layout.TryPlace(relic.Key, cell, relic.Footprint, out var placement)) return false;
            if (flipped) Layout.TryFlip(placement.Id);
            var obj = CreateRelicObject(relic, "", out var visual);
            obj.transform.position = _surface.FootprintWorldPosition(placement.Cell, placement.Size);
            var view = obj.AddComponent<ExhibitionRelic>();
            view.Configure(relic, placement, visual);
            _objects.Add(placement.Id, obj);
            _relics.Add(placement.Id, view);
            PlacementAdded?.Invoke(placement);
            return true;
        }

        /// <summary>
        /// 받침대와 유물 그림, 터치 영역을 만든다. 격자에는 놓지 않는다. 원점은 칸의 한가운데이고 받침대가 그 위에 가운데 맞춰 앉는다.
        /// 그림 묶음이 없으면 임시 전시대 그림으로 그린다.
        /// </summary>
        private GameObject CreateRelicObject(ExhibitionPlaceable relic, string prefix, out Transform visual)
        {
            var obj = ContentObject(prefix + "Relic " + relic.ServerId);
            visual = new GameObject("Visual").transform;
            visual.SetParent(obj.transform, false);
            var art = _hudArt ? _hudArt.Arrange : null;
            Sprite pedestal = art ? art.Pedestal : null;
            Sprite picture = art ? art.Relic(relic.ServerId) : null;
            Rect touch;
            if (pedestal || picture)
            {
                float cell = CellLocalWidth();
                float half = cell * RelicMaxWidth / 2, bottom = 0, top = cell * RelicLift;
                if (pedestal)
                {
                    var size = AddSprite(visual, "Pedestal", pedestal, new Vector2(cell * PedestalWidth, cell * 4), 0, Vector2.zero);
                    half = Mathf.Max(half, size.x / 2); bottom = -size.y / 2;
                }
                if (picture)
                {
                    // 그림마다 상자를 채우는 정도가 달라 유물별 배율을 곱한다(ArrangeModeArt.RelicScale).
                    var box = new Vector2(cell * RelicMaxWidth, cell * RelicMaxHeight) * art.RelicScale(relic.ServerId);
                    var size = AddSprite(visual, "Relic", picture, box, 1, Vector2.zero);
                    visual.Find("Relic").localPosition = new Vector3(0, cell * RelicLift + size.y / 2, 0);
                    top = cell * RelicLift + size.y;
                }
                touch = new Rect(-half, bottom, half * 2, top - bottom);
            }
            else
            {
                _visuals.ExhibitionStand(visual);
                touch = new Rect(-.18f, 0, .36f, .42f);
            }
            var hitArea = obj.AddComponent<BoxCollider2D>();
            hitArea.size = touch.size; hitArea.offset = touch.center;
            MirrorSceneRoot.SetLayer(obj.transform, _root.RenderLayer);
            return obj;
        }

        /// <summary>그림을 상자(maxSize) 안에 비율을 지켜 넣는다. 가운데가 position에 온다.</summary>
        /// <returns>그린 크기.</returns>
        private Vector2 AddSprite(Transform parent, string name, Sprite sprite, Vector2 maxSize, int order, Vector2 position)
        {
            var part = new GameObject(name, typeof(SpriteRenderer));
            part.transform.SetParent(parent, false);
            var renderer = part.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite; renderer.sortingOrder = order;
            if (_material) renderer.sharedMaterial = _material;
            Vector2 native = sprite.bounds.size;
            float scale = Mathf.Min(maxSize.x / Mathf.Max(.0001f, native.x), maxSize.y / Mathf.Max(.0001f, native.y));
            part.transform.localScale = new Vector3(scale, scale, 1);
            part.transform.localPosition = (Vector3)(position - (Vector2)sprite.bounds.center * scale);
            return native * scale;
        }

        /// <summary>격자 한 칸 마름모의 가로 너비. 배치물 그림의 좌표(내용 묶음의 로컬)로 잰다.</summary>
        private float CellLocalWidth()
        {
            var grid = _surface.Grid;
            Transform space = _content ? _content : transform;
            float min = float.MaxValue, max = float.MinValue;
            foreach (var corner in new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one })
            {
                float x = space.InverseTransformPoint(_surface.transform.TransformPoint(grid.ToLocal(corner))).x;
                min = Mathf.Min(min, x); max = Mathf.Max(max, x);
            }
            return Mathf.Max(.01f, max - min);
        }

        /// <summary>
        /// 놓인 건물의 좌우를 뒤집는다. 차지하는 칸은 그대로다. 다음 송신에서 서버에 저장된다.
        /// </summary>
        /// <remarks>
        /// 입력 잠금(<see cref="InteractionLocked"/>)은 보지 않는다. 건물 상세 화면이 잠금을 건 채로 부르기 때문이다.
        /// 화면 정책이 배치 편집을 막은 곳(친구 방문 등)에서는 뒤집지 않는다.
        /// </remarks>
        /// <returns>편집할 수 없는 화면이거나 그 건물이 놓여 있지 않으면 false.</returns>
        public bool TryFlipBuilding(int buildingId)
        {
            if (_policy && !_policy.AllowLayoutEditing) return false;
            var building = FindBuilding(buildingId);
            if (!building || !Layout.TryFlip(building.PlacementId)) return false;
            building.RefreshFacing();
            return true;
        }

        /// <summary>
        /// 놓인 건물을 집어 옮길 자리의 터치를 기다린다. 길게 눌러 "이동"을 고른 것과 같다. 건물 상세 화면의 배치 버튼이 닫은 뒤에 부른다.
        /// </summary>
        /// <returns>편집할 수 없거나 그 건물이 놓여 있지 않으면 false.</returns>
        public bool BeginBuildingMove(int buildingId)
        {
            var building = FindBuilding(buildingId);
            if (!CanEdit || !building) return false;
            ExecuteAction(building.PlacementId, HousingAction.Move);
            return _selectedId == building.PlacementId;
        }

        /// <summary>
        /// 터치한 칸을 여러 칸짜리 배치물의 기준 칸으로 바꾼다. 터치한 칸이 차지할 칸 가운데 가장 앞(화면 아래쪽) 칸이 되게 하고,
        /// 격자 밖으로 나가면 안쪽으로 당긴다. 1×1이면 터치한 칸 그대로다.
        /// </summary>
        public Vector2Int AnchorForTouch(Vector2Int touched, Vector2Int size)
        {
            var grid = _surface.Grid.Size;
            var anchor = touched - (size - Vector2Int.one);
            return new Vector2Int(Mathf.Clamp(anchor.x, 0, Mathf.Max(0, grid.x - size.x)),
                Mathf.Clamp(anchor.y, 0, Mathf.Max(0, grid.y - size.y)));
        }

        /// <summary>이 정령의 도깨비가 전시관에 놓여 있는지.</summary>
        public bool IsSpiritPlaced(int relicId) => FindWanderer(relicId);

        /// <summary>
        /// 이 정령의 도깨비 이름. 보유 목록에 있으면 그 이름(이름을 바꾼 뒤의 값)을, 없으면 놓을 때 받은 이름을 돌려준다.
        /// </summary>
        /// <returns>이름을 모르면 null.</returns>
        public string SpiritNameOf(int relicId)
        {
            string key = ExhibitionPlaceable.SpiritType + ":" + relicId;
            var owned = Inventory ? Inventory.Find(key) : null;
            string name = owned != null ? owned.DisplayName : _spiritNames.TryGetValue(relicId, out var placed) ? placed : null;
            // 이름 없이 만든 보유 객체는 식별자를 이름 자리에 둔다. 화면에 보일 이름은 아니다.
            return name == key ? null : name;
        }

        /// <summary>이 정령의 놓인 도깨비. 없으면 null.</summary>
        public DokkaebiWanderer FindWanderer(int relicId)
        {
            foreach (var wanderer in _wanderers.Values)
                if (wanderer && wanderer.RelicId == relicId) return wanderer;
            return null;
        }

        /// <summary>
        /// 도깨비 한 마리를 기준 자리에 놓는다. 같은 정령은 한 마리만 놓을 수 있다.
        /// </summary>
        /// <returns>이미 놓였거나 그 칸을 쓸 수 없으면 false이며 아무것도 만들지 않는다.</returns>
        /// <exception cref="ArgumentNullException">spirit이 null인 경우.</exception>
        /// <exception cref="ArgumentException">spirit이 도깨비가 아닌 경우.</exception>
        public bool TryAddSpirit(ExhibitionPlaceable spirit, Vector2Int cell)
        {
            if (spirit == null) throw new ArgumentNullException(nameof(spirit));
            if (!spirit.IsSpirit) throw new ArgumentException("도깨비만 놓을 수 있습니다: " + spirit.Key, nameof(spirit));
            return CanEdit && AddSpirit(spirit, cell);
        }

        /// <summary>편집 가능 여부를 보지 않고 도깨비를 세운다. 플레이어의 편집이 아니라 저장된 배치를 되살릴 때도 쓴다.</summary>
        private bool AddSpirit(ExhibitionPlaceable spirit, Vector2Int cell)
        {
            if (IsSpiritPlaced(spirit.ServerId) || !Layout.CanAddWalker(cell)) return false;

            var obj = ContentObject("Dokkaebi " + spirit.ServerId);
            var visual = new GameObject("Visual");
            visual.transform.SetParent(obj.transform, false);
            var touch = new Rect(-.12f, 0, .24f, .45f);
            if (_visualCatalog && _visualCatalog.TryGet(false, spirit.ServerId, out var definition) && definition.Prefab)
            {
                // 앞·뒤 그림을 함께 만들고 걷는 방향에 따라 바꾼다(DokkaebiWanderer).
                visual.AddComponent<DokkaebiVisualView>().Build(definition, _material);
                touch = definition.TouchRect;
            }
            else _visuals.Dokkaebi(visual.transform);
            var hitArea = obj.AddComponent<BoxCollider2D>();
            hitArea.size = touch.size; hitArea.offset = touch.center;
            MirrorSceneRoot.SetLayer(obj.transform, _root.RenderLayer);

            var wanderer = obj.AddComponent<DokkaebiWanderer>();
            if (!wanderer.Configure(Layout, _surface, cell, _policy, spirit.ServerId))
            {
                Destroy(obj);
                return false;
            }
            _wanderers.Add(wanderer.WalkerId, wanderer);
            _spiritNames[spirit.ServerId] = spirit.DisplayName;
            // 작업대 도깨비 그림처럼 선명도에 따라 흐리게(흐려짐) 또는 흐린 흑백(재봉인)으로 그린다.
            visual.AddComponent<DokkaebiClarityLook>();
            ApplySpiritClarity(wanderer);
            SpiritPlaced?.Invoke(wanderer);
            return true;
        }

        /// <summary>이 정령의 선명도. 작업대 상태를 받은 적이 없으면 선명으로 친다.</summary>
        public Clarity SpiritClarityOf(int relicId) =>
            Inventory && Inventory.TryGetSpirit(relicId, out var spirit) ? spirit.Clarity : Clarity.Clear;

        /// <summary>놓인 도깨비 하나의 모습을 그 정령의 지금 선명도에 맞춘다.</summary>
        private void ApplySpiritClarity(DokkaebiWanderer wanderer)
        {
            var look = wanderer ? wanderer.GetComponentInChildren<DokkaebiClarityLook>(true) : null;
            if (!look) return;
            // 도깨비마다 다른 스텐실 값을 써서, 겹친 다른 도깨비는 서로 가리지 않게 한다.
            look.Apply(SpiritClarityOf(wanderer.RelicId), _hudArt ? _hudArt.DokkaebiClarity : null,
                DokkaebiClarityLook.StencilFor(wanderer.WalkerId));
        }

        /// <summary>놓인 도깨비 모두의 모습을 선명도에 맞춘다. 작업대 상태를 다시 받았을 때 부른다.</summary>
        private void RefreshSpiritClarity()
        {
            foreach (var wanderer in _wanderers.Values) ApplySpiritClarity(wanderer);
        }

        /// <summary>
        /// 도깨비를 그 칸에 놓되, 쓸 수 없는 칸이면 세울 수 있는 가장 가까운 칸에 놓는다. 서버에 저장된 자리를 되살릴 때 쓴다.
        /// </summary>
        /// <remarks>
        /// 편집이 잠겨 있어도 세운다. 잠긴 동안 복원이 막히면 그 도깨비가 홈에 없는 것으로 남아 다음 송신에서 회수로 나가기 때문이다.
        /// </remarks>
        /// <returns>이미 놓였거나 세울 칸이 하나도 없으면 false.</returns>
        /// <exception cref="ArgumentNullException">spirit이 null인 경우.</exception>
        /// <exception cref="ArgumentException">spirit이 도깨비가 아닌 경우.</exception>
        public bool TryAddSpiritNear(ExhibitionPlaceable spirit, Vector2Int cell)
        {
            if (spirit == null) throw new ArgumentNullException(nameof(spirit));
            if (!spirit.IsSpirit) throw new ArgumentException("도깨비만 놓을 수 있습니다: " + spirit.Key, nameof(spirit));
            if (AddSpirit(spirit, cell)) return true;
            if (IsSpiritPlaced(spirit.ServerId)) return false;
            return TryFindNearestFreeCell(cell, 0, out var best) && AddSpirit(spirit, best);
        }

        /// <summary>
        /// 막힌 칸(되살릴 건물이 설 자리)에 서 있거나 그리로 걸어 들어가는 도깨비를 가장 가까운 빈칸으로 옮겨 세운다.
        /// 막힌 칸에서는 걷는 길을 예약할 수 없어 그대로 두면 그 자리에 갇힌다. 편집 가능 여부와 무관하게 옮긴다.
        /// </summary>
        /// <returns>옮긴 도깨비 수. 옮길 빈칸이 없는 도깨비는 그대로 둔다.</returns>
        public int MoveSpiritsOffBlockedCells()
        {
            int moved = 0;
            foreach (var wanderer in _wanderers.Values)
            {
                if (!wanderer || (!Layout.IsBlocked(wanderer.CurrentCell) && !Layout.IsBlocked(wanderer.TargetCell))) continue;
                if (TryFindNearestFreeCell(wanderer.CurrentCell, wanderer.WalkerId, out var cell) && wanderer.TryMoveAnchor(cell)) moved++;
            }
            return moved;
        }

        /// <summary>걷는 객체를 세울 수 있는 칸 가운데 기준 칸에서 가장 가까운 것을 찾는다.</summary>
        /// <param name="ignoredWalkerId">자기 자리를 옮길 때 자신이 쓰는 칸을 빈칸으로 친다.</param>
        private bool TryFindNearestFreeCell(Vector2Int origin, int ignoredWalkerId, out Vector2Int best)
        {
            var size = _surface.Grid.Size;
            bool found = false; int bestDistance = int.MaxValue; best = origin;
            for (int x = 0; x < size.x; x++)
                for (int y = 0; y < size.y; y++)
                {
                    var candidate = new Vector2Int(x, y);
                    int distance = Mathf.Abs(x - origin.x) + Mathf.Abs(y - origin.y);
                    if (distance >= bestDistance || !Layout.CanAddWalker(candidate, ignoredWalkerId)) continue;
                    found = true; bestDistance = distance; best = candidate;
                }
            return found;
        }

        private void UpdateFacing(HousingPlacement placement)
        {
            var obj = _objects[placement.Id];
            if (!_definitions[placement.Id].VisualPrefab) _visuals.SetFacing(obj.transform, placement.QuarterTurns);
            else foreach (var component in obj.GetComponentsInChildren<MonoBehaviour>(true))
                if (component is IHousingRotationView view) view.SetFacing(placement.QuarterTurns);
        }

        /// <summary>RT 좌표에서 가장 앞에 보이는 전시물 또는 도깨비의 배치 인스턴스 ID. 없으면 0.</summary>
        public int ItemAtTexturePoint(Vector2 texturePoint)
        {
            var ray = SceneCamera.ScreenPointToRay(texturePoint);
            int id = 0;
            int frontOrder = int.MinValue;
            foreach (var pair in _objects)
                if (Hits(ray, pair.Value, ref frontOrder)) id = pair.Key;
            // 같은 깊이면 도깨비가 앞이다.
            foreach (var pair in _wanderers)
                if (pair.Value && Hits(ray, pair.Value.gameObject, ref frontOrder)) id = pair.Key;
            return id;
        }

        private bool Hits(Ray ray, GameObject obj, ref int frontOrder)
        {
            if (!obj.activeInHierarchy) return false;
            var plane = new Plane(Vector3.forward, obj.transform.position);
            if (!plane.Raycast(ray, out float distance)) return false;
            var hitArea = obj.GetComponent<BoxCollider2D>();
            Vector2 local = obj.transform.InverseTransformPoint(ray.GetPoint(distance));
            var delta = local - hitArea.offset;
            if (Mathf.Abs(delta.x) > hitArea.size.x * .5f || Mathf.Abs(delta.y) > hitArea.size.y * .5f) return false;
            int order = DepthOrder(obj);
            if (order < frontOrder) return false;
            frontOrder = order;
            return true;
        }

        public void ExecuteAction(int id, HousingAction action)
        {
            if (action == HousingAction.Cancel) { ResetSelection(); return; }
            if (!CanEdit) return;
            if (_selectionController) _selectionController.Clear();
            if (action == HousingAction.Place) { RequestPlacement(); return; }
            // 다른 대상을 편집하던 중이면 먼저 끝낸다.
            if (_selectedId != 0 && _selectedId != id) ResetSelection();
            if (_wanderers.ContainsKey(id)) { ExecuteSpiritAction(id, action); return; }
            if (!_objects.ContainsKey(id)) return;
            _selectedId = id; _placing = false;
            switch (action)
            {
                case HousingAction.Move:
                    RefreshSelection("손을 떼고 이동할 빈칸을 터치하세요.");
                    break;
                case HousingAction.Recall:
                    RemoveSelected();
                    break;
                case HousingAction.Rotate:
                    // 건물의 회전은 좌우 뒤집기다. 서버가 건물의 방향을 좌우 두 가지로 가진다.
                    if (_relics.TryGetValue(id, out var relic))
                    {
                        Layout.TryFlip(id);
                        relic.RefreshFacing();
                        ResetSelection();
                        Menu.SetMessage("유물을 좌우로 뒤집었습니다.");
                        break;
                    }
                    if (_buildings.TryGetValue(id, out var flippable))
                    {
                        bool flipped = TryFlipBuilding(flippable.BuildingId);
                        ResetSelection();
                        Menu.SetMessage(flipped ? "건물을 좌우로 뒤집었습니다." : "이곳에서는 뒤집을 수 없습니다.");
                        break;
                    }
                    if (!_definitions.ContainsKey(id)) { ResetSelection(); break; }
                    if (!Layout.TryRotate(id)) { ResetSelection(); Menu.SetMessage("이곳에서는 회전할 수 없습니다."); break; }
                    var placement = Layout.GetPlacement(id);
                    UpdateFacing(placement);
                    ResetSelection();
                    Menu.SetMessage($"전시물 방향: {placement.QuarterTurns * 90}°");
                    break;
            }
        }

        private void ExecuteSpiritAction(int id, HousingAction action)
        {
            // 도깨비의 이동은 끌기다(BeginSpiritDrag). 누름 없이 부르는 이 경로로는 옮기지 않는다.
            if (action != HousingAction.Recall) return;
            _selectedId = id;
            RemoveSelected();
        }

        /// <summary>
        /// 도깨비를 집어 든다. 끄는 동안 배회를 멈추고 손가락을 따라 그린다. 자리와 예약은 놓을 때까지 그대로다.
        /// </summary>
        /// <param name="id">도깨비의 배치 인스턴스 ID.</param>
        /// <returns>편집할 수 없거나 도깨비가 아니면 false.</returns>
        public bool BeginSpiritDrag(int id, Vector2 texturePoint)
        {
            // 상세 화면이 열려 있으면 끌 수 없다. CanEdit도 같은 잠금을 보지만, 끌기는 도깨비의 정지를 건드리므로 따로 막아 둔다.
            if (InteractionLocked) return false;
            if (!CanEdit || !_wanderers.TryGetValue(id, out var wanderer) || !wanderer) return false;
            CancelSpiritDrag();
            if (_selectionController) _selectionController.Clear();
            ClosePicker();
            ResetSelection();
            HideHoldMenu();
            _draggedId = id;
            wanderer.SetPaused(true);
            DragSpiritTo(texturePoint);
            return true;
        }

        /// <summary>끌고 있는 도깨비를 RT 좌표가 가리키는 상판 위치에 그린다.</summary>
        public void DragSpiritTo(Vector2 texturePoint)
        {
            if (!_wanderers.TryGetValue(_draggedId, out var wanderer) || !wanderer) return;
            var ray = SceneCamera.ScreenPointToRay(texturePoint);
            var plane = new Plane(_surface.transform.forward, _surface.transform.position);
            if (plane.Raycast(ray, out float distance)) wanderer.SetDragPosition(ray.GetPoint(distance));
        }

        /// <summary>
        /// 끌던 도깨비를 놓는다. 손을 뗀 곳이 세울 수 있는 칸이면 그 칸이 새 기준 자리가 되고,
        /// 상판 밖이거나 막힌 칸이면 원래 걷던 자리로 돌아간다.
        /// </summary>
        /// <returns>자리를 옮겼으면 true.</returns>
        public bool EndSpiritDrag(Vector2 texturePoint)
        {
            if (!_wanderers.TryGetValue(_draggedId, out var wanderer) || !wanderer) { _draggedId = 0; return false; }
            _draggedId = 0;
            bool moved = CanEdit && _surface.TryGetCell(SceneCamera, texturePoint, out var cell) && wanderer.TryMoveAnchor(cell);
            if (!moved) wanderer.RestorePathPosition();
            wanderer.SetPaused(false);
            return moved;
        }

        /// <summary>끌기를 놓지 않고 끝낸다. 도깨비는 원래 걷던 자리로 돌아간다.</summary>
        public void CancelSpiritDrag()
        {
            if (_wanderers.TryGetValue(_draggedId, out var wanderer) && wanderer)
            {
                wanderer.RestorePathPosition();
                wanderer.SetPaused(false);
            }
            _draggedId = 0;
        }

        public void RequestPlacement()
        {
            if (!CanEdit) return;
            if (_selectionController) _selectionController.Clear();
            ResetSelection();
            if (PlacementRequested != null) PlacementRequested.Invoke();
            else if (Picker) OpenPicker();
        }

        public bool BeginPlacement(HousingItemDefinition definition)
        {
            if (!CanEdit || !definition || !definition.IsValid) return false;
            if (_selectionController) _selectionController.Clear();
            ClosePicker();
            ResetSelection();
            _pendingItem = definition;
            _placing = true;
            RefreshSelection("빈칸을 터치해 전시물을 배치하세요.");
            return true;
        }

        /// <summary>보유 객체(도깨비나 건물)를 놓을 빈칸 터치를 기다린다.</summary>
        /// <returns>편집할 수 없거나, 이미 놓인 도깨비·건물이거나, 서버 배치를 불러오기 전의 건물이면 false.</returns>
        public bool BeginPlacement(ExhibitionPlaceable placeable)
        {
            if (!CanEdit || placeable == null || IsPlaced(placeable)) return false;
            if (placeable.IsBuilding && BuildingsWaitForServer) return false;
            if (_selectionController) _selectionController.Clear();
            ClosePicker();
            ResetSelection();
            _pendingPlaceable = placeable;
            _placing = true;
            RefreshSelection(placeable.IsSpirit
                ? $"빈칸을 터치해 {placeable.DisplayName} 도깨비를 놓으세요."
                : $"빈칸을 터치해 {placeable.DisplayName} 건물을 놓으세요.");
            return true;
        }

        private bool IsPlaced(ExhibitionPlaceable placeable) =>
            placeable.IsSpirit ? IsSpiritPlaced(placeable.ServerId)
            : placeable.IsRelic ? IsRelicPlaced(placeable.ServerId)
            : IsBuildingPlaced(placeable.ServerId);

        /// <summary>
        /// 놓을 대상을 고르는 목록을 그 탭으로 연다. 홈 왼쪽 아래의 도깨비 배치·유물/건물 배치 아이콘이 부른다.
        /// 고른 뒤 빈칸을 터치해 놓는 흐름은 빈 상판을 길게 눌러 "배치"를 고른 것과 같다.
        /// </summary>
        /// <param name="tab"><see cref="SpiritTab"/> 또는 <see cref="BuildingTab"/>.</param>
        /// <returns>편집할 수 없어 열지 못했으면 false.</returns>
        public bool OpenPlacementPicker(int tab)
        {
            if (!CanEdit || !Picker) return false;
            if (_selectionController) _selectionController.Clear();
            HideHoldMenu();
            ResetSelection();
            OpenPicker(tab);
            return true;
        }

        /// <summary>놓을 대상을 고르는 목록을 띄우고 보유 목록을 다시 읽는다.</summary>
        /// <param name="tab">처음 보일 탭. 빈 상판의 "배치"는 늘 도깨비 탭으로 연다.</param>
        private void OpenPicker(int tab = SpiritTab)
        {
            Picker.SelectTab(tab);
            Picker.Show(PlacementOptions(), PickerMessage());
            Inventory.Refresh();
            // 서버 모드의 보유 건물은 전시관 응답에서 온다. 방금 받은 건물이 보이도록 목록을 열 때 새로 읽는다.
            if (ServerSync) ServerSync.RefreshOwned();
        }

        private void ClosePicker()
        {
            if (Picker) Picker.Hide();
        }

        /// <summary>고르는 목록의 도깨비 탭 번호.</summary>
        public const int SpiritTab = 0;

        /// <summary>고르는 목록의 건물 탭 번호.</summary>
        public const int BuildingTab = 1;

        /// <summary>
        /// 지금 놓을 수 있는 대상. 아직 놓지 않은 보유 도깨비와 건물이며, 목록에서는 종류별 탭으로 나뉜다.
        /// 서버 모드에서 서버 배치를 불러오기 전에는 건물이 나오지 않는다.
        /// </summary>
        public List<HousingPlacementOption> PlacementOptions()
        {
            var options = new List<HousingPlacementOption>();
            if (Inventory)
                foreach (var item in Inventory.Items)
                    // 유물은 배치 모드의 서랍에서만 놓는다.
                    if (!item.IsRelic && !IsPlaced(item) && !(item.IsBuilding && BuildingsWaitForServer))
                        options.Add(new HousingPlacementOption(item.Key, item.DisplayName, item.IsBuilding ? BuildingTab : SpiritTab));
            return options;
        }

        private string PickerMessage()
        {
            if (!Inventory) return null;
            // 안내는 지금 보이는 탭의 것이다. 도깨비 탭은 작업대 조회(Loading·Error)를, 건물 탭은 전시관 불러오기를 본다.
            bool buildings = Picker && Picker.SelectedTab == BuildingTab;
            if (buildings && BuildingsWaitForServer)
            {
                // 연결이 없으면 불러오기를 건너뛰기만 해 실패 사유가 남지 않는다. 그때 "불러오는 중"으로 남지 않게 따로 알린다.
                if (!ServerSync.Reachable) return "인터넷에 연결되면 건물 목록을 불러옵니다.";
                return ServerSync.LastError != null ? "건물 목록을 불러오지 못했습니다." : "건물 목록을 불러오는 중입니다.";
            }
            if (!buildings && Inventory.Loading) return "도깨비 목록을 불러오는 중입니다.";
            if (!buildings && Inventory.Error != null) return "도깨비 목록을 불러오지 못했습니다.";
            foreach (var item in Inventory.Items)
                if (!item.IsRelic && item.IsBuilding == buildings && !IsPlaced(item)) return null;
            return buildings ? "놓을 수 있는 건물이 없습니다." : "놓을 수 있는 도깨비가 없습니다.";
        }

        private void OnInventoryChanged()
        {
            RefreshSpiritClarity();
            if (IsPicking) Picker.Show(PlacementOptions(), PickerMessage());
        }

        private void OnPickerChosen(string key)
        {
            var placeable = Inventory ? Inventory.Find(key) : null;
            if (!BeginPlacement(placeable)) OnInventoryChanged();
        }

        public void SelectCell(Vector2Int cell)
        {
            if (!CanEdit || !_surface.Grid.Contains(cell)) return;
            if (_placing)
            {
                bool added = _pendingPlaceable == null ? TryAdd(_pendingItem, cell)
                    : _pendingPlaceable.IsSpirit ? TryAddSpirit(_pendingPlaceable, cell)
                    : TryAddBuilding(_pendingPlaceable, AnchorForTouch(cell, _pendingPlaceable.Footprint));
                if (added) ResetSelection();
                else RefreshSelection("다른 빈칸을 선택하세요.");
                return;
            }
            var item = Layout.At(cell);
            var moving = _selectedId != 0 ? Layout.GetPlacement(_selectedId) : null;
            // 옮기는 배치물이 지금 차지한 칸을 터치해도 옮길 수 있다. 여러 칸짜리를 한 칸만 밀 때 그렇게 된다.
            if (item != null && item != moving)
            {
                RefreshSelection("전시물을 꾹 눌러 편집하세요.");
            }
            else if (moving != null)
            {
                if (Layout.TryMove(_selectedId, AnchorForTouch(cell, moving.Size)))
                {
                    _objects[_selectedId].transform.position = _surface.FootprintWorldPosition(moving.Cell, moving.Size);
                    ResetSelection();
                }
                else RefreshSelection("이곳에는 이동할 수 없습니다.");
            }
        }

        public void RemoveSelected()
        {
            if (!CanEdit) return;
            if (_selectionController) _selectionController.Clear();
            if (_wanderers.TryGetValue(_selectedId, out var wanderer))
            {
                if (_draggedId == _selectedId) _draggedId = 0;
                int relicId = wanderer.RelicId;
                Layout.RemoveWalker(_selectedId);
                _wanderers.Remove(_selectedId);
                Discard(wanderer.gameObject);
                ResetSelection();
                SpiritRecalled?.Invoke(relicId);
                return;
            }
            RemovePlacedObject(_selectedId);
        }

        /// <summary>격자에 놓인 배치물(전시물·건물·유물)을 걷는다. 편집 가능 여부는 부르는 쪽이 본다.</summary>
        private void RemovePlacedObject(int id)
        {
            var removed = Layout.GetPlacement(id);
            if (!Layout.Remove(id)) return;
            Discard(_objects[id]);
            _objects.Remove(id);
            _definitions.Remove(id);
            _buildings.Remove(id);
            _relics.Remove(id);
            if (_selectedId == id) ResetSelection();
            PlacementRemoved?.Invoke(removed);
        }

        /// <summary>
        /// 배치 모드가 고칠 수 있는 화면인지(내 홈). 입력 잠금(<see cref="InteractionLocked"/>)은 보지 않는다.
        /// 배치 모드가 홈 입력을 잠근 채 이 경로로만 고치기 때문이다.
        /// </summary>
        public bool CanArrange => !_policy || _policy.AllowLayoutEditing;

        /// <summary>배치 모드로 옮기거나 회수할 수 있는 배치물(건물·유물)인지.</summary>
        public bool IsArrangeable(int placementId) => _buildings.ContainsKey(placementId) || _relics.ContainsKey(placementId);

        /// <summary>RT 좌표에서 가장 앞에 보이는 건물·유물의 배치 인스턴스 ID. 도깨비와 전시물은 보지 않는다. 없으면 0.</summary>
        public int ArrangeableAt(Vector2 texturePoint)
        {
            var ray = SceneCamera.ScreenPointToRay(texturePoint);
            int id = 0, frontOrder = int.MinValue;
            foreach (var pair in _objects)
                if (IsArrangeable(pair.Key) && Hits(ray, pair.Value, ref frontOrder)) id = pair.Key;
            return id;
        }

        /// <summary>배치물의 그림 오브젝트. 없으면 null.</summary>
        public GameObject PlacedObject(int placementId) => _objects.TryGetValue(placementId, out var obj) ? obj : null;

        /// <summary>RT 좌표가 이 오브젝트의 터치 영역 안인지.</summary>
        public bool HitsObject(GameObject obj, Vector2 texturePoint)
        {
            if (!obj || !obj.GetComponent<BoxCollider2D>()) return false;
            int frontOrder = int.MinValue;
            return Hits(SceneCamera.ScreenPointToRay(texturePoint), obj, ref frontOrder);
        }

        /// <summary>
        /// 격자에 놓지 않고 건물·유물 그림만 만든다. 배치 모드가 새 물건의 자리를 고르는 동안 미리 보인다. 다 쓰면 부르는 쪽이 지운다.
        /// </summary>
        /// <param name="visual">좌우로 뒤집을 그림의 뿌리.</param>
        /// <exception cref="ArgumentException">item이 건물이나 유물이 아닌 경우.</exception>
        public GameObject CreateArrangePreview(ExhibitionPlaceable item, out Transform visual)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            if (item.IsBuilding) return CreateBuildingObject(item, "Preview ", out visual);
            if (item.IsRelic) return CreateRelicObject(item, "Preview ", out visual);
            throw new ArgumentException("건물과 유물만 미리 볼 수 있습니다: " + item.Key, nameof(item));
        }

        /// <summary>
        /// 배치 모드의 확정: 놓인 건물·유물을 기준 칸과 방향으로 옮긴다. 입력 잠금은 보지 않는다(<see cref="CanArrange"/>).
        /// 옮기지 못하면 원래 자리와 방향으로 다시 그린다.
        /// </summary>
        /// <returns>옮겼으면 true. 자리를 쓸 수 없거나(겹침·도깨비·격자 밖) 고칠 수 없는 화면이면 false.</returns>
        public bool ArrangeMove(int placementId, Vector2Int cell, bool flipped)
        {
            if (!CanArrange || !IsArrangeable(placementId)) return false;
            var placement = Layout.GetPlacement(placementId);
            bool moved = placement.Cell == cell || Layout.TryMove(placementId, cell);
            if (moved && placement.Flipped != flipped) Layout.TryFlip(placementId);
            RefreshArranged(placementId);
            return moved;
        }

        /// <summary>놓인 건물·유물을 격자 모델의 자리와 방향대로 다시 그린다. 배치 모드가 미리 보기를 되돌릴 때 쓴다.</summary>
        public void RefreshArranged(int placementId)
        {
            var placement = Layout.GetPlacement(placementId);
            if (placement == null || !_objects.TryGetValue(placementId, out var obj)) return;
            obj.transform.position = _surface.FootprintWorldPosition(placement.Cell, placement.Size);
            if (_buildings.TryGetValue(placementId, out var building)) building.RefreshFacing();
            if (_relics.TryGetValue(placementId, out var relic)) relic.RefreshFacing();
        }

        /// <summary>배치 모드의 확정: 새 건물·유물을 기준 칸에 그 방향으로 놓는다. 입력 잠금은 보지 않는다.</summary>
        /// <returns>놓았으면 true. 이미 놓였거나, 자리를 쓸 수 없거나, 서버 배치를 불러오기 전의 건물이면 false.</returns>
        public bool ArrangePlace(ExhibitionPlaceable item, Vector2Int cell, bool flipped)
        {
            if (!CanArrange || item == null || IsPlaced(item)) return false;
            if (item.IsBuilding) return !BuildingsWaitForServer && AddBuilding(item, cell, flipped);
            return item.IsRelic && AddRelic(item, cell, flipped);
        }

        /// <summary>배치 모드의 회수: 놓인 건물·유물을 걷어 보유 목록으로 돌린다. 입력 잠금은 보지 않는다.</summary>
        public bool ArrangeRecall(int placementId)
        {
            if (!CanArrange || !IsArrangeable(placementId)) return false;
            RemovePlacedObject(placementId);
            return true;
        }

        /// <summary>
        /// 도깨비 배치 모드: 도깨비를 near에서 가장 가까운 빈칸에 세운다. 자리는 플레이어가 고르지 않는다. 입력 잠금은 보지 않는다.
        /// </summary>
        /// <returns>세웠으면 true. 이미 놓였거나, 도깨비가 아니거나, 세울 칸이 없거나, 고칠 수 없는 화면이면 false.</returns>
        public bool ArrangeAddSpirit(ExhibitionPlaceable spirit, Vector2Int near)
        {
            if (!CanArrange || spirit == null || !spirit.IsSpirit || IsSpiritPlaced(spirit.ServerId)) return false;
            var grid = _surface.Grid.Size;
            near = new Vector2Int(Mathf.Clamp(near.x, 0, grid.x - 1), Mathf.Clamp(near.y, 0, grid.y - 1));
            if (AddSpirit(spirit, near)) return true;
            return TryFindNearestFreeCell(near, 0, out var best) && AddSpirit(spirit, best);
        }

        /// <summary>도깨비 배치 모드: 이 정령의 도깨비를 걷어 보유 목록으로 돌린다. 입력 잠금은 보지 않는다.</summary>
        /// <returns>걷었으면 true. 놓여 있지 않거나 고칠 수 없는 화면이면 false.</returns>
        public bool ArrangeRecallSpirit(int relicId)
        {
            if (!CanArrange) return false;
            var wanderer = FindWanderer(relicId);
            if (!wanderer) return false;
            int id = wanderer.WalkerId;
            if (_draggedId == id) _draggedId = 0;
            Layout.RemoveWalker(id);
            _wanderers.Remove(id);
            Discard(wanderer.gameObject);
            if (_selectedId == id) ResetSelection();
            SpiritRecalled?.Invoke(relicId);
            return true;
        }

        /// <summary>도깨비 배치 모드 서랍에 보일 도깨비. 놓인 것과 놓지 않은 것을 모두 보유 목록 순서대로 돌려준다.</summary>
        public List<ExhibitionPlaceable> ArrangeSpiritOptions()
        {
            var options = new List<ExhibitionPlaceable>();
            if (!Inventory) return options;
            foreach (var item in Inventory.Items)
                if (item.IsSpirit) options.Add(item);
            return options;
        }

        /// <summary>도깨비 배치 모드 서랍의 안내(불러오는 중·실패·없음). 보일 도깨비가 있으면 null.</summary>
        public string ArrangeSpiritMessage()
        {
            if (!Inventory || ArrangeSpiritOptions().Count > 0) return null;
            if (Inventory.Loading) return "도깨비 목록을 불러오는 중입니다.";
            if (Inventory.Error != null) return "도깨비 목록을 불러오지 못했습니다.";
            return "아직 깨어난 도깨비가 없습니다.";
        }

        /// <summary>배치 모드 서랍에 보일, 아직 놓지 않은 유물이나 건물. 서버 배치를 불러오기 전에는 건물이 없다.</summary>
        public List<ExhibitionPlaceable> ArrangeOptions(bool buildings)
        {
            var options = new List<ExhibitionPlaceable>();
            if (!Inventory || (buildings && BuildingsWaitForServer)) return options;
            foreach (var item in Inventory.Items)
                if ((buildings ? item.IsBuilding : item.IsRelic) && !IsPlaced(item)) options.Add(item);
            return options;
        }

        /// <summary>배치 모드 서랍의 안내(불러오는 중·실패·없음). 보일 물건이 있으면 null.</summary>
        public string ArrangeMessage(bool buildings)
        {
            if (!Inventory) return null;
            if (buildings && BuildingsWaitForServer)
            {
                if (!ServerSync.Reachable) return "인터넷에 연결되면 건물 목록을 불러옵니다.";
                return ServerSync.LastError != null ? "건물 목록을 불러오지 못했습니다." : "건물 목록을 불러오는 중입니다.";
            }
            if (ArrangeOptions(buildings).Count > 0) return null;
            if (!buildings && Inventory.Loading) return "유물 목록을 불러오는 중입니다.";
            if (!buildings && Inventory.Error != null) return "유물 목록을 불러오지 못했습니다.";
            return buildings ? "놓을 수 있는 건물이 없습니다." : "놓을 수 있는 유물이 없습니다.";
        }

        /// <summary>서랍 카드에 그릴 그림. 유물은 유물 그림, 건물은 표현 카탈로그 프리팹의 첫 그림이다. 없으면 null.</summary>
        public Sprite ArrangeSprite(ExhibitionPlaceable item)
        {
            if (item == null) return null;
            if (item.IsRelic) return _hudArt && _hudArt.Arrange ? _hudArt.Arrange.Relic(item.ServerId) : null;
            if (!item.IsBuilding || !_visualCatalog || !_visualCatalog.TryGet(true, item.ServerId, out var definition) ||
                !definition.Prefab) return null;
            var renderer = definition.Prefab.GetComponentInChildren<SpriteRenderer>(true);
            return renderer ? renderer.sprite : null;
        }

        /// <summary>서버 모드에서 보유 건물을 다시 읽는다. 배치 모드가 서랍을 열 때 부른다.</summary>
        public void RefreshArrangeInventory()
        {
            if (Inventory) Inventory.Refresh();
            if (ServerSync) ServerSync.RefreshOwned();
        }

        // 에디터 테스트에서는 Destroy를 쓸 수 없다.
        private static void Discard(GameObject obj)
        {
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        public void ResetSelection()
        {
            _selectedId = 0; _placing = false;
            _pendingItem = null; _pendingPlaceable = null;
            RefreshSelection("전시물을 꾹 눌러 편집하세요.");
        }

        private void RefreshSelection(string message)
        {
            if (Menu) Menu.SetMessage(message);
            foreach (var pair in _editingAlphas)
            {
                if (!pair.Key) continue;
                var color = pair.Key.color; color.a = pair.Value; pair.Key.color = color;
            }
            _editingAlphas.Clear();
            GameObject selected = null;
            if (_selectedId != 0 && !_objects.TryGetValue(_selectedId, out selected) &&
                _wanderers.TryGetValue(_selectedId, out var wanderer) && wanderer) selected = wanderer.gameObject;
            if (!selected) return;
            foreach (var renderer in selected.GetComponentsInChildren<SpriteRenderer>())
            {
                var color = renderer.color; _editingAlphas.Add(renderer, color.a);
                color.a *= .6f; renderer.color = color;
            }
        }

        /// <summary>RT 좌표의 적중 결과를 화면 공용 선택 대상으로 변환합니다.</summary>
        public void SelectAtTexturePoint(Vector2 texturePoint)
        {
            // 상세 화면이 열려 있으면 배경·다른 도깨비·전시물의 탭은 아무 일도 하지 않는다.
            if (InteractionLocked) return;
            // 목록이 떠 있을 때 목록 밖을 누르면 목록만 닫는다.
            if (IsPicking) { ClosePicker(); return; }
            if (IsEditingCell || !_selectionController || !_selectionController.CanSelect) return;
            int id = ItemAtTexturePoint(texturePoint);
            if (_wanderers.TryGetValue(id, out var wanderer))
                _selectionController.Select(new ExhibitionSelectionTarget("home-npc:" + wanderer.RelicId, wanderer.transform));
            else if (_buildings.TryGetValue(id, out var building))
            {
                // 건물은 탭하면 상세 화면이 열린다. 열지 못하면(화면이 꺼져 있음) 선택만 한다.
                if (!BuildingScreen || !BuildingScreen.Open(building))
                    _selectionController.Select(new ExhibitionSelectionTarget("home-building:" + building.BuildingId, building.transform));
            }
            else if (id != 0)
                _selectionController.Select(new ExhibitionSelectionTarget("housing:" + id, _objects[id].transform));
            else _selectionController.Clear();
        }

        private int DepthOrder(GameObject obj) => ExhibitionDepth.OrderFor(_surface.transform.InverseTransformPoint(obj.transform.position).y);

        /// <summary>하우징 창 캔버스에서 1단위가 시안(1080×2400) 몇 px인지. 예전 배율이 20:9에서 내던 √5다.</summary>
        internal static readonly float HousingUnitsAtDesign = Mathf.Sqrt(5);

        private void CreateControls()
        {
            var canvas = new GameObject("Housing Controls", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            var ui = canvas.GetComponent<Canvas>();
            ui.renderMode = RenderMode.ScreenSpaceCamera; ui.worldCamera = SceneCamera;
            ui.planeDistance = 1; ui.sortingOrder = 3000;
            // 창들은 예전 배율(540×960 기준, 가로세로 반반)로 지어져 있다. 20:9(1080×2400)에서 그 배율은 √(2 × 2.5) = √5였다.
            // 그 화면의 크기는 그대로 두고, 다른 화면에서는 셸의 바와 같은 맞춤 배율을 따른다(넓은 화면에서 창이 커지지 않는다).
            DesignUI.FitDesign(canvas.GetComponent<CanvasScaler>(), HousingUnitsAtDesign);
            var screen = (RectTransform)canvas.transform;
            // 화면 위에 떠 있는 아이콘은 바 사이가 아니라 화면 전체를 기준으로 시안 자리에 둔다. 창들보다 먼저 만들어 아래에 그린다.
            Hud = gameObject.AddComponent<HomeHud>();
            Hud.Configure(this, screen, _hudArt);
            // 길게 누르기 메뉴는 누른 자리에 뜨므로 화면 전체를 쓴다.
            Menu = gameObject.AddComponent<HousingRadialMenu>();
            Menu.Configure(screen, SceneCamera, _font);
            HideHoldMenu();
            // 목록·상세·가챠 창은 셸의 바가 덮지 않는 곳에 둔다. 바가 있던 시절의 화면과 같은 자리다.
            SafeArea = UIFactory.Rect("Safe Area", screen, Vector2.zero, Vector2.one);
            ApplyInsets();
            _root.InsetsChanged += ApplyInsets;
            Picker = gameObject.AddComponent<HousingPlacementPicker>();
            Picker.Configure(SafeArea, _font, "도깨비", "건물");
            Picker.Chosen += OnPickerChosen;
            Picker.TabChanged += OnInventoryChanged;
            Picker.Cancelled += ClosePicker;
            DetailScreen = gameObject.AddComponent<DokkaebiDetailScreen>();
            DetailScreen.Configure(this, SafeArea, _font);
            BuildingScreen = gameObject.AddComponent<BuildingDetailScreen>();
            BuildingScreen.Configure(this, SafeArea, _font);
            // 도깨비 상세보다 나중에 만들어 가챠 창이 위에 그려진다. 둘이 함께 뜨는 일은 없다(서로 입력 잠금을 본다).
            Gacha = gameObject.AddComponent<GachaScreen>();
            // 상자를 여는 연출은 셸의 바 아래까지 화면 전체에 그린다(시안 HomeGacha.psd).
            Gacha.Configure(this, SafeArea, _font, Hud.View.GachaSlot, _hudArt, screen);
            // 촬영 모드는 화면 전체에 띠·셔터·결과 팝업을 그린다. 다른 창 위에 오도록 마지막에 만든다.
            Screenshot = gameObject.AddComponent<ScreenshotMode>();
            Screenshot.Configure(this, screen, Hud, _hudArt);
            // 배치 모드도 화면 전체에 제목·서랍·동그란 메뉴를 그린다. 촬영 모드와 함께 켜지는 일은 없다(서로 입력 잠금을 본다).
            Arrange = gameObject.AddComponent<ArrangeMode>();
            Arrange.Configure(this, screen, Hud, _hudArt, _material);
            MirrorSceneRoot.SetLayer(canvas.transform, _root.RenderLayer);
            // Configure may have run before Start. Register the new raycaster either way.
            _root.uiRaycasters = GetComponentsInChildren<GraphicRaycaster>(true);
            foreach (var raycaster in _root.uiRaycasters) raycaster.enabled = false;
        }

        /// <summary>안전 영역을 셸의 바가 덮지 않는 곳에 맞춘다.</summary>
        private void ApplyInsets()
        {
            if (!SafeArea) return;
            SafeArea.anchorMin = new Vector2(0, BottomInset);
            SafeArea.anchorMax = new Vector2(1, 1 - TopInset);
            SafeArea.offsetMin = Vector2.zero;
            SafeArea.offsetMax = Vector2.zero;
        }

        private float TopInset => _root ? _root.TopInset : 0;
        private float BottomInset => _root ? _root.BottomInset : 0;

        /// <summary>안전 영역이 카메라 화면에서 차지하는 높이의 비율(0~1).</summary>
        public float SafeAreaHeight => Mathf.Max(.01f, 1 - TopInset - BottomInset);

        /// <summary>
        /// 안전 영역 안의 비율 위치(왼쪽 아래 (0,0), 오른쪽 위 (1,1))를 카메라 화면 전체의 비율 위치로 바꾼다.
        /// 상세 화면이 대상을 창의 무대 자리에 맞출 때 쓴다. 바가 겹치지 않으면 그대로다.
        /// </summary>
        public Vector2 SafeAreaToViewport(Vector2 point) => new Vector2(point.x, BottomInset + point.y * SafeAreaHeight);

        private void LateUpdate()
        {
            if (!CanEdit && (IsEditingCell || IsPicking || IsDraggingSpirit))
            { CancelSpiritDrag(); ResetSelection(); HideHoldMenu(); ClosePicker(); }
            // The platform's intro animates its opacity separately from its transform.
            if (_content) _content.gameObject.SetActive(GetComponent<ExhibitionIntro>().IsComplete);
        }

        private void OnDisable()
        {
            if (_selectionController) _selectionController.Clear();
            CancelSpiritDrag();
            ClosePicker();
            if (Menu) ResetSelection();
            HideHoldMenu();
        }

        private void OnDestroy()
        {
            if (Inventory) Inventory.Changed -= OnInventoryChanged;
            if (ServerSync) ServerSync.StateChanged -= OnInventoryChanged;
            if (_root) _root.InsetsChanged -= ApplyInsets;
            if (Picker) { Picker.Chosen -= OnPickerChosen; Picker.Cancelled -= ClosePicker; Picker.TabChanged -= OnInventoryChanged; }
            _visuals?.Dispose();
        }
    }
}
