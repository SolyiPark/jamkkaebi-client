using System.Reflection;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 홈 상판의 흰 격자선을 확인한다. 선은 논리 격자(7×7)의 교점을 잇고, 상판 그림과 배치물 사이에 그리며,
    /// 놓을 칸을 고르거나 도깨비를 끄는 동안에만 보인다.
    /// </summary>
    public sealed class ExhibitionGridLinesTests
    {
        private GameObject _root;
        private ExhibitionGrid _grid;
        private ExhibitionSurface _surface;
        private SpriteRenderer _floor;
        private ExhibitionHousing _housing;
        private ExhibitionGridLines _lines;
        private Camera _camera;

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private static ExhibitionPlaceable Spirit(int relicId) =>
            new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, relicId, "도깨비 " + relicId);

        private static ExhibitionPlaceable Building(int id) =>
            new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, id, "건물 " + id);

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

            // 홈의 상판은 5번 그림이고, 그 SpriteRenderer에 ExhibitionSurface가 붙어 있다.
            var surfaceObject = new GameObject("Artwork 05", typeof(SpriteRenderer));
            surfaceObject.transform.SetParent(_root.transform, false);
            _floor = surfaceObject.GetComponent<SpriteRenderer>();
            _floor.sortingOrder = 100;
            _surface = surfaceObject.AddComponent<ExhibitionSurface>();
            SetField(_surface, "_grid", _grid);
            var content = new GameObject("Content"); content.transform.SetParent(surfaceObject.transform, false);

            _housing = _root.AddComponent<ExhibitionHousing>();
            SetField(_housing, "_surface", _surface);
            SetField(_housing, "_content", content.transform);
            // 편집 모드에서는 Unity가 Start를 부르지 않는다.
            typeof(ExhibitionHousing).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_housing, null);
            _lines = _root.GetComponent<ExhibitionGridLines>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_grid);
        }

        private Vector2 PointOf(Vector2Int cell) => _camera.WorldToScreenPoint(_surface.CellWorldPosition(cell));

        private static void AssertNear(Vector2 actual, Vector2 expected) =>
            Assert.That(Vector2.Distance(actual, expected), Is.LessThan(.0001f), $"{actual} != {expected}");

        /// <summary>LateUpdate가 하는 갱신. 편집 모드에서는 Unity가 부르지 않는다.</summary>
        private bool VisibleAfterRefresh()
        {
            _lines.Refresh();
            return _lines.IsVisible;
        }

        // ---------- 선의 자리 ----------

        [Test]
        public void Segments_JoinTheGridCornersIncludingTheBorder()
        {
            var segments = ExhibitionGridLines.Segments(_grid);

            Assert.That(_grid.Size, Is.EqualTo(new Vector2Int(7, 7)));
            Assert.That(segments, Has.Count.EqualTo(16), "7×7이면 U축으로 8개, V축으로 8개");
            for (int i = 0; i <= 7; i++)
            {
                // U값이 i인 선은 V 0~7을, V값이 i인 선은 U 0~7을 잇는다.
                AssertNear(segments[i].From, _grid.ToLocal(new Vector2(i, 0)));
                AssertNear(segments[i].To, _grid.ToLocal(new Vector2(i, 7)));
                AssertNear(segments[8 + i].From, _grid.ToLocal(new Vector2(0, i)));
                AssertNear(segments[8 + i].To, _grid.ToLocal(new Vector2(7, i)));
            }
            // 테두리는 상판 네 꼭짓점(후방·우측·좌측·전방)을 지난다.
            AssertNear(segments[0].From, new Vector2(0, .675f));
            AssertNear(segments[15].To, new Vector2(0, -1.725f));
        }

        [Test]
        public void Segments_EmptyForAnInvalidGrid()
        {
            SetField(_grid, "_size", new Vector2Int(0, 7));

            Assert.That(ExhibitionGridLines.Segments(_grid), Is.Empty);
            Assert.That(ExhibitionGridLines.Segments(null), Is.Empty);
        }

        [Test]
        public void LinesLieOnTheFloorBetweenTheArtworkAndPlacedObjects()
        {
            var segments = ExhibitionGridLines.Segments(_grid);
            var renderers = _surface.transform.Find("Grid Lines").GetComponentsInChildren<SpriteRenderer>(true);

            Assert.That(_lines.LineCount, Is.EqualTo(16));
            Assert.That(renderers, Has.Length.EqualTo(16));
            int layer = _root.GetComponent<MirrorSceneRoot>().RenderLayer;
            for (int i = 0; i < renderers.Length; i++)
            {
                var line = renderers[i].transform;
                var (from, to) = segments[i];
                // 상판 로컬 좌표에 놓여 상판의 시차·등장 위치를 그대로 따른다.
                Assert.That(line.parent.parent, Is.SameAs(_surface.transform));
                AssertNear(line.localPosition, (from + to) * .5f);
                Assert.That(line.localScale.x, Is.EqualTo((to - from).magnitude + ExhibitionGridLines.LineWidth).Within(.0001f));
                Assert.That(line.localScale.y, Is.EqualTo(ExhibitionGridLines.LineWidth).Within(.0001f));
                AssertNear(line.localRotation * Vector3.right, (to - from).normalized);
                Assert.That(renderers[i].color, Is.EqualTo(ExhibitionGridLines.LineColor));
                Assert.That((Vector3)(Vector4)renderers[i].color, Is.EqualTo(Vector3.one), "흰색");
                Assert.That(line.gameObject.layer, Is.EqualTo(layer), "홈 카메라가 그리는 레이어");
                // 상판 그림보다 위, 상판 위 어디에 선 배치물(깊이 보정 -50까지)보다도 아래다.
                Assert.That(renderers[i].sortingOrder, Is.GreaterThan(_floor.sortingOrder));
                Assert.That(renderers[i].sortingOrder, Is.LessThan(ExhibitionDepth.OrderFor(.675f, -50)));
            }
        }

        // ---------- 보이는 때 ----------

        [Test]
        public void HiddenUntilACellIsBeingChosen()
        {
            Assert.That(VisibleAfterRefresh(), Is.False, "평소에는 숨긴다");

            Assert.That(_housing.BeginPlacement(Spirit(2)), Is.True);
            Assert.That(VisibleAfterRefresh(), Is.True, "놓을 칸을 고르는 동안 보인다");

            _housing.SelectCell(new Vector2Int(2, 2));
            Assert.That(_housing.FindWanderer(2), Is.Not.Null);
            Assert.That(VisibleAfterRefresh(), Is.False, "놓고 나면 숨긴다");

            Assert.That(_housing.BeginPlacement(Building(3)), Is.True);
            Assert.That(VisibleAfterRefresh(), Is.True);
            _housing.ExecuteAction(0, HousingAction.Cancel);
            Assert.That(VisibleAfterRefresh(), Is.False, "취소하면 숨긴다");
        }

        [Test]
        public void ShownWhileMovingABuildingUntilItLands()
        {
            Assert.That(_housing.TryAddBuilding(Building(3), Vector2Int.zero), Is.True);
            Assert.That(VisibleAfterRefresh(), Is.False);

            Assert.That(_housing.BeginBuildingMove(3), Is.True);
            Assert.That(VisibleAfterRefresh(), Is.True, "옮길 칸을 고르는 동안 보인다");

            _housing.SelectCell(new Vector2Int(5, 5));
            Assert.That(_housing.FindBuilding(3).Cell, Is.EqualTo(new Vector2Int(4, 4)));
            Assert.That(VisibleAfterRefresh(), Is.False, "옮기고 나면 숨긴다");
        }

        [Test]
        public void ShownWhileDraggingASpirit()
        {
            var cell = new Vector2Int(1, 1);
            Assert.That(_housing.TryAddSpirit(Spirit(2), cell), Is.True);
            var spirit = _housing.FindWanderer(2);

            Assert.That(_housing.BeginSpiritDrag(spirit.WalkerId, PointOf(cell)), Is.True);
            Assert.That(VisibleAfterRefresh(), Is.True, "끄는 동안 보인다");

            _housing.EndSpiritDrag(PointOf(new Vector2Int(4, 2)));
            Assert.That(VisibleAfterRefresh(), Is.False, "놓으면 숨긴다");

            _housing.BeginSpiritDrag(spirit.WalkerId, PointOf(new Vector2Int(4, 2)));
            _housing.CancelSpiritDrag();
            Assert.That(VisibleAfterRefresh(), Is.False, "끌기를 취소해도 숨긴다");
        }

        [Test]
        public void HiddenWhileInputIsLocked()
        {
            // 도깨비·건물 상세, 가챠, 촬영 모드가 모두 이 잠금을 건다.
            Assert.That(_housing.BeginPlacement(Spirit(2)), Is.True);
            Assert.That(VisibleAfterRefresh(), Is.True);

            _housing.SetInteractionLocked(true);
            Assert.That(VisibleAfterRefresh(), Is.False);
            Assert.That(_housing.BeginPlacement(Spirit(2)), Is.False);
            Assert.That(VisibleAfterRefresh(), Is.False);

            _housing.SetInteractionLocked(false);
            Assert.That(VisibleAfterRefresh(), Is.False, "잠금을 풀어도 편집이 다시 시작되기 전에는 숨긴다");
        }

        [Test]
        public void FollowsTheFloorOpacity()
        {
            var renderer = _surface.transform.Find("Grid Lines").GetComponentInChildren<SpriteRenderer>(true);
            Assert.That(_housing.BeginPlacement(Spirit(2)), Is.True);

            var floor = _floor.color; floor.a = .5f; _floor.color = floor;
            Assert.That(VisibleAfterRefresh(), Is.True);
            Assert.That(renderer.color.a, Is.EqualTo(ExhibitionGridLines.LineColor.a * .5f).Within(.0001f));

            floor.a = 1; _floor.color = floor;
            _lines.Refresh();
            Assert.That(renderer.color.a, Is.EqualTo(ExhibitionGridLines.LineColor.a).Within(.0001f));
        }
    }
}
