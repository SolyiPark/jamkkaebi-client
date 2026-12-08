using System.Reflection;
using Jamkkaebi.Scripts.UI.Exhibition;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI
{
    public sealed class ExhibitionHomePolicyTests
    {
        [Test]
        public void MovementDisabledPreservesTraversalAndFixedAnchor()
        {
            var root = new GameObject("Movement"); var grid = ScriptableObject.CreateInstance<ExhibitionGrid>();
            var policy = ScriptableObject.CreateInstance<ExhibitionBehaviorPolicy>();
            try
            {
                var surface = root.AddComponent<ExhibitionSurface>();
                typeof(ExhibitionSurface).GetField("_grid", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(surface, grid);
                var layout = new HousingLayout(grid); var wanderer = root.AddComponent<DokkaebiWanderer>();
                var cell = new Vector2Int(1, 1); wanderer.Configure(layout, surface, cell, policy);
                JsonUtility.FromJsonOverwrite("{\"_enableAmbientMovement\":false}", policy);
                Vector3 position = root.transform.position;
                typeof(DokkaebiWanderer).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(wanderer, null);
                Assert.AreEqual(position, root.transform.position); Assert.AreEqual(cell, wanderer.PlacementCell);
                Assert.AreEqual(cell, wanderer.CurrentCell); Assert.AreEqual(cell, wanderer.TargetCell);
                Assert.IsFalse(layout.CanPlace(cell, Vector2Int.one));
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(grid); Object.DestroyImmediate(policy); }
        }

        [Test]
        public void DemoSpiritIsPlacedOnlyForTheDemoMockAccount()
        {
            Assert.IsTrue(ExhibitionHousing.PlacesDemoSpirit(usesServer: false, startsEmpty: false), "데모 상태의 모의 모드는 홈이 비지 않게 세운다");
            Assert.IsFalse(ExhibitionHousing.PlacesDemoSpirit(usesServer: false, startsEmpty: true),
                "빈 새 계정은 튜토리얼이 직접 세우게 안내하므로 미리 세우지 않는다");
            Assert.IsFalse(ExhibitionHousing.PlacesDemoSpirit(usesServer: true, startsEmpty: false), "서버 모드는 플레이어가 직접 놓는다");
        }
    }
}
