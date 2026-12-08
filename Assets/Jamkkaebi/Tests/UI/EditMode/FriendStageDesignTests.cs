using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Exhibition;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Jamkkaebi.Tests.UI
{
    /// <summary>친구 방문 스테이지의 배경이 홈과 같은 합성인지 본다(메뉴 Jamkkaebi/Friends/Apply Home Background).</summary>
    public sealed class FriendStageDesignTests
    {
        private const string StagePrefabPath = "Assets/Jamkkaebi/Prefabs/Friends/FriendExhibitionStage.prefab";

        [Test]
        public void MoonMovesWithTheSkyAndNothingStretches()
        {
            var stage = AssetDatabase.LoadAssetAtPath<GameObject>(StagePrefabPath);
            Assert.IsTrue(stage, "방문 스테이지 프리팹이 있다");
            var layers = new Dictionary<string, ExhibitionLayer>();
            foreach (ExhibitionLayer layer in stage.GetComponentsInChildren<ExhibitionLayer>(true))
                layers[layer.gameObject.name] = layer;

            Assert.IsTrue(layers.TryGetValue("Artwork 00", out ExhibitionLayer paper), "흰 바탕이 있다");
            Assert.IsTrue(paper.CoverBackground, "흰 바탕만 화면을 덮게 늘어난다");

            ExhibitionLayer sky = layers["Artwork 01"], moon = layers["Artwork 03"];
            Assert.AreEqual(sky.Parallax, moon.Parallax, "달의 시차는 하늘과 같다");
            Assert.AreEqual(sky.IntroDelay, moon.IntroDelay);
            Assert.IsTrue(moon.SkipIntro && sky.SkipIntro);
            Assert.Less(moon.GetComponent<SpriteRenderer>().sortingOrder, layers["Artwork 02"].GetComponent<SpriteRenderer>().sortingOrder,
                "달은 뒷산 뒤에 그린다");

            for (int number = 1; number <= 10; number++)
            {
                ExhibitionLayer layer = layers[$"Artwork {number:00}"];
                Assert.IsFalse(layer.CoverBackground || layer.FillSceneryWidth, $"Artwork {number:00}은 원본 크기다");
            }
        }
    }
}
