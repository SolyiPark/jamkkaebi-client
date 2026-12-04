using System;
using System.Collections.Generic;
using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Collection;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 하우징을 실제로 세워 건물의 놓기·옮기기·회수와 보유 목록, 송신용 캡처를 확인한다.
    /// 건물은 2×2를 차지하고 방향은 좌우 두 가지이며, 기준 칸은 서버 좌표의 왼쪽 위 칸이다.
    /// </summary>
    public sealed class HousingBuildingTests
    {
        private static readonly Vector2Int Two = new Vector2Int(2, 2);

        private GameObject _root;
        private ExhibitionGrid _grid;
        private ExhibitionSurface _surface;
        private ExhibitionHousing _housing;
        private Camera _camera;

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private static ExhibitionPlaceable Building(int id, string name = null) =>
            new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, id, name ?? "건물 " + id);

        private static ExhibitionPlaceable Spirit(int relicId) =>
            new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, relicId, "도깨비 " + relicId);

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

            var surfaceObject = new GameObject("Surface"); surfaceObject.transform.SetParent(_root.transform, false);
            _surface = surfaceObject.AddComponent<ExhibitionSurface>();
            SetField(_surface, "_grid", _grid);
            var content = new GameObject("Content"); content.transform.SetParent(surfaceObject.transform, false);

            _housing = _root.AddComponent<ExhibitionHousing>();
            SetField(_housing, "_surface", _surface);
            SetField(_housing, "_content", content.transform);
            // 편집 모드에서는 Unity가 Start를 부르지 않는다.
            typeof(ExhibitionHousing).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_housing, null);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_root);
            UnityEngine.Object.DestroyImmediate(_grid);
        }

        private Vector2 PointOf(Vector3 world) => _camera.WorldToScreenPoint(world);

        // ---------- 보유 건물 ----------

        [Test]
        public void OwnedBuildingTakesTwoByTwoAndASpiritOne()
        {
            var building = Building(3, "경복궁");

            Assert.That(building.IsBuilding, Is.True);
            Assert.That(building.IsSpirit, Is.False);
            Assert.That(building.Key, Is.EqualTo("BUILDING:3"));
            Assert.That(building.Footprint, Is.EqualTo(Two));
            Assert.That(Spirit(2).Footprint, Is.EqualTo(Vector2Int.one));
            Assert.Throws<ArgumentException>(() => new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, 0, "건물"));
            Assert.Throws<ArgumentException>(() => new ExhibitionPlaceable("HOUSE", 1, "건물"));
        }

        // ---------- 놓기 ----------

        [Test]
        public void PlacingABuildingOccupiesFourCellsFromItsAnchor()
        {
            var anchor = new Vector2Int(2, 3);
            HousingPlacement added = null;
            _housing.PlacementAdded += placement => added = placement;

            Assert.That(_housing.TryAddBuilding(Building(1, "석굴암"), anchor), Is.True);

            var building = _housing.FindBuilding(1);
            Assert.That(building, Is.Not.Null);
            Assert.That(_housing.IsBuildingPlaced(1), Is.True);
            Assert.That(_housing.Buildings, Has.Count.EqualTo(1));
            Assert.That(building.BuildingId, Is.EqualTo(1));
            Assert.That(building.DisplayName, Is.EqualTo("석굴암"));
            Assert.That(building.Cell, Is.EqualTo(anchor), "기준 칸은 서버로 나갈 왼쪽 위 칸이다");
            Assert.That(added, Is.Not.Null);
            Assert.That(added.Id, Is.EqualTo(building.PlacementId));
            Assert.That(added.ItemId, Is.EqualTo("BUILDING:1"));
            foreach (var cell in new[] { anchor, anchor + Vector2Int.right, anchor + Vector2Int.up, anchor + Vector2Int.one })
            {
                Assert.That(_housing.Layout.At(cell)?.Id, Is.EqualTo(building.PlacementId), cell.ToString());
                Assert.That(_housing.Layout.CanAddWalker(cell), Is.False, "건물 칸에는 도깨비가 서지 못한다: " + cell);
            }
            Assert.That(_housing.Layout.At(anchor + new Vector2Int(2, 0)), Is.Null);
            Assert.That(Vector3.Distance(building.transform.position, _surface.FootprintWorldPosition(anchor, Two)), Is.LessThan(.001f),
                "차지하는 칸의 한가운데에 선다");
        }

        [Test]
        public void BuildingIsRefusedWhereItDoesNotFitOrIsAlreadyPlaced()
        {
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(6, 0)), Is.False, "2×2가 격자 밖으로 나간다");
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(0, 6)), Is.False);
            Assert.That(_housing.TryAddSpirit(Spirit(2), new Vector2Int(3, 3)), Is.True);
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(2, 2)), Is.False, "도깨비가 서 있는 칸이 끼어 있다");
            Assert.That(_housing.Buildings, Is.Empty);
            Assert.That(_housing.Layout.Placements, Is.Empty, "실패하면 아무것도 남기지 않는다");

            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(0, 0)), Is.True);
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(4, 4)), Is.False, "같은 건물은 한 채만 놓는다");
            Assert.That(_housing.TryAddBuilding(Building(2), new Vector2Int(1, 1)), Is.False, "다른 건물과 한 칸이라도 겹치면 안 된다");
            Assert.That(_housing.TryAddBuilding(Building(2), new Vector2Int(2, 0)), Is.True, "맞닿게는 놓을 수 있다");
            Assert.That(_housing.Buildings, Has.Count.EqualTo(2));
        }

        [Test]
        public void BuildingMethodsRejectSpiritsAndNull()
        {
            Assert.Throws<ArgumentNullException>(() => _housing.TryAddBuilding(null, Vector2Int.zero));
            Assert.Throws<ArgumentException>(() => _housing.TryAddBuilding(Spirit(2), Vector2Int.zero));
            Assert.Throws<ArgumentNullException>(() => _housing.TryRestoreBuilding(null, Vector2Int.zero));
            Assert.Throws<ArgumentException>(() => _housing.TryRestoreBuilding(Spirit(2), Vector2Int.zero));
            Assert.Throws<ArgumentException>(() => _housing.TryAddSpirit(Building(1), Vector2Int.zero));
        }

        [Test]
        public void TouchedCellBecomesTheFrontCellAndIsPulledInsideTheGrid()
        {
            Assert.That(_housing.AnchorForTouch(new Vector2Int(3, 4), Two), Is.EqualTo(new Vector2Int(2, 3)),
                "터치한 칸이 2×2의 가장 앞 칸이 된다");
            Assert.That(_housing.AnchorForTouch(new Vector2Int(0, 0), Two), Is.EqualTo(Vector2Int.zero), "격자 안으로 당긴다");
            Assert.That(_housing.AnchorForTouch(new Vector2Int(6, 0), Two), Is.EqualTo(new Vector2Int(5, 0)));
            Assert.That(_housing.AnchorForTouch(new Vector2Int(6, 6), Two), Is.EqualTo(new Vector2Int(5, 5)));
            Assert.That(_housing.AnchorForTouch(new Vector2Int(3, 4), Vector2Int.one), Is.EqualTo(new Vector2Int(3, 4)), "1×1은 그대로다");
        }

        // ---------- 고르는 목록에서 놓기 ----------

        [Test]
        public void PickerOffersUnplacedBuildingsAndPlacesTheChosenOneOnATouchedCell()
        {
            _housing.Inventory.Set(new[] { Spirit(2), Building(1, "석굴암"), Building(2, "경천사지 십층석탑") });
            var options = _housing.PlacementOptions();
            Assert.That(options, Has.Count.EqualTo(3), "도깨비와 건물이 같은 목록에 나온다");
            Assert.That(options[1].Key, Is.EqualTo("BUILDING:1"));
            Assert.That(options[1].Label, Is.EqualTo("석굴암"));

            Assert.That(_housing.BeginPlacement(_housing.Inventory.Find("BUILDING:1")), Is.True);
            Assert.That(_housing.IsPlacing, Is.True);
            _housing.SelectCell(new Vector2Int(3, 4));

            Assert.That(_housing.IsPlacing, Is.False);
            Assert.That(_housing.FindBuilding(1).Cell, Is.EqualTo(new Vector2Int(2, 3)));
            Assert.That(_housing.PlacementOptions().ConvertAll(option => option.Key), Is.EqualTo(new[] { "SPIRIT:2", "BUILDING:2" }),
                "놓은 건물은 목록에서 빠진다");
            Assert.That(_housing.BeginPlacement(_housing.Inventory.Find("BUILDING:1")), Is.False, "이미 놓인 건물은 다시 놓지 못한다");
        }

        [Test]
        public void PickerSplitsDokkaebiAndBuildingsIntoTabs()
        {
            _housing.Inventory.Set(new[] { Spirit(2), Spirit(8), Building(1, "석굴암") });
            var options = _housing.PlacementOptions();
            Assert.That(options.ConvertAll(option => option.Tab),
                Is.EqualTo(new[] { ExhibitionHousing.SpiritTab, ExhibitionHousing.SpiritTab, ExhibitionHousing.BuildingTab }));

            _housing.RequestPlacement();
            var picker = _housing.Picker;
            Assert.That(picker.IsVisible, Is.True);
            Assert.That(picker.HasTabs, Is.True);
            Assert.That(picker.SelectedTab, Is.EqualTo(ExhibitionHousing.SpiritTab), "도깨비 탭으로 열린다");
            Assert.That(picker.VisibleOptionCount, Is.EqualTo(2));
            Assert.That(MessageOf(picker), Is.Empty);

            picker.SelectTab(ExhibitionHousing.BuildingTab);
            Assert.That(picker.VisibleOptionCount, Is.EqualTo(1));
            Assert.That(MessageOf(picker), Is.Empty);

            // 건물을 놓으면 건물 탭만 비고, 안내도 그 탭의 것이다.
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(4, 4)), Is.True);
            _housing.RequestPlacement();
            Assert.That(picker.SelectedTab, Is.EqualTo(ExhibitionHousing.SpiritTab), "다시 열면 도깨비 탭이다");
            Assert.That(MessageOf(picker), Is.Empty);
            picker.SelectTab(ExhibitionHousing.BuildingTab);
            Assert.That(picker.VisibleOptionCount, Is.Zero);
            Assert.That(MessageOf(picker), Is.EqualTo("놓을 수 있는 건물이 없습니다."));
            picker.SelectTab(ExhibitionHousing.SpiritTab);
            Assert.That(MessageOf(picker), Is.Empty);
        }

        [Test]
        public void BuildingsCannotBeChosenOrPlacedBeforeTheServerLayoutIsLoaded()
        {
            // 서버 모드인데 아직 서버 배치를 불러오지 못한 홈. 설정하지 않은 동기화 컴포넌트는 불러오지 않은 상태다.
            var sync = _root.AddComponent<ExhibitionServerSync>();
            typeof(ExhibitionHousing).GetProperty(nameof(ExhibitionHousing.ServerSync)).SetValue(_housing, sync);
            _housing.Inventory.Set(new[] { Spirit(2), Building(1, "석굴암") });

            Assert.That(_housing.PlacementOptions().ConvertAll(option => option.Key), Is.EqualTo(new[] { "SPIRIT:2" }),
                "도깨비는 고를 수 있고 건물은 나오지 않는다");
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(4, 4)), Is.False,
                "먼저 놓은 건물이 서버에 놓여 있던 건물의 자리를 차지하면 그 건물이 회수로 나간다");

            _housing.RequestPlacement();
            Assert.That(MessageOf(_housing.Picker), Is.Empty, "도깨비 탭의 안내는 그대로다");
            _housing.Picker.SelectTab(ExhibitionHousing.BuildingTab);
            Assert.That(_housing.Picker.VisibleOptionCount, Is.Zero);
            Assert.That(MessageOf(_housing.Picker), Is.EqualTo("인터넷에 연결되면 건물 목록을 불러옵니다."),
                "없다고 안내하지 않는다. 설정하지 않은 동기화 컴포넌트는 연결도 확인되지 않은 상태다");
            Assert.That(_housing.BeginPlacement(Building(1)), Is.False, "목록을 거치지 않고도 놓기를 시작하지 못한다");
            Assert.That(_housing.BeginPlacement(Spirit(2)), Is.True);
            _housing.ResetSelection();

            Assert.That(_housing.TryRestoreBuilding(Building(1), new Vector2Int(4, 4)), Is.True, "저장된 배치를 되살리는 것은 막지 않는다");
        }

        private static string MessageOf(HousingPlacementPicker picker)
        {
            foreach (var text in picker.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                if (text.name == "Message") return text.text;
            return null;
        }

        [Test]
        public void PlacementStaysPendingWhenTheTouchedCellCannotTakeTheBuilding()
        {
            Assert.That(_housing.TryAddSpirit(Spirit(2), new Vector2Int(3, 3)), Is.True);
            Assert.That(_housing.BeginPlacement(Building(1)), Is.True);

            _housing.SelectCell(new Vector2Int(4, 4));
            Assert.That(_housing.IsPlacing, Is.True, "놓지 못하면 다른 칸을 기다린다");
            Assert.That(_housing.Buildings, Is.Empty);

            _housing.SelectCell(new Vector2Int(1, 6));
            Assert.That(_housing.FindBuilding(1).Cell, Is.EqualTo(new Vector2Int(0, 5)));
        }

        // ---------- 옮기기·회전·회수 ----------

        [Test]
        public void MoveTakesTheTouchedCellEvenWhenItIsOneOfItsOwn()
        {
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(2, 2)), Is.True);
            var building = _housing.FindBuilding(1);

            _housing.ExecuteAction(building.PlacementId, HousingAction.Move);
            Assert.That(_housing.IsEditingCell, Is.True);
            // 지금 차지한 칸(2,3)을 터치하면 그 칸이 가장 앞 칸이 되어 한 칸 뒤로 밀린다.
            _housing.SelectCell(new Vector2Int(2, 3));

            Assert.That(_housing.IsEditingCell, Is.False);
            Assert.That(building.Cell, Is.EqualTo(new Vector2Int(1, 2)));
            Assert.That(Vector3.Distance(building.transform.position, _surface.FootprintWorldPosition(new Vector2Int(1, 2), Two)),
                Is.LessThan(.001f));
            Assert.That(_housing.Layout.At(new Vector2Int(3, 3)), Is.Null, "떠난 칸은 풀린다");
        }

        [Test]
        public void MoveIsRefusedOntoAnotherBuildingOrASpirit()
        {
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(0, 0)), Is.True);
            Assert.That(_housing.TryAddBuilding(Building(2), new Vector2Int(4, 4)), Is.True);
            Assert.That(_housing.TryAddSpirit(Spirit(2), new Vector2Int(2, 2)), Is.True);
            var building = _housing.FindBuilding(1);

            _housing.ExecuteAction(building.PlacementId, HousingAction.Move);
            _housing.SelectCell(new Vector2Int(4, 4));
            Assert.That(building.Cell, Is.EqualTo(Vector2Int.zero), "다른 건물의 칸은 받지 않는다");
            _housing.SelectCell(new Vector2Int(3, 2));
            Assert.That(building.Cell, Is.EqualTo(Vector2Int.zero), "도깨비가 선 칸이 끼면 옮기지 않는다");
            Assert.That(_housing.IsEditingCell, Is.True, "다른 칸을 기다린다");

            _housing.SelectCell(new Vector2Int(1, 6));
            Assert.That(building.Cell, Is.EqualTo(new Vector2Int(0, 5)));
        }

        [Test]
        public void RotatingABuildingFlipsItWithoutChangingItsCells()
        {
            var anchor = new Vector2Int(2, 2);
            Assert.That(_housing.TryAddBuilding(Building(1), anchor), Is.True);
            var building = _housing.FindBuilding(1);
            var placement = _housing.Layout.GetPlacement(building.PlacementId);
            var visual = building.transform.Find("Visual");
            Assert.That(building.Flipped, Is.False, "새로 놓은 건물은 기본 방향이다");
            Assert.That(visual.localScale.x, Is.EqualTo(1f));

            _housing.ShowHoldMenu(PointOf(building.transform.position), building.PlacementId);
            Assert.That(_housing.Menu.AllowsRotate, Is.True, "건물의 회전은 좌우 뒤집기다");
            Assert.That(_housing.Menu.VisibleActionCount, Is.EqualTo(3));

            _housing.ExecuteAction(building.PlacementId, HousingAction.Rotate);
            Assert.That(building.Flipped, Is.True);
            Assert.That(placement.Flipped, Is.True);
            Assert.That(placement.QuarterTurns, Is.Zero, "칸을 돌리는 회전은 쓰지 않는다");
            Assert.That(placement.Cell, Is.EqualTo(anchor));
            Assert.That(placement.Size, Is.EqualTo(Two));
            Assert.That(visual.localScale.x, Is.EqualTo(-1f), "그림을 좌우로 뒤집어 그린다");
            Assert.That(_housing.IsEditingCell, Is.False);

            _housing.ExecuteAction(building.PlacementId, HousingAction.Rotate);
            Assert.That(building.Flipped, Is.False, "다시 돌리면 원래 방향이다");
            Assert.That(visual.localScale.x, Is.EqualTo(1f));
        }

        [Test]
        public void FlipByBuildingIdWorksWhileLockedButNotForAnUnplacedBuilding()
        {
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(2, 2)), Is.True);

            _housing.SetInteractionLocked(true);
            Assert.That(_housing.TryFlipBuilding(1), Is.True, "건물 상세 화면이 잠금을 건 채로 뒤집는다");
            Assert.That(_housing.FindBuilding(1).Flipped, Is.True);
            Assert.That(_housing.TryFlipBuilding(7), Is.False);
            _housing.SetInteractionLocked(false);
        }

        [Test]
        public void RestoredBuildingStandsInItsSavedFacingAndTheCaptureCarriesIt()
        {
            Assert.That(_housing.TryRestoreBuilding(Building(1), new Vector2Int(0, 0), true), Is.True);
            Assert.That(_housing.TryRestoreBuilding(Building(2), new Vector2Int(3, 3)), Is.True);
            Assert.That(_housing.FindBuilding(1).Flipped, Is.True);
            Assert.That(_housing.FindBuilding(1).transform.Find("Visual").localScale.x, Is.EqualTo(-1f));
            Assert.That(_housing.FindBuilding(2).Flipped, Is.False);

            var draft = ExhibitionLayoutCapture.Capture(_housing,
                new Dictionary<string, int> { ["BUILDING:1"] = 1, ["BUILDING:2"] = 2 }, new int[0]);
            foreach (var obj in draft.Objects)
                Assert.That(obj.Flipped, Is.EqualTo(obj.ServerId == 1), obj.Key);
        }

        [Test]
        public void RecalledBuildingComesBackInTheDefaultFacing()
        {
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(2, 2)), Is.True);
            Assert.That(_housing.TryFlipBuilding(1), Is.True);
            _housing.ExecuteAction(_housing.FindBuilding(1).PlacementId, HousingAction.Recall);

            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(2, 2)), Is.True);
            Assert.That(_housing.FindBuilding(1).Flipped, Is.False, "서버도 전시관에서 내린 건물을 기본 방향으로 되돌린다");
        }

        [Test]
        public void BeginBuildingMoveWaitsForTheNewCell()
        {
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(2, 2)), Is.True);
            Assert.That(_housing.BeginBuildingMove(7), Is.False);

            Assert.That(_housing.BeginBuildingMove(1), Is.True);
            Assert.That(_housing.IsEditingCell, Is.True);
            _housing.SelectCell(new Vector2Int(5, 5));
            Assert.That(_housing.FindBuilding(1).Cell, Is.EqualTo(new Vector2Int(4, 4)), "터치한 칸이 가장 앞 칸이 된다");
            Assert.That(_housing.IsEditingCell, Is.False);
        }

        [Test]
        public void RecallRemovesTheBuildingAndOffersItAgain()
        {
            _housing.Inventory.Set(new[] { Building(1) });
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(2, 2)), Is.True);
            int id = _housing.FindBuilding(1).PlacementId;
            HousingPlacement removed = null;
            _housing.PlacementRemoved += placement => removed = placement;

            _housing.ExecuteAction(id, HousingAction.Recall);

            Assert.That(_housing.FindBuilding(1), Is.Null);
            Assert.That(_housing.Buildings, Is.Empty);
            Assert.That(_housing.Layout.Placements, Is.Empty);
            Assert.That(removed?.ItemId, Is.EqualTo("BUILDING:1"));
            Assert.That(_housing.Layout.CanAddWalker(new Vector2Int(3, 3)), Is.True, "차지하던 칸이 풀린다");
            Assert.That(_housing.PlacementOptions(), Has.Count.EqualTo(1), "회수한 건물은 목록에 다시 나온다");
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(4, 4)), Is.True);
        }

        [Test]
        public void TouchOnTheBuildingHitsItsPlacement()
        {
            Assert.That(_housing.TryAddBuilding(Building(3), new Vector2Int(2, 2)), Is.True);
            var building = _housing.FindBuilding(3);

            Assert.That(_housing.ItemAtTexturePoint(PointOf(building.transform.position)), Is.EqualTo(building.PlacementId));
        }

        // ---------- 저장된 자리에 되살리기 ----------

        [Test]
        public void RestoreMovesSpiritsOffTheSiteAndWorksWhileEditingIsLocked()
        {
            Assert.That(_housing.TryAddSpirit(Spirit(2), new Vector2Int(3, 3)), Is.True);
            _housing.SetInteractionLocked(true);
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(0, 0)), Is.False, "잠긴 동안 플레이어의 편집은 막힌다");

            Assert.That(_housing.TryRestoreBuilding(Building(1), new Vector2Int(2, 2)), Is.True, "저장된 배치는 잠겨 있어도 되살린다");

            Assert.That(_housing.FindBuilding(1).Cell, Is.EqualTo(new Vector2Int(2, 2)));
            var cell = _housing.FindWanderer(2).PlacementCell;
            Assert.That(cell.x < 2 || cell.x > 3 || cell.y < 2 || cell.y > 3, Is.True, "도깨비가 건물 자리 밖으로 옮겨졌다: " + cell);
            Assert.That(_housing.Layout.IsBlocked(new Vector2Int(2, 2)), Is.False, "잠시 막았던 칸은 남기지 않는다");
        }

        [Test]
        public void RestoreIsRefusedOutsideTheGridOverAnotherBuildingOrTwice()
        {
            Assert.That(_housing.TryRestoreBuilding(Building(1), new Vector2Int(6, 6)), Is.False);
            // 2,2는 되살리려는 자리(1,1~2,2) 안이다. 세울 수 있었다면 이 도깨비가 비켜났을 것이다.
            Assert.That(_housing.TryAddSpirit(Spirit(2), new Vector2Int(2, 2)), Is.True);
            Assert.That(_housing.TryAddBuilding(Building(2), new Vector2Int(0, 0)), Is.True);

            Assert.That(_housing.TryRestoreBuilding(Building(1), new Vector2Int(1, 1)), Is.False, "먼저 놓인 건물과 겹친다");
            Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(2, 2)), "세우지 못하면 도깨비도 옮기지 않는다");
            Assert.That(_housing.Layout.IsBlocked(new Vector2Int(2, 2)), Is.False);
            Assert.That(_housing.TryRestoreBuilding(Building(1), new Vector2Int(4, 0)), Is.True);
            Assert.That(_housing.TryRestoreBuilding(Building(1), new Vector2Int(4, 4)), Is.False, "이미 놓인 건물이다");
        }

        // ---------- 송신용 캡처 ----------

        [Test]
        public void CaptureBindsPlacedBuildingsAndMarksUnplacedOwnedOnesAsRecalled()
        {
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(5, 0)), Is.True);
            var owned = new Dictionary<string, int> { ["BUILDING:1"] = 1, ["BUILDING:2"] = 2 };

            var draft = ExhibitionLayoutCapture.Capture(_housing, owned, Array.Empty<int>());

            Assert.That(draft.Objects, Has.Count.EqualTo(2));
            var placed = draft.Objects[0];
            Assert.That(placed.Key, Is.EqualTo("BUILDING:1"));
            Assert.That(placed.Placed, Is.True);
            Assert.That(placed.Cell, Is.EqualTo(new Vector2Int(5, 0)));
            Assert.That(placed.Footprint, Is.EqualTo(Two));
            Assert.That(placed.QuarterTurns, Is.Zero);
            Assert.That(draft.Objects[1].Key, Is.EqualTo("BUILDING:2"));
            Assert.That(draft.Objects[1].Placed, Is.False, "보유했지만 놓지 않은 건물은 회수로 나간다");
        }

        [Test]
        public void SignatureAddsBuildingsOnlyWhenThereAreSome()
        {
            Assert.That(_housing.TryAddSpirit(Spirit(2), new Vector2Int(1, 1)), Is.True);
            Assert.That(ExhibitionServerSync.SignatureOf(_housing), Is.EqualTo("2@1,1;"), "건물이 없으면 도깨비만의 요약과 같다");

            Assert.That(_housing.TryAddBuilding(Building(2), new Vector2Int(3, 3)), Is.True);
            Assert.That(_housing.TryAddBuilding(Building(1), new Vector2Int(5, 0)), Is.True);

            Assert.That(ExhibitionServerSync.SignatureOf(_housing), Is.EqualTo("2@1,1;|B:1@5,0;2@3,3;"));
        }

        // ---------- 보유 목록 ----------

        [Test]
        public void InventoryReplacesBuildingsWithoutTouchingSpirits()
        {
            var inventory = _housing.Inventory;
            inventory.Set(new[] { Spirit(2), Building(1) });
            int changes = 0;
            inventory.Changed += () => changes++;

            inventory.SetBuildings(new[] { Building(2), Building(3), Spirit(9), null, Building(2) });

            Assert.That(changes, Is.EqualTo(1));
            var keys = new List<string>();
            foreach (var item in inventory.Items) keys.Add(item.Key);
            Assert.That(keys, Is.EqualTo(new[] { "SPIRIT:2", "BUILDING:2", "BUILDING:3" }),
                "건물만 바뀌고, 건물이 아닌 것과 겹치는 것은 버린다");
            Assert.Throws<ArgumentNullException>(() => inventory.SetBuildings(null));
        }

        [Test]
        public void MockBuildingsComeFromErasWhoseRelicsAreAllRestored()
        {
            var catalog = CollectionCatalogData.CreateCatalog();
            try
            {
                var progress = new CollectionProgress(catalog);
                Assert.That(ExhibitionInventory.UnlockedBuildings(progress), Is.Empty);

                // 고려(두 번째 시대)의 유물을 모두 마친다. 삼국은 하나만 마친다.
                foreach (var relic in catalog.Relics)
                    if (relic.EraId == "goryeo") progress.RegisterRestorationCompleted(relic.Id);
                progress.RegisterRestorationCompleted("samguk-incense-burner");

                var buildings = ExhibitionInventory.UnlockedBuildings(progress);
                Assert.That(buildings, Has.Count.EqualTo(1));
                Assert.That(buildings[0].Key, Is.EqualTo("BUILDING:2"), "buildingId는 시대 순서다");
                Assert.That(buildings[0].DisplayName, Is.EqualTo("경천사지 십층석탑"));
            }
            finally { UnityEngine.Object.DestroyImmediate(catalog); }
            Assert.Throws<ArgumentNullException>(() => ExhibitionInventory.UnlockedBuildings(null));
        }
    }
}
