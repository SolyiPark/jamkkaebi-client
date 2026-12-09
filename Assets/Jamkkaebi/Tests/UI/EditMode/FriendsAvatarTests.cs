using System;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Friends;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 친구 화면의 프로필 그림이 셸(프로필 바·계정 창)과 같은 구운 동그란 그림을 마스크 없이 쓰는지 검사합니다.
    /// 스텐실 마스크로 자르면 가장자리에 계단이 집니다.
    /// </summary>
    public sealed class FriendsAvatarTests
    {
        private const string ArtPath = "Assets/Jamkkaebi/Configuration/FriendsArt.asset";

        private FriendsArt _art;
        private GameObject _canvas;
        private RectTransform _content;
        private Sprite _spiritCircle;
        private Sprite _defaultCircle;

        [SetUp]
        public void SetUp()
        {
            _art = AssetDatabase.LoadAssetAtPath<FriendsArt>(ArtPath);
            Assert.That(_art, Is.Not.Null, "친구 화면 그림 묶음");
            _canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            _content = DesignUI.Rect("Content", (RectTransform)_canvas.transform, 0, 0, DesignUI.Width, 400);
            _spiritCircle = WhiteSprite();
            _defaultCircle = WhiteSprite();
        }

        /// <summary>공용 흰 텍스처 전체를 쓰는 그림. 텍스처 크기를 가정하지 않도록 실제 크기로 자른다.</summary>
        private static Sprite WhiteSprite()
        {
            Texture2D texture = Texture2D.whiteTexture;
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
        }

        [TearDown]
        public void TearDown()
        {
            if (_canvas) Object.DestroyImmediate(_canvas);
            // 공용 흰 텍스처는 지우지 않고 만든 그림만 지운다.
            if (_spiritCircle) Object.DestroyImmediate(_spiritCircle);
            if (_defaultCircle) Object.DestroyImmediate(_defaultCircle);
        }

        [Test]
        public void SpiritWithBakedCircleIsDrawnWithoutAMask()
        {
            Transform avatar = Avatar(FriendRow(3, Circles));

            Image art = avatar.Find("Art").GetComponent<Image>();
            Assert.That(art.sprite, Is.SameAs(_spiritCircle), "셸과 같은 구운 그림");
            Assert.That(art.preserveAspect, Is.True);
            Assert.That(avatar.GetComponentsInChildren<Mask>(true), Is.Empty, "마스크로 자르지 않는다");
            Assert.That(avatar.Find("Clip"), Is.Null, "바탕은 구운 그림에 들어 있다");
            Assert.That(avatar.Find("Ring"), Is.Not.Null, "링은 그대로 깐다");
        }

        [Test]
        public void FriendWithoutSpiritUsesTheBakedDefaultCircle()
        {
            Transform avatar = Avatar(FriendRow(null, Circles));

            Assert.That(avatar.Find("Art").GetComponent<Image>().sprite, Is.SameAs(_defaultCircle));
            Assert.That(avatar.GetComponentsInChildren<Mask>(true), Is.Empty);
        }

        [Test]
        public void WithoutBakedCircleFallsBackToTheMaskedPortrait()
        {
            // 셸 없이 친구 씬만 열었거나 구운 그림이 없는 번호면 예전처럼 마스크로 잘라 그린다.
            Transform avatar = Avatar(FriendRow(3, _ => default));

            Assert.That(avatar.Find("Clip"), Is.Not.Null);
            Assert.That(avatar.Find("Clip").GetComponent<Mask>(), Is.Not.Null);
        }

        private AvatarLook Circles(int? spiritId) => default(AvatarLook).WithCircle(spiritId.HasValue ? _spiritCircle : _defaultCircle);

        private RectTransform FriendRow(int? spiritId, Func<int?, AvatarLook> looks) =>
            FriendsListView.BuildRow(_content, _art, looks, new FriendProfile("도토리", "H2RX9KTA", 3, 40, spiritId: spiritId), 0,
                true, true, () => { }, () => { }, (id, button) => { });

        private static Transform Avatar(RectTransform row)
        {
            Transform avatar = row.Find("Avatar");
            Assert.That(avatar, Is.Not.Null, "프로필 칸");
            return avatar;
        }
    }
}
