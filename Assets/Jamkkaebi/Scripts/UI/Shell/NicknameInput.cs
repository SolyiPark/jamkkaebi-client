using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 공용 팝업 안의 닉네임 입력칸. 흰 둥근 칸 가운데에 이름처럼 큰 글자로 쓴다.
    /// 계정 창의 이름 바꾸기와 처음 가입할 때의 이름 정하기 팝업이 같이 쓴다.
    /// </summary>
    internal static class NicknameInput
    {
        /// <summary>칸 크기와 자리(시안 px, 틀 왼쪽 위 원점, 아래로 +).</summary>
        public const float Width = 760;
        public const float Height = 120;
        public const float Top = 400;
        private const float Radius = 24;
        private const float TextSize = 56;
        private const float Padding = 40;

        private static readonly Color PlaceholderInk = new Color32(188, 188, 188, 255); // #bcbcbc(작업대 이름 바꾸기와 같은 색)
        private static readonly Color Edge = new Color32(112, 105, 105, 110);

        /// <summary>틀 가운데에 입력칸을 놓는다.</summary>
        /// <param name="parent">칸을 놓을 곳(틀이나 틀과 같은 좌표의 묶음).</param>
        /// <param name="art">글꼴(이름 글꼴). 없으면 TMP 기본 글꼴로 그린다.</param>
        /// <param name="top">칸의 위 끝(시안 px). 주지 않으면 <see cref="Top"/>(계정 창 자리)이다.</param>
        public static TMP_InputField Add(RectTransform parent, CommonPopupArt art, float top = Top)
        {
            Image field = DesignUI.Fill("Input", parent, WorkbenchUI.PillSprite, Color.white, (CommonPopup.Width - Width) / 2, top,
                Width, Height);
            field.color = Color.white;
            if (field.sprite)
            {
                field.type = Image.Type.Sliced;
                field.pixelsPerUnitMultiplier = WorkbenchUI.PillRadius / Radius;
            }
            field.raycastTarget = true;
            Outline edge = field.gameObject.AddComponent<Outline>();
            edge.effectColor = Edge;
            edge.effectDistance = new Vector2(2, -2);
            // 입력칸은 꺼 둔 채로 글자 칸을 다 연결한 뒤 켠다. 켜질 때 글자 칸이 있어야 커서·선택 표시를 만든다(작업대 이름 바꾸기와 같다).
            field.gameObject.SetActive(false);
            RectTransform area = UIFactory.Rect("Text Area", field.rectTransform, Vector2.zero, Vector2.one);
            area.offsetMin = new Vector2(Padding, 0);
            area.offsetMax = new Vector2(-Padding, 0);
            area.gameObject.AddComponent<RectMask2D>();
            TMP_FontAsset font = art ? art.NameFont : null;
            TMP_Text placeholder = FieldText("Placeholder", area, font, LoginMessages.NicknamePlaceholder, PlaceholderInk);
            TMP_Text text = FieldText("Text", area, font, string.Empty, CommonPopup.TextInk);

            TMP_InputField input = field.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.lineType = TMP_InputField.LineType.SingleLine;
            // 입력한 글의 꺾쇠가 서식으로 읽히지 않게 한다.
            input.richText = false;
            // 이모지는 UTF-16 두 칸이라 넉넉히 받고, 실제 길이는 NicknameRule이 코드포인트로 센다.
            input.characterLimit = NicknameRule.MaxLength * 2;
            // 방향키로 창 밖의 버튼(하단 탭)으로 옮겨 가지 않게 한다.
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            input.transition = Selectable.Transition.None;
            MobileInput.Configure(input);
            field.gameObject.SetActive(true);
            return input;
        }

        private static TMP_Text FieldText(string name, RectTransform area, TMP_FontAsset font, string text, Color color)
        {
            RectTransform rect = UIFactory.Rect(name, area, Vector2.zero, Vector2.one);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.text = text;
            label.fontSize = TextSize;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.richText = false;
            label.raycastTarget = false;
            return label;
        }
    }
}
