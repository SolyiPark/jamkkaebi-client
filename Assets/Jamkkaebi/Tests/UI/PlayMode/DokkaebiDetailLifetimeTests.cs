using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Tests.UI.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 도깨비 상세 화면의 수명을 실제 코루틴과 프레임으로 확인한다. 기다리는 대사가 있는 채로 닫히거나 꺼졌을 때
    /// 늦은 대사가 뜨지 않는지, 붙잡은 도깨비가 실제로 걷지 않다가 닫으면 다시 걷는지, 대상이 사라지면 닫히는지 본다.
    /// </summary>
    /// <remarks>
    /// EditMode 테스트는 Update·OnDisable·코루틴 이어 돌리기가 일어나지 않아 이 경로를 검증하지 못한다.
    /// 셸 없이 홈만 세운 것이며, 셸과 함께 도는 모습은 DokkaebiDetailShellTests가 본다.
    /// </remarks>
    public sealed class DokkaebiDetailLifetimeTests
    {
        private const float Timeout = 8f;
        private const float LineDelay = .3f;
        private static readonly DateTime Now = new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc);
        private static readonly Vector2Int Cell = new Vector2Int(3, 3);

        private GameObject _root;
        private ExhibitionGrid _grid;
        private ExhibitionBehaviorPolicy _policy;
        private ExhibitionHousing _housing;
        private MirrorSceneRoot _sceneRoot;
        private DokkaebiDetailScreen _screen;
        private DokkaebiWanderer _spirit;
        private RecordingDialogueSource _dialogue;
        private readonly List<string> _log = new List<string>();

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("시간 안에 일어나지 않았습니다: " + what);
                yield return null;
            }
        }

        private static IEnumerator Seconds(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        private bool Logged(string part) => _log.Exists(line => line.Contains(part));

        /// <summary>홈을 세우고 도깨비 한 마리를 놓는다. 대사는 대역이 실제 프레임을 넘기며 잠깐 기다린 뒤 돌려준다.</summary>
        private IEnumerator BuildHome(bool ambientMovement)
        {
            _log.Clear();
            DokkaebiDetailLog.Sink = _log.Add;
            _grid = ScriptableObject.CreateInstance<ExhibitionGrid>();
            _policy = ScriptableObject.CreateInstance<ExhibitionBehaviorPolicy>();
            JsonUtility.FromJsonOverwrite("{\"_enableAmbientMovement\":" + (ambientMovement ? "true" : "false") + "}", _policy);

            _root = new GameObject("Home");
            _root.SetActive(false);
            var cameraObject = new GameObject("Camera"); cameraObject.transform.SetParent(_root.transform, false);
            cameraObject.transform.localPosition = new Vector3(0, 0, -10);
            var camera = cameraObject.AddComponent<Camera>(); camera.orthographic = true;
            _sceneRoot = _root.AddComponent<MirrorSceneRoot>();
            _sceneRoot.sceneCamera = camera;
            _root.AddComponent<ExhibitionCameraController>().Configure(camera);
            var surfaceObject = new GameObject("Surface"); surfaceObject.transform.SetParent(_root.transform, false);
            var surface = surfaceObject.AddComponent<ExhibitionSurface>();
            SetField(surface, "_grid", _grid);
            var content = new GameObject("Content"); content.transform.SetParent(surfaceObject.transform, false);
            var intro = _root.AddComponent<ExhibitionIntro>();
            _housing = _root.AddComponent<ExhibitionHousing>();
            SetField(_housing, "_surface", surface);
            SetField(_housing, "_content", content.transform);
            SetField(_housing, "_policy", _policy);
            _root.SetActive(true);
            yield return null;
            intro.Complete();

            _screen = _housing.DetailScreen;
            Assert.That(_screen, Is.Not.Null, "하우징이 상세 화면을 붙여야 한다");
            _screen.SetBackend(new HeldRelicDetailBackend(() => Now), () => Now);
            _dialogue = new RecordingDialogueSource
            {
                DelaySeconds = LineDelay,
                Reply = input => input == SpiritDialogueInput.Tap
                    ? new SpiritDialogueLine("인사", SpiritDialogueAction.Positive)
                    : new SpiritDialogueLine(input.ToString())
            };
            _screen.SetDialogueSource(_dialogue);
            _screen.SetWorkbenchNavigation(_ => true);
            Assert.That(_housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 2, "달빛"), Cell), Is.True);
            _spirit = _housing.FindWanderer(2);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            DokkaebiDetailLog.Sink = null;
            if (_root) Object.Destroy(_root);
            if (_grid) Object.Destroy(_grid);
            if (_policy) Object.Destroy(_policy);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DelayedLineReplacesTheEllipsisAndUnlocksTheChoices()
        {
            yield return BuildHome(false);

            Assert.That(_screen.Open(_spirit), Is.True);
            Assert.That(_screen.View.BubbleLabel.text, Is.EqualTo(DokkaebiDetailView.WaitingText));
            Assert.That(_screen.View.AskStatusButton.interactable, Is.False);

            yield return WaitFor(() => !_screen.WaitingForLine, "늦게 온 인사");
            Assert.That(_screen.View.BubbleLabel.text, Is.EqualTo("인사"));
            Assert.That(_screen.View.AskStatusButton.interactable, Is.True);
            Assert.That(Logged("행동 요청됨 relicId=2 행동=Thankful, 애니메이터에 없어 재생 생략"), Is.True,
                "기뻐함은 감사 트리거로 부르며, 재생할 동작이 없으면 콘솔에 남는다");

            _screen.View.ListenStoryButton.onClick.Invoke();
            Assert.That(_screen.WaitingForLine, Is.True);
            yield return WaitFor(() => !_screen.WaitingForLine, "늦게 온 이야기");
            Assert.That(_screen.View.BubbleLabel.text, Is.EqualTo("ListenStory"));
            Assert.That(_dialogue.Shown, Is.EqualTo(new[] { true, true }), "띄운 대사는 띄웠다고 답한다");
        }

        [UnityTest]
        public IEnumerator ClosingWhileALineIsPendingShowsNothingLater()
        {
            yield return BuildHome(false);
            _screen.Open(_spirit);
            Assert.That(_screen.WaitingForLine, Is.True);

            _screen.Close();
            yield return Seconds(LineDelay * 3);

            Assert.That(_screen.View.IsVisible, Is.False);
            Assert.That(_screen.View.BubbleVisible, Is.False, "닫힌 뒤에 말풍선이 뜨면 안 된다");
            Assert.That(Logged("대사 표시"), Is.False);
        }

        [UnityTest]
        public IEnumerator RevealFinishesAndTheViewBecomesFullyVisible()
        {
            yield return BuildHome(false);
            _screen.Open(_spirit);
            var group = _screen.View.NameLabel.GetComponentInParent<CanvasGroup>();
            Assert.That(group.alpha, Is.LessThan(1f), "등장은 투명한 상태에서 시작한다");

            yield return WaitFor(() => Mathf.Approximately(group.alpha, 1), "등장 끝");
        }

        [UnityTest]
        public IEnumerator DisablingOnlyTheComponentClosesAndReenablingAllowsReopening()
        {
            yield return BuildHome(false);
            _screen.Open(_spirit);

            // 컴포넌트만 끈다. Unity는 이때 코루틴을 멈추지 않으므로 화면이 직접 멈추고 닫아야 한다.
            _screen.enabled = false;
            yield return Seconds(LineDelay * 3);

            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(_housing.InteractionLocked, Is.False);
            Assert.That(_sceneRoot.NavigationLocked, Is.False);
            Assert.That(_spirit.Held, Is.False);
            Assert.That(_screen.View.BubbleVisible, Is.False);
            Assert.That(Logged("대사 표시"), Is.False, "꺼진 뒤에 늦은 대사가 뜨면 안 된다");

            _screen.enabled = true;
            Assert.That(_screen.Open(_spirit), Is.True);
            yield return WaitFor(() => !_screen.WaitingForLine, "다시 켠 뒤의 인사");
        }

        [UnityTest]
        public IEnumerator DeactivatingTheHomeClosesAndLeavesNothingLocked()
        {
            yield return BuildHome(false);
            _screen.Open(_spirit);

            _root.SetActive(false);
            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(_sceneRoot.NavigationLocked, Is.False, "탭 줄 잠금이 남으면 다른 탭으로 갈 수 없다");
            _root.SetActive(true);
            yield return Seconds(LineDelay * 3);

            Assert.That(_housing.InteractionLocked, Is.False);
            Assert.That(_spirit.Held, Is.False);
            Assert.That(_screen.View.IsVisible, Is.False);
            Assert.That(Logged("대사 표시"), Is.False);
        }

        [UnityTest]
        public IEnumerator LosingTheSpiritClosesTheScreen()
        {
            yield return BuildHome(false);
            _screen.Open(_spirit);

            Object.Destroy(_spirit.gameObject);
            yield return WaitFor(() => !_screen.IsOpen, "대상이 사라진 뒤 닫힘");

            Assert.That(_housing.InteractionLocked, Is.False);
            Assert.That(_sceneRoot.NavigationLocked, Is.False);
        }

        [UnityTest]
        public IEnumerator HeldSpiritStandsStillAndWalksAgainAfterClosing()
        {
            yield return BuildHome(true);
            yield return WaitFor(() => _spirit.CurrentCell != _spirit.TargetCell, "걷기 시작");

            // 걷는 중에 연다. 가던 칸까지 가지 않고 그 자리에서 바로 멈춰야 한다.
            _screen.Open(_spirit);
            int steps = _spirit.CompletedSteps;
            Vector3 position = _spirit.transform.position;
            Vector2Int target = _spirit.TargetCell;
            yield return Seconds(2f);

            Assert.That(_spirit.CompletedSteps, Is.EqualTo(steps), "붙잡힌 동안에는 걸음이 늘지 않는다");
            Assert.That(Vector3.Distance(_spirit.transform.position, position), Is.LessThan(.0001f), "그 자리에 서 있어야 한다");

            _screen.Close();
            yield return WaitFor(() => _spirit.CompletedSteps > steps, "닫은 뒤 다시 걷기");
            Assert.That(_spirit.PlacementCell, Is.EqualTo(target), "닫으면 가던 칸으로 마저 걷는다");
        }
    }
}
