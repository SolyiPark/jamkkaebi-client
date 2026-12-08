using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈의 배치 모드. 홈 왼쪽 아래 유물/건물 배치 아이콘(<see cref="HomeHud.ArrangeRequested"/>)으로 건물·유물을,
    /// 도깨비 배치 아이콘(<see cref="HomeHud.SpiritArrangeRequested"/>)으로 도깨비를 놓는 모드로 켠다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>켜면 홈 입력을 잠가(<see cref="ExhibitionHousing.SetInteractionLocked"/>) 홈 아이콘·보물상자 아이콘·선택 표시를 걷고,
    /// 탭 이동과 셸의 바를 숨긴다. 시점 옮기기·확대는 열어 두고(<see cref="ExhibitionHousing.SetCameraOpenWhileLocked"/>) 격자선을 계속 보인다.
    /// 배치는 잠금과 무관한 하우징의 배치 모드 경로(<see cref="ExhibitionHousing.ArrangeMove"/> 등)로만 고친다.</item>
    /// <item>놓인 건물·유물을 누르면 편집을 시작한다. 편집하는 동안 다른 물건은 누를 수 없고, 동그란 메뉴의 확정·취소로 끝낸다.
    /// 편집 대상 밖(빈 바닥·다른 물건·상판 밖)을 누르면 확정으로 본다.
    /// 편집 대상을 끌면 칸 단위로 옮기고(잡은 자리를 지킨다), 다른 곳을 끌면 시점을 옮긴다.</item>
    /// <item>확정하기 전에는 그림과 바닥 표시만 움직이고 격자 모델은 그대로다. 바닥 표시는 놓을 수 있으면 파랑, 겹치거나 도깨비가 서 있으면 빨강이다.
    /// 놓을 수 없는 자리에서는 확정이 흐려진다.</item>
    /// <item>회전은 좌우 뒤집기다(서버 배치 계약). 회수는 놓인 물건을 걷어 서랍으로 돌린다. 새로 놓는 물건에는 회수가 없다.</item>
    /// <item>서랍에서 물건을 고르면 서랍이 접히고, 화면 가운데에서 가장 가까운 빈자리에 미리 놓은 뒤 시점을 그리로 옮긴다.</item>
    /// <item>유물은 서버 배치에 없는 종류라 보내지 않는다. 놓은 자리는 Play 세션 동안만 남는다.</item>
    /// <item>나가기 아이콘이나 뒤로 가기(Escape)로 나간다. 편집 중이면 뒤로 가기는 편집만 취소한다. 나가면 확정하지 않은 편집은 버린다.</item>
    /// <item>도깨비 모드(<see cref="SpiritMode"/>)는 서랍에 「도깨비」 탭 하나만 두고, 보유한 도깨비를 작업대 정령 카드(선명도 칩 없이)로 모두 보인다.
    /// 카드를 누르면 놓고(자리는 고르지 않는다: 서랍 위로 보이는 곳 가운데에서 가장 가까운 빈칸), 다시 누르면 회수한다.
    /// 놓인 도깨비의 카드에는 왼쪽 위에 확인 표시가 붙는다. 이 모드에서는 놓인 건물·유물을 눌러도 편집하지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class ArrangeMode : MonoBehaviour
    {
        public const string Title = "배치 모드";
        /// <summary>도깨비 모드의 제목.</summary>
        public const string SpiritTitle = "도깨비 배치";
        public const string NoRoom = "놓을 빈자리가 없어요";
        public const string CannotPlace = "이곳에는 놓을 수 없어요";
        public const int RelicTab = 0;
        public const int BuildingTab = 1;

        /// <summary>바닥 표시의 정렬 순서. 격자선(120) 위, 놓인 배치물(150 이상) 아래다.</summary>
        public const int FootprintOrder = 125;
        /// <summary>놓을 수 있는 자리의 바닥 표시(시안 사각형 14: #125de7, 투명도 30%).</summary>
        public static readonly Color ValidColor = new Color32(18, 93, 231, 77);
        /// <summary>놓을 수 없는 자리의 바닥 표시.</summary>
        public static readonly Color InvalidColor = new Color32(226, 64, 52, 96);
        // 동그란 메뉴 반지름(시안 px): 바닥 표시 너비의 비율과 최솟값. 건물의 고리 가운데는 바닥 가운데보다 반지름의 이만큼 위다.
        // 유물은 그려진 받침대와 유물 전체(위 끝 ~ 아래 끝)의 세로 가운데에 둔다. 키 큰 유물일수록 고리가 올라간다(2026-12-06 시안).
        private const float RingRadiusPerWidth = .64f;
        private const float RingMinimumRadius = 120;
        private const float RingLift = .3f;
        // 이보다 확대해 둘러보는 중이면 새 물건을 화면 가운데 근처에 놓는다. 그렇지 않으면 상판 한가운데 근처다
        // (기본 시점에서는 화면 가운데가 상판 위쪽 꼭짓점 근처라 그곳에 놓으면 구석이 된다).
        private const float ZoomedIn = 1.05f;

        private ExhibitionHousing _housing;
        private MirrorSceneRoot _root;
        private HomeHud _hud;
        private ArrangeModeView _view;
        private Transform _footprint;
        private Mesh _footprintMesh;
        private MeshRenderer _footprintRenderer;
        private readonly List<ArrangeModeView.Item> _items = new List<ArrangeModeView.Item>();
        private bool _subscribed;

        // 편집 상태. 놓인 물건이면 _editId가, 새 물건이면 _newItem이 있다.
        private bool _editing;
        private int _editId;
        private ExhibitionPlaceable _newItem;
        private GameObject _object;
        private Transform _visual;
        private Vector2Int _size;
        private Vector2Int _cell;
        private bool _flipped;
        private bool _dragging;
        private bool _grabbed;
        private Vector2Int _grab;
        private Vector2Int _shownCell = new Vector2Int(int.MinValue, 0);
        private Vector2Int _shownSize;
        private bool _shownValid;

        public ArrangeModeView View => _view;
        /// <summary>배치 모드가 켜져 있는지.</summary>
        public bool IsActive { get; private set; }
        /// <summary>물건 하나를 편집하는 중인지.</summary>
        public bool IsEditing => _editing;
        /// <summary>편집 중인 놓인 물건의 배치 인스턴스 ID. 새 물건이거나 편집 중이 아니면 0.</summary>
        public int EditingId => _editId;
        /// <summary>새로 놓는 중인 물건. 놓인 물건을 편집 중이거나 편집 중이 아니면 null.</summary>
        public ExhibitionPlaceable NewItem => _newItem;
        /// <summary>편집 중인 물건의 그림(놓인 물건 그대로, 새 물건은 미리 보기). 편집 중이 아니면 null.</summary>
        public GameObject EditObject => _object;
        /// <summary>확정하면 놓일 기준 칸.</summary>
        public Vector2Int EditCell => _cell;
        /// <summary>확정하면 놓일 좌우 방향.</summary>
        public bool EditFlipped => _flipped;
        /// <summary>지금 자리에 놓을 수 있는지(격자 안, 다른 배치물·도깨비와 겹치지 않음).</summary>
        public bool CanConfirm => _editing && _housing && _housing.Layout.CanPlace(_cell, _size, _editId);
        /// <summary>도깨비를 놓는 모드인지. 아니면 건물·유물을 놓는 모드다.</summary>
        public bool SpiritMode { get; private set; }
        /// <summary>서랍의 탭(<see cref="RelicTab"/> 또는 <see cref="BuildingTab"/>). 도깨비 모드에서는 늘 <see cref="RelicTab"/>(첫 탭)이다.</summary>
        public int Tab { get; private set; }
        /// <summary>바닥 표시(편집 중에만 보인다).</summary>
        public MeshRenderer Footprint => _footprintRenderer;
        public bool FootprintVisible => _footprint && _footprint.gameObject.activeSelf;

        /// <summary>하우징이 화면을 만들 때 한 번 부른다.</summary>
        /// <param name="housing">홈 하우징.</param>
        /// <param name="canvas">홈의 카메라 캔버스(화면 전체).</param>
        /// <param name="hud">유물/건물 배치 아이콘이 있는 홈 아이콘. 없으면 <see cref="Enter"/>로만 켠다.</param>
        /// <param name="art">홈 그림 묶음. 없으면 단색으로 그린다.</param>
        /// <param name="material">바닥 표시 재질. 배치물 그림과 같은 Sprite 재질을 쓴다.</param>
        /// <exception cref="ArgumentNullException">housing이나 canvas가 null인 경우.</exception>
        public void Configure(ExhibitionHousing housing, RectTransform canvas, HomeHud hud = null, HomeHudArt art = null,
            Material material = null)
        {
            if (!housing) throw new ArgumentNullException(nameof(housing));
            if (!canvas) throw new ArgumentNullException(nameof(canvas));
            if (_view != null) return;
            _housing = housing;
            _root = housing.GetComponent<MirrorSceneRoot>();
            _hud = hud;
            _view = new ArrangeModeView(canvas, art);
            _view.ExitClicked += Exit;
            _view.TabClicked += OnTabClicked;
            _view.HandleClicked += ToggleDrawer;
            _view.ItemChosen += OnItemChosen;
            _view.CancelClicked += OnCancelClicked;
            _view.ConfirmClicked += OnConfirmClicked;
            _view.RecallClicked += OnRecallClicked;
            _view.RotateClicked += Rotate;
            if (_hud)
            {
                _hud.ArrangeRequested += Enter;
                _hud.SpiritArrangeRequested += EnterSpirits;
            }
            CreateFootprint(material);
        }

        /// <summary>건물·유물 배치 모드를 켠다. 홈 아이콘을 보일 수 없는 때(다른 창이 열림 등)나 고칠 수 없는 화면, 이미 켜져 있으면 아무것도 하지 않는다.</summary>
        public void Enter() => Open(false);

        /// <summary>도깨비 배치 모드를 켠다. 켜지지 않는 조건은 <see cref="Enter"/>와 같다.</summary>
        public void EnterSpirits() => Open(true);

        private void Open(bool spirits)
        {
            if (IsActive || _view == null || !_housing || _housing.InteractionLocked || !_housing.CanArrange) return;
            if (_hud && !_hud.CanShow()) return;
            IsActive = true;
            _housing.SetInteractionLocked(true);
            _housing.SetCameraOpenWhileLocked(true);
            if (_root)
            {
                _root.SetNavigationLocked(true);
                _root.SetHideShellBars(true);
            }
            Subscribe(true);
            SpiritMode = spirits;
            Tab = RelicTab;
            _view.SetSpiritMode(spirits);
            _view.SetTab(Tab);
            _view.SetVisible(true);
            RefreshItems();
            _housing.RefreshArrangeInventory();
        }

        /// <summary>배치 모드를 끄고 잠근 것을 모두 푼다. 확정하지 않은 편집은 버린다.</summary>
        public void Exit()
        {
            if (!IsActive) return;
            Cancel();
            IsActive = false;
            SpiritMode = false;
            Subscribe(false);
            _view?.SetVisible(false);
            if (_housing)
            {
                _housing.SetCameraOpenWhileLocked(false);
                _housing.SetInteractionLocked(false);
            }
            if (_root)
            {
                _root.SetHideShellBars(false);
                _root.SetNavigationLocked(false);
            }
        }

        /// <summary>서랍의 탭을 바꾼다. 접혀 있으면 펼친다.</summary>
        public void SelectTab(int tab)
        {
            if (!IsActive) return;
            // 도깨비 모드에는 탭이 하나뿐이다.
            Tab = tab == BuildingTab && !SpiritMode ? BuildingTab : RelicTab;
            _view.SetTab(Tab);
            _view.SetDrawerOpen(true);
            RefreshItems();
        }

        /// <summary>서랍을 펼치거나 접는다.</summary>
        public void ToggleDrawer()
        {
            if (IsActive) _view.SetDrawerOpen(!_view.DrawerOpen);
        }

        /// <summary>
        /// 서랍에서 고른 물건을 새로 놓기 시작한다. 서랍을 접고, 화면 가운데에서 가장 가까운 빈자리에 미리 놓은 뒤 시점을 그리로 옮긴다.
        /// 편집 중이던 것은 취소한다.
        /// </summary>
        /// <returns>시작했으면 true. 빈자리가 없으면 안내를 띄우고 false.</returns>
        public bool Choose(string key)
        {
            if (!IsActive || !_housing.Inventory) return false;
            if (SpiritMode) return ToggleSpirit(key);
            var item = _housing.Inventory.Find(key);
            if (item == null || !(item.IsBuilding || item.IsRelic)) return false;
            Cancel();
            if (!TryFindFreeAnchor(item.Footprint, out var cell))
            {
                ShowError(NoRoom);
                return false;
            }
            _object = _housing.CreateArrangePreview(item, out _visual);
            _newItem = item;
            _editId = 0;
            BeginEdit(item.Footprint, cell, false);
            RefreshItems();
            if (_housing.CameraController) _housing.CameraController.MoveTo(FootprintCenter());
            return true;
        }

        /// <summary>
        /// 도깨비 모드에서 고른 도깨비를 놓거나 회수한다. 놓여 있지 않으면 서랍 위로 보이는 곳 가운데에서 가장 가까운 빈칸에 세우고,
        /// 놓여 있으면 걷는다. 서랍은 펼친 채 둔다.
        /// </summary>
        /// <returns>놓거나 걷었으면 true. 세울 빈칸이 없으면 안내를 띄우고 false.</returns>
        public bool ToggleSpirit(string key)
        {
            if (!IsActive || !SpiritMode || !_housing.Inventory) return false;
            var item = _housing.Inventory.Find(key);
            if (item == null || !item.IsSpirit) return false;
            bool done;
            if (_housing.IsSpiritPlaced(item.ServerId)) done = _housing.ArrangeRecallSpirit(item.ServerId);
            else
            {
                done = _housing.ArrangeAddSpirit(item, SpiritOrigin());
                if (!done) ShowError(NoRoom);
            }
            RefreshItems();
            return done;
        }

        /// <summary>
        /// 새 도깨비를 세울 기준 칸. 서랍 위로 보이는 곳(제목 아래 ~ 펼친 서랍 위)에 서는 빈칸 가운데 그곳의 가로 가운데·아래쪽 끝에서
        /// 가장 가까운 칸이다. 기본 시점에서는 상판의 앞쪽 절반이 서랍에 가리므로, 보이는 상판의 앞쪽 가장자리 근처가 된다.
        /// 보이는 빈칸이 없으면 상판 한가운데다(하우징이 그 근처 빈칸을 찾는다).
        /// </summary>
        private Vector2Int SpiritOrigin()
        {
            var surface = _housing.Surface;
            var camera = _housing.SceneCamera;
            var grid = surface.Grid.Size;
            Vector2Int best = grid / 2;
            if (!camera) return best;
            // 도깨비 몸이 서랍에 가리지 않게 발이 서랍 위에서 이만큼 떨어진 칸만 본다(시안 px).
            const float drawerMargin = 140;
            float top = _view.OpenAreaTop, bottom = _view.OpenAreaBottom - drawerMargin;
            var target = new Vector2(ArrangeModeView.DesignWidth / 2, bottom);
            float bestDistance = float.MaxValue;
            for (int x = 0; x < grid.x; x++)
                for (int y = 0; y < grid.y; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if (!_housing.Layout.CanAddWalker(cell)) continue;
                    Vector2 point = _view.ViewportToDesign(camera.WorldToViewportPoint(surface.CellWorldPosition(cell)));
                    if (point.y < top || point.y > bottom || point.x < 0 || point.x > ArrangeModeView.DesignWidth) continue;
                    float distance = (point - target).sqrMagnitude;
                    if (distance >= bestDistance) continue;
                    bestDistance = distance;
                    best = cell;
                }
            return best;
        }

        /// <summary>놓인 건물·유물의 편집을 시작한다. 편집 중이거나 도깨비 모드면 무시한다.</summary>
        /// <returns>시작했으면 true.</returns>
        public bool Edit(int placementId)
        {
            if (!IsActive || SpiritMode || _editing || !_housing.IsArrangeable(placementId)) return false;
            var placement = _housing.Layout.GetPlacement(placementId);
            var obj = _housing.PlacedObject(placementId);
            if (placement == null || !obj) return false;
            _object = obj;
            _visual = obj.transform.Find("Visual");
            _newItem = null;
            _editId = placementId;
            BeginEdit(placement.Size, placement.Cell, placement.Flipped);
            // 격자 위의 물건을 집을 때만 돌 소리를 낸다. 서랍·메뉴 버튼은 버튼 소리다(ArrangeModeView)
            SoundManager.Play(SoundEffect.HousingPickUp);
            return true;
        }

        /// <summary>
        /// 전시관을 눌렀다(끌지 않음). 편집 중이 아니면 그 자리의 건물·유물 편집을 시작한다.
        /// 편집 중에 편집 대상 밖을 누르면 확정으로 본다(놓을 수 없는 자리면 <see cref="Confirm"/>이 안내를 띄우고 편집을 이어 간다).
        /// </summary>
        public void Tap(Vector2 texturePoint)
        {
            if (!IsActive || SpiritMode) return;
            if (_editing)
            {
                if (!OnEditTarget(texturePoint, out _, out _)) Confirm();
                return;
            }
            int id = _housing.ArrangeableAt(texturePoint);
            if (id != 0) Edit(id);
        }

        /// <summary>
        /// 누른 곳이 편집 대상(그림이나 바닥 표시)이면 끌기를 시작한다. 그 밖이면 false이고, 입력은 시점 옮기기로 간다.
        /// </summary>
        public bool BeginDrag(Vector2 texturePoint)
        {
            _dragging = false;
            if (!IsActive || !_editing) return false;
            if (!OnEditTarget(texturePoint, out bool onCell, out Vector2Int cell)) return false;
            _dragging = true;
            // 잡은 칸과 기준 칸의 차이를 지켜 옮긴다. 상판 밖(그림의 위쪽)을 잡았으면 처음 상판에 닿을 때 잡는다.
            _grabbed = onCell;
            _grab = onCell ? cell - _cell : Vector2Int.zero;
            return true;
        }

        /// <summary>누른 곳이 편집 대상의 바닥 표시나 그림 위인지. onCell·cell은 누른 곳이 상판 위일 때 그 칸이다.</summary>
        private bool OnEditTarget(Vector2 texturePoint, out bool onCell, out Vector2Int cell)
        {
            onCell = _housing.Surface.TryGetCell(_housing.SceneCamera, texturePoint, out cell);
            bool onFootprint = onCell && cell.x >= _cell.x && cell.y >= _cell.y && cell.x < _cell.x + _size.x && cell.y < _cell.y + _size.y;
            return onFootprint || _housing.HitsObject(_object, texturePoint);
        }

        /// <summary>끌고 있는 편집 대상을 손가락 아래 칸으로 옮긴다. 격자 밖으로는 나가지 않는다.</summary>
        public void DragTo(Vector2 texturePoint)
        {
            if (!_dragging || !_editing) return;
            if (!_housing.Surface.TryGetCell(_housing.SceneCamera, texturePoint, out var cell)) return;
            if (!_grabbed)
            {
                _grabbed = true;
                _grab = cell - _cell;
                return;
            }
            MoveTo(cell - _grab);
        }

        public void EndDrag() => _dragging = false;

        /// <summary>편집 대상의 기준 칸을 옮긴다(미리 보기). 격자 밖이면 안쪽으로 당긴다.</summary>
        public void MoveTo(Vector2Int anchor)
        {
            if (!_editing) return;
            var grid = _housing.Surface.Grid.Size;
            anchor.x = Mathf.Clamp(anchor.x, 0, Mathf.Max(0, grid.x - _size.x));
            anchor.y = Mathf.Clamp(anchor.y, 0, Mathf.Max(0, grid.y - _size.y));
            if (anchor == _cell) return;
            _cell = anchor;
            ApplyPreview();
        }

        /// <summary>편집 대상을 좌우로 뒤집는다(미리 보기).</summary>
        public void Rotate()
        {
            if (!_editing) return;
            _flipped = !_flipped;
            ApplyPreview();
        }

        /// <summary>
        /// 편집을 확정한다. 놓인 물건은 그 자리·방향으로 옮기고, 새 물건은 놓는다. 놓을 수 없는 자리면 안내를 띄우고 편집을 이어 간다.
        /// </summary>
        /// <returns>배치를 바꿨으면 true.</returns>
        public bool Confirm()
        {
            if (!_editing) return false;
            if (!CanConfirm)
            {
                ShowError(CannotPlace);
                return false;
            }
            bool done;
            if (_newItem != null)
            {
                var item = _newItem;
                DiscardPreview();
                done = _housing.ArrangePlace(item, _cell, _flipped);
                if (!done) ShowError(CannotPlace);
            }
            else
            {
                done = _housing.ArrangeMove(_editId, _cell, _flipped);
                if (!done)
                {
                    // 놓을 수 없어 하우징이 원래 자리로 되돌렸다. 미리 보기를 다시 그려 편집을 이어 간다.
                    ShowError(CannotPlace);
                    ApplyPreview();
                    return false;
                }
            }
            EndEdit();
            RefreshItems();
            return done;
        }

        /// <summary>편집을 취소한다. 놓인 물건은 원래 자리·방향으로 돌리고, 새 물건의 미리 보기는 지운다.</summary>
        public void Cancel()
        {
            if (!_editing) return;
            bool wasNew = _newItem != null;
            if (wasNew) DiscardPreview();
            else if (_housing) _housing.RefreshArranged(_editId);
            EndEdit();
            // 새 물건은 서랍으로 돌아간다.
            if (wasNew) RefreshItems();
        }

        /// <summary>편집 중인 놓인 물건을 회수해 서랍으로 돌린다. 새 물건에는 없다.</summary>
        /// <returns>회수했으면 true.</returns>
        public bool Recall()
        {
            if (!_editing || _newItem != null) return false;
            bool recalled = _housing.ArrangeRecall(_editId);
            _object = null;
            EndEdit();
            RefreshItems();
            return recalled;
        }

        // 할 수 없는 배치를 알린다.
        private void ShowError(string message)
        {
            SoundManager.Play(SoundEffect.Error);
            _view.ShowMessage(message);
        }

        private void BeginEdit(Vector2Int size, Vector2Int cell, bool flipped)
        {
            _editing = true;
            _dragging = false;
            _size = size;
            _cell = cell;
            _flipped = flipped;
            _view.SetDrawerOpen(false);
            ApplyPreview();
        }

        private void EndEdit()
        {
            _editing = false;
            _dragging = false;
            _object = null;
            _visual = null;
            _newItem = null;
            _editId = 0;
            if (_footprint) _footprint.gameObject.SetActive(false);
            _shownCell = new Vector2Int(int.MinValue, 0);
            _view?.HideRing();
        }

        private void DiscardPreview()
        {
            if (!_object) return;
            if (Application.isPlaying) Destroy(_object);
            else DestroyImmediate(_object);
            _object = null;
        }

        /// <summary>편집 대상의 그림을 후보 자리·방향에 그리고 바닥 표시를 맞춘다.</summary>
        private void ApplyPreview()
        {
            if (!_editing || !_object) return;
            _object.transform.position = FootprintCenter();
            var building = _object.GetComponent<ExhibitionBuilding>();
            var relic = _object.GetComponent<ExhibitionRelic>();
            if (building) building.ShowFacing(_flipped);
            else if (relic) relic.ShowFacing(_flipped);
            else ExhibitionBuilding.FlipVisual(_visual, _flipped);
            RefreshFootprint();
        }

        private Vector3 FootprintCenter() => _housing.Surface.FootprintWorldPosition(_cell, _size);

        /// <summary>
        /// 이 크기를 놓을 수 있는 기준 칸 가운데 상판 한가운데에서 가장 가까운 것을 찾는다. 확대해 둘러보는 중이고 화면 가운데가
        /// 상판 위면 화면 가운데에서 잰다.
        /// </summary>
        private bool TryFindFreeAnchor(Vector2Int size, out Vector2Int best)
        {
            var grid = _housing.Surface.Grid.Size;
            Vector2 origin = (Vector2)grid / 2;
            var camera = _housing.SceneCamera;
            var view = _housing.CameraController;
            if (camera && view && view.Zoom > ZoomedIn &&
                _housing.Surface.TryGetCell(camera, new Vector2(camera.pixelWidth, camera.pixelHeight) * .5f, out var center))
                origin = center + Vector2.one * .5f;
            best = default;
            float bestDistance = float.MaxValue;
            for (int x = 0; x + size.x <= grid.x; x++)
                for (int y = 0; y + size.y <= grid.y; y++)
                {
                    var anchor = new Vector2Int(x, y);
                    if (!_housing.Layout.CanPlace(anchor, size)) continue;
                    float distance = ((Vector2)anchor + (Vector2)size / 2 - origin).sqrMagnitude;
                    if (distance >= bestDistance) continue;
                    bestDistance = distance;
                    best = anchor;
                }
            return bestDistance < float.MaxValue;
        }

        /// <summary>
        /// 물건의 시대 번호(삼국·고려·조선 = 0·1·2). 유물·도깨비는 relicId의 작업대 유물 정보로, 건물은 buildingId(시대 순서 + 1)로 정한다.
        /// 모르면 -1이다(기본 띠로 그린다).
        /// </summary>
        public static int EraOf(ExhibitionPlaceable item)
        {
            if (item == null) return -1;
            if (item.Type == ExhibitionPlaceable.BuildingType)
                return item.ServerId >= 1 && item.ServerId <= 3 ? item.ServerId - 1 : -1;
            return WorkbenchRelicSeed.Instance.TryFind(item.ServerId, out WorkbenchRelicInfo info)
                ? WorkbenchHomeView.EraIndexOf(info.EraName)
                : -1;
        }

        /// <summary>도감 카탈로그의 건물 그림(작업대 건물 카드와 같다). 셸이 없거나 모르는 번호면 null.</summary>
        private static Sprite BuildingIllustrationOf(int buildingId)
        {
            var eras = SharedRecords.Current ? SharedRecords.Current.Collection?.Catalog?.Eras : null;
            return eras != null && buildingId >= 1 && buildingId <= eras.Count ? eras[buildingId - 1]?.BuildingIllustration : null;
        }

        /// <summary>도깨비 카드의 내용. 작업대 정령 카드와 같은 값(이름·유물 이름·선명도·시대·봉인 매개체)이다.</summary>
        private SpiritCardData SpiritCardOf(ExhibitionPlaceable item)
        {
            bool known = WorkbenchRelicSeed.Instance.TryFind(item.ServerId, out WorkbenchRelicInfo info);
            return new SpiritCardData(item.ServerId, item.DisplayName, known ? info.RealName : WorkbenchText.UnknownRelic,
                _housing.SpiritClarityOf(item.ServerId), known ? info.EraName : WorkbenchText.UnknownEra,
                known ? info.SealMedium : (SealMedium?)null);
        }

        private void RefreshItems()
        {
            if (!IsActive || _view == null) return;
            if (SpiritMode)
            {
                _items.Clear();
                foreach (var item in _housing.ArrangeSpiritOptions())
                    _items.Add(new ArrangeModeView.Item(item.Key, SpiritCardOf(item), _housing.IsSpiritPlaced(item.ServerId)));
                _view.ShowItems(_items, _housing.ArrangeSpiritMessage());
                return;
            }
            bool buildings = Tab == BuildingTab;
            _items.Clear();
            foreach (var item in _housing.ArrangeOptions(buildings))
            {
                // 지금 새로 놓는 중인 물건은 서랍에서 뺀다.
                if (_newItem != null && item.Key == _newItem.Key) continue;
                if (item.IsBuilding)
                {
                    // 건물은 작업대 건물 목록과 같은 카드로, 같은 그림(도감 카탈로그의 건물 그림)을 쓴다.
                    _items.Add(new ArrangeModeView.Item(item.Key, item.DisplayName, BuildingIllustrationOf(item.ServerId), EraOf(item),
                        item.ServerId));
                    continue;
                }
                _items.Add(new ArrangeModeView.Item(item.Key, item.DisplayName, _housing.ArrangeSprite(item), EraOf(item)));
            }
            _view.ShowItems(_items, _housing.ArrangeMessage(buildings));
        }

        private void Subscribe(bool subscribe)
        {
            if (_subscribed == subscribe || !_housing) return;
            _subscribed = subscribe;
            var inventory = _housing.Inventory;
            var sync = _housing.ServerSync;
            if (subscribe)
            {
                if (inventory) inventory.Changed += RefreshItems;
                if (sync) sync.StateChanged += RefreshItems;
            }
            else
            {
                if (inventory) inventory.Changed -= RefreshItems;
                if (sync) sync.StateChanged -= RefreshItems;
            }
        }

        private void OnTabClicked(int tab)
        {
            // 고른 탭을 다시 누르면 서랍을 펼치거나 접는다.
            if (tab == Tab) ToggleDrawer();
            else SelectTab(tab);
        }

        private void OnItemChosen(string key) => Choose(key);
        private void OnCancelClicked() => Cancel();
        private void OnConfirmClicked() => Confirm();
        private void OnRecallClicked() => Recall();

        private void CreateFootprint(Material material)
        {
            var surface = _housing.Surface;
            if (!surface) return;
            _footprint = new GameObject("Arrange Footprint", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            _footprint.SetParent(surface.transform, false);
            _footprintMesh = new Mesh { name = "Arrange Footprint" };
            _footprintMesh.MarkDynamic();
            _footprint.GetComponent<MeshFilter>().sharedMesh = _footprintMesh;
            _footprintRenderer = _footprint.GetComponent<MeshRenderer>();
            if (material) _footprintRenderer.sharedMaterial = material;
            _footprintRenderer.sortingOrder = FootprintOrder;
            if (_root) MirrorSceneRoot.SetLayer(_footprint, _root.RenderLayer);
            _footprint.gameObject.SetActive(false);
        }

        /// <summary>바닥 표시를 후보 자리의 마름모로 그리고, 놓을 수 있는지에 따라 색을 바꾼다. 달라진 것이 없으면 그대로 둔다.</summary>
        private void RefreshFootprint()
        {
            if (!_footprint || !_editing) return;
            bool valid = CanConfirm;
            if (!_footprint.gameObject.activeSelf) _footprint.gameObject.SetActive(true);
            if (_shownCell == _cell && _shownSize == _size && _shownValid == valid) return;
            _shownCell = _cell; _shownSize = _size; _shownValid = valid;
            var grid = _housing.Surface.Grid;
            Vector2 a = grid.ToLocal(_cell), b = grid.ToLocal(_cell + new Vector2Int(_size.x, 0));
            Vector2 c = grid.ToLocal(_cell + _size), d = grid.ToLocal(_cell + new Vector2Int(0, _size.y));
            Color color = valid ? ValidColor : InvalidColor;
            _footprintMesh.Clear();
            _footprintMesh.vertices = new Vector3[] { a, b, c, d };
            _footprintMesh.colors = new[] { color, color, color, color };
            _footprintMesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            // 격자 축의 방향에 상관없이 보이도록 양면을 그린다.
            _footprintMesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };
            _footprintMesh.RecalculateBounds();
        }

        /// <summary>바닥 표시를 화면에 투영해 동그란 메뉴의 자리와 반지름을 잡는다.</summary>
        private void RefreshRing()
        {
            var camera = _housing.SceneCamera;
            if (!camera || !_editing) { _view.HideRing(); return; }
            var grid = _housing.Surface.Grid;
            var surface = _housing.Surface.transform;
            float left = float.MaxValue, right = float.MinValue;
            foreach (var corner in new[] { _cell, _cell + new Vector2Int(_size.x, 0), _cell + _size, _cell + new Vector2Int(0, _size.y) })
            {
                Vector2 point = _view.ViewportToDesign(camera.WorldToViewportPoint(surface.TransformPoint(grid.ToLocal(corner))));
                left = Mathf.Min(left, point.x); right = Mathf.Max(right, point.x);
            }
            Vector2 center = _view.ViewportToDesign(camera.WorldToViewportPoint(FootprintCenter()));
            float radius = Mathf.Max(RingMinimumRadius, (right - left) * RingRadiusPerWidth);
            if (EditingRelic && TryDrawnSpan(camera, out float top, out float bottom)) center.y = (top + bottom) / 2;
            else center.y -= radius * RingLift;
            _view.ShowRing(center, radius, _newItem == null, CanConfirm);
        }

        private bool EditingRelic => _newItem != null ? _newItem.IsRelic : _object && _object.GetComponent<ExhibitionRelic>();

        /// <summary>편집 대상의 그림 전체가 시안 px 판에서 차지하는 위 끝과 아래 끝(아래로 +). 그린 것이 없으면 false.</summary>
        private bool TryDrawnSpan(Camera camera, out float top, out float bottom)
        {
            top = bottom = 0;
            if (!_object) return false;
            bool any = false;
            var bounds = new Bounds();
            foreach (var part in _object.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!part.sprite || !part.enabled) continue;
                if (any) bounds.Encapsulate(part.bounds);
                else { bounds = part.bounds; any = true; }
            }
            if (!any) return false;
            top = _view.ViewportToDesign(camera.WorldToViewportPoint(new Vector3(bounds.center.x, bounds.max.y, bounds.center.z))).y;
            bottom = _view.ViewportToDesign(camera.WorldToViewportPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z))).y;
            return true;
        }

        private void Update()
        {
            if (!IsActive || _view == null) return;
            // 뒤로 가기: 옮기는 중이면 그것만 그만두고, 아니면 꾸미기를 끝낸다. 가져가서 종료 묻기 창이 함께 뜨지 않게 한다.
            if (BackKey.TryConsume())
            {
                if (_editing) Cancel();
                else Exit();
                if (!IsActive) return;
            }
            _view.Tick(Time.unscaledDeltaTime);
        }

        // 카메라가 자리를 잡은 뒤(LateUpdate) 동그란 메뉴를 바닥 표시 위로 옮긴다.
        private void LateUpdate()
        {
            if (!IsActive || !_editing) return;
            // 서버 배치를 다시 받아 편집하던 건물이 사라졌으면 편집을 끝낸다.
            if (!_object || (_newItem == null && _housing.Layout.GetPlacement(_editId) == null))
            {
                EndEdit();
                RefreshItems();
                return;
            }
            // 도깨비가 걸어 들어오거나 나가면 놓을 수 있는지가 바뀐다.
            RefreshFootprint();
            RefreshRing();
        }

        private void OnDisable() => Exit();

        private void OnDestroy()
        {
            Exit();
            if (_hud)
            {
                _hud.ArrangeRequested -= Enter;
                _hud.SpiritArrangeRequested -= EnterSpirits;
            }
            if (_view != null)
            {
                _view.ExitClicked -= Exit;
                _view.TabClicked -= OnTabClicked;
                _view.HandleClicked -= ToggleDrawer;
                _view.ItemChosen -= OnItemChosen;
                _view.CancelClicked -= OnCancelClicked;
                _view.ConfirmClicked -= OnConfirmClicked;
                _view.RecallClicked -= OnRecallClicked;
                _view.RotateClicked -= Rotate;
                _view.Destroy();
                _view = null;
            }
            if (_footprintMesh)
            {
                if (Application.isPlaying) Destroy(_footprintMesh);
                else DestroyImmediate(_footprintMesh);
            }
        }
    }
}
