using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Friends;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>친구 화면 알약 줄(친구 목록·요청·차단)의 이름이 길어도 잘리지 않고 다 보이는지 검사합니다.</summary>
    public sealed class FriendsRowNameTests
    {
        private const string ArtPath = "Assets/Jamkkaebi/Configuration/FriendsArt.asset";
        // 닉네임 최대 길이(10자)를 채운 이름.
        private const string LongName = "달빛아래잠든도깨비들";
        private const string ShortName = "도토리";

        private FriendsArt _art;
        private GameObject _canvas;
        private RectTransform _content;

        [SetUp]
        public void SetUp()
        {
            _art = AssetDatabase.LoadAssetAtPath<FriendsArt>(ArtPath);
            Assert.That(_art, Is.Not.Null, "친구 화면 그림 묶음");
            Assert.That(_art.Popup && _art.Popup.NameFont, Is.True, "실제 이름 글꼴로 잰다");
            // TMP는 위에 Canvas가 있어야 글자를 배치한다. 크기를 바꾸지 않는 월드 공간 Canvas를 쓴다.
            _canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            _content = DesignUI.Rect("Content", (RectTransform)_canvas.transform, 0, 0, DesignUI.Width, 400);
        }

        [TearDown]
        public void TearDown()
        {
            if (_canvas) Object.DestroyImmediate(_canvas);
        }

        [Test]
        public void FriendRow_LongNameShrinksToFitInsteadOfEllipsis()
        {
            TMP_Text name = Name(FriendRow(LongName));

            AssertFits(name, LongName);
            Assert.That(name.fontSize, Is.LessThan(FriendsListView.NameSize), "길면 글자를 줄인다");
        }

        [Test]
        public void FriendRow_ShortNameKeepsTheDesignSize()
        {
            TMP_Text name = Name(FriendRow(ShortName));

            AssertFits(name, ShortName);
            Assert.That(name.fontSize, Is.EqualTo(FriendsListView.NameSize), "짧으면 시안 크기 그대로");
        }

        [Test]
        public void PersonRow_LongNameShrinksToFitInsteadOfEllipsis()
        {
            // 요청·차단·추천 줄. 오른쪽에 버튼이 있어 이름 칸 너비는 친구 줄과 같다.
            RectTransform row = FriendsPagesView.PersonRow(_content, _art, null, new FriendProfile(LongName, "H2RX9KTA", 3, 40), 0,
                "H2RX9KTA");
            TMP_Text name = Name(row);

            AssertFits(name, LongName);
            Assert.That(name.rectTransform.anchoredPosition.x + name.rectTransform.sizeDelta.x,
                Is.LessThanOrEqualTo(FriendsPagesView.LeftButton), "이름 칸이 왼쪽 버튼에 닿지 않는다");
        }

        private RectTransform FriendRow(string name) =>
            FriendsListView.BuildRow(_content, _art, null, new FriendProfile(name, "H2RX9KTA", 3, 40), 0, true, true,
                () => { }, () => { }, (id, button) => { });

        private static TMP_Text Name(RectTransform row)
        {
            TMP_Text name = row.Find("Name").GetComponent<TMP_Text>();
            name.ForceMeshUpdate(true, true);
            return name;
        }

        private static void AssertFits(TMP_Text name, string expected)
        {
            Assert.That(name.text, Is.EqualTo(expected));
            Assert.That(name.enableAutoSizing, Is.True);
            Assert.That(name.fontSize, Is.InRange(FriendsListView.NameMinSize, FriendsListView.NameSize));
            Assert.That(name.isTextTruncated, Is.False, "말줄임하지 않는다");
            Assert.That(name.textInfo.characterCount, Is.EqualTo(expected.Length), "한 글자도 빠지지 않는다");
            Assert.That(name.textInfo.lineCount, Is.EqualTo(1), "한 줄이다");
        }
    }
}
