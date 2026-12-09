using System.Linq;
using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Friends;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 전시관 도깨비의 방향 규칙, 앞·뒤 그림 전환, 대사 몸짓과 리그 트리거의 대응을 확인한다.
    /// 애니메이터 재생 자체는 에디터 Play에서 본다(편집 모드에서는 애니메이터가 돌지 않는다).
    /// </summary>
    public sealed class DokkaebiRigPresentationTests
    {
        private const string CatalogPath = "Assets/Jamkkaebi/Configuration/ExhibitionVisualCatalog.asset";

        // 7×7 격자의 한 칸 방향(ExhibitionGrid의 U·V). +U는 오른쪽 아래, +V는 왼쪽 아래다.
        private static readonly Vector2 U = new Vector2(.3f, -1.2f / 7);
        private static readonly Vector2 V = new Vector2(-.3f, -1.2f / 7);

        private static readonly object[] StepCases =
        {
            new object[] { V, false, false },   // 왼쪽 아래(카메라 쪽): 앞모습 기본 방향
            new object[] { U, false, true },    // 오른쪽 아래: 앞모습 뒤집기
            new object[] { -V, true, false },   // 오른쪽 위(안쪽): 뒷모습 기본 방향
            new object[] { -U, true, true },    // 왼쪽 위: 뒷모습 뒤집기
        };

        [TestCaseSource(nameof(StepCases))]
        public void StepPicksFrontOrBackAndFlip(Vector2 delta, bool back, bool flip)
        {
            var facing = DokkaebiFacing.FromStep(delta, DokkaebiFacing.Default);
            Assert.That(facing.Back, Is.EqualTo(back));
            Assert.That(facing.Flip, Is.EqualTo(flip));
        }

        [Test]
        public void NoMovementKeepsFacing()
        {
            var current = new DokkaebiFacing(true, true);
            Assert.That(DokkaebiFacing.FromStep(Vector2.zero, current), Is.EqualTo(current));
        }

        [Test]
        public void PurelySidewaysStepKeepsFrontOrBack()
        {
            var back = new DokkaebiFacing(true, false);
            // 뒷모습에서 왼쪽으로 가면 뒷모습을 유지한 채 뒤집는다.
            Assert.That(DokkaebiFacing.FromStep(Vector2.left, back), Is.EqualTo(new DokkaebiFacing(true, true)));
        }

        [Test]
        public void TowardViewerKeepsTheSideItWasLooking()
        {
            // 뒷모습 기본은 오른쪽을 보므로 앞모습으로 돌면 오른쪽을 보는 앞모습(뒤집기)이다.
            Assert.That(new DokkaebiFacing(true, false).TowardViewer(), Is.EqualTo(new DokkaebiFacing(false, true)));
            Assert.That(new DokkaebiFacing(true, true).TowardViewer(), Is.EqualTo(new DokkaebiFacing(false, false)));
            Assert.That(new DokkaebiFacing(false, true).TowardViewer(), Is.EqualTo(new DokkaebiFacing(false, true)));
        }

        [TestCase(SpiritDialogueAction.Positive, false, false, "Thankful")]
        [TestCase(SpiritDialogueAction.Struggle, false, false, null)]
        [TestCase(SpiritDialogueAction.Idle, false, false, null)]
        [TestCase(SpiritDialogueAction.Idle, true, false, "Negative")]
        // 까먹은 말은 패키지가 고른 몸짓(기뻐함이어도)과 상관없이 시무룩하다
        [TestCase(SpiritDialogueAction.Positive, false, true, "Negative")]
        [TestCase(SpiritDialogueAction.Idle, false, true, "Negative")]
        public void DialogueLineMapsToRigTrigger(SpiritDialogueAction action, bool asksForCare, bool isForgotLine, string expected)
        {
            Assert.That(DokkaebiDetailScreen.ReactionTrigger(new SpiritDialogueLine("대사", action, asksForCare, isForgotLine)),
                Is.EqualTo(expected));
        }

        [Test]
        public void DialogueLinePicksTalkOrSadSound()
        {
            var care = new SpiritDialogueLine("정화해 줘", SpiritDialogueAction.Idle, true);
            var plain = new SpiritDialogueLine("안녕");
            Assert.That(DokkaebiDetailScreen.LineSound(care, false), Is.EqualTo(SoundEffect.DokkaebiSad),
                "관리를 부탁하는 대사는 열 때의 첫 대사여도 시무룩한 목소리다");
            Assert.That(DokkaebiDetailScreen.LineSound(care, true), Is.EqualTo(SoundEffect.DokkaebiSad));
            Assert.That(DokkaebiDetailScreen.LineSound(plain, true), Is.EqualTo(SoundEffect.DokkaebiTalk));
            Assert.That(DokkaebiDetailScreen.LineSound(plain, false), Is.EqualTo(SoundEffect.None));
            var forgot = new SpiritDialogueLine("하려던 말이 있었는데 까먹어버렸어...", SpiritDialogueAction.Positive, false, true);
            Assert.That(DokkaebiDetailScreen.LineSound(forgot, false), Is.EqualTo(SoundEffect.DokkaebiSad),
                "하려던 말을 까먹었다는 대사는 열 때의 첫 대사여도 실망한 목소리다");
            Assert.That(DokkaebiDetailScreen.LineSound(forgot, true), Is.EqualTo(SoundEffect.DokkaebiSad));
            Assert.That(DokkaebiDetailScreen.LineSound(new SpiritDialogueLine("", SpiritDialogueAction.Idle, true), true),
                Is.EqualTo(SoundEffect.None), "말없음은 소리가 없다");
            Assert.That(DokkaebiDetailScreen.LineSound(null, true), Is.EqualTo(SoundEffect.None));
        }

        [Test]
        public void VoicePitchIsHigherForGirlsAndLowerForBoysWithinTwentyPercent()
        {
            foreach (int girl in new[] { 1, 2, 6, 7, 9 })
                Assert.That(DokkaebiDetailScreen.VoicePitch(girl), Is.GreaterThan(1f).And.AtMost(1.2f), $"relicId {girl}");
            foreach (int boy in new[] { 3, 4, 5, 8 })
                Assert.That(DokkaebiDetailScreen.VoicePitch(boy), Is.LessThan(1f).And.AtLeast(0.8f), $"relicId {boy}");
            Assert.That(DokkaebiDetailScreen.VoicePitch(0), Is.EqualTo(1f));
            Assert.That(Enumerable.Range(1, 9).Select(DokkaebiDetailScreen.VoicePitch).Distinct().Count(), Is.EqualTo(9),
                "도깨비마다 피치가 다르다");
        }

        [Test]
        public void CatalogHasFrontAndBackForAllNineDokkaebi()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ExhibitionVisualCatalog>(CatalogPath);
            Assert.IsNotNull(catalog);
            catalog.Validate();
            for (int id = 1; id <= 9; id++)
            {
                Assert.IsTrue(catalog.TryGet(false, id, out var definition), $"relicId {id}");
                Assert.IsNotNull(definition.Prefab, $"relicId {id} 앞모습");
                Assert.IsNotNull(definition.BackPrefab, $"relicId {id} 뒷모습");
            }
        }

        [Test]
        public void AllNineDokkaebiShareOnePixelScaleAndFootOffset()
        {
            // 18개 psb는 같은 캔버스·같은 픽셀 크기로 그려 다리가 픽셀까지 같다. 배율이 하나여야 몸통 크기가 같다.
            var catalog = AssetDatabase.LoadAssetAtPath<ExhibitionVisualCatalog>(CatalogPath);
            Assert.IsTrue(catalog.TryGet(false, 1, out var first));
            for (int id = 2; id <= 9; id++)
            {
                Assert.IsTrue(catalog.TryGet(false, id, out var definition), $"relicId {id}");
                Assert.That(definition.Scale, Is.EqualTo(first.Scale), $"relicId {id} 배율");
                Assert.That(definition.FootOffset, Is.EqualTo(first.FootOffset), $"relicId {id} 바닥 접점");
            }
        }

        [Test]
        public void ViewSwitchesBetweenFrontAndBackAndFlips()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ExhibitionVisualCatalog>(CatalogPath);
            Assert.IsTrue(catalog.TryGet(false, 8, out var definition));
            var material = new Material(Shader.Find("Sprites/Default"));
            var root = new GameObject("Visual");
            try
            {
                var view = root.AddComponent<DokkaebiVisualView>();
                view.Build(definition, material);
                Assert.That(root.transform.childCount, Is.EqualTo(2));
                Assert.IsFalse(view.ShowingBack);
                // 꺼 둔 뒷모습에도 재질을 씌운다.
                Assert.IsTrue(root.GetComponentsInChildren<SpriteRenderer>(true).All(r => r.sharedMaterial == material));

                view.SetFacing(new DokkaebiFacing(true, true));
                Assert.IsTrue(view.ShowingBack);
                Assert.That(root.transform.GetChild(0).gameObject.activeSelf, Is.False);
                Assert.That(root.transform.localScale.x, Is.EqualTo(-1));

                view.SetFacing(DokkaebiFacing.Default);
                Assert.IsFalse(view.ShowingBack);
                Assert.That(root.transform.localScale.x, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(material); }
        }

        [Test]
        public void ReleasingTheHoldMidStepTurnsBackTowardTheStep()
        {
            // 걷는 도중 상세 화면이 붙잡으면 얼굴이 보이게 돌아선다. 놓으면 남은 길 쪽으로 다시 돌아서야 한다.
            var catalog = AssetDatabase.LoadAssetAtPath<ExhibitionVisualCatalog>(CatalogPath);
            var grid = ScriptableObject.CreateInstance<ExhibitionGrid>();
            var root = new GameObject("Home");
            try
            {
                var sceneRoot = root.AddComponent<MirrorSceneRoot>();
                sceneRoot.sceneCamera = new GameObject("Camera").AddComponent<Camera>();
                sceneRoot.sceneCamera.transform.SetParent(root.transform, false);
                sceneRoot.sceneCamera.orthographic = true;
                root.AddComponent<ExhibitionCameraController>().Configure(sceneRoot.sceneCamera);
                var surfaceObject = new GameObject("Surface"); surfaceObject.transform.SetParent(root.transform, false);
                var surface = surfaceObject.AddComponent<ExhibitionSurface>();
                SetField(surface, "_grid", grid);
                var content = new GameObject("Content"); content.transform.SetParent(surfaceObject.transform, false);
                var housing = root.AddComponent<ExhibitionHousing>();
                SetField(housing, "_surface", surface);
                SetField(housing, "_content", content.transform);
                SetField(housing, "_visualCatalog", catalog);
                // 편집 모드에서는 Unity가 Start를 부르지 않는다.
                typeof(ExhibitionHousing).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(housing, null);
                Assert.That(housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 2, "향산이"), new Vector2Int(3, 3)), Is.True);
                var wanderer = housing.FindWanderer(2);
                Assert.IsNotNull(wanderer.View, "카탈로그가 있으면 리깅 표현을 쓴다");

                // 이웃 세 칸을 다른 도깨비로 막아 첫 걸음이 -U(왼쪽 위, 안쪽)로만 가게 한다. 그 방향은 뒤집은 뒷모습이다.
                Assert.That(housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 1, "a"), new Vector2Int(4, 3)), Is.True);
                Assert.That(housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 3, "b"), new Vector2Int(3, 4)), Is.True);
                Assert.That(housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 4, "c"), new Vector2Int(3, 2)), Is.True);
                SetField(wanderer, "_idle", -1f);
                typeof(DokkaebiWanderer).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(wanderer, null);
                Assert.That(wanderer.TargetCell, Is.EqualTo(new Vector2Int(2, 3)), "남은 한 칸으로 걷기 시작한다");
                Assert.That(wanderer.View.Facing, Is.EqualTo(new DokkaebiFacing(true, true)), "안쪽 왼쪽으로 걸으면 뒤집은 뒷모습");

                wanderer.SetHeld(true);
                Assert.That(wanderer.View.Facing, Is.EqualTo(new DokkaebiFacing(false, false)), "붙잡히면 같은 쪽을 보는 앞모습");
                wanderer.SetHeld(false);
                Assert.That(wanderer.View.Facing, Is.EqualTo(new DokkaebiFacing(true, true)), "놓으면 걷던 칸 쪽 뒷모습으로 돌아선다");
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(grid); }
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        [Test]
        public void ViewWithoutBackPrefabStaysFrontWhenFacingAway()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ExhibitionVisualCatalog>(CatalogPath);
            Assert.IsTrue(catalog.TryGet(false, 8, out var full));
            var frontOnly = new ExhibitionVisualDefinition(8, full.Prefab, full.Scale, full.FootOffset, full.TouchRect);
            var root = new GameObject("Visual");
            try
            {
                var view = root.AddComponent<DokkaebiVisualView>();
                view.Build(frontOnly, null);
                view.SetFacing(new DokkaebiFacing(true, false));
                Assert.IsFalse(view.ShowingBack);
                Assert.That(root.transform.GetChild(0).gameObject.activeSelf, Is.True);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
