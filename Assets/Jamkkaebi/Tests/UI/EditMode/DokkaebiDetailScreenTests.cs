using System;
using System.Collections.Generic;
using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Tests.UI.Support;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 하우징을 실제로 세워 도깨비 상세 화면의 진입·잠금·이탈과, 상세 조회·대사 요청의 늦은 응답 처리를 확인한다.
    /// 백엔드와 대사 요청 경계는 응답 시점을 테스트가 정하는 대역이다. 실제 코루틴 수명과 화면 배치는 PlayMode 테스트가 본다.
    /// </summary>
    public sealed class DokkaebiDetailScreenTests
    {
        private static readonly DateTime Now = new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc);
        private static readonly Vector2Int ClearCell = new Vector2Int(1, 1);
        private static readonly Vector2Int FadedCell = new Vector2Int(5, 5);
        private static readonly Vector2Int ResealedCell = new Vector2Int(3, 2);
        private static readonly Vector2Int EmptyCell = new Vector2Int(2, 4);

        private GameObject _root;
        private ExhibitionGrid _grid;
        private ExhibitionSurface _surface;
        private ExhibitionHousing _housing;
        private ExhibitionCameraController _cameraController;
        private Camera _camera;
        private RenderTexture _texture;
        private MirrorSceneRoot _sceneRoot;
        private DokkaebiDetailScreen _screen;
        private DokkaebiDetailView _view;
        private HeldRelicDetailBackend _backend;
        private RecordingDialogueSource _dialogue;
        private DokkaebiWanderer _clear;
        private DokkaebiWanderer _faded;
        private DokkaebiWanderer _resealed;
        private readonly List<string> _log = new List<string>();
        private readonly List<int> _navigated = new List<int>();

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        [SetUp]
        public void SetUp()
        {
            _log.Clear(); _navigated.Clear();
            DokkaebiDetailLog.Sink = _log.Add;

            _grid = ScriptableObject.CreateInstance<ExhibitionGrid>();
            _root = new GameObject("Home");
            var cameraObject = new GameObject("Camera"); cameraObject.transform.SetParent(_root.transform, false);
            cameraObject.transform.localPosition = new Vector3(0, 0, -10);
            _camera = cameraObject.AddComponent<Camera>();
            _camera.orthographic = true; _camera.orthographicSize = 5;
            // 실제 홈처럼 세로 시안 비율(1080×2400) 렌더 텍스처에 그린다. 없으면 카메라와 화면 캔버스가 에디터 화면 크기를 따라가서
            // 배치 실행(가로 화면)에서는 캔버스 높이가 아래 판보다 낮아져 도깨비 자리가 화면 밖으로 밀린다.
            _texture = new RenderTexture(1080, 2400, 0);
            _camera.targetTexture = _texture;
            _sceneRoot = _root.AddComponent<MirrorSceneRoot>();
            _sceneRoot.sceneCamera = _camera;
            _cameraController = _root.AddComponent<ExhibitionCameraController>();
            _cameraController.Configure(_camera);
            JsonUtility.FromJsonOverwrite("{\"_transitionSeconds\":0}", _cameraController);

            var surfaceObject = new GameObject("Surface"); surfaceObject.transform.SetParent(_root.transform, false);
            _surface = surfaceObject.AddComponent<ExhibitionSurface>();
            SetField(_surface, "_grid", _grid);
            var content = new GameObject("Content"); content.transform.SetParent(surfaceObject.transform, false);

            _housing = _root.AddComponent<ExhibitionHousing>();
            SetField(_housing, "_surface", _surface);
            SetField(_housing, "_content", content.transform);
            // 편집 모드에서는 Unity가 Start를 부르지 않는다.
            typeof(ExhibitionHousing).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_housing, null);

            Assert.That(_housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 2, "목록 이름"), ClearCell), Is.True);
            Assert.That(_housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 8, "둘"), FadedCell), Is.True);
            Assert.That(_housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 9, "셋"), ResealedCell), Is.True);
            _clear = _housing.FindWanderer(2); _faded = _housing.FindWanderer(8); _resealed = _housing.FindWanderer(9);

            _backend = new HeldRelicDetailBackend(() => Now);
            _dialogue = new RecordingDialogueSource();
            _screen = _housing.DetailScreen;
            Assert.That(_screen, Is.Not.Null, "하우징이 상세 화면을 붙여야 한다");
            _screen.SetBackend(_backend, () => Now);
            _screen.SetDialogueSource(_dialogue);
            _screen.SetWorkbenchNavigation(relicId => { _navigated.Add(relicId); return true; });
            _view = _screen.View;
        }

        [TearDown]
        public void TearDown()
        {
            DokkaebiDetailLog.Sink = null;
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_grid);
            Object.DestroyImmediate(_texture);
        }

        /// <summary>격자 칸의 중심이 화면에 찍히는 좌표. 하우징이 받는 RT 좌표와 같은 공간이다.</summary>
        private Vector2 PointOf(Vector2Int cell) => _camera.WorldToScreenPoint(_surface.CellWorldPosition(cell));

        /// <summary>그 칸에 선 도깨비의 몸통을 누른다. 칸 중심은 바닥 접점이라 터치 영역의 아래쪽 가장자리에 걸린다.</summary>
        private void Tap(Vector2Int cell) =>
            _housing.SelectAtTexturePoint(_camera.WorldToScreenPoint(_surface.CellWorldPosition(cell) + Vector3.up * .2f));

        private bool Logged(string part) => _log.Exists(line => line.Contains(part));

        // ---------- 진입 ----------

        [Test]
        public void TappingASpiritOpensItsDetailAndLocksTheHome()
        {
            Tap(ClearCell);

            Assert.That(_screen.IsOpen, Is.True);
            Assert.That(_screen.RelicId, Is.EqualTo(2));
            Assert.That(_view.IsVisible, Is.True);
            Assert.That(_housing.InteractionLocked, Is.True);
            Assert.That(_housing.CanEdit, Is.False);
            Assert.That(_clear.Held && _clear.Paused, Is.True, "탭한 도깨비는 제자리에 선다");
            Assert.That(_faded.Paused, Is.False, "다른 도깨비는 계속 돌아다닌다");
            Assert.That(_sceneRoot.NavigationLocked, Is.True, "하단 탭 줄을 숨기는 잠금");
            Assert.That(_cameraController.HasFocus, Is.True);
            Assert.That(Logged("열림 relicId=2"), Is.True);
        }

        [Test]
        public void OpeningLeavesNoSelectionHighlight()
        {
            var renderers = _clear.GetComponentsInChildren<SpriteRenderer>(true);
            Assume.That(renderers, Is.Not.Empty);
            var alphas = Array.ConvertAll(renderers, renderer => renderer.color.a);

            Tap(ClearCell);

            Assert.That(_housing.SelectionController.Current, Is.Null, "선택은 화면을 열며 해제한다");
            for (int i = 0; i < renderers.Length; i++)
                Assert.That(renderers[i].color.a, Is.EqualTo(alphas[i]), "확대된 도깨비가 반투명하면 안 된다");
        }

        [Test]
        public void FocusPutsTheSpiritAboveThePanelAndZoomsPastTheViewLimit()
        {
            Tap(ClearCell);
            _view.SetReveal(1);
            _cameraController.Apply();

            Vector3 feet = _camera.WorldToViewportPoint(_clear.transform.position);
            Assert.That(feet.x, Is.EqualTo(.5f).Within(.001f), "도깨비는 가운데에 선다");
            Assert.That(feet.y, Is.EqualTo(1 - _view.FeetFromTop).Within(.001f));
            var design = (RectTransform)_view.Panel.parent;
            float panelTop = -_view.Panel.anchoredPosition.y / design.sizeDelta.y;
            Assert.That(1 - feet.y, Is.LessThan(panelTop), "바닥 접점이 아래 판보다 위에 있어야 판에 가려지지 않는다");

            Vector3 head = _camera.WorldToViewportPoint(_clear.transform.position + Vector3.up * .45f);
            Assert.That(head.y - feet.y, Is.EqualTo(DokkaebiDetailView.BodyFraction).Within(.01f), "더미 도깨비의 키가 무대에 맞게 확대된다");
            Assert.That(_camera.orthographicSize,
                Is.LessThan(ExhibitionCameraController.CalculateOrthographicSize(_camera.aspect, ExhibitionCameraController.MaximumViewZoom)),
                "기본 시점의 2배 상한보다 더 확대한다");
        }

        [Test]
        public void OpeningHidesBothShellBarsAndFocusUsesTheWholeScreen()
        {
            // 상세 화면은 배치 모드처럼 위아래 바를 모두 숨기고 화면 전체에 그린다. 바의 자리를 빼고 맞추면 도깨비가 내려앉는다.
            const float top = 250f / 2400;
            _sceneRoot.SetShellInsets(top, 0);
            Tap(ClearCell);
            _cameraController.Apply();

            Assert.That(_sceneRoot.HideShellBars, Is.True, "위쪽 프로필 바를 숨긴다");
            Assert.That(_sceneRoot.NavigationLocked, Is.True, "하단 탭 줄을 숨긴다");
            Vector3 feet = _camera.WorldToViewportPoint(_clear.transform.position);
            Assert.That(feet.y, Is.EqualTo(1 - _view.FeetFromTop).Within(.001f), "바닥 접점은 화면 전체의 비율 자리다");
            Vector3 head = _camera.WorldToViewportPoint(_clear.transform.position + Vector3.up * .45f);
            Assert.That(head.y - feet.y, Is.EqualTo(DokkaebiDetailView.BodyFraction).Within(.01f), "키도 화면 전체 높이에 맞춘다");
        }

        [Test]
        public void TappingTheFloorOrAnItemDoesNotOpen()
        {
            Tap(EmptyCell);

            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(_housing.InteractionLocked, Is.False);
        }

        // ---------- 열려 있는 동안의 잠금 ----------

        [Test]
        public void WhileOpenTapsSelectNothingAndTheSameSpiritDoesNotClose()
        {
            Tap(ClearCell);

            Tap(FadedCell);
            Assert.That(_screen.RelicId, Is.EqualTo(2), "다른 도깨비로 넘어가지 않는다");
            Assert.That(_housing.SelectionController.Current, Is.Null);

            Tap(ClearCell);
            Tap(EmptyCell);
            Assert.That(_screen.IsOpen, Is.True, "도깨비를 다시 탭하거나 배경을 탭해도 나가지 않는다");
            Assert.That(_housing.SelectionController.Current, Is.Null);
            Assert.That(_cameraController.HasFocus, Is.True, "탭이 포커스를 지우면 안 된다");
            Assert.That(_clear.Held, Is.True);
        }

        [Test]
        public void WhileOpenDraggingMenusAndPlacementAreRefused()
        {
            Tap(ClearCell);

            Assert.That(_housing.BeginSpiritDrag(_clear.WalkerId, PointOf(ClearCell)), Is.False, "보고 있는 도깨비를 끌 수 없다");
            Assert.That(_housing.BeginSpiritDrag(_faded.WalkerId, PointOf(FadedCell)), Is.False, "다른 도깨비도 끌 수 없다");
            Assert.That(_housing.IsDraggingSpirit, Is.False);

            Assert.That(_housing.BeginPlacement(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 5, "넷")), Is.False);

            _housing.ExecuteAction(_faded.WalkerId, HousingAction.Recall);
            Assert.That(_housing.FindWanderer(8), Is.Not.Null, "회수도 되지 않는다");
        }

        [Test]
        public void OpeningCancelsADragInProgressWithoutDroppingIt()
        {
            Assert.That(_housing.BeginSpiritDrag(_faded.WalkerId, PointOf(FadedCell)), Is.True);
            _housing.DragSpiritTo(PointOf(EmptyCell));

            Assert.That(_screen.Open(_clear), Is.True);

            Assert.That(_housing.IsDraggingSpirit, Is.False);
            Assert.That(_faded.PlacementCell, Is.EqualTo(FadedCell), "끌던 도깨비는 놓이지 않고 원래 자리로 돌아간다");
            Assert.That(_faded.Paused, Is.False);
            Assert.That(Vector3.Distance(_faded.transform.position, _surface.CellWorldPosition(FadedCell)), Is.LessThan(.001f));
        }

        [Test]
        public void HoldAndDragPauseAreCountedSeparately()
        {
            _clear.SetHeld(true);
            _clear.SetPaused(true);
            _clear.SetPaused(false);
            Assert.That(_clear.Paused, Is.True, "끌기의 정지를 풀어도 상세 화면이 붙잡고 있으면 걷지 않는다");

            _clear.SetHeld(false);
            Assert.That(_clear.Paused, Is.False);

            _clear.SetPaused(true);
            _clear.SetHeld(true);
            _clear.SetHeld(false);
            Assert.That(_clear.Paused, Is.True, "상세 화면이 놓아도 끌기가 멈춰 두었으면 걷지 않는다");
        }

        [Test]
        public void SavedLayoutIsStillRestoredWhileOpen()
        {
            Tap(ClearCell);

            // 서버 배치 복원은 편집 잠금과 무관해야 한다. 막히면 그 도깨비가 다음 송신에서 회수로 나간다.
            Assert.That(_housing.TryAddSpiritNear(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 5, "넷"), EmptyCell), Is.True);
            Assert.That(_housing.FindWanderer(5), Is.Not.Null);
        }

        // ---------- 이탈 ----------

        [Test]
        public void CloseButtonRestoresEverything()
        {
            Tap(ClearCell);

            _view.CloseButton.onClick.Invoke();

            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(_screen.RelicId, Is.Zero);
            Assert.That(_view.IsVisible, Is.False);
            Assert.That(_housing.InteractionLocked, Is.False);
            Assert.That(_housing.CanEdit, Is.True);
            Assert.That(_clear.Held || _clear.Paused, Is.False, "도깨비가 다시 걷는다");
            Assert.That(_sceneRoot.NavigationLocked, Is.False, "하단 탭 줄이 돌아온다");
            Assert.That(_sceneRoot.HideShellBars, Is.False, "위쪽 프로필 바가 돌아온다");
            Assert.That(_cameraController.HasFocus, Is.False);
            Assert.That(_dialogue.Cancels, Does.Contain(2), "진행 중 대사 요청을 버린다");
            Assert.That(Logged("닫힘 relicId=2"), Is.True);
        }

        [Test]
        public void AfterClosingTheHomeWorksAgainAndAnotherSpiritCanBeOpened()
        {
            Tap(ClearCell);
            _screen.Close();

            Assert.That(_housing.BeginSpiritDrag(_clear.WalkerId, PointOf(ClearCell)), Is.True, "닫으면 다시 끌 수 있다");
            _housing.CancelSpiritDrag();

            Tap(FadedCell);
            Assert.That(_screen.IsOpen, Is.True);
            Assert.That(_screen.RelicId, Is.EqualTo(8));
            Assert.That(_clear.Paused, Is.False);
            Assert.That(_faded.Held, Is.True);
        }

        [Test]
        public void FailingCancelStillRestoresEverything()
        {
            Tap(ClearCell);
            _dialogue.CancelFailure = new InvalidOperationException("취소 실패");

            Assert.Throws<InvalidOperationException>(() => _screen.Close());

            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(_housing.InteractionLocked, Is.False, "대사 경계의 취소가 실패해도 홈 잠금이 남으면 안 된다");
            Assert.That(_sceneRoot.NavigationLocked, Is.False);
            Assert.That(_sceneRoot.HideShellBars, Is.False);
            Assert.That(_clear.Held, Is.False);
            Assert.That(_cameraController.HasFocus, Is.False);
            Assert.That(_view.IsVisible, Is.False);
            _dialogue.CancelFailure = null;
        }

        [Test]
        public void DisabledScreenDoesNotOpen()
        {
            _screen.enabled = false;

            Assert.That(_screen.Open(_clear), Is.False);
            Tap(ClearCell);

            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(_housing.InteractionLocked, Is.False);
            Assert.That(_sceneRoot.NavigationLocked, Is.False);
            Assert.That(_clear.Held, Is.False);
        }

        [Test]
        public void ClosingTwiceIsHarmless()
        {
            Tap(ClearCell);
            _screen.Close();
            int lines = _log.Count;

            _screen.Close();

            Assert.That(_log.Count, Is.EqualTo(lines));
            Assert.That(_housing.InteractionLocked, Is.False);
        }

        [Test]
        public void WorkbenchButtonClosesFirstThenAsksTheShell()
        {
            bool closedBeforeNavigation = false;
            _screen.SetWorkbenchNavigation(relicId =>
            {
                closedBeforeNavigation = !_screen.IsOpen && !_sceneRoot.NavigationLocked;
                _navigated.Add(relicId);
                return true;
            });
            Tap(FadedCell);

            _view.WorkbenchButton.onClick.Invoke();

            Assert.That(_navigated, Is.EqualTo(new[] { 8 }));
            Assert.That(closedBeforeNavigation, Is.True, "탭 잠금을 먼저 풀어야 탭 전환 요청이 무시되지 않는다");
            Assert.That(Logged("작업대 상세로 이동 relicId=8"), Is.True);
        }

        [Test]
        public void WorkbenchButtonReportsWhenTheShellIsMissing()
        {
            _screen.SetWorkbenchNavigation(_ => false);
            Tap(ClearCell);

            _view.WorkbenchButton.onClick.Invoke();

            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(Logged("작업대 상세로 이동하지 못함 relicId=2"), Is.True);
        }

        // ---------- 수치(유물 상세 조회) ----------

        [Test]
        public void HeaderShowsTheListNameUntilTheDetailArrives()
        {
            _backend.Hold = true;

            Tap(ClearCell);

            Assert.That(_view.NameLabel.text, Is.EqualTo("목록 이름"));
            Assert.That(_view.ClarityLabel.text, Is.EqualTo(DokkaebiDetailData.Unknown));
            Assert.That(_view.IntimacyLevelLabel.text, Is.EqualTo(DokkaebiDetailData.Unknown), "모르는 값을 0으로 채우지 않는다");
            Assert.That(_view.IntimacyCountLabel.text, Is.EqualTo(DokkaebiDetailData.Unknown));
            Assert.That(_view.CountdownLabel.text, Is.Empty);

            _backend.Release();

            Assert.That(_view.NameLabel.text, Is.EqualTo(_backend.DetailOf(2).SpiritName));
            Assert.That(_view.ClarityLabel.text, Is.EqualTo("반짝"));
            Assert.That(_view.IntimacyLevelLabel.text, Is.EqualTo("1단계"), "작업대 정령 상세와 같은 게이지");
            Assert.That(_view.IntimacyCountLabel.text, Is.EqualTo("0/3"));
            Assert.That(_view.CountdownLabel.text, Does.StartWith("흐릿 상태까지 "), "작업대와 같은 남은 시간 줄");
            Assert.That(_view.WorkbenchEmphasized, Is.False);
            Assert.That(_backend.DetailRequests, Is.EqualTo(1), "열 때 한 번만 조회한다");
        }

        [Test]
        public void FadedSpiritEmphasizesTheWorkbenchButton()
        {
            Tap(FadedCell);

            Assert.That(_view.ClarityLabel.text, Is.EqualTo("흐릿"));
            Assert.That(_view.WorkbenchEmphasized, Is.True);
            Assert.That(_view.AskStatusButton.gameObject.activeSelf && _view.ListenStoryButton.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void ResealedSpiritLeavesOnlyTheWorkbenchButton()
        {
            Tap(ResealedCell);

            Assert.That(_view.ClarityLabel.text, Is.EqualTo("깜깜"));
            Assert.That(_view.AskStatusButton.gameObject.activeSelf, Is.False);
            Assert.That(_view.ListenStoryButton.gameObject.activeSelf, Is.False);
            Assert.That(_view.WorkbenchButton.gameObject.activeSelf, Is.True);
            Assert.That(_view.WorkbenchEmphasized, Is.True);
        }

        [Test]
        public void ChoicesHiddenForOneSpiritComeBackForTheNext()
        {
            Tap(ResealedCell);
            _screen.Close();

            Tap(ClearCell);

            Assert.That(_view.AskStatusButton.gameObject.activeSelf && _view.ListenStoryButton.gameObject.activeSelf, Is.True);
            Assert.That(_view.WorkbenchEmphasized, Is.False);
        }

        [Test]
        public void FailedDetailKeepsUnknownValuesAndIsNotRetried()
        {
            _backend.Failure = "서버에 닿지 못했어요.";

            Tap(ClearCell);

            Assert.That(_screen.IsOpen, Is.True, "수치를 못 받아도 화면은 열린다");
            Assert.That(_view.ClarityLabel.text, Is.EqualTo(DokkaebiDetailData.Unknown));
            Assert.That(_view.IntimacyLevelLabel.text, Is.EqualTo(DokkaebiDetailData.Unknown), "모의 값으로 바꾸지 않는다");
            Assert.That(_view.CountdownLabel.text, Is.Empty);
            Assert.That(_backend.DetailRequests, Is.EqualTo(1), "그 자리에서 다시 보내지 않는다");
            Assert.That(Logged("상세 조회 실패 relicId=2"), Is.True);
        }

        [Test]
        public void DetailThatArrivesAfterClosingIsDropped()
        {
            _backend.Hold = true;
            Tap(ClearCell);
            _screen.Close();

            _backend.Release();

            Assert.That(_view.IsVisible, Is.False);
            Assert.That(Logged("늦은 상세 조회 버림 relicId=2"), Is.True);
        }

        [Test]
        public void DetailOfAnEarlierSpiritDoesNotOverwriteTheCurrentOne()
        {
            _backend.Hold = true;
            Tap(ClearCell);
            _screen.Close();
            Action lateClear = _backend.Release;
            // 두 번째 조회는 바로 응답하게 하되, 첫 조회의 응답은 아직 붙잡아 둔다.
            _backend.Hold = false;
            var second = new HeldRelicDetailBackend(() => Now);
            _screen.SetBackend(second, () => Now);
            Tap(FadedCell);
            string name = _view.NameLabel.text;

            lateClear();

            Assert.That(_screen.RelicId, Is.EqualTo(8));
            Assert.That(_view.NameLabel.text, Is.EqualTo(name));
            Assert.That(_view.ClarityLabel.text, Is.EqualTo("흐릿"));
        }

        // ---------- 대사 ----------

        [Test]
        public void OpeningRequestsAGreetingAndShowsEllipsisWhileWaiting()
        {
            _dialogue.Hold = true;

            Tap(ClearCell);

            Assert.That(_dialogue.Requests, Is.EqualTo(new[] { (2, SpiritDialogueInput.Tap) }));
            Assert.That(_screen.WaitingForLine, Is.True);
            Assert.That(_view.BubbleVisible, Is.True);
            Assert.That(_view.BubbleLabel.text, Is.EqualTo(DokkaebiDetailView.WaitingText));
            Assert.That(_view.AskStatusButton.interactable || _view.ListenStoryButton.interactable, Is.False, "기다리는 동안 선택지는 잠긴다");
            Assert.That(_view.CloseButton.interactable && _view.WorkbenchButton.interactable, Is.True, "닫기와 작업대 이동은 늘 누를 수 있다");

            _dialogue.Release();

            Assert.That(_screen.WaitingForLine, Is.False);
            Assert.That(_view.BubbleLabel.text, Is.EqualTo("Tap"));
            Assert.That(_view.AskStatusButton.interactable && _view.ListenStoryButton.interactable, Is.True);
        }

        [Test]
        public void ChoiceButtonsRequestTheirInputs()
        {
            Tap(ClearCell);

            _view.AskStatusButton.onClick.Invoke();
            Assert.That(_view.BubbleLabel.text, Is.EqualTo("AskStatus"));
            _view.ListenStoryButton.onClick.Invoke();
            Assert.That(_view.BubbleLabel.text, Is.EqualTo("ListenStory"));

            Assert.That(_dialogue.Requests, Is.EqualTo(new[]
            {
                (2, SpiritDialogueInput.Tap), (2, SpiritDialogueInput.AskStatus), (2, SpiritDialogueInput.ListenStory)
            }));
        }

        [Test]
        public void LineThatArrivesAfterClosingIsDropped()
        {
            _dialogue.Hold = true;
            Tap(ClearCell);
            _screen.Close();

            _dialogue.Release();

            Assert.That(_view.BubbleVisible, Is.False, "닫힌 뒤에 말풍선이 뜨면 안 된다");
            Assert.That(_view.IsVisible, Is.False);
            Assert.That(Logged("늦은 대사 버림 relicId=2 입력=Tap"), Is.True);
        }

        [Test]
        public void SupersededRequestIsCancelledAndItsLineIsDropped()
        {
            _dialogue.Hold = true;
            Tap(ClearCell);

            // 잠긴 버튼은 화면에서 누를 수 없다. 경계가 밀려난 요청을 돌려주는 경우를 만들려고 직접 부른다.
            _view.AskStatusButton.onClick.Invoke();
            Assert.That(_dialogue.Cancels, Is.EqualTo(new[] { 2 }), "앞선 요청을 버린다");

            _dialogue.Release();

            Assert.That(_view.BubbleLabel.text, Is.EqualTo("AskStatus"), "나중 요청의 대사만 뜬다");
            Assert.That(Logged("늦은 대사 버림 relicId=2 입력=Tap"), Is.True);
            Assert.That(_screen.WaitingForLine, Is.False);
        }

        [Test]
        public void LineOfAnEarlierSpiritDoesNotShowOnTheNextOne()
        {
            _dialogue.Hold = true;
            Tap(ClearCell);
            _screen.Close();
            Tap(FadedCell);

            _dialogue.Release();

            Assert.That(_screen.RelicId, Is.EqualTo(8));
            Assert.That(_view.BubbleLabel.text, Is.EqualTo("Tap"), "지금 도깨비의 인사");
            Assert.That(Logged("늦은 대사 버림 relicId=2"), Is.True);
            Assert.That(Logged("대사 표시 relicId=8"), Is.True);
        }

        [Test]
        public void SilentReactionHidesTheBubble()
        {
            _dialogue.Reply = _ => new SpiritDialogueLine(null, SpiritDialogueAction.Struggle);

            Tap(ClearCell);

            Assert.That(_view.BubbleVisible, Is.False);
            Assert.That(_view.AskStatusButton.interactable, Is.True);
            Assert.That(Logged("대사 없음 relicId=2"), Is.True);
        }

        [Test]
        public void ActionWithoutAnAnimationIsReportedToTheConsole()
        {
            _dialogue.Reply = _ => new SpiritDialogueLine("반가워", SpiritDialogueAction.Positive);

            Tap(ClearCell);

            // 기뻐함은 리그의 감사(Thankful) 트리거로 재생한다. 이 테스트의 도깨비는 애니메이터 없는 더미 그림이다.
            Assert.That(Logged("행동 요청됨 relicId=2 행동=Thankful, 애니메이터에 없어 재생 생략"), Is.True);
            Assert.That(_log, Has.All.StartsWith(DokkaebiDetailLog.Tag), "같은 꼬리표로 걸러 볼 수 있어야 한다");
        }

        [Test]
        public void IdleActionIsNotReported()
        {
            Tap(ClearCell);

            Assert.That(Logged("행동"), Is.False);
        }

        // ---------- 첫 대사: 상세 조회가 끝난 뒤에, 상태에 맞는 입력으로 ----------

        [Test]
        public void FirstLineWaitsForTheDetailSoAGreetingNeverFlashesBeforeARequestForCare()
        {
            _backend.Hold = true;

            Tap(ResealedCell);

            Assert.That(_dialogue.Requests, Is.Empty, "재봉인인지 알기 전에는 요청하지 않는다");
            Assert.That(_screen.WaitingForLine, Is.True);
            Assert.That(_view.BubbleLabel.text, Is.EqualTo(DokkaebiDetailView.WaitingText), "그동안 말풍선은 말줄임이다");
            Assert.That(_view.AskStatusButton.interactable || _view.ListenStoryButton.interactable, Is.False);

            _backend.Release();

            Assert.That(_dialogue.Requests, Is.EqualTo(new[] { (9, SpiritDialogueInput.AskStatus) }),
                "재봉인이면 인사 대신 닦아 달라는 부탁(안부)을 요청한다");
            Assert.That(_dialogue.Cancels, Is.Empty, "보낸 요청이 없으니 버릴 것도 없다");
            Assert.That(_screen.WaitingForLine, Is.False);
            Assert.That(_view.BubbleLabel.text, Is.EqualTo("AskStatus"));
        }

        [Test]
        public void FirstLineIsAGreetingUnlessTheSpiritIsResealed()
        {
            Tap(ClearCell);
            _screen.Close();
            Tap(FadedCell);

            Assert.That(_dialogue.Requests, Is.EqualTo(new[] { (2, SpiritDialogueInput.Tap), (8, SpiritDialogueInput.Tap) }));
            Assert.That(DokkaebiDetailScreen.FirstInput(_backend.DetailOf(9)), Is.EqualTo(SpiritDialogueInput.AskStatus));
            Assert.That(DokkaebiDetailScreen.FirstInput(null), Is.EqualTo(SpiritDialogueInput.Tap));
        }

        [Test]
        public void FailedDetailStillRequestsAGreetingWithUnknownState()
        {
            _backend.Failure = "서버에 닿지 못했어요.";

            Tap(ResealedCell);

            Assert.That(_dialogue.Requests, Is.EqualTo(new[] { (9, SpiritDialogueInput.Tap) }), "조회가 실패하면 탭 인사를 보낸다");
            Assert.That(_dialogue.States[0], Is.SameAs(SpiritDialogueState.Unknown), "모의 값으로 채우지 않는다");
            Assert.That(_view.BubbleLabel.text, Is.EqualTo("Tap"));
        }

        [Test]
        public void RequestsCarryTheStateTheDetailGave()
        {
            Tap(FadedCell);
            _view.AskStatusButton.onClick.Invoke();

            var detail = _backend.DetailOf(8);
            Assert.That(_dialogue.States, Has.Count.EqualTo(2));
            foreach (SpiritDialogueState state in _dialogue.States)
            {
                Assert.That(state.Clarity, Is.EqualTo(detail.Clarity));
                Assert.That(state.LastPurifiedAt, Is.EqualTo(detail.LastPurifiedAt), "UTC 그대로 넘긴다. 한국 시간으로는 대사 쪽이 바꾼다");
                Assert.That(state.CareCount, Is.EqualTo(detail.CareCount));
            }
        }

        [Test]
        public void ClosingWhileWaitingForTheDetailRequestsNothingLater()
        {
            _backend.Hold = true;
            Tap(ClearCell);
            _screen.Close();

            _backend.Release();

            Assert.That(_dialogue.Requests, Is.Empty, "닫은 뒤에 온 상세 조회는 대사를 요청하지 않는다");
            Assert.That(_screen.WaitingForLine, Is.False);
            Assert.That(_view.BubbleVisible, Is.False);
        }

        // ---------- 띄웠는지 돌려주기, 생각 중 글 ----------

        [Test]
        public void ScreenTellsTheSourceWhetherItShowedTheLine()
        {
            _dialogue.Hold = true;
            Tap(ClearCell);
            _view.AskStatusButton.onClick.Invoke();

            _dialogue.Release();

            Assert.That(_dialogue.Shown, Is.EqualTo(new[] { false, true }),
                "밀려난 인사는 버렸다고, 안부 대답은 띄웠다고 답한다. 버린 이야기가 들려준 것으로 남지 않게 한다");

            _dialogue.Hold = true;
            _view.ListenStoryButton.onClick.Invoke();
            _screen.Close();
            _dialogue.Release();
            Assert.That(_dialogue.Shown, Is.EqualTo(new[] { false, true, false }), "닫은 뒤에 온 이야기는 버렸다고 답한다");
        }

        [Test]
        public void ThinkingTextReplacesTheEllipsisUntilTheLineArrives()
        {
            _dialogue.Hold = true;
            Tap(ClearCell);

            _dialogue.Think("음...");

            Assert.That(_view.BubbleLabel.text, Is.EqualTo("음..."));
            Assert.That(_screen.WaitingForLine, Is.True, "생각 중에도 선택지는 잠겨 있다");
            Assert.That(_view.AskStatusButton.interactable, Is.False);

            _dialogue.Release();
            Assert.That(_view.BubbleLabel.text, Is.EqualTo("Tap"));
        }

        [Test]
        public void LateThinkingTextNeverCoversAShownLineOrReopensAClosedBubble()
        {
            Tap(ClearCell);
            Assume.That(_view.BubbleLabel.text, Is.EqualTo("Tap"));

            // 응답을 받은 요청의 알림이 늦게 왔다.
            _dialogue.Think("음...");
            Assert.That(_view.BubbleLabel.text, Is.EqualTo("Tap"), "늦게 온 알림이 띄운 대사를 덮으면 안 된다");

            // 밀려난 요청의 알림.
            _dialogue.Hold = true;
            _view.AskStatusButton.onClick.Invoke();
            _view.ListenStoryButton.onClick.Invoke();
            _dialogue.Think("");
            Assert.That(_view.BubbleLabel.text, Is.EqualTo(DokkaebiDetailView.WaitingText), "빈 글은 말줄임을 지우지 않는다");

            _screen.Close();
            _dialogue.Think("음...");
            Assert.That(_view.BubbleVisible, Is.False, "닫힌 뒤에 말풍선이 뜨면 안 된다");
        }

        // ---------- 미리 읽기 ----------

        [Test]
        public void OpeningTellsTheSourceToPrepareThatSpiritBeforeTheDetailArrives()
        {
            _backend.Hold = true;

            Tap(FadedCell);

            Assert.That(_dialogue.Prepares, Is.EqualTo(new[] { 8 }), "상세 조회를 기다리는 동안 그 도깨비의 말투를 미리 읽혀 둔다");
            Assert.That(_dialogue.Requests, Is.Empty);

            _backend.Release();
            _view.AskStatusButton.onClick.Invoke();
            Assert.That(_dialogue.Prepares, Has.Count.EqualTo(1), "화면을 열 때 한 번만 알린다");

            _screen.Close();
            Assert.That(_dialogue.Cancels, Does.Contain(8), "닫을 때의 취소가 미리 읽기도 멈춘다");
        }

        // ---------- 관리 뒤 감사 ----------

        [Test]
        public void SpiritThatOwesThanksOpensWithThanksAndStopsOwingOnceShown()
        {
            _dialogue.Owing.Add(2);
            _backend.Hold = true;

            Tap(ClearCell);
            Assert.That(_dialogue.Requests, Is.Empty, "감사도 상세 조회를 기다린다. 관리 횟수를 알아야 주인을 어떻게 부를지 정해진다");

            _backend.Release();

            Assert.That(_dialogue.Requests, Is.EqualTo(new[] { (2, SpiritDialogueInput.Care) }), "인사 대신 감사를 청한다");
            Assert.That(_dialogue.States[0].CareCount, Is.EqualTo(_backend.DetailOf(2).CareCount));
            Assert.That(_view.BubbleLabel.text, Is.EqualTo("Care"));
            Assert.That(_dialogue.OwesThanks(2), Is.False, "띄웠으니 전한 것이다");

            _backend.Hold = false;
            _screen.Close();
            Tap(ClearCell);
            Assert.That(_dialogue.Requests[1], Is.EqualTo((2, SpiritDialogueInput.Tap)), "다음에 열 때는 평소 인사다");
        }

        [Test]
        public void ThanksComeBeforeTheRequestForCareOfAResealedSpirit()
        {
            _dialogue.Owing.Add(9);

            Tap(ResealedCell);

            Assert.That(_dialogue.Requests, Is.EqualTo(new[] { (9, SpiritDialogueInput.Care) }));
            Assert.That(DokkaebiDetailScreen.FirstInput(_backend.DetailOf(9), owesThanks: true), Is.EqualTo(SpiritDialogueInput.Care));
            Assert.That(DokkaebiDetailScreen.FirstInput(_backend.DetailOf(9), owesThanks: false), Is.EqualTo(SpiritDialogueInput.AskStatus));
            Assert.That(DokkaebiDetailScreen.FirstInput(_backend.DetailOf(2), owesThanks: false), Is.EqualTo(SpiritDialogueInput.Tap));
        }

        [Test]
        public void ThanksThatWereNotShownAreOfferedAgainNextTime()
        {
            _dialogue.Owing.Add(2);
            _dialogue.Hold = true;
            Tap(ClearCell);
            _screen.Close();

            _dialogue.Release();

            Assert.That(_dialogue.Shown, Is.EqualTo(new[] { false }));
            Assert.That(_dialogue.OwesThanks(2), Is.True, "닫은 뒤에 온 감사는 전한 것이 아니다");

            _dialogue.Hold = false;
            Tap(ClearCell);
            Assert.That(_dialogue.Requests[1], Is.EqualTo((2, SpiritDialogueInput.Care)));
            Assert.That(_dialogue.OwesThanks(2), Is.False);
        }

        [Test]
        public void ThanksWaitForAnotherVisitWhenTheDetailFailed()
        {
            _dialogue.Owing.Add(2);
            _backend.Failure = "서버에 닿지 못했어요.";

            Tap(ClearCell);

            Assert.That(_dialogue.Requests, Is.EqualTo(new[] { (2, SpiritDialogueInput.Tap) }), "상세를 모르면 탭 인사를 한다");
            Assert.That(_dialogue.OwesThanks(2), Is.True, "감사는 남겨 두었다가 다음에 전한다");
            Assert.That(DokkaebiDetailScreen.FirstInput(null, owesThanks: true), Is.EqualTo(SpiritDialogueInput.Tap));
        }

        // ---------- 처음 깨어남의 감사 ----------

        [Test]
        public void AwakenedSpiritThanksOnceInsteadOfGreeting()
        {
            _dialogue.Awakened.Add(2);

            Tap(ClearCell);

            Assert.That(_dialogue.Requests, Is.EqualTo(new[] { (2, SpiritDialogueInput.Awaken) }));
            Assert.That(_view.BubbleLabel.text, Is.EqualTo("Awaken"));
            Assert.That(_dialogue.OwesAwakening(2), Is.False, "띄웠으니 전한 것이다");

            _screen.Close();
            Tap(ClearCell);
            Assert.That(_dialogue.Requests[1], Is.EqualTo((2, SpiritDialogueInput.Tap)), "다음에 열 때는 평소 인사다");
        }

        [Test]
        public void AwakeningComesBeforeCareThanksWhichWaitForTheNextVisit()
        {
            _dialogue.Awakened.Add(9);
            _dialogue.Owing.Add(9);

            Tap(ResealedCell);

            Assert.That(_dialogue.Requests, Is.EqualTo(new[] { (9, SpiritDialogueInput.Awaken) }));
            Assert.That(_dialogue.OwesThanks(9), Is.True, "관리 감사는 남아 있다");

            _screen.Close();
            Tap(ResealedCell);
            Assert.That(_dialogue.Requests[1], Is.EqualTo((9, SpiritDialogueInput.Care)), "다음에 열 때 관리 감사를 전한다");
            Assert.That(DokkaebiDetailScreen.FirstInput(_backend.DetailOf(9), owesThanks: true, owesAwakening: true),
                Is.EqualTo(SpiritDialogueInput.Awaken));
        }

        [Test]
        public void AwakeningThatWasNotShownIsOfferedAgainNextTime()
        {
            _dialogue.Awakened.Add(2);
            _dialogue.Hold = true;
            Tap(ClearCell);
            _screen.Close();

            _dialogue.Release();

            Assert.That(_dialogue.Shown, Is.EqualTo(new[] { false }));
            Assert.That(_dialogue.OwesAwakening(2), Is.True, "닫은 뒤에 온 대사는 전한 것이 아니다");

            _dialogue.Hold = false;
            Tap(ClearCell);
            Assert.That(_dialogue.Requests[1], Is.EqualTo((2, SpiritDialogueInput.Awaken)));
            Assert.That(_dialogue.OwesAwakening(2), Is.False);
        }

        [Test]
        public void AwakeningIsGivenEvenWhenTheDetailFailed()
        {
            _dialogue.Awakened.Add(2);
            _backend.Failure = "서버에 닿지 못했어요.";

            Tap(ClearCell);

            Assert.That(_dialogue.Requests, Is.EqualTo(new[] { (2, SpiritDialogueInput.Awaken) }),
                "정해진 대사라 정령의 상태를 몰라도 전한다");
            Assert.That(_dialogue.OwesAwakening(2), Is.False);
            Assert.That(DokkaebiDetailScreen.FirstInput(null, owesThanks: true, owesAwakening: true),
                Is.EqualTo(SpiritDialogueInput.Awaken));
        }

        // ---------- 이름 짓기 반응 ----------

        [Test]
        public void NamedSpiritReactsOnceInsteadOfGreeting()
        {
            _dialogue.Named.Add(2);

            Tap(ClearCell);

            Assert.That(_dialogue.Requests, Is.EqualTo(new[] { (2, SpiritDialogueInput.Name) }));
            Assert.That(_dialogue.States[0].CareCount, Is.EqualTo(_backend.DetailOf(2).CareCount), "관리 횟수를 함께 넘긴다");
            Assert.That(_dialogue.OwesNaming(2), Is.False, "띄웠으니 보인 것이다");

            _screen.Close();
            Tap(ClearCell);
            Assert.That(_dialogue.Requests[1], Is.EqualTo((2, SpiritDialogueInput.Tap)), "다음에 열 때는 평소 인사다");
        }

        [Test]
        public void WaitingReactionsAreGivenOnePerVisitInOrder()
        {
            _dialogue.Awakened.Add(9);
            _dialogue.Named.Add(9);
            _dialogue.Owing.Add(9);

            Tap(ResealedCell);
            _screen.Close();
            Tap(ResealedCell);
            _screen.Close();
            Tap(ResealedCell);
            _screen.Close();
            Tap(ResealedCell);

            Assert.That(_dialogue.Requests, Is.EqualTo(new[]
            {
                (9, SpiritDialogueInput.Awaken), (9, SpiritDialogueInput.Name), (9, SpiritDialogueInput.Care),
                (9, SpiritDialogueInput.AskStatus)
            }), "처음 깨어남, 이름 짓기 반응, 관리 감사 순으로 열 때마다 하나씩 전한다");
            var resealed = _backend.DetailOf(9);
            Assert.That(DokkaebiDetailScreen.FirstInput(resealed, owesThanks: true, owesAwakening: false, owesNaming: true),
                Is.EqualTo(SpiritDialogueInput.Name));
        }

        [Test]
        public void NamingReactionWaitsForAnotherVisitWhenTheDetailFailed()
        {
            _dialogue.Named.Add(2);
            _backend.Failure = "서버에 닿지 못했어요.";

            Tap(ClearCell);

            Assert.That(_dialogue.Requests, Is.EqualTo(new[] { (2, SpiritDialogueInput.Tap) }), "상세를 모르면 탭 인사를 한다");
            Assert.That(_dialogue.OwesNaming(2), Is.True, "반응은 남겨 두었다가 다음에 보인다");
            Assert.That(DokkaebiDetailScreen.FirstInput(null, owesNaming: true), Is.EqualTo(SpiritDialogueInput.Tap));
        }

        // ---------- 들려줄 이야기가 없는 정령 ----------

        [Test]
        public void SpiritWithoutStoriesHidesTheStoryButtonOnly()
        {
            _dialogue.WithoutStories.Add(2);
            _backend.Hold = true;

            Tap(ClearCell);
            Assert.That(_view.ListenStoryButton.gameObject.activeSelf, Is.False, "상세 조회 전에도 숨긴다");

            _backend.Release();
            Assert.That(_view.ListenStoryButton.gameObject.activeSelf, Is.False);
            Assert.That(_view.AskStatusButton.gameObject.activeSelf, Is.True, "인사와 안부는 공용 기본 대사로 나온다");
            Assert.That(_view.WorkbenchButton.gameObject.activeSelf, Is.True);

            _screen.Close();
            Tap(FadedCell);
            Assert.That(_view.ListenStoryButton.gameObject.activeSelf, Is.True, "이야기가 있는 정령에서는 다시 보인다");
        }

        [Test]
        public void DialogueSourceCannotBeSwappedWhileOpen()
        {
            Tap(ClearCell);

            Assert.Throws<InvalidOperationException>(() => _screen.SetDialogueSource(new RecordingDialogueSource()));
            Assert.Throws<ArgumentNullException>(() => _screen.SetDialogueSource(null));
        }
    }
}
