using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    /// 홈이 놓인 도깨비를 대사 쪽에 알리는지 본다: 홈이 시작하면 한 번, 그 뒤 도깨비를 놓거나 회수할 때마다 그때 놓인 것 전부를 알린다.
    /// 대사 쪽은 이 목록으로 놓인 도깨비의 대사를 먼저 만든다(npc-v0.10.0).
    /// </summary>
    /// <remarks>
    /// 셸과 서버 없이 홈만 세운 모의 모드다. 서버 배치를 되살리기 전에는 알리지 않는 길(서버 모드)은 여기서 돌리지 않는다.
    /// 대사 쪽은 기록하는 대역이라, 패키지가 그 목록으로 만드는 차례를 바꾸는지는 보지 않는다.
    /// </remarks>
    public sealed class HomePlacedSpiritsReportTests
    {
        private GameObject _root;
        private ExhibitionGrid _grid;
        private ExhibitionBehaviorPolicy _policy;
        private ExhibitionHousing _housing;
        private RecordingDialogueSource _dialogue;

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        /// <summary>홈을 세운다. 대사 쪽은 홈이 시작하기 전에 넣는다.</summary>
        private IEnumerator BuildHome()
        {
            _grid = ScriptableObject.CreateInstance<ExhibitionGrid>();
            _policy = ScriptableObject.CreateInstance<ExhibitionBehaviorPolicy>();
            JsonUtility.FromJsonOverwrite("{\"_enableAmbientMovement\":false}", _policy);

            _root = new GameObject("Home");
            _root.SetActive(false);
            var cameraObject = new GameObject("Camera"); cameraObject.transform.SetParent(_root.transform, false);
            cameraObject.transform.localPosition = new Vector3(0, 0, -10);
            var camera = cameraObject.AddComponent<Camera>(); camera.orthographic = true;
            var sceneRoot = _root.AddComponent<MirrorSceneRoot>();
            sceneRoot.sceneCamera = camera;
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
            _dialogue = new RecordingDialogueSource();
            _housing.SetDialogueSource(_dialogue);
            _root.SetActive(true);
            yield return null;
            intro.Complete();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_root) Object.Destroy(_root);
            if (_grid) Object.Destroy(_grid);
            if (_policy) Object.Destroy(_policy);
            yield return null;
        }

        private List<int> Placed() => _housing.Wanderers.Select(wanderer => wanderer.RelicId).ToList();

        private List<int> LastReport()
        {
            Assert.That(_dialogue.PlacedSpirits, Is.Not.Empty, "놓인 도깨비를 알린 적이 없다");
            return _dialogue.PlacedSpirits[_dialogue.PlacedSpirits.Count - 1];
        }

        [UnityTest]
        public IEnumerator HomeTellsTheDialogueWhichSpiritsArePlacedEachTimeTheyChange()
        {
            yield return BuildHome();
            Assert.That(_dialogue.PlacedSpirits, Is.Not.Empty, "홈이 시작하면 놓인 도깨비를 한 번 알린다");
            Assert.That(LastReport(), Is.EquivalentTo(Placed()));
            int started = _dialogue.PlacedSpirits.Count;

            Assert.That(_housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 2, "달빛"), new Vector2Int(3, 3)), Is.True);
            Assert.That(_dialogue.PlacedSpirits.Count, Is.EqualTo(started + 1), "놓을 때마다 알린다");
            Assert.That(LastReport(), Has.Member(2));
            Assert.That(LastReport(), Is.EquivalentTo(Placed()), "그때 놓인 것 전부를 넘긴다");

            Assert.That(_housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 3, "별빛"), new Vector2Int(1, 1)), Is.True);
            Assert.That(LastReport(), Is.EquivalentTo(Placed()));
            Assert.That(LastReport(), Is.SupersetOf(new[] { 2, 3 }));

            Assert.That(_housing.ArrangeRecallSpirit(2), Is.True);
            Assert.That(_dialogue.PlacedSpirits.Count, Is.EqualTo(started + 3), "회수할 때도 알린다");
            Assert.That(LastReport(), Has.No.Member(2));
            Assert.That(LastReport(), Is.EquivalentTo(Placed()));
        }

        [UnityTest]
        public IEnumerator PlacingASpiritThatCannotStandThereTellsNothing()
        {
            yield return BuildHome();
            Assert.That(_housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 2, "달빛"), new Vector2Int(3, 3)), Is.True);
            int before = _dialogue.PlacedSpirits.Count;

            Assert.That(_housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 2, "달빛"), new Vector2Int(1, 1)), Is.False,
                "이미 놓인 도깨비는 다시 놓이지 않는다");
            Assert.That(_housing.ArrangeRecallSpirit(4), Is.False, "놓이지 않은 도깨비는 회수되지 않는다");
            Assert.That(_dialogue.PlacedSpirits.Count, Is.EqualTo(before), "바뀐 것이 없으면 알리지 않는다");
        }
    }
}
