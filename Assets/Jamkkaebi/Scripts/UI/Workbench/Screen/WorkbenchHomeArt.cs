using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.UI.Common;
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
        /// <summary>건물 카드에서 건물 그림을 놓는 법. 그림마다 높이와 빈 곳이 달라 건물별로 맞춘다.</summary>
        [Serializable]
        public struct BuildingFraming
        {
            [Tooltip("건물 번호(도감 시대 순서, 1부터).")]
            public int buildingId;
            [Tooltip("원본 픽셀에 곱하는 배율.")]
            public float scale;
            [Tooltip("그림 가운데의 카드 위에서부터 거리. 카드는 873×370이고 곡선 띠는 위에서 258(양 끝)~312(가운데)부터 덮는다.")]
            public float centerY;
        }

        [Serializable]
        public struct Portrait
        {
            public int relicId;
            public Sprite sprite;
            [Tooltip("두 발 사이 가운데의 바닥 점. 그림 왼쪽 위에서 잰 너비·높이 비율(0~1). Build Home Art가 그림에서 잰다.")]
            public Vector2 feet;
            [Tooltip("발 너비(그림 너비에 대한 비율). 도깨비마다 몸통 크기를 같게 맞추는 기준이다. 0이면 아직 재지 않은 것이다.")]
            public float feetWidth;
            [Tooltip("실루엣 뒤에 까는 흰 빛. 그림 윤곽을 흐리게 번진 것으로, 사방이 GlowMargin만큼 더 크다. Build Home Art가 만든다.")]
            public Sprite glow;
            [Tooltip("봉인 해제 전에 보이는 검은 실루엣. 그림 안쪽의 투명·반투명 틈을 메워 뒤의 빛이 비치지 않는다. Build Home Art가 만든다.")]
            public Sprite silhouette;

            /// <summary>발 자리를 잰 그림인지.</summary>
            public bool HasFeet => feetWidth > 0;

            /// <summary>공개 단계에 맞는 그림. 봉인 해제 전에는 틈을 메운 실루엣(없으면 원본), 그 뒤로는 원본이다. 두 그림은 크기가 같다.</summary>
            public Sprite SpriteFor(RevealLevel level) =>
                level == RevealLevel.Silhouette && silhouette ? silhouette : sprite;
        }

        // 발 너비를 재는 줄: 맨 아래 불투명한 줄에서 몇 줄 위인지. 이 알파보다 크면 불투명으로 본다.
        private const int FeetProbeRows = 3;
        private const byte OpaqueAlpha = 128;

        /// <summary>
        /// 실루엣 빛의 번짐 정도(원본 그림 px, 표준편차). 시안의 drop-shadow(흰색 60%, 8~10px)를 도깨비 그림 크기에 맞춘 값이다.
        /// 상자 흐림을 세 번 겹쳐 가우스 흐림에 가깝게 만든다(반지름 10이면 표준편차 약 10).
        /// </summary>
        public const int GlowBlurRadius = 10;

        /// <summary>빛 그림이 원본 그림보다 사방으로 큰 정도(px). 흐림이 이 안에서 사라진다.</summary>
        public const int GlowMargin = GlowBlurRadius * 3;

        /// <summary>
        /// 실루엣을 만들 때 메우는 틈의 반지름(원본 px). 이 두 배 너비까지의 좁은 틈(파츠 사이 이음매)은 바깥과 이어져 있어도 메운다.
        /// </summary>
        public const int SilhouetteCloseRadius = 2;

        /// <summary>
        /// 비네트가 투명한 가운데 영역. 가운데에서 가장자리(변의 가운데)까지 거리의 이 비율 안쪽은 투명하다.
        /// 불투명해지는 곳(<see cref="VignetteOuter"/>, 모서리)까지 멀리 떨어뜨려, 넓고 부드럽게(블러처럼) 번지며 원의 경계가 보이지 않게 한다.
        /// </summary>
        public const float VignetteInner = .6f;

        /// <summary>비네트가 불투명해지는 거리(변의 가운데까지 거리 1 기준). 모서리(√2)에서 가장 어둡다.</summary>
        public const float VignetteOuter = 1.41421356f;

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
        [Tooltip("흐려짐·재봉인 카드의 가장자리를 어둡게 하는 비네트(검은색, 가운데 투명). Build Home Art가 만든다.")]
        public Sprite cardVignette;
        [Tooltip("카드 왼쪽 위 선명도 칩. 시대 칩을 선명도 색으로 칠한 그림으로, Clarity 순서(선명·흐려짐·재봉인)다.")]
        public Sprite[] clarityChips = new Sprite[3];
        public Sprite bannerSamguk;
        public Sprite bannerGoryeo;
        public Sprite bannerJoseon;
        [Tooltip("건물 카드 바탕(흰 물결 무늬). 카드 크기(873×370)에 맞춘 그림이다.")]
        public Sprite buildingBackdrop;
        [Tooltip("건물 카드 아래의 곡선 띠. 삼국·고려·조선 순서. 조선 띠를 시대 색으로 칠한 그림이다.")]
        public Sprite[] buildingBanners = new Sprite[3];
        [Tooltip("건물 카드의 건물별 그림 배율·위치. 없는 건물은 화면의 기본값(경복궁 시안)을 쓴다.")]
        public List<BuildingFraming> buildingFramings = new List<BuildingFraming>();

        [Header("글꼴")]
        [Tooltip("정령 이름·슬롯 말풍선 제목(세종학당체 Bold).")]
        public TMP_FontAsset titleFont;
        [Tooltip("작업대 요청 결과 안내(세종학당체 Regular). 슬롯 말풍선 제목은 titleFont(Bold)를 쓴다.")]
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

        [Header("유물 상세(시안 WorkbenchDetail_intergrated.psd)")]
        [Tooltip("상세 화면의 창문. 홈보다 크게 확대되어 있다.")]
        public Sprite detailWindow;
        [Tooltip("상세 화면의 책상. 홈보다 크게 확대되어 있다.")]
        public Sprite detailDesk;
        [Tooltip("진행 단계를 담는 흰 테두리 패널.")]
        public Sprite detailPanel;
        public Sprite titleBar;
        [Tooltip("시대 칩. 삼국·고려·조선 순서. 각 시대 띠의 두 색으로 칠했다.")]
        public Sprite[] eraChips = new Sprite[3];
        public Sprite stepDone;
        public Sprite stepCurrent;
        public Sprite stepLocked;
        [Tooltip("마친 단계 매듭 위에 찍는 '完' 도장.")]
        public Sprite stepStamp;
        public Sprite purifyButton;
        public Sprite closeButton;
        [Tooltip("단계 이름의 흰 외곽선(세종학당체 Bold). 시안은 바깥 4px이다.")]
        public Material stepOutline;
        [Tooltip("'유물 정화하기'의 녹색 외곽선(세종학당체 Bold). 시안은 바깥 7px이다.")]
        public Material purifyOutline;

        [Header("정령 상세(시안 WorkbenchRelicDetail_integrated.psd)")]
        [Tooltip("정령 이름을 담는 흰 띠. 연필 아이콘과 함께 이름 바꾸기 버튼이다.")]
        public Sprite spiritNameBar;
        [Tooltip("이름 띠 오른쪽의 연필 아이콘(흰색 그림, 화면이 회색으로 칠한다).")]
        public Sprite pencilIcon;
        [Tooltip("친밀도 게이지의 테두리(흰 바탕에 녹색 테두리).")]
        public Sprite intimacyFrame;
        [Tooltip("친밀도 게이지의 채움. 양 끝 반원을 9-slice로 지키며 가로로 늘인다.")]
        public Sprite intimacyFill;
        [Tooltip("난이도 버튼. 쉬움·보통·어려움 순서(녹색·파랑·빨강).")]
        public Sprite[] difficultyButtons = new Sprite[3];
        [Tooltip("난이도 글자의 외곽선(세종학당체 Bold, 바깥 3px). 쉬움·보통·어려움 순서.")]
        public Material[] difficultyOutlines = new Material[3];
        [Tooltip("고를 수 없는 난이도 글자의 회색 외곽선.")]
        public Material difficultyDisabledOutline;
        [Tooltip("남은 시간·경과일 글자(Pretendard Bold).")]
        public TMP_FontAsset boldFont;
        [Tooltip("남은 시간·경과일 글자의 어두운 외곽선(바깥 3px).")]
        public Material noticeOutline;
        [Tooltip("성공 화면 「정화 성공」 글꼴(국립박물관문화재단클래식 Bold). 없으면 titleFont를 쓴다.")]
        public TMP_FontAsset successTitleFont;
        [Tooltip("성공 화면 「정화 성공」의 외곽선(successTitleFont에 상단 바 닉네임과 같은 색 #303030).")]
        public Material successTitleOutline;

        [Header("건물 강화 팝업(시안 WorkbenchTowerDetail_integrated.psd)")]
        [Tooltip("건물 이름 위의 큰 별(80×77). 아직 올리지 않은 레벨의 별은 화면이 어둡게 칠한다.")]
        public Sprite levelUpStarLarge;
        [Tooltip("레벨 줄 왼쪽의 작은 별(56×54). 레벨 수만큼 겹쳐 놓는다.")]
        public Sprite levelUpStar;
        [Tooltip("레벨 줄 바탕(894×81, #ded7d2 둥근 사각형). 잠긴 줄은 같은 모양의 검은 반투명을 덮는다.")]
        public Sprite levelUpRow;
        [Tooltip("레벨 줄 오른쪽 비용 칸(반투명 흰 알약과 정성 하트, 133×52). 숫자는 화면이 쓴다.")]
        public Sprite levelUpCostPill;
        [Tooltip("강화 버튼 안의 비용 칸(진한 녹색 알약과 정성 하트, 133×52). 숫자는 화면이 쓴다.")]
        public Sprite levelUpButtonCost;
        [Tooltip("잠긴 레벨 줄의 오른쪽 끝에 놓는 흰 자물쇠(34×45).")]
        public Sprite levelUpLock;
        [Tooltip("연 레벨 줄의 오른쪽 끝에 놓는 초록 체크(홈 배치 모드의 확인 그림, 96×96을 64×64로).")]
        public Sprite levelUpDone;

        [Header("연속 기록 연출")]
        [Tooltip("그날 처음 성공해 연속 일수가 늘 때 가운데에 띄우는 도깨비불(상단 바 연속 아이콘의 원본, 219×321).")]
        public Sprite streakFlame;

        [Header("팝업(난이도 선택·이름 바꾸기·건물 알림·건물 강화)")]
        [Tooltip("공용 팝업의 틀·제목 띠·X·공용 버튼 그림과 글꼴(Configuration/CommonPopupArt). 홈의 상자 팝업과 같은 자산이다.")]
        public CommonPopupArt popup;
        [Tooltip("난이도 선택 카드. 쉬움·보통·어려움 순서(녹색·파랑·빨강).")]
        public Sprite[] difficultyCards = new Sprite[3];

        /// <summary>난이도 버튼 그림. 없으면 null.</summary>
        public Sprite DifficultyButtonOf(MinigameDifficulty difficulty) => ItemOf(difficultyButtons, difficulty);

        /// <summary>난이도 선택 카드 그림. 없으면 null.</summary>
        public Sprite DifficultyCardOf(MinigameDifficulty difficulty) => ItemOf(difficultyCards, difficulty);

        /// <summary>난이도 글자의 외곽선 재질. 없으면 null.</summary>
        public Material DifficultyOutlineOf(MinigameDifficulty difficulty) => ItemOf(difficultyOutlines, difficulty);

        // 난이도 값은 쉬움 1부터 시작한다.
        private static T ItemOf<T>(T[] items, MinigameDifficulty difficulty) where T : class
        {
            int index = (int)difficulty - (int)MinigameDifficulty.Easy;
            return items != null && index >= 0 && index < items.Length ? items[index] : null;
        }

        /// <summary>시대 번호의 칩 그림. 모르는 시대면 null.</summary>
        public Sprite EraChipOf(int era) => eraChips != null && era >= 0 && era < eraChips.Length ? eraChips[era] : null;

        /// <summary>선명도 칩 그림. 없으면 null.</summary>
        public Sprite ClarityChipOf(Clarity clarity)
        {
            int index = (int)clarity;
            return clarityChips != null && index >= 0 && index < clarityChips.Length ? clarityChips[index] : null;
        }

        /// <summary>유물 번호의 도깨비 그림. 없으면 null.</summary>
        public Sprite PortraitOf(int relicId) => TryGetPortrait(relicId, out Portrait portrait) ? portrait.sprite : null;

        /// <summary>건물 번호의 카드 그림 배율·위치. 없으면 false.</summary>
        public bool TryGetBuildingFraming(int buildingId, out BuildingFraming framing)
        {
            foreach (BuildingFraming candidate in buildingFramings)
            {
                if (candidate.buildingId != buildingId || candidate.scale <= 0) continue;
                framing = candidate;
                return true;
            }
            framing = default;
            return false;
        }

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

        /// <summary>
        /// 봉인 해제 전의 검은 실루엣을 만든다. 그림 파츠 사이의 반투명 이음매나 안쪽 구멍은 그대로 검게 칠하면 뒤의 흰 빛이 비치므로,
        /// 불투명한 부분을 <see cref="SilhouetteCloseRadius"/>만큼 닫고(팽창 후 침식) 바깥과 이어지지 않은 빈 곳을 채워 완전히 불투명하게 한다.
        /// 바깥과 바깥에서 <see cref="SilhouetteCloseRadius"/>칸 안의 윤곽 가장자리(불투명한 쪽)는 원래 알파를 지켜 붓 자국 같은 테두리를 남긴다.
        /// </summary>
        /// <param name="pixels">Texture2D.GetPixels32 순서(아래 줄부터)의 원본 픽셀.</param>
        /// <returns>검은색 픽셀(같은 크기·순서). 크기가 맞지 않으면 null.</returns>
        public static Color32[] BuildSilhouette(Color32[] pixels, int width, int height)
        {
            if (pixels == null || width <= 0 || height <= 0 || pixels.Length != width * height) return null;

            // 팽창이 그림 밖으로 번질 자리를 사방에 둔다.
            const int r = SilhouetteCloseRadius;
            int paddedWidth = width + r * 2;
            int paddedHeight = height + r * 2;
            var solid = new bool[paddedWidth * paddedHeight];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    solid[(y + r) * paddedWidth + x + r] = pixels[y * width + x].a > OpaqueAlpha;

            bool[] closed = Spread(Spread(solid, paddedWidth, paddedHeight, r, true), paddedWidth, paddedHeight, r, false);

            // 가장자리에서 닿는 빈 곳만 바깥이다. 닿지 않는 빈 곳(안쪽 구멍)은 채운다.
            var outside = new bool[closed.Length];
            var stack = new Stack<int>();
            for (int i = 0; i < closed.Length; i++)
            {
                int x = i % paddedWidth;
                int y = i / paddedWidth;
                bool edge = x == 0 || y == 0 || x == paddedWidth - 1 || y == paddedHeight - 1;
                if (!edge || closed[i] || outside[i]) continue;
                outside[i] = true;
                stack.Push(i);
                while (stack.Count > 0)
                {
                    int at = stack.Pop();
                    int ax = at % paddedWidth;
                    int ay = at / paddedWidth;
                    if (ax > 0) Visit(at - 1);
                    if (ax < paddedWidth - 1) Visit(at + 1);
                    if (ay > 0) Visit(at - paddedWidth);
                    if (ay < paddedHeight - 1) Visit(at + paddedWidth);
                }
            }

            // 바깥에서 r칸 안의 불투명한 픽셀은 윤곽의 부드러운(붓 자국) 가장자리라 원래 알파를 지킨다.
            bool[] nearOutside = Spread(outside, paddedWidth, paddedHeight, r, true);
            var silhouette = new Color32[pixels.Length];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int at = (y + r) * paddedWidth + x + r;
                    byte original = pixels[y * width + x].a;
                    bool keep = outside[at] || nearOutside[at] && original > OpaqueAlpha;
                    silhouette[y * width + x] = new Color32(0, 0, 0, keep ? original : (byte)255);
                }
            }

            return silhouette;

            void Visit(int next)
            {
                if (closed[next] || outside[next]) return;
                outside[next] = true;
                stack.Push(next);
            }
        }

        /// <summary>
        /// 가로·세로로 <paramref name="radius"/>칸씩 넓힌 사각 창으로 팽창(<paramref name="grow"/>)하거나 침식한다. 그림 밖은 비어 있는 것으로 본다.
        /// </summary>
        private static bool[] Spread(bool[] source, int width, int height, int radius, bool grow)
        {
            var horizontal = new bool[source.Length];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    horizontal[y * width + x] = Window(source, x, y, width, height, radius, 1, 0, grow);
            var result = new bool[source.Length];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    result[y * width + x] = Window(horizontal, x, y, width, height, radius, 0, 1, grow);
            return result;
        }

        /// <summary>한 방향 창 안에 하나라도 있으면(팽창) 또는 모두 있으면(침식) true.</summary>
        private static bool Window(bool[] source, int x, int y, int width, int height, int radius, int stepX, int stepY,
            bool any)
        {
            for (int d = -radius; d <= radius; d++)
            {
                int sx = x + d * stepX;
                int sy = y + d * stepY;
                bool on = sx >= 0 && sy >= 0 && sx < width && sy < height && source[sy * width + sx];
                if (any && on) return true;
                if (!any && !on) return false;
            }

            return !any;
        }

        /// <summary>
        /// 도깨비 그림의 윤곽을 흐리게 번진 흰 빛 그림을 만든다. 실루엣(검게 칠한 그림) 뒤에 깔아 시안의 흰 drop-shadow를 낸다.
        /// </summary>
        /// <param name="pixels">Texture2D.GetPixels32 순서(아래 줄부터)의 원본 픽셀.</param>
        /// <param name="glowWidth">빛 그림 너비(원본 + 양옆 <see cref="GlowMargin"/>).</param>
        /// <param name="glowHeight">빛 그림 높이(원본 + 위아래 <see cref="GlowMargin"/>).</param>
        /// <returns>흰색에 흐린 불투명도를 담은 픽셀(같은 순서). 크기가 맞지 않으면 null.</returns>
        public static Color32[] BuildGlow(Color32[] pixels, int width, int height, out int glowWidth, out int glowHeight)
        {
            glowWidth = width + GlowMargin * 2;
            glowHeight = height + GlowMargin * 2;
            if (pixels == null || width <= 0 || height <= 0 || pixels.Length != width * height) return null;

            var alpha = new float[glowWidth * glowHeight];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    alpha[(y + GlowMargin) * glowWidth + x + GlowMargin] = pixels[y * width + x].a / 255f;

            // 상자 흐림 세 번 ≈ 가우스 흐림
            var buffer = new float[alpha.Length];
            for (int pass = 0; pass < 3; pass++)
            {
                BoxBlur(alpha, buffer, glowWidth, glowHeight, 1, glowWidth);   // 가로
                BoxBlur(buffer, alpha, glowHeight, glowWidth, glowWidth, 1);   // 세로
            }

            var glow = new Color32[alpha.Length];
            for (int i = 0; i < alpha.Length; i++)
                glow[i] = new Color32(255, 255, 255, (byte)Mathf.Clamp(Mathf.RoundToInt(alpha[i] * 255), 0, 255));
            return glow;
        }

        /// <summary>
        /// 한 방향 상자 흐림. <paramref name="lines"/>개의 줄마다 <paramref name="length"/>칸을 <paramref name="step"/> 간격으로 읽는다.
        /// 줄의 시작은 <paramref name="lineStride"/> 간격이다. 그림 밖은 투명으로 본다.
        /// </summary>
        private static void BoxBlur(float[] source, float[] target, int length, int lines, int step, int lineStride)
        {
            const int radius = GlowBlurRadius;
            const float scale = 1f / (radius * 2 + 1);
            for (int line = 0; line < lines; line++)
            {
                int start = line * lineStride;
                float sum = 0;
                for (int i = 0; i <= radius && i < length; i++) sum += source[start + i * step];
                for (int i = 0; i < length; i++)
                {
                    target[start + i * step] = sum * scale;
                    int add = i + radius + 1;
                    int remove = i - radius;
                    if (add < length) sum += source[start + add * step];
                    if (remove >= 0) sum -= source[start + remove * step];
                }
            }
        }

        /// <summary>
        /// size×size 비네트를 만든다. 검은색이고, 가운데에서 <paramref name="inner"/>까지는 투명하며
        /// 변의 가운데(거리 1)로 갈수록 부드럽게(smoothstep) 진해져 불투명해진다. 거리는 원형으로 재므로 모서리 쪽이 가장 어둡다.
        /// </summary>
        /// <param name="inner">투명하게 남길 반지름(가장자리까지 거리의 비율, 0 이상 outer 미만).</param>
        /// <param name="outer">불투명해지는 반지름(같은 비율). 1이면 변의 가운데, √2면 모서리에서 불투명하다.</param>
        /// <returns>Texture2D.GetPixels32 순서(아래 줄부터)의 픽셀. 크기가 1 이하거나 반지름이 범위 밖이면 null.</returns>
        public static Color32[] BuildVignette(int size, float inner, float outer = 1)
        {
            if (size <= 1 || inner < 0 || inner >= outer) return null;
            var pixels = new Color32[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 픽셀 칸의 가운데에서 잰다. 짝수 크기도 좌우·상하가 대칭이 된다.
                    float dx = (x + .5f - half) / half;
                    float dy = (y + .5f - half) / half;
                    float t = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - inner) / (outer - inner));
                    // smoothstep: 투명이 시작되는 곳에 경계선이 생기지 않게 기울기 0에서 시작한다.
                    float alpha = t * t * (3 - 2 * t);
                    pixels[y * size + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(alpha * 255));
                }
            }

            return pixels;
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

        /// <summary>시대 번호의 건물 카드 띠 그림. 모르는 시대면 null.</summary>
        public Sprite BuildingBannerOf(int era) =>
            buildingBanners != null && era >= 0 && era < buildingBanners.Length ? buildingBanners[era] : null;

        /// <summary>시대 번호의 정령 이름 외곽선 재질. 모르는 시대면 null.</summary>
        public Material NameOutlineOf(int era) =>
            nameOutlines != null && era >= 0 && era < nameOutlines.Length ? nameOutlines[era] : null;
    }
}
