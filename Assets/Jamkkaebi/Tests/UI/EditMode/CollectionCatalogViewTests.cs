using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Collection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 새 도감 화면(<see cref="CollectionCatalogView"/>)의 잠금 표현, 입력 요청, 상세 카드 뒤집기와 배치 규칙을 검사합니다.
    /// 그림은 저장된 그림 묶음(Configuration/CollectionArt)을 쓰고, 실제 모양은 배치 Unity 캡처로 시안과 비교합니다.
    /// </summary>
    public sealed class CollectionCatalogViewTests
    {
        private const string ArtPath = "Assets/Jamkkaebi/Configuration/CollectionArt.asset";
        private const string IncenseId = "samguk-incense-burner";
        private const string TurtleId = "samguk-turtle-water-dropper";
        private const string SourceUrl = "https://www.emuseum.go.kr/detail?relicId=PS0100100300100533300000";

        private GameObject _root;
        private CollectionCatalog _catalog;
        private CollectionCatalogView _view;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Collection catalog view root", typeof(Camera));
            MirrorSceneRoot sceneRoot = _root.AddComponent<MirrorSceneRoot>();
            sceneRoot.sceneCamera = _root.GetComponent<Camera>();
            _view = _root.AddComponent<CollectionCatalogView>();
            _view.SetArt(AssetDatabase.LoadAssetAtPath<CollectionArt>(ArtPath));
            _view.Initialize(sceneRoot, null);

            // 구조 카탈로그에 금동대향로의 상세 자료만 넣는다(저장소 CSV와 같은 모양).
            CollectionCatalog structure = CollectionCatalogData.CreateCatalog();
            try
            {
                _catalog = ScriptableObject.CreateInstance<CollectionCatalog>();
                _catalog.Configure(structure.Eras, structure.Relics.Select(relic => relic.Id != IncenseId ? relic
                    : new CollectionRelicDefinition(relic.Id, relic.EraId, relic.Name, relic.SpiritName,
                        "<b>설명</b> 첫 줄\n둘째 줄", "기록 첫 줄\n\n셋째 줄", relic.Accent, facts: new CollectionRelicFacts(
                            "백제금동대향로", "한국-백제", "충청남도-부여군", "", "높이 62.5cm, 최대지름 19cm", SourceUrl,
                            "<b>용도</b> 교육자료(2022)\n<b>발굴</b> 국사편찬위원회"))));
            }
            finally
            {
                Object.DestroyImmediate(structure);
            }
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_catalog);
        }

        private void Render(CollectionProgress progress, CollectionPage page = CollectionPage.Overview, string relicId = null)
        {
            string eraId = relicId != null ? _catalog.FindRelic(relicId).EraId : null;
            _view.Render(new CollectionViewData(progress, null, page, eraId, relicId), 1);
        }

        private static string NameOf(Button card) => card.transform.Find("Name").GetComponent<TMP_Text>().text;

        /// <summary>저장된 그림 묶음이 세 시대와 아홉 유물의 그림을 모두 갖는지 검사합니다(Setup Collection Art 결과).</summary>
        [Test]
        public void SavedArtCoversEveryEraAndRelic()
        {
            CollectionArt art = _view.Art;
            Assert.That(art, Is.Not.Null, "Jamkkaebi/Collection/Setup Collection Art를 실행하세요.");
            Assert.That(art.Popup, Is.Not.Null);
            Assert.That(art.Back && art.DetailBackOverlay && art.SourceChip && art.PanelTitleOutline, Is.True);
            foreach (CollectionEraDefinition era in _catalog.Eras)
            {
                CollectionArt.EraArt look = art.FindEra(era.Id);
                Assert.That(look, Is.Not.Null, era.Id);
                Assert.That(look.chip && look.relicCard && look.relicCardLarge && look.buildingCard && look.buildingCardLocked,
                    Is.True, era.Id);
                Assert.That(look.chipOutline && look.nameOutline, Is.True, era.Id);
            }
            foreach (CollectionRelicDefinition relic in _catalog.Relics)
            {
                CollectionArt.RelicArt look = art.FindRelic(relic.Id);
                Assert.That(look, Is.Not.Null, relic.Id);
                Assert.That(look.image, Is.Not.Null, relic.Id);
                Assert.That(look.cardRect.width, Is.GreaterThan(0), relic.Id);
            }
            Assert.That(art.FindRelic(IncenseId).detailFront, Is.Not.Null, "금동대향로 앞면은 시안을 합친 그림이다");
            Assert.That(art.FindRelic(IncenseId).detailBack, Is.Not.Null, "금동대향로 뒷면도 글자만 뺀 시안 그림이다");
        }

        /// <summary>
        /// 홈: 잠긴 유물·건물은 이름이 "???"이고 그림이 검은 실루엣이며 누를 수 없습니다. 복원한 유물을 누르면 상세를 요청합니다.
        /// </summary>
        [Test]
        public void Home_LockedCardsAreSilhouettesAndOnlyRestoredRelicsOpen()
        {
            var progress = new CollectionProgress(_catalog);
            progress.RegisterRestorationCompleted(IncenseId);
            var requested = new List<string>();
            _view.RelicRequested += requested.Add;

            Render(progress);

            Assert.That(_view.EraButtons, Is.Empty, "시대 상세가 없다");
            Assert.That(_view.RelicButtons.Keys, Is.EquivalentTo(_catalog.Relics.Select(relic => relic.Id)));
            Assert.That(_view.BuildingButtons.Keys, Is.EquivalentTo(_catalog.Eras.Select(era => era.Id)));
            Button turtle = _view.RelicButtons[TurtleId];
            Assert.That(NameOf(turtle), Is.EqualTo(CollectionCatalogView.LockedName));
            Assert.That(turtle.transform.Find("Image").GetComponent<Image>().color, Is.EqualTo(Color.black));
            Assert.That(turtle.transform.Find("Frame").GetComponent<Image>().color,
                Is.EqualTo(CollectionCatalogView.LockedCardTint), "잠긴 카드는 배경도 어둡다");
            Button incense = _view.RelicButtons[IncenseId];
            Assert.That(incense.interactable, Is.True);
            Assert.That(NameOf(incense), Is.EqualTo("금동대향로"));
            Assert.That(incense.transform.Find("Image").GetComponent<Image>().color, Is.EqualTo(Color.white));
            Assert.That(incense.transform.Find("Frame").GetComponent<Image>().color, Is.EqualTo(Color.white));
            Button samguk = _view.BuildingButtons["samguk"];
            Assert.That(NameOf(samguk), Is.EqualTo(CollectionCatalogView.LockedName));
            Assert.That(samguk.transform.Find("Frame").GetComponent<Image>().sprite,
                Is.EqualTo(_view.Art.FindEra("samguk").buildingCardLocked), "건물은 검은 실루엣 그림");
            Assert.That(samguk.transform.Find("Frame").GetComponent<Image>().color,
                Is.EqualTo(CollectionCatalogView.LockedCardTint), "잠긴 건물 카드도 배경이 어둡다");

            var buildings = new List<string>();
            _view.BuildingRequested += buildings.Add;
            turtle.onClick.Invoke();
            Assert.That(_view.NoticeText, Is.EqualTo(CollectionCatalogView.LockedRelicNotice), "잠긴 유물은 안내만 띄운다");
            samguk.onClick.Invoke();
            Assert.That(_view.NoticeText, Is.EqualTo(CollectionCatalogView.LockedBuildingNotice), "잠긴 건물도 안내만 띄운다");
            Assert.That(requested, Is.Empty, "잠긴 유물은 상세를 요청하지 않는다");
            Assert.That(buildings, Is.Empty, "잠긴 건물은 건물 관리를 요청하지 않는다");

            incense.onClick.Invoke();
            Assert.That(requested, Is.EqualTo(new[] { IncenseId }));
        }

        /// <summary>해금한 건물 카드는 건물 이름을 보이고, 누르면 그 시대의 건물을 요청합니다.</summary>
        [Test]
        public void Home_UnlockedBuildingRequestsItsEra()
        {
            var progress = new CollectionProgress(_catalog);
            foreach (CollectionRelicDefinition relic in _catalog.Relics.Where(relic => relic.EraId == "goryeo"))
                progress.RegisterRestorationCompleted(relic.Id);
            var requested = new List<string>();
            _view.BuildingRequested += requested.Add;

            Render(progress);

            Button goryeo = _view.BuildingButtons["goryeo"];
            Assert.That(goryeo.interactable, Is.True);
            Assert.That(NameOf(goryeo), Is.EqualTo(_catalog.FindEra("goryeo").BuildingName));
            Assert.That(goryeo.transform.Find("Frame").GetComponent<Image>().sprite,
                Is.EqualTo(_view.Art.FindEra("goryeo").buildingCard));
            Assert.That(goryeo.transform.Find("Frame").GetComponent<Image>().color, Is.EqualTo(Color.white));
            goryeo.onClick.Invoke();
            Assert.That(requested, Is.EqualTo(new[] { "goryeo" }));
        }

        /// <summary>유물 이름은 시안처럼 자간 -2px로 쓰고, 카드 폭(265)을 넘는 긴 이름은 35 대신 30 이하로 줄입니다.</summary>
        [Test]
        public void Home_LongRelicNamesShrinkToFitTheCard()
        {
            var progress = new CollectionProgress(_catalog);
            foreach (CollectionRelicDefinition relic in _catalog.Relics) progress.RegisterRestorationCompleted(relic.Id);

            Render(progress);

            TMP_Text NameLabel(string id) => _view.RelicButtons[id].transform.Find("Name").GetComponent<TMP_Text>();
            TMP_Text shortName = NameLabel(IncenseId);
            Assert.That(shortName.fontSize, Is.EqualTo(35));
            Assert.That(shortName.characterSpacing * shortName.fontSize / 100, Is.EqualTo(-2).Within(1e-3), "자간 -2px");
            TMP_Text longName = NameLabel("goryeo-pomegranate-water-dropper");
            Assert.That(longName.text, Is.EqualTo("청자 석류 모양 연적"));
            Assert.That(longName.fontSize, Is.LessThanOrEqualTo(30));
            Assert.That(longName.GetPreferredValues(longName.text).x, Is.LessThanOrEqualTo(265.5f));
        }

        /// <summary>
        /// 시대 섹션은 설명 줄 수만큼 아래로 밀립니다. 시안처럼 삼국(2줄) 다음 고려 칩이 1527, 조선 칩이 2621(시안 y)에 옵니다.
        /// </summary>
        [Test]
        public void Home_SectionsFollowDesignPositions()
        {
            CollectionCatalog structure = CollectionCatalogData.CreateCatalog();
            CollectionCatalog catalog = ScriptableObject.CreateInstance<CollectionCatalog>();
            try
            {
                catalog.Configure(structure.Eras.Select(era => new CollectionEraDefinition(era.Id, era.Name, era.Period,
                        era.Id == "samguk" ? "첫 줄\n둘째 줄" : "한 줄", era.BuildingName, era.Accent)),
                    structure.Relics);
                _view.Render(new CollectionViewData(new CollectionProgress(catalog), null, CollectionPage.Overview, null, null), 1);
                Transform content = _view.Scroll.content;
                float DesignTop(string name) => -((RectTransform)content.Find(name)).anchoredPosition.y
                    + CollectionCatalogView.HeaderHeight;
                Assert.That(DesignTop("Era samguk"), Is.EqualTo(397).Within(.5f));
                Assert.That(DesignTop("Era goryeo"), Is.EqualTo(1527).Within(1.5f));
                Assert.That(DesignTop("Era joseon"), Is.EqualTo(2621).Within(2f));
                Assert.That(DesignTop("Building joseon") + 390, Is.EqualTo(3623).Within(2.5f));
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(structure);
            }
        }

        /// <summary>
        /// 상세: 카드를 누르면 뒷면(정보·출처)과 앞면이 번갈아 보이고 아래 안내도 바뀝니다. 같은 유물을 다시 그려도 보던 면을 지키며,
        /// 출처 버튼은 CSV의 출처 링크를 엽니다.
        /// </summary>
        [Test]
        public void Detail_CardFlipsAndSourceOpensUrl()
        {
            var progress = new CollectionProgress(_catalog);
            progress.RegisterRestorationCompleted(IncenseId);
            var opened = new List<string>();
            _view.OpenUrl = opened.Add;

            Render(progress, CollectionPage.Relic, IncenseId);

            Assert.That(_view.BackButton, Is.Not.Null);
            Assert.That(_view.CardButton, Is.Not.Null);
            Assert.That(_view.CardButton.GetComponent<ButtonSound>().Sound, Is.EqualTo(SoundEffect.CollectionCardFlip),
                "카드는 버튼 소리 대신 뒤집는 소리를 낸다");
            Assert.That(_view.IsShowingBack, Is.False);
            Assert.That(_view.HintText.text, Is.EqualTo(CollectionCatalogView.FrontHint));

            _view.CardButton.onClick.Invoke();
            Assert.That(_view.IsShowingBack, Is.True);
            Assert.That(_view.HintText.text, Is.EqualTo(CollectionCatalogView.BackHint));
            TMP_Text facts = _view.SourceButton.transform.parent.Find("Facts").GetComponent<TMP_Text>();
            Assert.That(facts.text, Does.Contain("<b>명칭</b>  백제금동대향로").And.Not.Contain("재질"), "빈 값은 줄을 뺀다");

            _view.SourceButton.onClick.Invoke();
            Assert.That(opened, Is.EqualTo(new[] { SourceUrl }));
            Assert.That(_view.IsShowingBack, Is.True, "출처를 눌러도 뒤집히지 않는다");

            Render(progress, CollectionPage.Relic, IncenseId);
            Assert.That(_view.IsShowingBack, Is.True, "기록 갱신으로 다시 그려도 보던 면을 지킨다");
            _view.CardButton.onClick.Invoke();
            Assert.That(_view.IsShowingBack, Is.False);
            Assert.That(_view.HintText.text, Is.EqualTo(CollectionCatalogView.FrontHint));

            _view.CardButton.onClick.Invoke();
            Render(progress);
            Render(progress, CollectionPage.Relic, IncenseId);
            Assert.That(_view.IsShowingBack, Is.False, "홈에 다녀오면 앞면부터 보인다");
        }

        /// <summary>뒷면 자료가 하나도 없는 유물은 카드를 뒤집지 않고 안내도 쓰지 않습니다.</summary>
        [Test]
        public void Detail_WithoutFactsDoesNotFlip()
        {
            var progress = new CollectionProgress(_catalog);
            progress.RegisterRestorationCompleted(TurtleId);

            Render(progress, CollectionPage.Relic, TurtleId);

            Assert.That(_view.CardButton, Is.Null);
            Assert.That(_view.HintText, Is.Null);
            Assert.That(_view.SourceButton, Is.Null);
            Assert.That(_view.IsShowingBack, Is.False);
        }

        /// <summary>설명 상자는 본문 줄 수만큼 늘고, 다음 상자와 출처 목록이 시안 간격(58, 49)으로 따라옵니다.</summary>
        [Test]
        public void Detail_PanelsGrowWithTheirBodyAndReferencesFollow()
        {
            var progress = new CollectionProgress(_catalog);
            progress.RegisterRestorationCompleted(IncenseId);

            Render(progress, CollectionPage.Relic, IncenseId);

            Transform body = _view.Scroll.content.Find("Body");
            var description = (RectTransform)body.Find("Description");
            var records = (RectTransform)body.Find("Records");
            var references = (RectTransform)body.Find("References");
            float Top(RectTransform rect) => -rect.anchoredPosition.y;
            Assert.That(Top(description), Is.EqualTo(1329));
            Assert.That(description.rect.height, Is.EqualTo(178 + 2 * 67 + 75).Within(.01f), "본문 2줄");
            Assert.That(records.rect.height, Is.EqualTo(178 + 3 * 67 + 75).Within(.01f), "빈 줄을 포함해 3줄");
            Assert.That(Top(records), Is.EqualTo(Top(description) + description.rect.height + 58).Within(.01f));
            Assert.That(Top(references), Is.EqualTo(Top(records) + records.rect.height + 49).Within(.01f));
            Assert.That(references.rect.height, Is.EqualTo(2 * 37).Within(.01f));
        }

        /// <summary>
        /// 캔버스가 1080보다 넓은 화면(셸은 20:9보다 짧은 화면에서 캔버스 폭을 늘린다)에서도 상세 그라데이션이 양옆 끝까지 이어집니다.
        /// 상세 스크롤은 1080 띠로 자르지 않고, 홈 스크롤은 전처럼 자릅니다.
        /// </summary>
        [Test]
        public void Detail_GradientReachesBothEdgesOfAWideCanvasWithoutClipping()
        {
            var progress = new CollectionProgress(_catalog);
            progress.RegisterRestorationCompleted(IncenseId);

            Render(progress);
            Assert.That(_view.Scroll.viewport.GetComponent<RectMask2D>(), Is.Not.Null, "홈 스크롤은 띠 안으로 자른다");

            Render(progress, CollectionPage.Relic, IncenseId);
            Assert.That(_view.Scroll.viewport.GetComponent<RectMask2D>(), Is.Null, "상세 스크롤은 1080 띠로 자르지 않는다");

            // 3:4 태블릿 세로 화면이면 캔버스 높이 2400에 폭 1800이고, 1080 띠 양옆으로 360씩 더 보인다.
            const float wideCanvas = 2400f * 3 / 4;
            float extra = (wideCanvas - DesignUI.Width) / 2;
            var gradient = (RectTransform)_view.Scroll.content.Find("Body/Gradient");
            float left = gradient.anchoredPosition.x;
            float right = left + gradient.rect.width;
            Assert.That(left, Is.LessThanOrEqualTo(-extra), "왼쪽 끝까지");
            Assert.That(right, Is.GreaterThanOrEqualTo(DesignUI.Width + extra), "오른쪽 끝까지");
            Assert.That(left + right, Is.EqualTo(DesignUI.Width).Within(.01f), "띠 가운데를 기준으로 양옆이 같다");
        }
    }
}
