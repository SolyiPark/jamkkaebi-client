using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Friends;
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

        [TestCase(SpiritDialogueAction.Positive, false, "Thankful")]
        [TestCase(SpiritDialogueAction.Struggle, false, null)]
        [TestCase(SpiritDialogueAction.Idle, false, null)]
        [TestCase(SpiritDialogueAction.Idle, true, "Negative")]
        public void DialogueLineMapsToRigTrigger(SpiritDialogueAction action, bool asksForCare, string expected)
        {
            Assert.That(DokkaebiDetailScreen.ReactionTrigger(new SpiritDialogueLine("대사", action, asksForCare)), Is.EqualTo(expected));
        }

        [TestCase("answer_status", Clarity.Faded, true)]
        [TestCase("answer_status", Clarity.Resealed, true)]
        [TestCase("answer_status", Clarity.Clear, false)]
        [TestCase("answer_status", null, false)]
        [TestCase("greet", Clarity.Resealed, false)]
        [TestCase("thank_calm", Clarity.Faded, false)]
        public void OnlyStatusAnswerOfAFadedSpiritAsksForCare(string actionId, Clarity? clarity, bool expected)
        {
            Assert.That(NpcDialogueService.AsksForCare(actionId, clarity), Is.EqualTo(expected));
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
