using System;
using System.Collections;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 작업대가 공용 로딩 화면을 거치는 모습을 실제 프레임으로 확인한다. 건물 강화 팝업은 받을 때까지 홈을 그대로 두고 로딩 화면을 덮으며,
    /// 받으면 팝업을 띄우고, 받지 못하면 홈에 이유를 보인다. 보고 있는 상세를 다시 받을 때는 로딩 화면 없이 그 화면에 머문다.
    /// </summary>
    /// <remarks>
    /// 셸 없이 작업대 화면만 세운다. 건물 상세·유물 상세 조회의 응답을 테스트가 정하고, 나머지는 모의 백엔드가 바로 답한다.
    /// EditMode에서는 로딩 화면을 만들지 않아(Play 중이 아님) 이 경로를 볼 수 없다.
    /// </remarks>
    public sealed class WorkbenchLoadingTests
    {
        private const float Timeout = 8f;
        private static readonly DateTime Now = new DateTime(2026, 12, 6, 3, 0, 0, DateTimeKind.Utc);

        private GameObject _root;
        private WorkbenchScreenController _workbench;
        private HeldBuildingBackend _backend;

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("시간 안에 일어나지 않았습니다: " + what);
                yield return null;
            }
        }

        private static bool OverlayIs(LoadingOverlayStage stage) => LoadingOverlay.CurrentStage == stage;

        private bool Shows(string text) =>
            _root.GetComponentsInChildren<TMP_Text>().Any(label => label.text == text)
            || _root.GetComponentsInChildren<UnityEngine.UI.Text>().Any(label => label.text == text);

        /// <summary>강화 팝업을 그렸는지. 팝업에만 있는 닫기 버튼으로 본다.</summary>
        private bool PopupShown => _workbench.Detail.Buttons.ContainsKey("BuildingClose");

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return WaitFor(() => OverlayIs(LoadingOverlayStage.Hidden), "앞 테스트의 로딩 화면이 사라짐");
            _root = new GameObject("Workbench");
            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(_root.transform, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            var sceneRoot = _root.AddComponent<MirrorSceneRoot>();
            sceneRoot.sceneCamera = camera;
            _workbench = _root.AddComponent<WorkbenchScreenController>();
            _backend = new HeldBuildingBackend(() => Now);
            _workbench.Initialize(sceneRoot, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), _backend, () => Now);
            yield return WaitFor(() => _workbench.Home.HasData && OverlayIs(LoadingOverlayStage.Hidden), "작업대 홈");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_root) Object.Destroy(_root);
            // 화면이 사라지면 그 화면이 연 로딩은 저절로 취소된다. 다음 테스트에 로딩 화면을 남기지 않는다.
            yield return WaitFor(() => OverlayIs(LoadingOverlayStage.Hidden), "로딩 화면이 사라짐");
        }

        [UnityTest]
        public IEnumerator PopupOpensAfterTheBuildingArrives_WhileTheLoadingScreenCoversTheHome()
        {
            _backend.Hold = true;
            _workbench.OpenBuilding(1);
            Assert.That(_workbench.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.BuildingLevelUp),
                "화면 번호는 바로 바꿔 앞선 요청의 늦은 응답을 막는다");
            yield return WaitFor(() => OverlayIs(LoadingOverlayStage.Showing), "로딩 화면");
            Assert.That(PopupShown, Is.False, "받기 전에는 팝업을 띄우지 않는다");
            Assert.That(_workbench.Home.HasData, Is.True, "홈은 그대로 둔다");

            _backend.Release();
            yield return WaitFor(() => PopupShown, "강화 팝업");
            yield return WaitFor(() => OverlayIs(LoadingOverlayStage.Hidden), "팝업을 띄운 뒤 로딩 화면이 사라짐");
            Assert.That(_workbench.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.BuildingLevelUp));
        }

        [UnityTest]
        public IEnumerator BuildingThatCannotBeRead_StaysOnTheHomeWithTheReason()
        {
            const string reason = "건물을 불러오지 못했어요.";
            _backend.Hold = true;
            _backend.Failure = reason;
            _workbench.OpenBuilding(1);
            yield return WaitFor(() => OverlayIs(LoadingOverlayStage.Showing), "로딩 화면");

            _backend.Release();
            yield return WaitFor(() => _workbench.CurrentPage == WorkbenchScreenController.Page.Home
                && OverlayIs(LoadingOverlayStage.Hidden), "홈으로 돌아옴");
            Assert.That(PopupShown, Is.False, "받지 못했으면 팝업으로 넘어가지 않는다");
            yield return WaitFor(() => Shows(reason), "홈의 안내");
        }

        [UnityTest]
        public IEnumerator OpeningTheHomeAgain_EndsTheLoadingOfThePopupItReplaces()
        {
            _backend.Hold = true;
            _workbench.OpenBuilding(1);
            yield return WaitFor(() => OverlayIs(LoadingOverlayStage.Showing), "로딩 화면");

            // 팝업 응답은 아직 오지 않았다. 홈으로 돌아가면 버려질 응답을 기다리며 화면을 막고 있지 않는다.
            _workbench.ShowHome();
            yield return WaitFor(() => OverlayIs(LoadingOverlayStage.Hidden), "앞의 로딩이 바로 끝남");
            _backend.Release();
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(_workbench.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.Home));
            Assert.That(PopupShown, Is.False, "늦게 온 응답으로 팝업을 띄우지 않는다");
        }

        [UnityTest]
        public IEnumerator ReloadingTheShownDetail_StaysThereAndShowsTheReasonWhenItFails()
        {
            const int spirit = 2;
            const string reason = "상세를 불러오지 못했어요.";
            _workbench.OpenDetail(spirit);
            yield return WaitFor(() => _workbench.CurrentPage == WorkbenchScreenController.Page.SpiritDetail
                && _workbench.Detail.Buttons.ContainsKey("Purify") && OverlayIs(LoadingOverlayStage.Hidden), "정령 상세");

            _backend.DetailFailure = reason;
            _workbench.OpenDetail(spirit);
            Assert.That(OverlayIs(LoadingOverlayStage.Hidden), Is.True, "보고 있는 상세를 다시 받을 때는 넘어갈 화면이 없어 로딩 화면을 띄우지 않는다");
            yield return WaitFor(() => Shows(reason), "상세에 보인 이유");
            Assert.That(_workbench.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.SpiritDetail), "홈으로 나가지 않는다");
            Assert.That(_workbench.Detail.Buttons.ContainsKey("Purify"), Is.True, "보던 상세가 그대로 있다");
        }

        /// <summary>
        /// 건물 상세 조회의 응답 시점과 결과를 테스트가 정하는 작업대 백엔드 대역. 다른 요청은 모의 백엔드로 넘긴다.
        /// </summary>
        private sealed class HeldBuildingBackend : IWorkbenchBackend
        {
            private readonly IWorkbenchBackend _inner;
            private Action _pending;

            /// <summary>true인 동안 온 건물 상세 조회는 <see cref="Release"/>까지 응답을 미룬다.</summary>
            public bool Hold { get; set; }

            /// <summary>null이 아니면 건물 상세 조회가 이 사유로 실패한다. 아니면 최대 레벨(3)인 건물을 준다.</summary>
            public string Failure { get; set; }

            /// <summary>null이 아니면 유물 상세 조회가 이 사유로 실패한다. 아니면 모의 백엔드가 답한다.</summary>
            public string DetailFailure { get; set; }

            public HeldBuildingBackend(Func<DateTime> clock) => _inner = WorkbenchDemo.CreateBackend(clock, 0);

            public void Release()
            {
                Action pending = _pending;
                _pending = null;
                pending?.Invoke();
            }

            public IEnumerator GetBuilding(int buildingId, Action<BuildingLevelInfo> completed, Action<string> failed)
            {
                string failure = Failure;
                Action respond = failure != null
                    ? (Action)(() => failed(failure))
                    : () => completed(new BuildingLevelInfo(buildingId, null, 3, 3, 0, null));
                if (Hold) _pending = respond;
                else respond();
                yield break;
            }

            public IEnumerator GetWorkbench(Action<WorkbenchSnapshot> completed, Action<string> failed) =>
                _inner.GetWorkbench(completed, failed);

            public IEnumerator GetRelicDetail(int relicId, Action<RelicDetail> completed, Action<string> failed)
            {
                if (DetailFailure != null)
                {
                    failed(DetailFailure);
                    yield break;
                }
                yield return _inner.GetRelicDetail(relicId, completed, failed);
            }

            public IEnumerator GetBoxStatus(Action<BoxStatus> completed, Action<string> failed) =>
                _inner.GetBoxStatus(completed, failed);

            public IEnumerator OpenBox(BoxSource source, string requestId, Action<BoxOpenOutcome> completed,
                Action<string> failed) => _inner.OpenBox(source, requestId, completed, failed);

            public IEnumerator StartPurification(int relicId, MinigameDifficulty? difficulty,
                Action<PurificationSession> completed, Action<string> failed) =>
                _inner.StartPurification(relicId, difficulty, completed, failed);

            public IEnumerator ReportPurification(string sessionToken, PlayReport report, Action<SettlementResult> completed,
                Action<string> failed) => _inner.ReportPurification(sessionToken, report, completed, failed);

            public IEnumerator RenameSpirit(int relicId, string name, Action<string> completed, Action<string> failed) =>
                _inner.RenameSpirit(relicId, name, completed, failed);

            public IEnumerator LevelUpBuilding(int buildingId, int targetLevel, Action<BuildingLevelUpResult> completed,
                Action<string> failed) => _inner.LevelUpBuilding(buildingId, targetLevel, completed, failed);
        }
    }
}
