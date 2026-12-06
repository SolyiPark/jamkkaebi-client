using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 건물 카드: 흰 물결 바탕 위의 건물 그림, 시대 색 곡선 띠 위의 건물 이름. 작업대 건물 목록과 홈 배치 모드의 건물 탭이 같이 쓴다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>정령 카드 세 칸을 차지한다(첫 칸 왼쪽 끝 ~ 셋째 칸 오른쪽 끝, 873×370). 건물 그림이 옆으로 넓기 때문이다.</item>
    /// <item>바탕·그림·띠는 카드 모양(<see cref="WorkbenchHomeArt.cardBase"/>)으로 자른다. 누를 때의 동작은 부르는 쪽이 붙인다.</item>
    /// <item>레벨은 카드에 쓰지 않는다(2026-12-06). 작업대에서는 카드를 누르면 뜨는 강화 팝업의 별로 보인다.</item>
    /// </list>
    /// </remarks>
    public static class WorkbenchBuildingCard
    {
        /// <summary>카드 너비. 정령 카드 칸 간격 297.5 × 2 + 카드 너비 278.</summary>
        public const float Width = 2 * 297.5f + 278;
        /// <summary>카드 높이(정령 카드와 같다).</summary>
        public const float Height = 370;

        // 건물 카드 시안: 물결 바탕 위에 건물 그림을 크게 두고, 아래의 곡선 띠(901×153)가 그림 아랫단을 덮는다.
        // 건물 그림은 원본 픽셀에 배율을 곱해 가로 가운데에 놓는다. 배율·세로 자리는 건물마다 WorkbenchHomeArt.buildingFramings에서 고른다.
        // 기본값은 시안의 경복궁(1939×1108)이다: 0.503배(976×557), 그림 가운데가 카드 위에서 171.5. 위쪽 병풍 끝과 아래 기단 모서리는 카드 모양과 띠에 가린다.
        private const float PictureScale = .503f;
        private const float PictureCenterY = 171.5f;
        private const float BannerTop = 258; // 띠 그림 윗변(양 끝이 가장 높다)
        private const float BannerWidth = 901;
        private const float BannerHeight = 153;
        private const float NameSize = 45; // 정령 카드 이름과 같다
        private const float NameMinSize = 28;
        private const float NameMid = 325; // 이름 글자 몸의 세로 가운데
        private const float NameWidth = Width - 80;
        private static readonly Color BackdropFallback = new Color32(250, 250, 250, 255);

        /// <summary>parent의 (x, y)(왼쪽 위 기준)에 건물 카드를 짓는다.</summary>
        /// <param name="objectName">카드 오브젝트 이름.</param>
        /// <param name="parent">카드를 넣을 목록.</param>
        /// <param name="art">작업대 그림 묶음. 없으면 단색 판과 TMP 기본 글꼴로 그린다.</param>
        /// <param name="buildingId">서버 buildingId. 건물별 그림 배율을 고른다.</param>
        /// <param name="era">시대 번호(<see cref="WorkbenchHomeView.EraIndexOf"/>). 모르면 -1이며 조선 띠를 회색으로 물들인다.</param>
        /// <param name="buildingName">건물 이름. 서식으로 해석하지 않는다.</param>
        /// <param name="illustration">도감 카탈로그의 건물 그림. 없으면 그림 없이 그린다.</param>
        /// <param name="x">카드 왼쪽.</param>
        /// <param name="y">카드 위(아래로 +).</param>
        /// <param name="name">건물 이름 글자.</param>
        /// <returns>카드 바탕 이미지(누를 곳).</returns>
        public static Image Build(string objectName, RectTransform parent, WorkbenchHomeArt art, int buildingId, int era,
            string buildingName, Sprite illustration, float x, float y, out TMP_Text name)
        {
            Image card = WorkbenchHomeView.Fill(objectName, parent, art ? art.cardBase : null, Color.white, x, y, Width, Height);
            if (card.sprite && card.sprite.border != Vector4.zero) card.type = Image.Type.Sliced;
            card.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            Sprite backdrop = art ? art.buildingBackdrop : null;
            Image back = WorkbenchHomeView.Fill("Backdrop", card.rectTransform, backdrop, BackdropFallback, 0, 0, Width, Height);
            if (backdrop) WorkbenchHomeView.Envelope(back, backdrop);

            if (illustration)
            {
                // 원본 픽셀 크기에 배율을 곱해 가운데를 맞춘다. 카드 밖으로 나간 부분은 카드 모양에 잘린다.
                float scale = PictureScale, centerY = PictureCenterY;
                if (art && art.TryGetBuildingFraming(buildingId, out WorkbenchHomeArt.BuildingFraming framing))
                {
                    scale = framing.scale;
                    centerY = framing.centerY;
                }
                Vector2 size = illustration.rect.size * scale;
                Image picture = WorkbenchHomeView.Fill("Illustration", card.rectTransform, illustration, Color.white,
                    (Width - size.x) / 2, centerY - size.y / 2, size.x, size.y);
                picture.raycastTarget = false;
            }

            // 시대 색 곡선 띠. 그림이 없으면 시대 색으로 채운 사각형 띠를 쓴다. 아래쪽은 카드 모양에 잘린다.
            Sprite banner = art ? art.BuildingBannerOf(era) : null;
            Color tint = Color.white;
            if (!banner)
            {
                banner = art ? art.BuildingBannerOf(2) : null;
                tint = banner ? new Color(.6f, .6f, .6f) : WorkbenchHomeView.EraColorOf(era);
            }
            WorkbenchHomeView.Fill("Banner", card.rectTransform, banner, tint, (Width - BannerWidth) / 2, BannerTop, BannerWidth,
                BannerHeight).color = tint;

            name = WorkbenchHomeView.Label("BuildingName", card.rectTransform, art ? art.titleFont : null, buildingName, NameSize,
                Color.white, TextAlignmentOptions.Midline, (Width - NameWidth) / 2, NameMid - 32, NameWidth, 64);
            // 서버가 준 이름이다. 꺾쇠가 들어 있어도 서식으로 해석하지 않는다.
            name.richText = false;
            name.enableAutoSizing = true;
            name.fontSizeMin = NameMinSize;
            name.fontSizeMax = NameSize;
            Material outline = art ? art.NameOutlineOf(era) : null;
            if (outline) name.fontSharedMaterial = outline;
            return card;
        }
    }
}
