using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using TMPro;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 작업대 홈 화면(시안 Workbench.psd)의 그림·글꼴·재질 묶음. 에디터 메뉴 Jamkkaebi/Workbench/Build Home Art가 채운다.
    /// </summary>
    /// <remarks>
    /// 비어 있는 칸은 화면이 단색 상자와 기본 글꼴로 대신 그린다. 그래서 이 자산 없이도 화면은 열린다(EditMode 테스트).
    /// </remarks>
    [CreateAssetMenu(menuName = "Jamkkaebi/Workbench/Home Art")]
    public sealed class WorkbenchHomeArt : ScriptableObject
    {
        [Serializable]
        public struct Portrait
        {
            public int relicId;
            public Sprite sprite;
            [Tooltip("두 발 사이 가운데의 바닥 점. 그림 왼쪽 위에서 잰 너비·높이 비율(0~1). Build Home Art가 그림에서 잰다.")]
            public Vector2 feet;
            [Tooltip("발 너비(그림 너비에 대한 비율). 도깨비마다 몸통 크기를 같게 맞추는 기준이다. 0이면 아직 재지 않은 것이다.")]
            public float feetWidth;

            /// <summary>발 자리를 잰 그림인지.</summary>
            public bool HasFeet => feetWidth > 0;
        }

        // 발 너비를 재는 줄: 맨 아래 불투명한 줄에서 몇 줄 위인지. 이 알파보다 크면 불투명으로 본다.
        private const int FeetProbeRows = 3;
        private const byte OpaqueAlpha = 128;

        // 페이즈 연출 값이 없을 때 쓰는 카드 바탕 밝기. PhaseData_1·2·3과 같은 값이다.
        private static readonly (Color tint, float awakening)[] DefaultTones =
        {
            (new Color(.82f, .82f, .84f), 0),
            (Color.white, .5f),
            (Color.white, 1)
        };

        [Header("배경")]
        public Sprite wall;
        public Sprite window;
        public Sprite desk;
        [Tooltip("작업대 아래쪽을 어둡게 덮는 그라데이션.")]
        public Sprite shade;

        [Header("슬롯")]
        [Tooltip("빈 슬롯 카드. '새로운 유물을 뽑아보세요' 글자가 그려져 있다.")]
        public Sprite slotEmpty;
        public Sprite bubble;
        public Sprite pipDone;
        public Sprite pipCurrent;
        public Sprite pipLocked;

        [Header("목록")]
        [Tooltip("9-slice 테두리가 있는 패널. 펼치면 세로로 늘어난다.")]
        public Sprite panel;
        public Sprite chevron;
        public Sprite listTabOn;
        public Sprite listTabOff;
        public Sprite labelSpirits;
        public Sprite labelBuildings;
        [Tooltip("카드 모양(둥근 사각형). 카드 안의 그림을 이 모양으로 자른다.")]
        public Sprite cardBase;
        public Sprite bannerSamguk;
        public Sprite bannerGoryeo;
        public Sprite bannerJoseon;

        [Header("글꼴")]
        [Tooltip("정령 이름(세종학당체 Bold).")]
        public TMP_FontAsset titleFont;
        [Tooltip("말풍선(세종학당체 Regular).")]
        public TMP_FontAsset bubbleFont;
        [Tooltip("유물 이름·선명도 칩(Pretendard Medium, 굵기는 Font Weight로 고른다).")]
        public TMP_FontAsset bodyFont;
        [Tooltip("정령 이름의 외곽선. 삼국·고려·조선 순서.")]
        public Material[] nameOutlines = new Material[3];

        [Header("유물")]
        [Tooltip("카드 바탕에 깔 봉인 매개체 배경.")]
        public SealMediumCatalog sealMediums;
        public List<Portrait> portraits = new List<Portrait>();
        [Tooltip("봉인 해제 후(형태만 드러남)·재봉인된 도깨비를 흑백으로 그리는 UI 재질.")]
        public Material grayscale;
        [Tooltip("정화 페이즈 연출 값(미니게임과 같은 자산). 카드 바탕은 재봉인이면 1, 흐려짐이면 2, 선명이면 3 페이즈의 밝기와 깨어난 배경 비율을 쓴다.")]
        public PhaseCatalog phases;

        /// <summary>유물 번호의 도깨비 그림. 없으면 null.</summary>
        public Sprite PortraitOf(int relicId) => TryGetPortrait(relicId, out Portrait portrait) ? portrait.sprite : null;

        /// <summary>유물 번호의 도깨비 그림과 발 자리. 그림이 없으면 false.</summary>
        public bool TryGetPortrait(int relicId, out Portrait portrait)
        {
            foreach (Portrait candidate in portraits)
            {
                if (candidate.relicId != relicId || !candidate.sprite) continue;
                portrait = candidate;
                return true;
            }
            portrait = default;
            return false;
        }

        /// <summary>
        /// 봉인 매개체의 봉인된 배경과 깨어난(밝은) 배경. 매개체를 모르거나 카탈로그·그림이 없으면 그 칸은 null.
        /// </summary>
        public (Sprite dormant, Sprite awakened) BackdropsOf(SealMedium? medium)
        {
            if (!medium.HasValue || !sealMediums) return (null, null);
            try
            {
                SealMediumData data = sealMediums.GetSealMediumData(medium.Value);
                return data ? (data.BackgroundSprite, data.AwakenedBackgroundSprite) : (null, null);
            }
            catch (InvalidOperationException)
            {
                // 카탈로그에 그 매개체가 없으면 카드는 단색 바탕으로 그린다.
                return (null, null);
            }
        }

        /// <summary>
        /// 선명도에 맞는 카드 바탕의 밝기(봉인된 배경에 곱할 색)와 깨어난 배경을 섞는 비율.
        /// 재봉인은 페이즈 1, 흐려짐은 2, 선명은 3의 값을 쓴다. 그 페이즈 연출 값이 없으면 기본값을 쓴다.
        /// </summary>
        public (Color tint, float awakening) BackdropToneOf(Clarity clarity)
        {
            int phase = clarity switch
            {
                Clarity.Resealed => 1,
                Clarity.Faded => 2,
                _ => 3
            };
            PhaseData data = phases ? phases.GetPhaseData(phase) : null;
            return data ? (data.BackgroundTint, data.Awakening) : DefaultTones[phase - 1];
        }

        /// <summary>
        /// 도깨비 그림에서 두 발 사이 가운데의 바닥 점과 발 너비를 잰다. 모든 도깨비는 같은 몸통에 장식만 다르므로,
        /// 발을 기준으로 크기와 자리를 맞추면 장식과 관계없이 몸통이 같은 크기·자리에 온다.
        /// </summary>
        /// <param name="pixels">Texture2D.GetPixels32 순서(아래 줄부터)의 픽셀.</param>
        /// <param name="feet">발 가운데 바닥 점. 그림 왼쪽 위에서 잰 너비·높이 비율.</param>
        /// <param name="feetWidth">발 너비. 그림 너비에 대한 비율.</param>
        /// <returns>불투명한 픽셀이 없거나 크기가 맞지 않으면 false.</returns>
        /// <remarks>맨 아래 불투명한 줄에서 3줄 위(발끝의 둥근 부분을 피한 줄)의 왼쪽·오른쪽 끝을 발 너비로 본다.</remarks>
        public static bool TryMeasureFeet(Color32[] pixels, int width, int height, out Vector2 feet, out float feetWidth)
        {
            feet = Vector2.zero;
            feetWidth = 0;
            if (pixels == null || width <= 0 || height <= 0 || pixels.Length != width * height) return false;

            int bottom = -1;
            for (int y = 0; y < height && bottom < 0; y++)
                if (RowSpan(pixels, width, y, out _, out _)) bottom = y;
            if (bottom < 0) return false;

            int row = Mathf.Min(bottom + FeetProbeRows, height - 1);
            if (!RowSpan(pixels, width, row, out int left, out int right))
                RowSpan(pixels, width, bottom, out left, out right);
            feet = new Vector2((left + right + 1) / 2f / width, (height - bottom) / (float)height);
            feetWidth = (right - left + 1) / (float)width;
            return true;
        }

        /// <summary>한 줄(아래에서 y번째)의 가장 왼쪽·오른쪽 불투명 픽셀. 불투명한 픽셀이 없으면 false.</summary>
        private static bool RowSpan(Color32[] pixels, int width, int y, out int left, out int right)
        {
            left = -1;
            right = -1;
            for (int x = 0; x < width; x++)
            {
                if (pixels[y * width + x].a <= OpaqueAlpha) continue;
                if (left < 0) left = x;
                right = x;
            }
            return left >= 0;
        }

        /// <summary>시대 번호(<see cref="WorkbenchHomeView.EraIndexOf"/>)의 띠 그림. 모르는 시대면 null.</summary>
        public Sprite BannerOf(int era) => era switch
        {
            0 => bannerSamguk,
            1 => bannerGoryeo,
            2 => bannerJoseon,
            _ => null
        };

        /// <summary>시대 번호의 정령 이름 외곽선 재질. 모르는 시대면 null.</summary>
        public Material NameOutlineOf(int era) =>
            nameOutlines != null && era >= 0 && era < nameOutlines.Length ? nameOutlines[era] : null;
    }
}
