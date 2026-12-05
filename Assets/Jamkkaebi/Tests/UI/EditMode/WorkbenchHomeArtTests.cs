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
        /// 실루엣 빛은 사방이 GlowMargin만큼 큰 흰 그림이고, 윤곽 안쪽은 진하며 바깥으로 갈수록 옅어져 가장자리에서 사라지는지 검사합니다.
        /// </summary>
        [Test]
        public void BuildGlow_SoftWhiteAroundTheShape()
        {
            // 40×40 그림 가운데 20×20이 불투명하다.
            var pixels = new Color32[40 * 40];
            for (int y = 10; y < 30; y++)
                for (int x = 10; x < 30; x++)
                    pixels[y * 40 + x] = new Color32(10, 20, 30, 255);

            Color32[] glow = WorkbenchHomeArt.BuildGlow(pixels, 40, 40, out int width, out int height);

            int m = WorkbenchHomeArt.GlowMargin;
            Assert.AreEqual(40 + m * 2, width);
            Assert.AreEqual(40 + m * 2, height);
            Assert.AreEqual(width * height, glow.Length);
            Color32 At(int x, int y) => glow[(y + m) * width + x + m];   // 원본 좌표
            Assert.AreEqual(255, At(20, 20).r, "흰색");
            Assert.Greater(At(20, 20).a, At(5, 20).a, "윤곽 안이 바깥보다 진하다");
            Assert.Greater(At(5, 20).a, 0, "윤곽 바깥으로 번진다");
            Assert.AreEqual(0, glow[0].a, "가장자리에서는 사라진다");
            Assert.AreEqual(At(20, 5).a, At(20, 34).a, 1, "위아래가 같다");
            Assert.AreEqual(At(5, 20).a, At(34, 20).a, 1, "좌우가 같다");
            Assert.IsNull(WorkbenchHomeArt.BuildGlow(new Color32[3], 2, 2, out _, out _), "크기가 맞지 않음");
        }

        /// <summary>
        /// 실루엣은 검은색이고, 안쪽 구멍과 바깥까지 이어진 좁은 틈·반투명 이음매는 불투명하게 메우며,
        /// 넓게 트인 바깥과 윤곽(바깥에서 2칸 안)의 부드러운 가장자리는 원래 알파를 지키는지 검사합니다.
        /// </summary>
        [Test]
        public void BuildSilhouette_FillsHolesAndSeams()
        {
            const int size = 30;
            var pixels = new Color32[size * size];
            void Paint(int left, int bottom, int right, int top, byte alpha)
            {
                for (int y = bottom; y <= top; y++)
                    for (int x = left; x <= right; x++)
                        pixels[y * size + x] = new Color32(200, 100, 50, alpha);
            }

            Paint(5, 5, 24, 24, 255);   // 몸통
            Paint(12, 12, 14, 14, 0);   // 안쪽 구멍
            Paint(5, 18, 9, 18, 0);     // 왼쪽 바깥과 이어진 1px 틈
            Paint(16, 8, 16, 20, 180);  // 반투명 이음매
            Paint(4, 10, 4, 12, 90);    // 윤곽 바깥의 부드러운 가장자리
            Paint(5, 10, 5, 12, 200);   // 윤곽 안쪽의 부드러운 가장자리

            Color32[] silhouette = WorkbenchHomeArt.BuildSilhouette(pixels, size, size);

            Assert.AreEqual(pixels.Length, silhouette.Length);
            Color32 At(int x, int y) => silhouette[y * size + x];
            Assert.AreEqual(new Color32(0, 0, 0, 255), At(10, 10), "몸통은 검은 불투명");
            Assert.AreEqual(255, At(13, 13).a, "안쪽 구멍을 메운다");
            Assert.AreEqual(255, At(7, 18).a, "바깥과 이어진 좁은 틈도 메운다");
            Assert.AreEqual(255, At(16, 14).a, "반투명 이음매를 불투명하게");
            Assert.AreEqual(90, At(4, 11).a, "윤곽 가장자리는 원래 알파");
            Assert.AreEqual(200, At(5, 11).a, "윤곽 안쪽 가장자리도 원래 알파");
            Assert.AreEqual(255, At(6, 18).a, "틈 입구도 메운다(원래 투명)");
            Assert.AreEqual(0, At(0, 0).a, "바깥은 투명");
            Assert.AreEqual(0, At(1, 15).a, "몸통에서 떨어진 바깥");
            Assert.IsNull(WorkbenchHomeArt.BuildSilhouette(new Color32[3], 2, 2), "크기가 맞지 않음");
        }

        /// <summary>
        /// 비네트는 검은색이고 가운데(inner 안쪽)는 투명하며, 가장자리로 갈수록 진해져 모서리가 가장 어둡고 상하좌우가 대칭인지 검사합니다.
        /// </summary>
        [Test]
        public void BuildVignette_ClearCenterDarkEdge()
        {
            const int size = 64;
            Color32[] pixels = WorkbenchHomeArt.BuildVignette(size, .5f);

            Assert.AreEqual(size * size, pixels.Length);
            Color32 At(int x, int y) => pixels[y * size + x];
            Assert.AreEqual(0, At(32, 32).a, "가운데는 투명");
            Assert.AreEqual(0, At(32, 44).a, "inner 안쪽도 투명");
            Assert.AreEqual(0, At(0, 32).r, "검은색");
            Assert.Greater(At(0, 32).a, At(8, 32).a, "가장자리로 갈수록 진하다");
            Assert.Greater(At(8, 32).a, 0);
            Assert.AreEqual(255, At(0, 0).a, "모서리는 불투명");
            Assert.AreEqual(At(0, 32).a, At(size - 1, 32).a, "좌우가 같다");
            Assert.AreEqual(At(32, 0).a, At(32, size - 1).a, "위아래가 같다");
            Assert.AreEqual(At(0, 32).a, At(32, 0).a, "가로세로가 같다");

            Assert.IsNull(WorkbenchHomeArt.BuildVignette(1, .5f), "크기가 너무 작음");
            Assert.IsNull(WorkbenchHomeArt.BuildVignette(64, 1f), "투명 영역이 가장자리를 넘음");
            Assert.IsNull(WorkbenchHomeArt.BuildVignette(64, -.1f));
        }

        /// <summary>
        /// 투명한 원이 네 변에 닿게(inner 1) 하고 모서리(√2)에서 불투명하게 하면, 변을 따라서는 투명하고
        /// 모서리 쪽만 어두워 원의 모양이 보이지 않는지 검사합니다.
        /// </summary>
        [Test]
        public void BuildVignette_InnerOne_DarkensOnlyCorners()
        {
            const int size = 64;
            Color32[] pixels = WorkbenchHomeArt.BuildVignette(size, 1, Mathf.Sqrt(2));

            Color32 At(int x, int y) => pixels[y * size + x];
            Assert.AreEqual(0, At(0, 32).a, "변의 가운데는 투명");
            Assert.AreEqual(0, At(32, 0).a);
            Assert.Greater(At(0, 0).a, 240, "모서리는 거의 불투명");
            Assert.Greater(At(0, 0).a, At(8, 8).a, "모서리로 갈수록 진하다");
            Assert.AreEqual(At(0, 0).a, At(size - 1, size - 1).a, "네 모서리가 같다");
            Assert.IsNull(WorkbenchHomeArt.BuildVignette(size, 1.5f, Mathf.Sqrt(2)), "투명 영역이 불투명 거리를 넘음");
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
