using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Collection;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>실제 디자인 대신 기록용 View를 연결해도 Presenter가 기능 규칙을 유지하는지 검사합니다.</summary>
    public sealed class CollectionViewContractTests
    {
        private GameObject _root;
        private CollectionCatalog _catalog;
        private CollectionPresenter _presenter;
        private CollectionRecordingView _view;
        private SharedRecords _shared;
        private CollectionCatalog _otherCatalog;

        [SetUp]
        public void SetUp()
        {
            _catalog = CollectionCatalogData.CreateCatalog();
            _root = new GameObject("Collection contract root");
            _root.SetActive(false);
            _view = _root.AddComponent<CollectionRecordingView>();
            _presenter = _root.AddComponent<CollectionPresenter>();
            SetField("_catalog", _catalog);
            SetField("_font", Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            SetField("_view", _view);
            // EditMode의 단위 검사이므로 준비한 참조를 넣은 뒤 초기화 함수(Awake)를 각 검사에서 직접 호출합니다.
            // 공유 기록 유무를 검사마다 다르게 준비해야 하므로 SetUp에서는 부르지 않습니다.
            // 실제 Play Mode의 씬 로드·입력·렌더링까지 검증했다는 의미는 아닙니다. 그 부분은 Player 검사로 확인합니다.
        }

        [TearDown]
        public void TearDown()
        {
            // EditMode에서 직접 부른 Awake는 OnDestroy가 따라 불리지 않으므로 공유 기록을 직접 비웁니다.
            if (_shared) Object.DestroyImmediate(_shared.gameObject);
            SetCurrentSharedRecords(null);
            if (_otherCatalog) Object.DestroyImmediate(_otherCatalog);
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_catalog);
        }

        /// <summary>화면 모양이 없어도 요청이 잠금 검사·신규 확인·뒤로가기를 거쳐 처리되는지 확인합니다.</summary>
        [Test]
        public void ReplacementViewRoutesInputThroughPresenterLockAndUnreadRules()
        {
            InvokeLifecycle("Awake");
            var progress = new CollectionProgress(_catalog);
            progress.RegisterRestorationCompleted("samguk-frog-figurine");
            _presenter.BindProgress(progress);
            Assert.That(_root.GetComponent<CollectionDefaultView>(), Is.Null);
            Assert.That(_view.LastData.Page, Is.EqualTo(CollectionPage.Overview));

            _view.SelectEra("samguk");
            _view.SelectRelic("samguk-turtle-water-dropper");
            Assert.That(_presenter.Page, Is.EqualTo(CollectionPage.Era));
            Assert.That(_presenter.Progress.RestoredCount, Is.EqualTo(1));

            _view.SelectRelic("samguk-frog-figurine");
            Assert.That(_view.LastData.Page, Is.EqualTo(CollectionPage.Relic));
            Assert.That(_view.LastData.SelectedRelicId, Is.EqualTo("samguk-frog-figurine"));
            Assert.That(_presenter.Progress.IsUnread("samguk-frog-figurine"), Is.False);
            _view.Back();
            _view.Back();
            Assert.That(_presenter.Page, Is.EqualTo(CollectionPage.Overview));
        }

        /// <summary>
        /// 도깨비 숨기기 요청이 지금 보는 유물일 때만 창구로 가고, 유물 상세의 안내지에만 숨김 상태가 실리는지 확인합니다.
        /// 창구가 없으면(셸 없이 도감만 연 경우) 조작을 표시하지 않습니다.
        /// </summary>
        [Test]
        public void VisibilityRequestsReachTheDeskOnlyForTheRelicOnScreen()
        {
            InvokeLifecycle("Awake");
            var progress = new CollectionProgress(_catalog);
            progress.RegisterRestorationCompleted("samguk-frog-figurine");
            _presenter.BindProgress(progress);
            Assert.That(SpiritVisibilityDesk.TryFindRelicId(Jamkkaebi.Scripts.UI.Workbench.WorkbenchRelicSeed.Instance,
                "samguk-frog-figurine", out int relicId), Is.True);

            _view.SelectRelic("samguk-frog-figurine");
            Assert.That(_view.LastData.SpiritVisibility, Is.Null, "창구가 없으면 표시하지 않는다");

            // 모의 창구는 요청 없이 메모리에서 바꾼다.
            var desk = new SpiritVisibilityDesk(null, routine => { });
            _presenter.BindVisibility(desk);
            Assert.That(desk.Get(relicId).Hidden, Is.False, "유물 상세를 보고 있으면 붙일 때 읽는다");

            // 다른 유물, 잠긴 유물의 요청은 버린다.
            _view.ChangeVisibility("samguk-turtle-water-dropper", true);
            _view.ChangeVisibility(null, true);
            Assert.That(desk.Get(relicId).Hidden, Is.False);

            _view.ChangeVisibility("samguk-frog-figurine", true);
            Assert.That(desk.Get(relicId).Hidden, Is.True);
            _view.SelectRelic("samguk-frog-figurine");
            Assert.That(_view.LastData.SpiritVisibility.HasValue, Is.True);
            Assert.That(_view.LastData.SpiritVisibility.Value.Hidden, Is.True);

            // 탭이 다시 보이면 숨김 여부를 다시 읽는다(도감은 숨어 있어도 꺼지지 않아 OnEnable이 불리지 않는다).
            var reads = new System.Collections.Generic.List<System.Collections.IEnumerator>();
            var server = new SpiritVisibilityDesk(new Jamkkaebi.Scripts.UI.Common.JamkkaebiApiClient("https://example.invalid", "token",
                (method, path, body, authenticated, completed) => null), reads.Add);
            _presenter.BindVisibility(server);
            Assert.That(reads.Count, Is.EqualTo(1), "붙일 때 한 번");
            server.Reset();
            _presenter.NotifyVisible();
            Assert.That(reads.Count, Is.EqualTo(2), "다시 보일 때 한 번 더");
            _presenter.BindVisibility(desk);

            // 유물 상세를 떠나면 안내지에 싣지 않고, 그 유물의 요청도 받지 않는다.
            _view.Back();
            Assert.That(_view.LastData.SpiritVisibility, Is.Null);
            _view.ChangeVisibility("samguk-frog-figurine", false);
            _view.CheckVisibility("samguk-frog-figurine");
            Assert.That(desk.Get(relicId).Hidden, Is.True);
            _presenter.BindVisibility(server);
            _presenter.NotifyVisible();
            Assert.That(reads.Count, Is.EqualTo(2), "유물 상세가 아니면 읽지 않는다");
        }

        /// <summary>
        /// 시대 상세가 없는 디자인은 유물 상세에서 뒤로 가면 시대 목록으로 돌아가고,
        /// 숨기기를 보이지 않는 디자인이면 도깨비 숨김 상태를 서버에서 읽지도, 안내지에 싣지도 않는지 확인합니다.
        /// </summary>
        [Test]
        public void ViewWithoutEraPageReturnsToOverviewAndSkipsVisibility()
        {
            _view.UsesEraPage = false;
            _view.UsesVisibility = false;
            InvokeLifecycle("Awake");
            var progress = new CollectionProgress(_catalog);
            progress.RegisterRestorationCompleted("samguk-frog-figurine");
            _presenter.BindProgress(progress);
            var reads = new System.Collections.Generic.List<System.Collections.IEnumerator>();
            var server = new SpiritVisibilityDesk(new Jamkkaebi.Scripts.UI.Common.JamkkaebiApiClient("https://example.invalid", "token",
                (method, path, body, authenticated, completed) => null), reads.Add);
            _presenter.BindVisibility(server);

            _view.SelectRelic("samguk-frog-figurine");
            Assert.That(_view.LastData.Page, Is.EqualTo(CollectionPage.Relic));
            Assert.That(_view.LastData.SpiritVisibility, Is.Null);
            _presenter.NotifyVisible();
            Assert.That(reads, Is.Empty, "숨기기를 보이지 않으면 읽지 않는다");

            _view.Back();
            Assert.That(_presenter.Page, Is.EqualTo(CollectionPage.Overview));
            Assert.That(_presenter.SelectedEraId, Is.Null);

            // 보던 유물이 새 기록에서 잠기면 시대 목록으로 돌아간다.
            _view.SelectRelic("samguk-frog-figurine");
            _presenter.BindProgress(new CollectionProgress(_catalog));
            Assert.That(_presenter.Page, Is.EqualTo(CollectionPage.Overview));
            Assert.That(_presenter.SelectedRelicId, Is.Null);
        }

        /// <summary>건물 카드 요청은 해금한 시대만, 그 시대의 건물 번호(시대 순서 + 1)로 작업대에 보내는지 확인합니다.</summary>
        [Test]
        public void BuildingRequestsOpenTheWorkbenchOnlyForUnlockedBuildings()
        {
            InvokeLifecycle("Awake");
            var opened = new System.Collections.Generic.List<int>();
            _presenter.OpenWorkbenchBuilding = id =>
            {
                opened.Add(id);
                return true;
            };
            var progress = new CollectionProgress(_catalog);
            foreach (var relic in _catalog.Relics)
                if (relic.EraId == "goryeo") progress.RegisterRestorationCompleted(relic.Id);
            progress.RegisterRestorationCompleted("samguk-frog-figurine");
            _presenter.BindProgress(progress);

            _view.SelectBuilding("samguk");
            _view.SelectBuilding("unknown");
            _view.SelectBuilding(null);
            Assert.That(opened, Is.Empty, "잠긴 건물·없는 시대는 보내지 않는다");

            _view.SelectBuilding("goryeo");
            Assert.That(opened, Is.EqualTo(new[] { 2 }));
            Assert.That(_presenter.Page, Is.EqualTo(CollectionPage.Overview), "도감 화면은 그대로 둔다");
            Assert.That(CollectionPresenter.BuildingIdOf(_catalog, "samguk"), Is.EqualTo(1));
            Assert.That(CollectionPresenter.BuildingIdOf(_catalog, "joseon"), Is.EqualTo(3));
            Assert.That(CollectionPresenter.BuildingIdOf(_catalog, "unknown"), Is.Zero);
        }

        /// <summary>디자인에 ScrollRect가 없다는 이유로 기록이나 외형 갱신이 중단되지 않는지 확인합니다.</summary>
        [Test]
        public void ProgressAndAppearanceRefreshWorkWithAViewWithoutScrollRect()
        {
            InvokeLifecycle("Awake");
            Assert.That(_presenter.Scroll, Is.Null);
            var progress = new CollectionProgress(_catalog);
            _presenter.BindProgress(progress);
            InvokeLifecycle("LateUpdate");
            Assert.That(_view.LastData.RestoredCount, Is.Zero);

            _presenter.BindAppearance(null);
            Assert.That(_view.LastData.Appearance, Is.Null);
            Assert.That(_view.RenderCount, Is.EqualTo(3));
        }

        /// <summary>셸 없이 열리면(공유 기록 없음) 오류 없이 빈 기록으로 시작하는지 검사합니다.</summary>
        [Test]
        public void WithoutSharedRecords_StartsWithEmptyProgress()
        {
            InvokeLifecycle("Awake");

            Assert.That(_presenter.Progress, Is.Not.Null);
            Assert.That(_presenter.Progress.Catalog, Is.SameAs(_catalog));
            Assert.That(_presenter.Progress.RestoredCount, Is.Zero);
            Assert.That(_view.LastData.RestoredCount, Is.Zero);
        }

        /// <summary>셸의 공유 기록이 같은 카탈로그를 쓰면 새로 만들지 않고 그 기록을 그대로 보는지 검사합니다.</summary>
        [Test]
        public void WithSharedRecords_UsesSharedProgress()
        {
            CreateSharedRecords(_catalog);
            _shared.Collection.RegisterRestorationCompleted("samguk-frog-figurine");

            InvokeLifecycle("Awake");

            Assert.That(_presenter.Progress, Is.SameAs(_shared.Collection));
            Assert.That(_view.LastData.RestoredCount, Is.EqualTo(1));
        }

        /// <summary>
        /// 셸의 공유 기록이 다른 카탈로그 인스턴스를 쓰면 오류를 남기고, 그 기록을 쓰지 않고 빈 기록으로 시작하는지 검사합니다.
        /// (다른 카탈로그의 기록을 받으면 BindProgress처럼 같은 카탈로그 규칙이 깨진다)
        /// </summary>
        [Test]
        public void WithSharedRecordsOfOtherCatalog_LogsErrorAndStartsEmpty()
        {
            _otherCatalog = CollectionCatalogData.CreateCatalog();
            CreateSharedRecords(_otherCatalog);
            _shared.Collection.RegisterRestorationCompleted("samguk-frog-figurine");

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("카탈로그"));
            InvokeLifecycle("Awake");

            Assert.That(_presenter.Progress, Is.Not.SameAs(_shared.Collection));
            Assert.That(_presenter.Progress.Catalog, Is.SameAs(_catalog));
            Assert.That(_presenter.Progress.RestoredCount, Is.Zero);
        }

        /// <summary>셸의 공유 기록을 만들고 Awake를 직접 불러 Current로 등록합니다.</summary>
        private void CreateSharedRecords(CollectionCatalog catalog)
        {
            var shell = new GameObject("Shared Records");
            shell.SetActive(false);
            _shared = shell.AddComponent<SharedRecords>();
            typeof(SharedRecords).GetField("_collectionCatalog", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(_shared, catalog);
            typeof(SharedRecords).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_shared, null);
            Assert.That(SharedRecords.Current, Is.SameAs(_shared));
        }

        private static void SetCurrentSharedRecords(SharedRecords value) => typeof(SharedRecords)
            .GetProperty(nameof(SharedRecords.Current), BindingFlags.Static | BindingFlags.Public)
            .SetValue(null, value);

        private void SetField(string name, object value) => typeof(CollectionPresenter)
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_presenter, value);

        private void InvokeLifecycle(string name) => typeof(CollectionPresenter)
            .GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_presenter, null);
    }
}
