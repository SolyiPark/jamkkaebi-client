using System;
using Jamkkaebi.Scripts.UI.Common.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 시안 좌표로 UI를 놓는 도우미. 원점은 부모의 왼쪽 위이고 아래로 +이며, 단위는 시안(1080×2400)의 px이다.
    /// </summary>
    /// <remarks>
    /// 공용 팝업(<see cref="CommonPopup"/>)과 작업대 화면이 함께 쓴다. 부모가 시안 px 크기로 그려지지 않는 캔버스면
    /// 부모의 크기를 시안 px로 두고 localScale로 줄이거나 키운다.
    /// </remarks>
    public static class DesignUI
    {
        /// <summary>시안의 너비(px).</summary>
        public const float Width = 1080;
        /// <summary>시안의 높이(px).</summary>
        public const float Height = 2400;

        /// <summary>
        /// 시안 전체(1080×2400)가 화면 안에 들어오는 배율. 20:9보다 길쭉한 화면은 너비에, 짧거나 넓은 화면은 높이에 맞춘다.
        /// </summary>
        /// <param name="width">화면(또는 캔버스) 너비.</param>
        /// <param name="height">화면(또는 캔버스) 높이.</param>
        public static float FitScale(float width, float height) => Mathf.Min(width / Width, height / Height);

        /// <summary>
        /// 캔버스 배율을 <see cref="FitScale"/>로 맞춘다. 캔버스는 너비 1080·높이 2400 이상이 되어, 길쭉한 화면은 위아래가,
        /// 넓은 화면은 양옆이 시안보다 남는다.
        /// </summary>
        /// <param name="scaler">맞출 캔버스 배율 부품.</param>
        /// <param name="unitsPerDesignPixel">
        /// 캔버스 1단위가 시안 몇 px인지. 시안 px을 그대로 단위로 쓰면 1이다. 홈 하우징 창처럼 다른 단위로 지어 둔 캔버스는
        /// 20:9 화면에서의 예전 배율을 넣으면 그 화면에서는 크기가 그대로이고 다른 화면에서만 맞춤 배율을 따른다.
        /// </param>
        public static void FitDesign(CanvasScaler scaler, float unitsPerDesignPixel = 1)
        {
            if (!scaler) throw new ArgumentNullException(nameof(scaler));
            if (unitsPerDesignPixel <= 0) throw new ArgumentOutOfRangeException(nameof(unitsPerDesignPixel));
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height) / unitsPerDesignPixel;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        /// <summary>
        /// 캔버스 가운데에 시안 너비(1080)의 세로 띠를 만든다. 캔버스가 시안보다 넓은 화면에서 목록·글이 양옆으로 퍼지지 않게
        /// 본문을 이 안에 둔다. 1080 너비 캔버스에서는 캔버스 전체와 같다.
        /// </summary>
        public static RectTransform Column(string name, Transform canvas)
        {
            RectTransform column = UIFactory.Rect(name, canvas, new Vector2(.5f, 0), new Vector2(.5f, 1));
            column.pivot = new Vector2(.5f, .5f);
            column.anchoredPosition = Vector2.zero;
            column.sizeDelta = new Vector2(Width, 0);
            return column;
        }

        /// <summary>
        /// <see cref="ZoomLayer"/> 안의 사각형을 층과 함께 옮기되 크기는 그대로 둔다(글자처럼 커지면 안 되는 것). 층 안이 아니면 아무것도 하지 않는다.
        /// 크기를 지키는 중심은 그 사각형의 pivot이다.
        /// </summary>
        public static void KeepSize(RectTransform rect)
        {
            if (!rect) throw new ArgumentNullException(nameof(rect));
            DesignCoverZoom zoom = rect.GetComponentInParent<DesignCoverZoom>();
            if (zoom) zoom.KeepSize(rect);
        }

        /// <summary>
        /// 시안 영역(<paramref name="design"/>)을 꽉 채운 빈 층을 만든다. 캔버스가 시안보다 넓으면 이 층이 시안 좌표
        /// <paramref name="focus"/>(왼쪽 위 원점)를 중심으로 캔버스 너비에 닿을 만큼 같은 비율로 커진다(<see cref="DesignCoverZoom"/>).
        /// 배경 그림을 이 층에 그리면 넓은 화면의 양옆이 그림으로 찬다. 층 안의 좌표는 시안 그대로다.
        /// </summary>
        public static RectTransform ZoomLayer(string name, RectTransform design, Vector2 focus)
        {
            if (!design) throw new ArgumentNullException(nameof(design));
            RectTransform layer = UIFactory.Rect(name, design, Vector2.zero, Vector2.one);
            layer.pivot = new Vector2(focus.x / Width, 1 - focus.y / Height);
            layer.gameObject.AddComponent<DesignCoverZoom>().Initialize(layer, design);
            return layer;
        }

        /// <summary>부모의 왼쪽 위를 원점으로 시안 좌표(x, y, 너비, 높이)에 빈 사각형을 놓는다.</summary>
        public static RectTransform Rect(string name, RectTransform parent, float x, float y, float width, float height)
        {
            RectTransform rect = UIFactory.Rect(name, parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        /// <summary>시안 좌표에 그림을 놓는다. 그림이 없으면 대신할 색으로 채운다.</summary>
        public static Image Fill(string name, RectTransform parent, Sprite sprite, Color fallback, float x, float y,
            float width, float height)
        {
            RectTransform rect = Rect(name, parent, x, y, width, height);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = sprite ? Color.white : fallback;
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// 한 줄 TMP 글자를 시안의 기준선에 맞춰 놓는다. (x, baseline)은 시안 글자의 가운데 정렬 기준점이다.
        /// 상자 높이는 글자 크기의 3배로 넉넉히 잡아(기준선이 상자 가운데) 줄 높이 때문에 글자가 지워지지 않게 한다.
        /// </summary>
        /// <param name="font">글꼴. 없으면 TMP 기본 글꼴을 쓴다(EditMode 테스트).</param>
        public static TMP_Text Text(string name, RectTransform parent, TMP_FontAsset font, string text, float size,
            Color color, float x, float baseline, float width)
        {
            float height = size * 3;
            RectTransform rect = Rect(name, parent, x - width / 2, baseline - height / 2, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Baseline;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        /// <summary>꺼진 버튼의 색. 배경 그림에 곱해 흐리게 한다(<see cref="Button"/>의 꺼진 색).</summary>
        public static readonly Color DisabledTint = new Color(.85f, .85f, .85f, .6f);

        /// <summary>
        /// 배경 그림에 Button을 붙인다. 누르면 조금 어두워지고, 꺼지면 흐려진다. 글자는 부르는 쪽이 자식으로 넣는다.
        /// 누르는 소리(<see cref="SoundEffect.UiTap"/>)도 붙인다. 다른 소리를 낼 버튼은 <see cref="ButtonSound.Attach"/>로 바꾼다.
        /// </summary>
        public static Button Button(Image background, Action click)
        {
            if (!background) throw new ArgumentNullException(nameof(background));
            if (click == null) throw new ArgumentNullException(nameof(click));
            background.raycastTarget = true;
            Button button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(() => click());
            ColorBlock colors = button.colors;
            colors.pressedColor = new Color(.8f, .8f, .8f);
            colors.disabledColor = DisabledTint;
            button.colors = colors;
            ButtonSound.Attach(button);
            return button;
        }
    }
}
