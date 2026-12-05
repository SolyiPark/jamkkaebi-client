using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 홈 씬이 시안(Home.psd·HomeBG.psd)대로 저장되어 있는지 확인한다. 메뉴 Jamkkaebi/Home/Apply Home Design의 결과다.
    /// </summary>
    public sealed class HomeSceneDesignTests
    {
        private const string ScenePath = "Assets/Jamkkaebi/Scenes/Home.unity";
        private const string TabsPath = "Assets/Jamkkaebi/Configuration/MainTabs.asset";
        private const int Sky = 1, Moon = 3, BackHills = 2;

        private Scene _scene;
        private Dictionary<int, ExhibitionLayer> _layers;

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            _layers = new Dictionary<int, ExhibitionLayer>();
            foreach (GameObject root in _scene.GetRootGameObjects())
                foreach (ExhibitionLayer layer in root.GetComponentsInChildren<ExhibitionLayer>(true))
                {
                    string name = layer.gameObject.name;
                    if (name.StartsWith("Artwork ") && int.TryParse(name.Substring("Artwork ".Length), out int number))
                        _layers[number] = layer;
                }
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid()) EditorSceneManager.CloseScene(_scene, true);
        }

        private T Find<T>() where T : Component
        {
            foreach (GameObject root in _scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found) return found;
            }
            return null;
        }

        private int Order(int number) => _layers[number].GetComponent<SpriteRenderer>().sortingOrder;

        [Test]
        public void BackgroundHasTheWhiteBaseAndAllElevenLayers()
        {
            for (int number = 0; number <= 10; number++)
            {
                Assert.That(_layers.ContainsKey(number), Is.True, $"Artwork {number:00}이 있어야 한다");
                Assert.That(_layers[number].GetComponent<SpriteRenderer>().sprite, Is.Not.Null, $"Artwork {number:00}의 그림");
            }
            Assert.That(Order(0), Is.LessThan(Order(Sky)), "흰 바탕은 하늘보다 뒤에 깐다");
            Assert.That(_layers[0].CoverBackground, Is.True, "흰 바탕만 화면을 덮도록 늘인다");
            Assert.That(_layers[0].Parallax, Is.EqualTo(0));
        }

        [Test]
        public void ArtworkLayersShareOneScaleSoTheMoonStaysWhereTheOriginalPutsIt()
        {
            for (int number = 1; number <= 10; number++)
            {
                ExhibitionLayer layer = _layers[number];
                Assert.That(layer.CoverBackground, Is.False, $"Artwork {number:00}은 화면에 맞춰 늘이지 않는다");
                Assert.That(layer.FillSceneryWidth, Is.False, $"Artwork {number:00}은 너비에 맞춰 늘이지 않는다");
                Assert.That(layer.transform.localPosition, Is.EqualTo(Vector3.zero), $"Artwork {number:00}의 자리");
                Assert.That(layer.transform.localScale, Is.EqualTo(Vector3.one), $"Artwork {number:00}의 배율");
            }
            Assert.That(Find<ExhibitionCameraController>().CoverArtwork, Is.True, "늘이지 않은 그림으로 화면을 덮게 카메라를 맞춘다");
        }

        [Test]
        public void TheMoonMovesWithTheSkyAndSitsBehindTheHills()
        {
            ExhibitionLayer sky = _layers[Sky], moon = _layers[Moon];
            Assert.That(moon.Parallax, Is.EqualTo(sky.Parallax), "달은 하늘과 한 몸으로 움직인다");
            Assert.That(moon.IntroDelay, Is.EqualTo(sky.IntroDelay));
            Assert.That(moon.SkipIntro, Is.True, "하늘처럼 처음부터 보인다");
            Assert.That(sky.SkipIntro, Is.True);
            Assert.That(Order(Sky), Is.LessThan(Order(Moon)));
            Assert.That(Order(Moon), Is.LessThan(Order(BackHills)), "달은 뒷산보다 뒤다");
            for (int number = 2; number <= 10; number++)
                if (number != Moon) Assert.That(_layers[number].SkipIntro, Is.False, $"Artwork {number:00}은 등장 연출을 한다");
        }

        [Test]
        public void HousingHasTheHomeIcons()
        {
            var housing = Find<ExhibitionHousing>();
            Assert.That(housing, Is.Not.Null);
            var art = new SerializedObject(housing).FindProperty("_hudArt").objectReferenceValue as HomeHudArt;
            Assert.That(art, Is.Not.Null, "홈 아이콘 그림 묶음이 연결되어 있어야 한다");
            Assert.That(art.DokkaebiPlacement, Is.Not.Null);
            Assert.That(art.BuildingPlacement, Is.Not.Null);
            Assert.That(art.Screenshot, Is.Not.Null);
        }

        [Test]
        public void HomeTabDrawsUnderTheShellBars()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<TabCatalog>(TabsPath);
            Assert.That(catalog, Is.Not.Null);
            TabDefinition home = catalog.tabs.Find(tab => tab.scenePath == ScenePath);
            Assert.That(home, Is.Not.Null, "홈 탭이 있어야 한다");
            Assert.That(home.overlayBars, Is.True, "홈은 셸의 바 아래까지 그린다(사각형 바 없음)");
        }
    }
}
