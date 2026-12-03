using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>작업대 홈 그림 묶음이 도깨비 그림의 발 자리를 재고, 선명도에 맞는 카드 바탕(매개체 배경·페이즈 밝기)을 고르는지 검사합니다.</summary>
    public sealed class WorkbenchHomeArtTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in _created)
                if (created) Object.DestroyImmediate(created);
            _created.Clear();
        }

        private T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }

        /// <summary>너비×높이 투명 그림에 불투명한 가로줄을 칠한다. 줄은 아래에서 센다(GetPixels32 순서).</summary>
        private static Color32[] Pixels(int width, int height, params (int row, int left, int right)[] spans)
        {
            var pixels = new Color32[width * height];
            foreach ((int row, int left, int right) in spans)
                for (int x = left; x <= right; x++)
                    pixels[row * width + x] = new Color32(255, 255, 255, 255);
            return pixels;
        }

        /// <summary>맨 아래 불투명한 줄에서 3줄 위의 양 끝으로 발 가운데와 너비를 재고, 바닥은 맨 아래 불투명한 줄의 아랫변인지 검사합니다.</summary>
        [Test]
        public void TryMeasureFeet_UsesTheRowAboveTheToes()
        {
            // 높이 10. 아래 2줄은 비어 있고, 2번 줄(발끝)은 좁고, 5번 줄(3줄 위)은 2~7, 그 위 몸통은 넓다.
            Color32[] pixels = Pixels(10, 10, (2, 4, 5), (3, 3, 6), (4, 2, 7), (5, 2, 7), (6, 0, 9), (7, 0, 9));

            Assert.IsTrue(WorkbenchHomeArt.TryMeasureFeet(pixels, 10, 10, out Vector2 feet, out float feetWidth));

            Assert.AreEqual(0.5f, feet.x, 1e-4f, "2~7의 가운데는 5(픽셀 칸의 경계 기준)");
            Assert.AreEqual(0.8f, feet.y, 1e-4f, "바닥은 위에서 8(아래 2줄이 비어 있다)");
            Assert.AreEqual(0.6f, feetWidth, 1e-4f, "발 너비 6칸");
        }

        /// <summary>발끝 위로 3줄이 없을 만큼 낮은 그림은 맨 아래 줄로 재는지 검사합니다.</summary>
        [Test]
        public void TryMeasureFeet_ShortImage_UsesTheBottomRow()
        {
            Color32[] pixels = Pixels(4, 2, (0, 1, 2));

            Assert.IsTrue(WorkbenchHomeArt.TryMeasureFeet(pixels, 4, 2, out Vector2 feet, out float feetWidth));

            Assert.AreEqual(0.5f, feet.x, 1e-4f);
            Assert.AreEqual(1f, feet.y, 1e-4f);
            Assert.AreEqual(0.5f, feetWidth, 1e-4f);
        }

        /// <summary>불투명한 픽셀이 없거나 크기가 맞지 않으면 재지 않는지 검사합니다.</summary>
        [Test]
        public void TryMeasureFeet_NothingToMeasure_ReturnsFalse()
        {
            Assert.IsFalse(WorkbenchHomeArt.TryMeasureFeet(new Color32[16], 4, 4, out _, out float width));
            Assert.AreEqual(0, width);
            Assert.IsFalse(WorkbenchHomeArt.TryMeasureFeet(new Color32[10], 4, 4, out _, out _), "픽셀 수가 너비×높이와 다르다");
            Assert.IsFalse(WorkbenchHomeArt.TryMeasureFeet(null, 4, 4, out _, out _));
        }

        /// <summary>
        /// 페이즈 카탈로그가 없으면 재봉인·흐려짐·선명이 페이즈 1·2·3의 기본값(어둡게·반쯤 섞음·깨어난 배경)을 쓰는지 검사합니다.
        /// </summary>
        [Test]
        public void BackdropToneOf_WithoutPhases_UsesDefaults()
        {
            var art = Track(ScriptableObject.CreateInstance<WorkbenchHomeArt>());

            (Color tint, float awakening) resealed = art.BackdropToneOf(Clarity.Resealed);
            Assert.AreEqual(new Color(.82f, .82f, .84f), resealed.tint);
            Assert.AreEqual(0, resealed.awakening);
            Assert.AreEqual((Color.white, .5f), art.BackdropToneOf(Clarity.Faded));
            Assert.AreEqual((Color.white, 1f), art.BackdropToneOf(Clarity.Clear));
        }

        /// <summary>페이즈 카탈로그가 있으면 선명도에 맞는 페이즈의 밝기와 깨어난 배경 비율을 그대로 쓰는지 검사합니다.</summary>
        [Test]
        public void BackdropToneOf_UsesThePhaseForTheClarity()
        {
            PhaseData first = Phase(1, new Color(.5f, .5f, .5f), 0);
            PhaseData second = Phase(2, Color.white, .25f);
            PhaseData third = Phase(3, new Color(.9f, .9f, 1f), .75f);
            var catalog = Track(ScriptableObject.CreateInstance<PhaseCatalog>());
            SetPrivateField(catalog, "_phases", new[] { third, first, second });
            var art = Track(ScriptableObject.CreateInstance<WorkbenchHomeArt>());
            art.phases = catalog;

            Assert.AreEqual((new Color(.5f, .5f, .5f), 0f), art.BackdropToneOf(Clarity.Resealed));
            Assert.AreEqual((Color.white, .25f), art.BackdropToneOf(Clarity.Faded));
            Assert.AreEqual((new Color(.9f, .9f, 1f), .75f), art.BackdropToneOf(Clarity.Clear));
        }

        /// <summary>매개체의 봉인된 배경과 깨어난 배경을 함께 돌려주고, 모르는 매개체는 예외 없이 비워 두는지 검사합니다.</summary>
        [Test]
        public void BackdropsOf_ReturnsBothBackgrounds()
        {
            Sprite dormant = NewSprite();
            Sprite awakened = NewSprite();
            var fog = Track(ScriptableObject.CreateInstance<SealMediumData>());
            SetPrivateField(fog, "_sealMedium", SealMedium.Fog);
            SetPrivateField(fog, "_backgroundSprite", dormant);
            SetPrivateField(fog, "_awakenedBackgroundSprite", awakened);
            var mediums = Track(ScriptableObject.CreateInstance<SealMediumCatalog>());
            SetPrivateField(mediums, "_sealMediums", new[] { fog });
            var art = Track(ScriptableObject.CreateInstance<WorkbenchHomeArt>());
            art.sealMediums = mediums;

            (Sprite dormant, Sprite awakened) found = art.BackdropsOf(SealMedium.Fog);
            Assert.AreSame(dormant, found.dormant);
            Assert.AreSame(awakened, found.awakened);
            Assert.AreEqual(((Sprite)null, (Sprite)null), art.BackdropsOf(SealMedium.Soot), "목록에 없는 매개체");
            Assert.AreEqual(((Sprite)null, (Sprite)null), art.BackdropsOf(null), "매개체를 모르는 유물");
        }

        /// <summary>유물 번호로 도깨비 그림과 발 자리를 찾고, 그림이 빠진 칸은 없는 것으로 보는지 검사합니다.</summary>
        [Test]
        public void TryGetPortrait_FindsByRelicId()
        {
            Sprite sprite = NewSprite();
            var art = Track(ScriptableObject.CreateInstance<WorkbenchHomeArt>());
            art.portraits.Add(new WorkbenchHomeArt.Portrait { relicId = 3 });
            art.portraits.Add(new WorkbenchHomeArt.Portrait { relicId = 4, sprite = sprite, feet = new Vector2(.5f, .9f), feetWidth = .4f });

            Assert.IsTrue(art.TryGetPortrait(4, out WorkbenchHomeArt.Portrait portrait));
            Assert.AreSame(sprite, portrait.sprite);
            Assert.IsTrue(portrait.HasFeet);
            Assert.AreSame(sprite, art.PortraitOf(4));
            Assert.IsFalse(art.TryGetPortrait(3, out _), "그림이 빠진 칸");
            Assert.IsNull(art.PortraitOf(9));
        }

        private PhaseData Phase(int phase, Color tint, float awakening)
        {
            var data = Track(ScriptableObject.CreateInstance<PhaseData>());
            SetPrivateField(data, "_phase", phase);
            SetPrivateField(data, "_backgroundTint", tint);
            SetPrivateField(data, "_awakening", awakening);
            return data;
        }

        private Sprite NewSprite()
        {
            Texture2D texture = Track(new Texture2D(2, 2));
            return Track(Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(.5f, .5f)));
        }

        /// <summary>ScriptableObject의 직렬화 필드를 채운다(SealMediumCatalogTests와 같은 방식).</summary>
        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, $"{target.GetType().Name}에 '{fieldName}' 필드가 없습니다.");
            field.SetValue(target, value);
        }
    }
}
