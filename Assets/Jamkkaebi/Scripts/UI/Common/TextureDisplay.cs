using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 렌더 텍스처에 그린 화면(탭 씬)이 실제 화면의 어디에 보이는지 알려 준다.
    /// 탭 씬의 캔버스는 텍스처 픽셀로 그려져서, 화면 픽셀(키보드 높이·<see cref="Screen.height"/>)과 함께 계산하려면 이것으로 바꾼다.
    /// </summary>
    public static class TextureDisplay
    {
        /// <summary>
        /// 텍스처가 그려지는 화면 사각형(화면 픽셀)을 돌려준다. 그 텍스처를 지금 보이지 않으면 null이다.
        /// 셸(<c>TabHost</c>)이 등록한다. 등록이 없으면(콘텐츠 씬만 단독으로 연 경우) 텍스처 픽셀을 화면 픽셀로 본다.
        /// </summary>
        public static Func<RenderTexture, Rect?> ScreenRectOf { get; set; }

        /// <summary>텍스처 너비 방향 픽셀 위치를 화면 픽셀 위치로 바꾼다.</summary>
        public static float ToScreenX(float textureX, int textureWidth, Rect screenRect) =>
            textureWidth > 0 ? screenRect.xMin + textureX / textureWidth * screenRect.width : textureX;

        /// <summary>텍스처 높이 방향 픽셀 위치를 화면 픽셀 위치로 바꾼다.</summary>
        public static float ToScreenY(float textureY, int textureHeight, Rect screenRect) =>
            textureHeight > 0 ? screenRect.yMin + textureY / textureHeight * screenRect.height : textureY;

        /// <summary>화면 픽셀 거리를 텍스처 픽셀 거리로 바꾼다(<see cref="ToScreenY"/>의 거리 역변환).</summary>
        public static float ToTextureDistance(float screenDistance, int textureHeight, Rect screenRect) =>
            screenRect.height > 0 ? screenDistance * textureHeight / screenRect.height : screenDistance;
    }
}
