using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 하우징을 실제로 세워 건물 상세 화면의 진입·잠금·이탈과 배치·회전 버튼, 상세 조회의 늦은 응답 처리를 확인한다.
    /// 서버 조회는 응답 시점을 테스트가 정하는 대역이다. 실제 코루틴 수명과 화면 배치는 PlayMode 테스트가 본다.
    /// </summary>
    public sealed class BuildingDetailScreenTests
    {
        private static readonly Vector2Int Anchor = new Vector2Int(2, 2);

        private GameObject _root;
        private ExhibitionGrid _grid;
        private ExhibitionSurface _surface;
        private ExhibitionHousing _housing;
        private Camera _camera;
        private MirrorSceneRoot _sceneRoot;
        private CollectionCatalog _catalog;
        private BuildingDetailScreen _screen;
        private BuildingDetailView _view;
        private readonly List<(int buildingId, Action<ServerApiResult> answer)> _asked = new List<(int, Action<ServerApiResult>)>();

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        [SetUp]
        public void SetUp()
        {
            _asked.Clear();
            _catalog = ScriptableObject.CreateInstance<CollectionCatalog>();
            _catalog.Configure(
                new[] { new CollectionEraDefinition("samguk", "삼국", "옛날", "세 나라가 겨루던 시대.", "석굴암", Color.red) },
                new[]
                {
                    new CollectionRelicDefinition("samguk-turtle-water-dropper", "samguk", "거북이 모양 연적", "거북이", "", "", Color.blue),
                    new CollectionRelicDefinition("samguk-incense-burner", "samguk", "금동대향로", "향산이", "", "", Color.blue)
                });

            _grid = ScriptableObject.CreateInstance<ExhibitionGrid>();
            _root = new GameObject("Home");
            var cameraObject = new GameObject("Camera"); cameraObject.transform.SetParent(_root.transform, false);
            cameraObject.transform.localPosition = new Vector3(0, 0, -10);
            _camera = cameraObject.AddComponent<Camera>();
            _camera.orthographic = true; _camera.orthographicSize = 5;
            _sceneRoot = _root.AddComponent<MirrorSceneRoot>();
            _sceneRoot.sceneCamera = _camera;

            var surfaceObject = new GameObject("Surface"); surfaceObject.transform.SetParent(_root.transform, false);
            _surface = surfaceObject.AddComponent<ExhibitionSurface>();
            SetField(_surface, "_grid", _grid);
            var content = new GameObject("Content"); content.transform.SetParent(surfaceObject.transform, false);

            _housing = _root.AddComponent<ExhibitionHousing>();
            SetField(_housing, "_surface", _surface);
            SetField(_housing, "_content", content.transform);
            // 편집 모드에서는 Unity가 Start를 부르지 않는다.
            typeof(ExhibitionHousing).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_housing, null);

            Assert.That(_housing.TryAddBuilding(new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, 1, "홈의 이름"), Anchor), Is.True);
            Assert.That(_housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 2, "지어 준 이름"), new Vector2Int(6, 6)), Is.True);

            _screen = _housing.BuildingScreen;
            Assert.That(_screen, Is.Not.Null, "하우징이 건물 상세 화면을 붙여야 한다");
            _screen.SetSource(Fetch, _catalog);
            _view = _screen.View;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_grid);
            Object.DestroyImmediate(_catalog);
        }

        /// <summary>응답을 테스트가 줄 때까지 붙들어 두는 조회.</summary>
        private IEnumerator Fetch(int buildingId, Action<ServerApiResult> completed)
        {
            _asked.Add((buildingId, completed));
            yield break;
        }

        private static ServerApiResult Ok(string json) =>
            new ServerApiResult(true, "S000", "성공", JToken.Parse(json.Replace('\'', '"')), 200);

        private ExhibitionBuilding Building => _housing.FindBuilding(1);

        private void TapBuilding() => _housing.SelectAtTexturePoint(_camera.WorldToScreenPoint(Building.transform.position));

        // ---------- 진입 ----------

        [Test]
        public void TappingABuildingOpensItsDetailAndLocksTheHome()
        {
            TapBuilding();

            Assert.That(_screen.IsOpen, Is.True);
            Assert.That(_screen.BuildingId, Is.EqualTo(1));
            Assert.That(_view.IsVisible, Is.True);
            Assert.That(_housing.InteractionLocked, Is.True);
            Assert.That(_housing.CanEdit, Is.False);
            Assert.That(_sceneRoot.NavigationLocked, Is.True, "열려 있는 동안 탭 줄을 숨긴다");
            Assert.That(_housing.SelectionController.Current, Is.Null, "선택 강조는 남기지 않는다");
            Assert.That(_asked, Has.Count.EqualTo(1));
            Assert.That(_asked[0].buildingId, Is.EqualTo(1));
            Assert.That(_screen.Loading, Is.True);

            // 답이 오기 전: 이름은 홈의 것, 시대와 도깨비는 도감의 것, 획득일과 이야기는 기다리는 글자다.
            Assert.That(_view.NameLabel.text, Is.EqualTo("홈의 이름"));
            Assert.That(_view.EraLabel.text, Is.EqualTo("삼국 · 옛날"));
            Assert.That(_view.AcquiredLabel.text, Is.EqualTo("획득일 " + BuildingDetailData.Waiting));
            Assert.That(_view.StoryLabel.text, Is.EqualTo(BuildingDetailData.Waiting));
            Assert.That(_view.ResidentCount, Is.EqualTo(2));
            Assert.That(_view.ResidentSpiritName(0), Is.EqualTo("거북이"));
            Assert.That(_view.ResidentRelicName(0), Is.EqualTo("거북이 모양 연적"));
            Assert.That(_view.ResidentSpiritName(1), Is.EqualTo("지어 준 이름"), "홈이 아는 이름을 쓴다");
            Assert.That(_view.MoveButton.gameObject.activeSelf && _view.FlipButton.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void ServerAnswerFillsTheNameDateAndStory()
        {
            TapBuilding();

            _asked[0].answer(Ok("{'buildingId':1,'name':'석굴암','level':4,'story':'돌을 쌓아 올렸다.','acquiredAt':'2026-12-01T09:00:00','balance':3}"));

            Assert.That(_screen.Loading, Is.False);
            Assert.That(_view.NameLabel.text, Is.EqualTo("석굴암"));
            Assert.That(_view.AcquiredLabel.text, Is.EqualTo("획득일 2026.12.01"));
            Assert.That(_view.StoryLabel.text, Is.EqualTo("돌을 쌓아 올렸다."));
            Assert.That(_view.ResidentCount, Is.EqualTo(2), "다시 그려도 줄이 겹쳐 쌓이지 않는다");
        }

        [Test]
        public void FailedOrUnreadableAnswerLeavesUnknownValuesAndIsNotAskedAgain()
        {
            TapBuilding();
            _asked[0].answer(new ServerApiResult(false, "NETWORK_ERROR", "서버에 연결할 수 없어요."));

            Assert.That(_screen.IsOpen, Is.True);
            Assert.That(_screen.Loading, Is.False);
            Assert.That(_view.NameLabel.text, Is.EqualTo("홈의 이름"));
            Assert.That(_view.AcquiredLabel.text, Is.EqualTo("획득일 " + BuildingDetailData.Unknown));
            Assert.That(_view.StoryLabel.text, Is.EqualTo("세 나라가 겨루던 시대."), "이야기를 못 받으면 도감의 시대 설명");
            Assert.That(_asked, Has.Count.EqualTo(1), "다시 묻지 않는다");

            _screen.Close();
            TapBuilding();
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("건물 상세 응답을 읽지 못했습니다"));
            _asked[1].answer(Ok("{'buildingId':5,'name':'다른 건물'}"));
            Assert.That(_view.NameLabel.text, Is.EqualTo("홈의 이름"), "다른 건물의 상세는 쓰지 않는다");
        }

        [Test]
        public void WithoutAServerNothingIsAskedAndTheCatalogIsShown()
        {
            _screen.SetSource(null, _catalog);

            TapBuilding();

            Assert.That(_screen.IsOpen, Is.True);
            Assert.That(_screen.Loading, Is.False);
            Assert.That(_asked, Is.Empty);
            Assert.That(_view.AcquiredLabel.text, Is.EqualTo("획득일 " + BuildingDetailData.Unknown));
            Assert.That(_view.StoryLabel.text, Is.EqualTo("세 나라가 겨루던 시대."));
        }

        // ---------- 회전과 배치 ----------

        [Test]
        public void FlipButtonFlipsTheBuildingAndKeepsTheScreenOpen()
        {
            TapBuilding();

            _view.FlipButton.onClick.Invoke();
            Assert.That(Building.Flipped, Is.True);
            Assert.That(Building.transform.Find("Visual").localScale.x, Is.EqualTo(-1f));
            Assert.That(_screen.IsOpen, Is.True, "뒤집힌 모습을 바로 보게 열어 둔다");
            Assert.That(Building.Cell, Is.EqualTo(Anchor));

            _view.FlipButton.onClick.Invoke();
            Assert.That(Building.Flipped, Is.False);
        }

        [Test]
        public void MoveButtonClosesTheScreenAndWaitsForTheNewCell()
        {
            TapBuilding();

            _view.MoveButton.onClick.Invoke();

            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(_view.IsVisible, Is.False);
            Assert.That(_housing.InteractionLocked, Is.False);
            Assert.That(_sceneRoot.NavigationLocked, Is.False);
            Assert.That(_housing.IsEditingCell, Is.True, "건물을 집은 채 옮길 자리를 기다린다");
            _housing.SelectCell(new Vector2Int(6, 1));
            Assert.That(Building.Cell, Is.EqualTo(new Vector2Int(5, 0)));
            Assert.That(_housing.IsEditingCell, Is.False);
        }

        // ---------- 이탈 ----------

        [Test]
        public void CloseRestoresTheHomeAndDropsALateAnswer()
        {
            TapBuilding();
            var late = _asked[0].answer;

            _view.CloseButton.onClick.Invoke();

            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(_screen.BuildingId, Is.Zero);
            Assert.That(_view.IsVisible, Is.False);
            Assert.That(_housing.InteractionLocked, Is.False);
            Assert.That(_sceneRoot.NavigationLocked, Is.False);

            late(Ok("{'buildingId':1,'name':'늦은 이름'}"));
            Assert.That(_view.IsVisible, Is.False, "닫은 뒤에 온 답으로 다시 뜨지 않는다");

            // 다시 열면 새로 묻고, 앞선 답은 새 화면에 섞이지 않는다.
            TapBuilding();
            Assert.That(_asked, Has.Count.EqualTo(2));
            late(Ok("{'buildingId':1,'name':'늦은 이름'}"));
            Assert.That(_view.NameLabel.text, Is.EqualTo("홈의 이름"));
            Assert.That(_screen.Loading, Is.True);
        }

        [Test]
        public void DoesNotOpenWhileAnotherScreenHoldsTheLockAndTapsAreIgnoredWhileOpen()
        {
            _housing.SetInteractionLocked(true);
            Assert.That(_screen.Open(Building), Is.False);
            TapBuilding();
            Assert.That(_screen.IsOpen, Is.False);
            _housing.SetInteractionLocked(false);

            Assert.That(_screen.Open(Building), Is.True);
            Assert.That(_screen.Open(Building), Is.False, "이미 열려 있다");
            TapBuilding();
            Assert.That(_screen.IsOpen, Is.True, "열려 있는 동안 홈의 탭은 아무 일도 하지 않는다");
            Assert.That(_asked, Has.Count.EqualTo(1));
        }

        [Test]
        public void DisablingTheScreenClosesIt()
        {
            TapBuilding();

            typeof(BuildingDetailScreen).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_screen, null);

            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(_housing.InteractionLocked, Is.False);
            Assert.That(_sceneRoot.NavigationLocked, Is.False);
        }
    }
}
