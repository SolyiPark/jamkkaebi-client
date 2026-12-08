using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 홈의 건물·유물 배치 모드: 켜고 끄기, 서랍의 탭과 카드, 새 물건 놓기, 놓인 물건 옮기기·뒤집기·회수, 확정 전 미리 보기와
    /// 놓을 수 없는 자리, 서버가 아는 유물만 받침대로 보내는 것, 서버 배치의 받침대 복원을 확인한다.
    /// </summary>
    public sealed class ArrangeModeTests
    {
        private GameObject _root;
        private ExhibitionGrid _grid;
        private ExhibitionSurface _surface;
        private ExhibitionHousing _housing;
        private Camera _camera;

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private static ExhibitionPlaceable Building(int id) =>
            new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, id, "건물 " + id);

        private static ExhibitionPlaceable Relic(int relicId) => ExhibitionInventory.RelicOf(relicId, "유물 " + relicId);

        private static ExhibitionPlaceable Spirit(int relicId) =>
            new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, relicId, "도깨비 " + relicId);

        private ArrangeMode Mode => _housing.Arrange;

        [SetUp]
        public void SetUp()
        {
            _grid = ScriptableObject.CreateInstance<ExhibitionGrid>();
            _root = new GameObject("Home");
            var cameraObject = new GameObject("Camera"); cameraObject.transform.SetParent(_root.transform, false);
            cameraObject.transform.localPosition = new Vector3(0, 0, -10);
            _camera = cameraObject.AddComponent<Camera>();
            _camera.orthographic = true; _camera.orthographicSize = 5;
            _root.AddComponent<MirrorSceneRoot>().sceneCamera = _camera;
            _root.AddComponent<ExhibitionCameraController>().Configure(_camera);

            var surfaceObject = new GameObject("Surface"); surfaceObject.transform.SetParent(_root.transform, false);
            _surface = surfaceObject.AddComponent<ExhibitionSurface>();
            SetField(_surface, "_grid", _grid);
            var content = new GameObject("Content"); content.transform.SetParent(surfaceObject.transform, false);

            _housing = _root.AddComponent<ExhibitionHousing>();
            SetField(_housing, "_surface", _surface);
            SetField(_housing, "_content", content.transform);
            // 편집 모드에서는 Unity가 Start를 부르지 않는다.
            typeof(ExhibitionHousing).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_housing, null);
            _housing.Inventory.Set(new[] { Relic(5), Relic(9), Building(1), Building(2), Spirit(5) });
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_grid);
        }

        private Vector2 PointOf(Vector3 world) => _camera.WorldToScreenPoint(world);
        private Vector2 CellPoint(Vector2Int cell) => PointOf(_surface.CellWorldPosition(cell));

        private void LateUpdateMode() =>
            typeof(ArrangeMode).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Mode, null);

        private int PlaceBuilding(int id, Vector2Int cell)
        {
            Assert.That(_housing.ArrangePlace(Building(id), cell, false), Is.True);
            return _housing.FindBuilding(id).PlacementId;
        }

        private IEnumerable<string> CardNames() => Mode.View.CardNames.Select(name => name.text);

        // ---------- 켜고 끄기 ----------

        [Test]
        public void PlacementIconEntersArrangeModeAndLocksTheHome()
        {
            _housing.Hud.View.BuildingButton.onClick.Invoke();

            Assert.That(Mode.IsActive, Is.True);
            Assert.That(_housing.InteractionLocked, Is.True);
            Assert.That(_housing.Hud.CanShow(), Is.False, "홈 아이콘을 걷는다");
            Assert.That(_housing.CanMoveCamera, Is.True, "시점 옮기기·확대는 열어 둔다");
            Assert.That(Mode.View.Visible, Is.True);
            Assert.That(Mode.View.Title.text, Is.EqualTo(ArrangeMode.Title));
            Assert.That(Mode.View.DrawerOpen, Is.False, "서랍은 접힌 채 시작한다(바로 올라오지 않는다)");
            Assert.That(Mode.View.DrawerProgress, Is.Zero);
            Assert.That(Mode.Tab, Is.EqualTo(ArrangeMode.RelicTab));
            var lines = _housing.GetComponent<ExhibitionGridLines>();
            lines.Refresh();
            Assert.That(lines.IsVisible, Is.True, "배치 모드에서는 격자선을 보인다");
        }

        [Test]
        public void ExitButtonUnlocksAndDropsTheUnconfirmedItem()
        {
            Mode.Enter();
            Assert.That(Mode.Choose("RELIC:5"), Is.True);
            GameObject preview = Mode.EditObject;

            Mode.View.ExitButton.onClick.Invoke();

            Assert.That(Mode.IsActive, Is.False);
            Assert.That(_housing.InteractionLocked, Is.False);
            Assert.That(_housing.Hud.CanShow(), Is.True);
            Assert.That(Mode.View.Visible, Is.False);
            Assert.That(preview == null, Is.True, "미리 보기를 지운다");
            Assert.That(_housing.Layout.Placements, Is.Empty);
        }

        [Test]
        public void DoesNotEnterWhereTheLayoutCannotBeEdited()
        {
            var policy = ScriptableObject.CreateInstance<ExhibitionBehaviorPolicy>();
            try
            {
                SetField(policy, "_allowLayoutEditing", false);
                SetField(_housing, "_policy", policy);
                Mode.Enter();
                Assert.That(Mode.IsActive, Is.False);
            }
            finally { Object.DestroyImmediate(policy); }
        }

        // ---------- 서랍 ----------

        [Test]
        public void RelicIsMadeFromARestoredSpiritWithTheRelicName()
        {
            var relic = Relic(5);

            Assert.That(relic.IsRelic, Is.True);
            Assert.That(relic.IsBuilding || relic.IsSpirit, Is.False);
            Assert.That(relic.Key, Is.EqualTo("RELIC:5"));
            Assert.That(relic.DisplayName, Is.EqualTo("상감 청자 매병"));
            Assert.That(relic.Footprint, Is.EqualTo(Vector2Int.one));
            Assert.That(ExhibitionInventory.RelicOf(99, "이름 없는 유물").DisplayName, Is.EqualTo("이름 없는 유물"));
        }

        [Test]
        public void BuildingCardsAreTheWorkbenchBuildingCard()
        {
            Mode.Enter();
            Mode.SelectTab(ArrangeMode.BuildingTab);

            var name = Mode.View.CardNames[0];
            var card = (RectTransform)name.transform.parent;
            Assert.That(name.name, Is.EqualTo("BuildingName"));
            Assert.That(card.sizeDelta, Is.EqualTo(new Vector2(WorkbenchBuildingCard.Width, WorkbenchBuildingCard.Height)));
            Assert.That(card.Find("Backdrop"), Is.Not.Null, "흰 물결 바탕");
            Assert.That(card.Find("Banner"), Is.Not.Null, "시대 색 곡선 띠");
            Assert.That(card.GetComponent<Mask>(), Is.Not.Null, "카드 모양으로 자른다");

            var second = (RectTransform)Mode.View.CardNames[1].transform.parent;
            Assert.That(second.anchoredPosition.x, Is.EqualTo(card.anchoredPosition.x), "한 줄에 한 장");
            Assert.That(card.anchoredPosition.y - second.anchoredPosition.y, Is.EqualTo(WorkbenchBuildingCard.Height + 25));
        }

        [Test]
        public void ExitIsABackArrowAtTheTopLeftBesideTheTitle()
        {
            Mode.Enter();
            LateUpdateMode();
            var exit = (RectTransform)Mode.View.ExitButton.transform;
            var title = Mode.View.Title.rectTransform;
            Assert.That(exit.name, Is.EqualTo("Exit"));
            Assert.That(exit.Find("Arrow"), Is.Not.Null, "블록 화살표 그림");
            Assert.That(exit.anchoredPosition.x, Is.LessThan(ArrangeModeView.DesignWidth / 4), "왼쪽 위");
            // 제목 글자 상자(기준선이 가운데인 3배 높이 상자)의 위쪽 절반 안, 곧 글자 높이에 둔다.
            float titleMiddle = title.anchoredPosition.y - title.sizeDelta.y / 2;
            Assert.That(exit.anchoredPosition.y, Is.GreaterThan(titleMiddle).And.LessThan(title.anchoredPosition.y));
        }

        [Test]
        public void RelicRingCentersOnTheDrawnRelicSoTallerRelicsRaiseIt()
        {
            // 유물 5는 납작한 그림, 9는 키 큰 그림. 같은 빈자리에 미리 놓았을 때 키 큰 쪽의 고리 가운데가 더 위다.
            var flatTexture = new Texture2D(128, 32);
            var tallTexture = new Texture2D(32, 128);
            var flat = Sprite.Create(flatTexture, new Rect(0, 0, 128, 32), new Vector2(.5f, .5f), 100);
            var tall = Sprite.Create(tallTexture, new Rect(0, 0, 32, 128), new Vector2(.5f, .5f), 100);
            var relics = new Sprite[9];
            relics[4] = flat; relics[8] = tall;
            var arrange = ScriptableObject.CreateInstance<ArrangeModeArt>();
            arrange.ConfigureRelics(null, relics);
            var hud = ScriptableObject.CreateInstance<HomeHudArt>();
            hud.ConfigureArrange(arrange);
            try
            {
                SetField(_housing, "_hudArt", hud);
                Mode.Enter();
                Assert.That(Mode.Choose("RELIC:5"), Is.True);
                LateUpdateMode();
                Vector2Int cell = Mode.EditCell;
                Vector2 flatCenter = Mode.View.RingCenter;
                Mode.Cancel();
                Assert.That(Mode.Choose("RELIC:9"), Is.True);
                LateUpdateMode();
                Assert.That(Mode.EditCell, Is.EqualTo(cell), "같은 자리에 미리 놓는다");
                Vector2 tallCenter = Mode.View.RingCenter;
                Assert.That(tallCenter.x, Is.EqualTo(flatCenter.x).Within(.01f));
                Assert.That(tallCenter.y, Is.LessThan(flatCenter.y - 1), "키 큰 유물의 고리가 더 위(시안 px는 아래로 +)");
            }
            finally
            {
                Mode.Exit();
                SetField(_housing, "_hudArt", null);
                Object.DestroyImmediate(hud);
                Object.DestroyImmediate(arrange);
                Object.DestroyImmediate(flat);
                Object.DestroyImmediate(tall);
                Object.DestroyImmediate(flatTexture);
                Object.DestroyImmediate(tallTexture);
            }
        }

        [Test]
        public void PlacedRelicPictureFollowsItsArtScale()
        {
            // 같은 정사각형 그림을 유물 5(배율 1)와 9(배율 0.75)에 넣고, 놓인 그림의 크기가 배율만큼 다른지 본다.
            var texture = new Texture2D(64, 64);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 64, 64), new Vector2(.5f, .5f), 100);
            var relics = new Sprite[9];
            relics[4] = sprite; relics[8] = sprite;
            var arrange = ScriptableObject.CreateInstance<ArrangeModeArt>();
            arrange.ConfigureRelics(null, relics, new float[] { 1, 1, 1, 1, 1, 1, 1, 1, .75f });
            var hud = ScriptableObject.CreateInstance<HomeHudArt>();
            hud.ConfigureArrange(arrange);
            try
            {
                SetField(_housing, "_hudArt", hud);
                Assert.That(_housing.ArrangePlace(Relic(5), new Vector2Int(1, 1), false), Is.True);
                Assert.That(_housing.ArrangePlace(Relic(9), new Vector2Int(4, 4), false), Is.True);

                float full = _housing.FindRelic(5).transform.Find("Visual/Relic").localScale.x;
                float small = _housing.FindRelic(9).transform.Find("Visual/Relic").localScale.x;
                Assert.That(small, Is.EqualTo(full * .75f).Within(1e-4f), "배율 0.75인 유물은 0.75배로 그린다");
                Assert.That(arrange.RelicScale(1), Is.EqualTo(1), "정하지 않은 유물은 1");
                Assert.That(arrange.RelicScale(10), Is.EqualTo(1), "범위 밖도 1");
            }
            finally
            {
                SetField(_housing, "_hudArt", null);
                Object.DestroyImmediate(hud);
                Object.DestroyImmediate(arrange);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void DrawerListsUnplacedRelicsAndBuildingsByTab()
        {
            Mode.Enter();
            Assert.That(CardNames(), Is.EqualTo(new[] { "상감 청자 매병", "묘작도" }));

            Mode.View.BuildingTabButton.onClick.Invoke();
            Assert.That(Mode.Tab, Is.EqualTo(ArrangeMode.BuildingTab));
            Assert.That(CardNames(), Is.EqualTo(new[] { "건물 1", "건물 2" }));

            PlaceBuilding(1, Vector2Int.zero);
            Mode.SelectTab(ArrangeMode.BuildingTab);
            Assert.That(CardNames(), Is.EqualTo(new[] { "건물 2" }), "놓인 건물은 서랍에서 빠진다");
        }

        [Test]
        public void EmptyTabExplainsWhy()
        {
            _housing.Inventory.Set(new[] { Building(1) });
            Mode.Enter();

            Assert.That(Mode.View.Cards, Is.Empty);
            Assert.That(Mode.View.Empty.text, Is.EqualTo("놓을 수 있는 유물이 없습니다."));
        }

        [Test]
        public void HandleAndSelectedTabFoldTheDrawer()
        {
            Mode.Enter();
            Mode.View.HandleButton.onClick.Invoke();
            Assert.That(Mode.View.DrawerOpen, Is.True, "손잡이를 누르면 펼친다");

            Mode.View.RelicTabButton.onClick.Invoke();
            Assert.That(Mode.View.DrawerOpen, Is.False, "고른 탭을 다시 누르면 펼치고 접는다");
            Mode.View.RelicTabButton.onClick.Invoke();
            Assert.That(Mode.View.DrawerOpen, Is.True);

            Mode.View.HandleButton.onClick.Invoke();
            Mode.View.BuildingTabButton.onClick.Invoke();
            Assert.That(Mode.View.DrawerOpen, Is.True, "다른 탭을 누르면 펼친다");
        }

        [Test]
        public void ReenteringStartsWithTheDrawerFolded()
        {
            Mode.Enter();
            Mode.ToggleDrawer();
            Mode.View.Tick(1);
            Assert.That(Mode.View.DrawerProgress, Is.EqualTo(1));

            Mode.Exit();
            Mode.Enter();

            Assert.That(Mode.View.DrawerOpen, Is.False);
            Assert.That(Mode.View.DrawerProgress, Is.Zero);
            Mode.View.Tick(1);
            Assert.That(Mode.View.DrawerProgress, Is.Zero, "그대로 접혀 있다");
        }

        // ---------- 새 물건 ----------

        [Test]
        public void ChoosingAnItemFoldsTheDrawerAndPreviewsItWithoutPlacing()
        {
            Mode.Enter();
            Mode.View.Cards[0].onClick.Invoke();

            Assert.That(Mode.IsEditing, Is.True);
            Assert.That(Mode.NewItem.Key, Is.EqualTo("RELIC:5"));
            Assert.That(Mode.View.DrawerOpen, Is.False, "고르면 서랍을 접는다");
            Assert.That(Mode.EditObject, Is.Not.Null);
            Assert.That(Mode.FootprintVisible, Is.True);
            Assert.That(Mode.CanConfirm, Is.True, "빈자리에 미리 놓는다");
            Assert.That(_housing.Layout.Placements, Is.Empty, "확정 전에는 격자에 놓지 않는다");
            Assert.That(CardNames(), Is.EqualTo(new[] { "묘작도" }), "놓는 중인 물건은 서랍에서 뺀다");
            Assert.That(Mode.EditObject.transform.position,
                Is.EqualTo(_surface.FootprintWorldPosition(Mode.EditCell, Vector2Int.one)));
        }

        [Test]
        public void ConfirmPlacesTheNewRelicWhereItWasPreviewed()
        {
            Mode.Enter();
            Mode.Choose("RELIC:5");
            Mode.MoveTo(new Vector2Int(4, 2));
            Mode.Rotate();

            Assert.That(Mode.Confirm(), Is.True);

            Assert.That(Mode.IsEditing, Is.False);
            var relic = _housing.FindRelic(5);
            Assert.That(relic, Is.Not.Null);
            Assert.That(relic.Cell, Is.EqualTo(new Vector2Int(4, 2)));
            Assert.That(relic.Flipped, Is.True);
            Assert.That(_housing.Layout.At(new Vector2Int(4, 2)).ItemId, Is.EqualTo("RELIC:5"));
            Assert.That(CardNames(), Is.EqualTo(new[] { "묘작도" }));
            Assert.That(Mode.FootprintVisible, Is.False);
        }

        [Test]
        public void NewItemGoesToTheFreeCellNearestTheMiddleOfTheFloor()
        {
            // 상판 한가운데 칸을 막아 두면 그 옆 빈칸에 놓는다.
            var middle = new Vector2Int(3, 3);
            Assert.That(_housing.ArrangePlace(Relic(9), middle, false), Is.True);
            Mode.Enter();
            Mode.Choose("RELIC:5");

            Assert.That(Mode.CanConfirm, Is.True);
            Assert.That(Mode.EditCell, Is.Not.EqualTo(middle));
            Assert.That(Vector2Int.Distance(Mode.EditCell, middle), Is.EqualTo(1), "가장 가까운 빈칸");
        }

        [Test]
        public void CancelDiscardsTheNewItemPreview()
        {
            Mode.Enter();
            Mode.Choose("BUILDING:2");
            GameObject preview = Mode.EditObject;

            Mode.View.CancelButton.onClick.Invoke();

            Assert.That(Mode.IsEditing, Is.False);
            Assert.That(preview == null, Is.True);
            Assert.That(_housing.Layout.Placements, Is.Empty);
        }

        [Test]
        public void NoRoomLeavesAMessage()
        {
            for (int x = 0; x < 7; x += 2)
                for (int y = 0; y < 7; y += 2)
                    if (x < 6 && y < 6) Assert.That(_housing.ArrangePlace(Building(10 + x * 7 + y), new Vector2Int(x, y), false), Is.True);
            Mode.Enter();
            Mode.SelectTab(ArrangeMode.BuildingTab);

            Assert.That(Mode.Choose("BUILDING:2"), Is.False);
            Assert.That(Mode.IsEditing, Is.False);
            Assert.That(Mode.View.MessageVisible, Is.True);
            Assert.That(Mode.View.Message.text, Is.EqualTo(ArrangeMode.NoRoom));
        }

        // ---------- 놓인 물건 ----------

        [Test]
        public void TappingAPlacedBuildingStartsEditingAndTappingAnotherConfirms()
        {
            int first = PlaceBuilding(1, Vector2Int.zero);
            int second = PlaceBuilding(2, new Vector2Int(4, 4));
            Mode.Enter();

            Mode.Tap(PointOf(_housing.PlacedObject(first).transform.position));
            Assert.That(Mode.EditingId, Is.EqualTo(first));
            Assert.That(Mode.View.DrawerOpen, Is.False);

            Mode.Tap(PointOf(_housing.PlacedObject(first).transform.position));
            Assert.That(Mode.EditingId, Is.EqualTo(first), "편집 중인 물건을 다시 누르면 그대로 편집한다");

            Mode.Tap(PointOf(_housing.PlacedObject(second).transform.position));
            Assert.That(Mode.IsEditing, Is.False, "편집 대상 밖을 누르면 확정으로 본다");
            Assert.That(Mode.EditingId, Is.Not.EqualTo(second), "다른 물건을 바로 고르지는 않는다");
        }

        [Test]
        public void TappingOutsideTheEditedItemConfirmsTheMove()
        {
            int id = PlaceBuilding(1, Vector2Int.zero);
            Mode.Enter();
            Mode.Edit(id);
            Mode.MoveTo(new Vector2Int(3, 3));

            Mode.Tap(CellPoint(new Vector2Int(6, 6)));

            Assert.That(Mode.IsEditing, Is.False, "빈 바닥을 누르면 확정한다");
            Assert.That(_housing.FindBuilding(1).Cell, Is.EqualTo(new Vector2Int(3, 3)), "옮긴 자리로 확정한다");
        }

        [Test]
        public void TappingOutsideANewItemPlacesIt()
        {
            Mode.Enter();
            Assert.That(Mode.Choose("RELIC:5"), Is.True);
            Vector2Int away = Mode.EditCell == Vector2Int.zero ? new Vector2Int(6, 6) : Vector2Int.zero;

            Mode.Tap(CellPoint(away));

            Assert.That(Mode.IsEditing, Is.False);
            Assert.That(_housing.Layout.Placements, Has.Count.EqualTo(1), "미리 놓은 자리에 놓는다");
        }

        [Test]
        public void MoveAndFlipArePreviewedUntilConfirmed()
        {
            int id = PlaceBuilding(1, Vector2Int.zero);
            Mode.Enter();
            Mode.Edit(id);
            Mode.MoveTo(new Vector2Int(3, 3));
            Mode.Rotate();

            var building = _housing.FindBuilding(1);
            Assert.That(building.Cell, Is.EqualTo(Vector2Int.zero), "확정 전에는 격자 모델이 그대로다");
            Assert.That(building.Flipped, Is.False);
            Assert.That(building.transform.position, Is.EqualTo(_surface.FootprintWorldPosition(new Vector2Int(3, 3), new Vector2Int(2, 2))));
            Assert.That(building.transform.Find("Visual").localScale.x, Is.LessThan(0), "뒤집은 모습을 미리 보인다");

            Mode.View.ConfirmButton.onClick.Invoke();

            Assert.That(building.Cell, Is.EqualTo(new Vector2Int(3, 3)));
            Assert.That(building.Flipped, Is.True);
            Assert.That(Mode.IsEditing, Is.False);
        }

        [Test]
        public void CancelPutsThePlacedBuildingBack()
        {
            int id = PlaceBuilding(1, Vector2Int.zero);
            var building = _housing.FindBuilding(1);
            Vector3 home = building.transform.position;
            Mode.Enter();
            Mode.Edit(id);
            Mode.MoveTo(new Vector2Int(3, 3));
            Mode.Rotate();

            Mode.Cancel();

            Assert.That(building.transform.position, Is.EqualTo(home));
            Assert.That(building.transform.Find("Visual").localScale.x, Is.GreaterThan(0));
            Assert.That(building.Cell, Is.EqualTo(Vector2Int.zero));
        }

        [Test]
        public void OverlappingSpotTurnsRedAndCannotBeConfirmed()
        {
            PlaceBuilding(1, Vector2Int.zero);
            int id = PlaceBuilding(2, new Vector2Int(4, 4));
            Mode.Enter();
            Mode.Edit(id);
            Mode.MoveTo(new Vector2Int(1, 1));
            LateUpdateMode();

            Assert.That(Mode.CanConfirm, Is.False);
            Assert.That(Mode.Footprint.GetComponent<MeshFilter>().sharedMesh.colors[0], Is.EqualTo(ArrangeMode.InvalidColor));
            Assert.That(Mode.View.ConfirmButton.interactable, Is.False, "놓을 수 없는 자리에서는 확정을 흐린다");
            Assert.That(Mode.Confirm(), Is.False);
            Assert.That(Mode.IsEditing, Is.True, "편집을 이어 간다");
            Assert.That(Mode.View.Message.text, Is.EqualTo(ArrangeMode.CannotPlace));

            Mode.MoveTo(new Vector2Int(3, 3));
            LateUpdateMode();
            Assert.That(Mode.Footprint.GetComponent<MeshFilter>().sharedMesh.colors[0], Is.EqualTo(ArrangeMode.ValidColor));
            Assert.That(Mode.View.ConfirmButton.interactable, Is.True);
        }

        [Test]
        public void DraggingKeepsTheGrabbedCellUnderTheFinger()
        {
            int id = PlaceBuilding(1, Vector2Int.zero);
            Mode.Enter();
            Mode.Edit(id);

            Assert.That(Mode.BeginDrag(CellPoint(Vector2Int.one)), Is.True, "차지한 칸을 잡는다");
            Mode.DragTo(CellPoint(new Vector2Int(4, 3)));
            Mode.EndDrag();
            Assert.That(Mode.EditCell, Is.EqualTo(new Vector2Int(3, 2)));

            Assert.That(Mode.BeginDrag(CellPoint(new Vector2Int(6, 6))), Is.False, "다른 곳을 끌면 시점 이동이다");
            Mode.BeginDrag(CellPoint(new Vector2Int(3, 2)));
            Mode.DragTo(CellPoint(new Vector2Int(6, 6)));
            Assert.That(Mode.EditCell, Is.EqualTo(new Vector2Int(5, 5)), "격자 밖으로 나가지 않는다");
        }

        [Test]
        public void RecallReturnsThePlacedRelicToTheDrawer()
        {
            Mode.Enter();
            Mode.Choose("RELIC:9");
            Mode.Confirm();
            int id = _housing.FindRelic(9).PlacementId;
            Assert.That(CardNames(), Is.EqualTo(new[] { "상감 청자 매병" }));

            Mode.Edit(id);
            Mode.View.RecallButton.onClick.Invoke();

            Assert.That(_housing.FindRelic(9), Is.Null);
            Assert.That(_housing.Layout.Placements, Is.Empty);
            Assert.That(CardNames(), Is.EqualTo(new[] { "상감 청자 매병", "묘작도" }));
        }

        [Test]
        public void RingShowsFourButtonsForPlacedItemsAndNoRecallForNewOnes()
        {
            int id = PlaceBuilding(1, Vector2Int.zero);
            Mode.Enter();
            Mode.Edit(id);
            LateUpdateMode();
            Assert.That(Mode.View.RingVisible, Is.True);
            Assert.That(Mode.View.RecallButton.gameObject.activeSelf, Is.True);

            Mode.Cancel();
            Assert.That(Mode.View.RingVisible, Is.False);

            Mode.Choose("RELIC:5");
            LateUpdateMode();
            Assert.That(Mode.View.RingVisible, Is.True);
            Assert.That(Mode.View.RecallButton.gameObject.activeSelf, Is.False, "새 물건에는 회수가 없다");
            Assert.That(Mode.Recall(), Is.False);
        }

        [Test]
        public void EraFollowsWorkbenchRelicInfoAndBuildingOrder()
        {
            // 이름표 띠·외곽선 색을 정하는 시대 번호: 삼국·고려·조선 = 0·1·2.
            Assert.That(ArrangeMode.EraOf(Relic(2)), Is.EqualTo(0), "금동대향로는 삼국");
            Assert.That(ArrangeMode.EraOf(Relic(5)), Is.EqualTo(1), "상감 청자 매병은 고려");
            Assert.That(ArrangeMode.EraOf(Relic(9)), Is.EqualTo(2), "묘작도는 조선");
            Assert.That(ArrangeMode.EraOf(new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, 1, "석굴암")), Is.EqualTo(0));
            Assert.That(ArrangeMode.EraOf(new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, 3, "경복궁")), Is.EqualTo(2));
            Assert.That(ArrangeMode.EraOf(new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, 7, "모름")), Is.EqualTo(-1));
            Assert.That(ArrangeMode.EraOf(null), Is.EqualTo(-1));
        }

        // ---------- 서버 ----------

        [Test]
        public void PedestalsAreNotSentWhenTheServerDoesNotKnowThem()
        {
            // 받침대를 모르는 옛 서버(내 전시관 응답에 relics가 없음)에는 받침대 목록을 넘기지 않는다.
            PlaceBuilding(1, Vector2Int.zero);
            Assert.That(_housing.ArrangePlace(Relic(5), new Vector2Int(4, 4), false), Is.True);

            var draft = ExhibitionLayoutCapture.Capture(_housing, new Dictionary<string, int> { ["BUILDING:1"] = 1 }, new int[0]);

            Assert.That(draft.Objects.Count, Is.EqualTo(1));
            Assert.That(draft.Objects[0].Key, Does.StartWith("BUILDING:1"));
        }

        [Test]
        public void PedestalsTheServerKnowsAreSentWithCellAndFacing()
        {
            _housing.Inventory.Set(new[] { Relic(2), Relic(5), Relic(9), Building(1) });
            PlaceBuilding(1, Vector2Int.zero);
            Assert.That(_housing.ArrangePlace(Relic(5), new Vector2Int(4, 4), true), Is.True);
            Assert.That(_housing.ArrangePlace(Relic(2), new Vector2Int(5, 5), false), Is.True);

            // 2번은 서버 보유 목록에 아직 없어 기기에만 둔다. 9번은 서버가 알지만 놓지 않았으니 회수로 보낸다.
            var draft = ExhibitionLayoutCapture.Capture(_housing, new Dictionary<string, int> { ["BUILDING:1"] = 1 },
                new int[0], new[] { 5, 9 });

            var pedestals = draft.Objects.Where(o => o.Type == ExhibitionPlaceable.RelicType).ToDictionary(o => o.ServerId);
            Assert.That(pedestals.Keys, Is.EquivalentTo(new[] { 5, 9 }));
            Assert.That(pedestals[5].Placed, Is.True);
            Assert.That(pedestals[5].Cell, Is.EqualTo(new Vector2Int(4, 4)));
            Assert.That(pedestals[5].Footprint, Is.EqualTo(Vector2Int.one));
            Assert.That(pedestals[5].Flipped, Is.True);
            Assert.That(pedestals[9].Placed, Is.False);
            Assert.That(draft.Objects.Count(o => o.Type == ExhibitionPlaceable.BuildingType), Is.EqualTo(1));
        }

        [Test]
        public void ServerPedestalIsRestoredOnceWithItsFacing()
        {
            Assert.That(_housing.TryRestoreRelic(Relic(5), new Vector2Int(2, 3), true), Is.True);

            var relic = _housing.FindRelic(5);
            Assert.That(relic.Cell, Is.EqualTo(new Vector2Int(2, 3)));
            Assert.That(relic.Flipped, Is.True);
            Assert.That(_housing.Layout.At(new Vector2Int(2, 3)).ItemId, Is.EqualTo("RELIC:5"));
            Assert.That(_housing.TryRestoreRelic(Relic(5), new Vector2Int(6, 6)), Is.False, "이미 놓인 유물");
            Assert.That(_housing.TryRestoreRelic(Relic(9), new Vector2Int(2, 3)), Is.False, "차지된 칸");
            Assert.That(() => _housing.TryRestoreRelic(Building(1), Vector2Int.zero), Throws.ArgumentException);
            Assert.That(() => _housing.TryRestoreRelic(null, Vector2Int.zero), Throws.ArgumentNullException);
        }

        // ---------- 도깨비 ----------

        [Test]
        public void DokkaebiIconOpensTheSpiritDrawerWithOneTabAndEveryOwnedSpirit()
        {
            _housing.Inventory.Set(new[] { Relic(5), Spirit(5), Spirit(9) });
            _housing.Hud.View.DokkaebiButton.onClick.Invoke();

            Assert.That(Mode.IsActive, Is.True);
            Assert.That(Mode.SpiritMode, Is.True);
            Assert.That(Mode.View.RelicTabButton.GetComponentInChildren<TMPro.TMP_Text>().text,
                Is.EqualTo(ArrangeModeView.SpiritTabLabel));
            Assert.That(Mode.View.Title.text, Is.EqualTo(ArrangeMode.SpiritTitle));
            Assert.That(Mode.View.BuildingTabButton.gameObject.activeSelf, Is.False, "탭은 하나뿐이다");
            Assert.That(CardNames(), Is.EqualTo(new[] { "도깨비 5", "도깨비 9" }));
            Assert.That(Mode.View.Cards[0].transform.Find("Clarity"), Is.Null, "작업대 카드에서 선명도 칩만 뺀다");
            Assert.That(Mode.View.Cards[0].transform.Find("SpiritName"), Is.Not.Null, "작업대 정령 카드를 그대로 쓴다");

            Mode.Exit();
            Mode.Enter();
            Assert.That(Mode.SpiritMode, Is.False);
            Assert.That(Mode.View.BuildingTabButton.gameObject.activeSelf, Is.True, "건물·유물 모드로 켜면 두 탭으로 돌아온다");
            Assert.That(Mode.View.Title.text, Is.EqualTo(ArrangeMode.Title));
            Assert.That(Mode.View.RelicTabButton.GetComponentInChildren<TMPro.TMP_Text>().text,
                Is.EqualTo(ArrangeModeView.RelicTabLabel));
        }

        [Test]
        public void TappingASpiritCardPlacesItAndTappingAgainRecallsIt()
        {
            int placed = 0, recalled = 0;
            _housing.SpiritPlaced += _ => placed++;
            _housing.SpiritRecalled += _ => recalled++;
            Mode.EnterSpirits();
            Mode.ToggleDrawer();
            Assert.That(Mode.View.CardPlaced, Is.EqualTo(new[] { false }));

            Mode.View.Cards[0].onClick.Invoke();

            Assert.That(_housing.IsSpiritPlaced(5), Is.True, "자리를 고르지 않고 바로 세운다");
            Assert.That(placed, Is.EqualTo(1));
            Assert.That(Mode.IsEditing, Is.False, "동그란 메뉴·바닥 표시 없이 끝난다");
            Assert.That(Mode.View.DrawerOpen, Is.True, "서랍은 펼친 채 둔다");
            Assert.That(Mode.View.CardPlaced, Is.EqualTo(new[] { true }));
            Assert.That(Mode.View.Cards[0].transform.Find("Placed"), Is.Not.Null, "놓인 도깨비 카드에는 확인 표시가 붙는다");

            Mode.View.Cards[0].onClick.Invoke();

            Assert.That(_housing.IsSpiritPlaced(5), Is.False);
            Assert.That(_housing.Wanderers, Is.Empty);
            Assert.That(recalled, Is.EqualTo(1));
            Assert.That(Mode.View.CardPlaced, Is.EqualTo(new[] { false }));
        }

        [Test]
        public void PlacingASpiritKeepsTheDrawerScrolledWhereItWas()
        {
            _housing.Inventory.Set(Enumerable.Range(1, 12).Select(Spirit).ToArray());
            Mode.EnterSpirits();
            Mode.ToggleDrawer();
            var content = (RectTransform)Mode.View.Drawer.Find("List/Content");
            float scrollable = content.sizeDelta.y - ((RectTransform)content.parent).rect.height;
            Assert.That(scrollable, Is.GreaterThan(200), "넘길 만큼 길다");
            content.anchoredPosition = new Vector2(0, 200);

            Mode.View.Cards[9].onClick.Invoke();

            Assert.That(Mode.View.CardPlaced[9], Is.True);
            Assert.That(content.anchoredPosition.y, Is.EqualTo(200), "도깨비를 세워도 맨 위로 올리지 않는다");

            Mode.View.Cards[9].onClick.Invoke();
            Assert.That(Mode.View.CardPlaced[9], Is.False);
            Assert.That(content.anchoredPosition.y, Is.EqualTo(200), "거둘 때도 보던 자리를 지킨다");

            Mode.Exit();
            Mode.EnterSpirits();
            Assert.That(content.anchoredPosition.y, Is.Zero, "다시 켜면 맨 위부터 보인다");
        }

        [Test]
        public void SwitchingTabsShowsTheListFromTheTop()
        {
            _housing.Inventory.Set(Enumerable.Range(1, 12).Select(Relic).Append(Building(1)).ToArray());
            Mode.Enter();
            Mode.ToggleDrawer();
            var content = (RectTransform)Mode.View.Drawer.Find("List/Content");
            Assert.That(content.sizeDelta.y - ((RectTransform)content.parent).rect.height, Is.GreaterThan(200), "넘길 만큼 길다");
            content.anchoredPosition = new Vector2(0, 200);

            Mode.View.BuildingTabButton.onClick.Invoke();
            Assert.That(content.anchoredPosition.y, Is.Zero, "다른 탭은 맨 위부터 보인다");
        }

        [Test]
        public void SpiritModeDoesNotEditPlacedBuildings()
        {
            int id = PlaceBuilding(1, new Vector2Int(2, 2));
            Mode.EnterSpirits();

            Mode.Tap(PointOf(_housing.PlacedObject(id).transform.position));

            Assert.That(Mode.IsEditing, Is.False);
            Assert.That(Mode.Edit(id), Is.False);
        }

        [Test]
        public void StandingDokkaebiKeepDifferentStencilSlotsAfterManyRecalls()
        {
            _housing.Inventory.Set(new[] { Spirit(5), Spirit(6) });
            Mode.EnterSpirits();
            Assert.That(Mode.ToggleSpirit("SPIRIT:5"), Is.True);
            int first = _housing.FindWanderer(5).WalkerId;
            // 배치 ID는 다시 쓰지 않는다. 6번을 걷고 놓기를 되풀이해 ID가 15 넘게 벌어지게 한다(예전 규칙이면 같은 값이 나온다).
            for (int i = 0; i < 16; i++)
            {
                Assert.That(Mode.ToggleSpirit("SPIRIT:6"), Is.True);
                int second = _housing.FindWanderer(6).WalkerId;
                Assert.That(_housing.StencilSlotOf(second), Is.Not.EqualTo(_housing.StencilSlotOf(first)),
                    $"서 있는 두 도깨비는 다른 스텐실 슬롯을 쓴다(배치 ID {first}·{second})");
                Assert.That(Mode.ToggleSpirit("SPIRIT:6"), Is.True);
            }
        }

        [Test]
        public void FreeStencilSlotIsTheLowestUnusedOne()
        {
            Assert.That(DokkaebiClarityLook.FreeSlot(new int[0]), Is.EqualTo(0));
            Assert.That(DokkaebiClarityLook.FreeSlot(new[] { 0, 1, 3 }), Is.EqualTo(2));
            var all = Enumerable.Range(0, DokkaebiClarityLook.StencilSlots).Concat(new[] { 0, 1 });
            Assert.That(DokkaebiClarityLook.FreeSlot(all), Is.EqualTo(2), "다 쓰면 가장 적게 쓰인 슬롯을 준다");
            Assert.That(DokkaebiClarityLook.StencilFor(0), Is.EqualTo(16));
            Assert.That(DokkaebiClarityLook.StencilFor(14), Is.EqualTo(240));
        }

        [Test]
        public void WandererFollowsTheSpiritClarityAsOnePicture()
        {
            var art = ScriptableObject.CreateInstance<HomeHudArt>();
            var shader = Shader.Find("Jamkkaebi/Sprite/Clarity");
            Assert.That(shader, Is.Not.Null);
            try
            {
                art.ConfigureDokkaebiClarity(shader);
                SetField(_housing, "_hudArt", art);
                _housing.Inventory.SetSpiritStates(new[] { new WorkbenchSpirit(5, "도깨비 5", Clarity.Resealed, 0) });
                Mode.EnterSpirits();
                Mode.ToggleSpirit("SPIRIT:5");
                var wanderer = _housing.FindWanderer(5);
                var parts = wanderer.GetComponentsInChildren<SpriteRenderer>(true);
                int[] orders = parts.Select(part => part.sortingOrder).ToArray();
                var look = wanderer.GetComponentInChildren<DokkaebiClarityLook>();

                Assert.That(look.Clarity, Is.EqualTo(Clarity.Resealed));
                Assert.That(parts.All(part => part.sharedMaterial == look.Material), Is.True, "모든 파츠가 한 재질을 쓴다");
                Assert.That(look.Material.shader, Is.SameAs(shader));
                Assert.That(look.Material.GetFloat("_Saturation"), Is.EqualTo(0), "재봉인은 흑백");
                Assert.That(look.Material.GetFloat("_Alpha"), Is.EqualTo(DokkaebiClarityLook.DimmedAlpha).Within(.001f));
                Assert.That(orders.Max(), Is.LessThanOrEqualTo(0), "앞 파츠부터 그리게 정렬 순서를 뒤집는다");

                _housing.Inventory.SetSpiritStates(new[] { new WorkbenchSpirit(5, "도깨비 5", Clarity.Faded, 0) });
                Assert.That(look.Material.GetFloat("_Saturation"), Is.EqualTo(1), "흐려짐은 색을 지킨다");
                Assert.That(look.Material.GetFloat("_Alpha"), Is.EqualTo(DokkaebiClarityLook.DimmedAlpha).Within(.001f));

                _housing.Inventory.SetSpiritStates(new[] { new WorkbenchSpirit(5, "도깨비 5", Clarity.Clear, 0) });
                Assert.That(look.Dimmed, Is.False);
                Assert.That(parts.Any(part => part.sharedMaterial && part.sharedMaterial.shader == shader), Is.False, "선명은 원래 재질");
                Assert.That(parts.Select(part => part.sortingOrder), Is.EqualTo(orders.Select(order => -order)), "정렬 순서를 되돌린다");
            }
            finally { Object.DestroyImmediate(art); }
        }
            // ---------- 홈에서 누르기 ----------

        [Test]
        public void TappingAPlacedRelicBuildingOrDokkaebiDoesNotFadeIt()
        {
            int buildingId = PlaceBuilding(1, new Vector2Int(0, 0));
            Assert.That(_housing.ArrangePlace(Relic(5), new Vector2Int(5, 5), false), Is.True);
            Mode.EnterSpirits();
            Assert.That(Mode.ToggleSpirit("SPIRIT:5"), Is.True);
            Mode.Exit();
            var relic = _housing.FindRelic(5).gameObject;
            var building = _housing.PlacedObject(buildingId);
            var dokkaebi = _housing.FindWanderer(5).gameObject;
            foreach (var target in new[] { relic, building, dokkaebi })
            {
                var parts = target.GetComponentsInChildren<SpriteRenderer>(true);
                float[] before = parts.Select(part => part.color.a).ToArray();
                var hit = target.GetComponent<BoxCollider2D>();
                _housing.SelectAtTexturePoint(PointOf(target.transform.TransformPoint(hit.offset)));
                // 도깨비는 누르면 상세 화면이 열리며 선택을 바로 해제한다.
                if (target == dokkaebi) Assert.That(_housing.DetailScreen.IsOpen, Is.True, "도깨비를 눌렀다");
                else Assert.That(_root.GetComponent<ExhibitionSelectionController>().Current?.Root, Is.SameAs(target.transform),
                    target.name + "을 눌렀다");
                Assert.That(parts.Select(part => part.color.a), Is.EqualTo(before), target.name + "은 눌러도 흐려지지 않는다");
            }
        }
    }
}
