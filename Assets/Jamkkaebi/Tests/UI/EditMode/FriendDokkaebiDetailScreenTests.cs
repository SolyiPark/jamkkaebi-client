using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Friends;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Tests.UI.Support;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 친구 전시관을 실제로 세워, 친구의 도깨비를 탭하면 손님으로 보는 상세 화면이 열리고 다시 누르기(인사)·닫기·방문 종료가
    /// 붙잡기와 셸 잠금을 바르게 되돌리는지 확인한다. 전시 응답은 그 자리에서 오는 대역이고, 대사 요청 경계도 응답 시점을 테스트가 정하는 대역이다.
    /// 걷기는 프레임마다 도는 갱신을 직접 불러 본다.
    /// </summary>
    public sealed class FriendDokkaebiDetailScreenTests
    {
        private const string Owner = "H2RX9KTA";
        private static readonly Vector2Int SpiritCell = new Vector2Int(1, 1);
        private static readonly Vector2Int OtherSpiritCell = new Vector2Int(5, 1);
        private static readonly Vector2Int BuildingCell = new Vector2Int(3, 4);

        private GameObject _root;
        private GameObject _canvas;
        private ExhibitionGrid _grid;
        private ExhibitionSurface _surface;
        private ExhibitionVisualCatalog _catalog;
        private Camera _camera;
        private RenderTexture _texture;
        private MirrorSceneRoot _sceneRoot;
        private FriendExhibitionRebuilder _rebuilder;
        private FriendDokkaebiDetailScreen _screen;
        private DokkaebiDetailView _view;
        private RecordingDialogueSource _dialogue;
        private SpiritVisitor _visitor;
        private readonly List<string> _log = new List<string>();

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private static T GetField<T>(object target, string name) =>
            (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

        [SetUp]
        public void SetUp()
        {
            _log.Clear();
            DokkaebiDetailLog.Sink = _log.Add;

            _grid = ScriptableObject.CreateInstance<ExhibitionGrid>();
            _catalog = ScriptableObject.CreateInstance<ExhibitionVisualCatalog>();
            _root = new GameObject("Friends");
            var cameraObject = new GameObject("Camera"); cameraObject.transform.SetParent(_root.transform, false);
            cameraObject.transform.localPosition = new Vector3(0, 0, -10);
            _camera = cameraObject.AddComponent<Camera>();
            _camera.orthographic = true; _camera.orthographicSize = 5;
            _texture = new RenderTexture(1080, 2400, 0);
            _camera.targetTexture = _texture;
            _sceneRoot = _root.AddComponent<MirrorSceneRoot>();
            _sceneRoot.sceneCamera = _camera;
            var cameraController = _root.AddComponent<ExhibitionCameraController>();
            JsonUtility.FromJsonOverwrite("{\"_transitionSeconds\":0}", cameraController);

            var surfaceObject = new GameObject("Surface"); surfaceObject.transform.SetParent(_root.transform, false);
            _surface = surfaceObject.AddComponent<ExhibitionSurface>();
            SetField(_surface, "_grid", _grid);
            var content = new GameObject("Content"); content.transform.SetParent(surfaceObject.transform, false);
            var stage = new GameObject("Stage"); stage.transform.SetParent(_root.transform, false);
            stage.SetActive(false);

            _rebuilder = _root.AddComponent<FriendExhibitionRebuilder>();
            _rebuilder.Configure(_sceneRoot, stage, _surface, content.transform, Array.Empty<ExhibitionLayer>(), _catalog, null);

            _canvas = new GameObject("Canvas", typeof(RectTransform));
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(540, 960);
            _screen = _root.AddComponent<FriendDokkaebiDetailScreen>();
            _screen.Configure(_rebuilder, _sceneRoot, (RectTransform)_canvas.transform);
            _dialogue = new RecordingDialogueSource();
            _screen.SetDialogueSource(_dialogue);
            _view = _screen.View;

            _visitor = new SpiritVisitor("손님", new[] { new DateTime(2026, 12, 9), new DateTime(2026, 12, 2) }, 2);
        }

        [TearDown]
        public void TearDown()
        {
            DokkaebiDetailLog.Sink = null;
            _view?.Destroy();
            Object.DestroyImmediate(_canvas);
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_grid);
            Object.DestroyImmediate(_catalog);
            Object.DestroyImmediate(_texture);
        }

        /// <summary>도깨비 둘과 건물 하나가 놓인 친구 전시관을 방문한다. 응답은 그 자리에서 온다.</summary>
        private void Visit(SpiritVisitor visitor = null)
        {
            var snapshot = new ExhibitionSnapshot(Owner, new[]
            {
                new SnapshotPlacement(false, 2, "향산이", SpiritCell),
                new SnapshotPlacement(false, 8, "말발굽", OtherSpiritCell),
                new SnapshotPlacement(true, 1, "석굴암", BuildingCell)
            }, visitor: visitor ?? _visitor);
            _rebuilder.Visit(Owner, new ImmediateBackend(snapshot));
            Assert.That(_rebuilder.Session.Scene, Is.Not.Null, "전시를 받았다");
            Assert.That(_rebuilder.Views, Has.Count.EqualTo(3), "방문 표현을 그렸다");
        }

        private VisitObject ObjectAt(Vector2Int cell) => _rebuilder.Views.Keys.Single(obj => obj.Placement.Anchor == cell);

        /// <summary>그 객체의 몸통을 누른다. 방문 표현의 터치 영역은 바닥 접점부터 위로 잡힌다.</summary>
        private bool Tap(VisitObject obj) =>
            _rebuilder.SelectAtTexturePoint(_camera.WorldToScreenPoint(_rebuilder.Views[obj].transform.position + Vector3.up * .2f));

        private bool Logged(string part) => _log.Exists(line => line.Contains(part));

        /// <summary>프레임마다 도는 걷기 갱신을 한 번 부른다. 다음 걸음을 바로 뗄 수 있게 쉬는 시간을 지운다.</summary>
        /// <param name="progress">이번 걸음에서 지난 시간을 한 칸 걷는 시간에 대한 비율로. 0.5와 1은 진행도도 정확히 그만큼이다.</param>
        private void StepWalking(float progress)
        {
            if (!GetField<bool>(_rebuilder, "_moving")) SetField(_rebuilder, "_nextWalk", float.NegativeInfinity);
            typeof(FriendExhibitionRebuilder).GetMethod("UpdateMovement", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_rebuilder, null);
            // 걸음을 뗐으면 이번 걸음의 진행 정도를 맞춰 한 번 더 돌린다.
            if (!GetField<bool>(_rebuilder, "_moving")) return;
            SetField(_rebuilder, "_moveStarted", Time.unscaledTime - progress * DokkaebiWanderPlan.SecondsPerCell);
            typeof(FriendExhibitionRebuilder).GetMethod("UpdateMovement", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_rebuilder, null);
        }

        // ---------- 열기 ----------

        [Test]
        public void TappingAFriendsSpiritOpensTheGuestDetailAndGreets()
        {
            Visit();
            VisitObject spirit = ObjectAt(SpiritCell);

            Assert.That(Tap(spirit), Is.True);

            Assert.That(_screen.IsOpen, Is.True);
            Assert.That(_screen.RelicId, Is.EqualTo(2));
            Assert.That(_screen.Target, Is.SameAs(spirit));
            Assert.That(_view.IsVisible && _view.Visiting, Is.True, "손님으로 보는 화면이다");
            Assert.That(_view.NameLabel.text, Is.EqualTo("향산이"), "친구가 지어 준 이름");
            Assert.That(_rebuilder.Held, Is.SameAs(spirit), "탭한 도깨비를 붙잡아 세운다");
            Assert.That(_rebuilder.SelectionController.Current, Is.Null, "고른 것은 풀고 상세 화면의 포커스만 남긴다");
            Assert.That(_rebuilder.CameraController.HasFocus, Is.True);
            Assert.That(_sceneRoot.NavigationLocked, Is.True);
            Assert.That(_sceneRoot.HideShellBars, Is.True, "상단 프로필 바도 숨긴다");
            Assert.That(_dialogue.Prepares, Is.EqualTo(new[] { 2 }));
            Assert.That(_dialogue.Requests, Is.EqualTo(new[] { (2, SpiritDialogueInput.Visit) }), "열면서 손님으로 인사를 청한다");
            Assert.That(_dialogue.Visits.Single().visitor, Is.SameAs(_visitor), "전시 응답의 방문 기록을 넘긴다");
            Assert.That(_view.BubbleLabel.text, Is.EqualTo("Visit"));
            Assert.That(_dialogue.Shown, Is.EqualTo(new[] { true }));
            Assert.That(Logged("친구 도깨비 열림 relicId=2"), Is.True);
        }

        [Test]
        public void VisitWithoutTheVisitorsRecordGreetsAsAnUnknownVisitor()
        {
            var snapshot = new ExhibitionSnapshot(Owner, new[] { new SnapshotPlacement(false, 2, "향산이", SpiritCell) });
            _rebuilder.Visit(Owner, new ImmediateBackend(snapshot));

            Assert.That(_screen.Open(ObjectAt(SpiritCell)), Is.True);

            Assert.That(_dialogue.Visits.Single().visitor, Is.SameAs(SpiritVisitor.Unknown));
        }

        [Test]
        public void TappingABuildingDoesNotOpenTheDetail()
        {
            Visit();

            Tap(ObjectAt(BuildingCell));

            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(_rebuilder.Held, Is.Null);
            Assert.That(_dialogue.Requests, Is.Empty);
        }

        [Test]
        public void WhileOpenTheExhibitionBehindCannotBeSelected()
        {
            Visit();
            Tap(ObjectAt(SpiritCell));

            Assert.That(Tap(ObjectAt(OtherSpiritCell)), Is.False);

            Assert.That(_screen.RelicId, Is.EqualTo(2), "다른 도깨비로 바뀌지 않는다");
            Assert.That(_dialogue.Requests, Has.Count.EqualTo(1));
        }

        // ---------- 다시 인사하기 ----------

        [Test]
        public void TappingTheHeldSpiritAsksForANewGreetingButNotWhileWaiting()
        {
            Visit();
            VisitObject spirit = ObjectAt(SpiritCell);
            Tap(spirit);
            _dialogue.Hold = true;

            Assert.That(Tap(spirit), Is.True, "붙잡은 도깨비를 누르면 받는다");

            Assert.That(_screen.WaitingForLine, Is.True);
            Assert.That(_view.BubbleLabel.text, Is.EqualTo(DokkaebiDetailView.WaitingText));
            Tap(spirit);
            Assert.That(_dialogue.Requests, Has.Count.EqualTo(2), "기다리는 동안 다시 누르면 새로 청하지 않는다");
            Assert.That(_dialogue.Cancels, Is.Empty, "기다리던 요청을 버리지도 않는다");

            _dialogue.Release();
            Assert.That(_screen.WaitingForLine, Is.False);

            _dialogue.Hold = false;
            Tap(spirit);
            Assert.That(_dialogue.Requests, Is.EqualTo(Enumerable.Repeat((2, SpiritDialogueInput.Visit), 3)),
                "열 때 한 번, 누를 때마다 한 번");
            Assert.That(_dialogue.Visits.Select(visit => visit.visitor), Is.All.SameAs(_visitor));
            Assert.That(_dialogue.Shown, Is.EqualTo(new[] { true, true, true }));
            Assert.That(_screen.IsOpen, Is.True, "누른다고 닫히거나 다른 화면으로 바뀌지 않는다");
            Assert.That(_rebuilder.Held, Is.SameAs(spirit));
        }

        [Test]
        public void TappingBesideTheHeldSpiritDoesNotGreet()
        {
            Visit();
            Tap(ObjectAt(SpiritCell));

            Assert.That(Tap(ObjectAt(BuildingCell)), Is.False);
            Assert.That(_rebuilder.SelectAtTexturePoint(Vector2.zero), Is.False, "화면 구석(빈 바닥)");

            Assert.That(_dialogue.Requests, Has.Count.EqualTo(1));
            Assert.That(_screen.RelicId, Is.EqualTo(2));
        }

        [Test]
        public void LineArrivingAfterClosingIsDropped()
        {
            Visit();
            _dialogue.Hold = true;
            Tap(ObjectAt(SpiritCell));

            _view.CloseButton.onClick.Invoke();
            _dialogue.Release();

            Assert.That(_dialogue.Shown, Is.EqualTo(new[] { false }), "닫은 뒤에 온 대사는 띄우지 않았다고 답한다");
            Assert.That(_view.IsVisible, Is.False);
            Assert.That(Logged("늦은 대사 버림 relicId=2"), Is.True);
        }

        // ---------- 닫기 ----------

        [Test]
        public void ClosingKeepsTheVisitsLockAndReleasesTheSpirit()
        {
            Visit();
            Assume.That(_sceneRoot.NavigationLocked, Is.True, "방문이 탭 이동을 잠가 두었다");
            Tap(ObjectAt(SpiritCell));

            _view.CloseButton.onClick.Invoke();

            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(_screen.RelicId, Is.Zero);
            Assert.That(_view.IsVisible, Is.False);
            Assert.That(_rebuilder.Held, Is.Null);
            Assert.That(_rebuilder.CameraController.HasFocus, Is.False);
            Assert.That(_sceneRoot.NavigationLocked, Is.True, "방문 중이므로 탭 이동은 잠긴 채 둔다");
            Assert.That(_sceneRoot.HideShellBars, Is.False);
            Assert.That(_dialogue.Cancels, Is.EqualTo(new[] { 2 }));
            Assert.That(Tap(ObjectAt(OtherSpiritCell)), Is.True, "닫으면 다시 고를 수 있다");
            Assert.That(_screen.RelicId, Is.EqualTo(8));
        }

        [Test]
        public void LeavingTheVisitClosesTheDetailBeforeRestoringTheShell()
        {
            Visit();
            Tap(ObjectAt(SpiritCell));

            _rebuilder.Leave();

            Assert.That(_screen.IsOpen, Is.False, "방문 표현을 지우기 전에 닫는다");
            Assert.That(_view.IsVisible, Is.False);
            Assert.That(_sceneRoot.NavigationLocked, Is.False, "방문 전의 값으로 돌아간다(상세 화면이 뒤늦게 잠그지 않는다)");
            Assert.That(_sceneRoot.HideShellBars, Is.False);
            Assert.That(_dialogue.Cancels, Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void ReloadingTheVisitClosesTheDetail()
        {
            Visit();
            Tap(ObjectAt(SpiritCell));

            Visit();

            Assert.That(_screen.IsOpen, Is.False, "다시 받은 전시의 새 표현에는 붙잡은 도깨비가 없다");
            Assert.That(_rebuilder.Held, Is.Null);
            Assert.That(_sceneRoot.NavigationLocked, Is.True, "방문은 이어진다");
        }

        // ---------- 걷기 ----------

        [Test]
        public void NobodyStartsWalkingWhileASpiritIsHeld()
        {
            Visit();
            VisitObject spirit = ObjectAt(SpiritCell);
            VisitObject other = ObjectAt(OtherSpiritCell);
            Tap(spirit);

            StepWalking(1);

            Assert.That(GetField<bool>(_rebuilder, "_moving"), Is.False, "붙잡은 동안에는 새 걸음을 떼지 않는다");
            Assert.That(spirit.Cell, Is.EqualTo(SpiritCell));
            Assert.That(other.Cell, Is.EqualTo(OtherSpiritCell));

            _view.CloseButton.onClick.Invoke();
            StepWalking(1);

            Assert.That(spirit.Cell, Is.Not.EqualTo(SpiritCell), "놓으면 다시 걷는다");
        }

        [Test]
        public void SpiritHeldMidStepStopsWhereItStandsUntilTheStepEnds()
        {
            Visit();
            VisitObject spirit = ObjectAt(SpiritCell);
            Transform view = _rebuilder.Views[spirit].transform;
            Vector3 start = view.localPosition;

            StepWalking(.5f);
            Vector3 halfway = view.localPosition;
            Assume.That(halfway, Is.Not.EqualTo(start), "걸음 중간이다");

            Assert.That(_screen.Open(spirit), Is.True);
            StepWalking(1);

            Assert.That(view.localPosition, Is.EqualTo(halfway), "남은 길을 걷지 않고 그 자리에 선다");
            Assert.That(GetField<bool>(_rebuilder, "_moving"), Is.False, "다른 도깨비의 걸음은 끝난다");

            // 닫으면 그 자리에서 다음 걸음을 뗀다. 남은 길을 한 번에 건너뛰지 않는다.
            _view.CloseButton.onClick.Invoke();
            StepWalking(0);
            Assert.That(view.localPosition, Is.EqualTo(halfway));
        }

        [Test]
        public void SpiritReleasedMidStepStaysPutWhenAnotherIsHeldInTheSameStep()
        {
            Visit();
            VisitObject first = ObjectAt(SpiritCell);
            VisitObject second = ObjectAt(OtherSpiritCell);
            Transform firstView = _rebuilder.Views[first].transform;
            Vector3 start = firstView.localPosition;

            StepWalking(.2f);
            Vector3 stopped = firstView.localPosition;
            Assume.That(stopped, Is.Not.EqualTo(start), "걸음 중간이다");

            // 같은 걸음 안에서 앞의 도깨비를 닫고 다른 도깨비를 연다.
            Assert.That(_screen.Open(first), Is.True);
            _view.CloseButton.onClick.Invoke();
            Assert.That(_screen.Open(second), Is.True);
            StepWalking(.6f);

            Assert.That(firstView.localPosition, Is.EqualTo(stopped), "앞서 멈춘 도깨비도 그 걸음이 끝날 때까지 그 자리에 둔다");
        }

        /// <summary>전시를 그 자리에서 돌려주는 대역. 코루틴이 이어 돌지 않는 편집 모드에서도 첫 구간에서 끝난다.</summary>
        private sealed class ImmediateBackend : IExhibitionBackend
        {
            private readonly ExhibitionSnapshot _snapshot;

            public ImmediateBackend(ExhibitionSnapshot snapshot) => _snapshot = snapshot;

            public IEnumerator GetExhibition(string friendCode, Action<ExhibitionSnapshot> completed, Action<string> failed)
            {
                completed(_snapshot);
                return Done();
            }

            public IEnumerator ClaimVisitReward(string friendCode, Action<int> completed, Action<string> failed)
            {
                completed(0);
                return Done();
            }

            private static IEnumerator Done()
            {
                yield break;
            }
        }
    }
}
