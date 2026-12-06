using System;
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

        /// <summary>배경 그림에 Button을 붙인다. 누르면 조금 어두워지고, 꺼지면 흐려진다. 글자는 부르는 쪽이 자식으로 넣는다.</summary>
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
            return button;
        }
    }
}
