using System;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Friends
{
    /// <summary>
    /// 친구 탭의 추가·요청·차단 화면 조각(구역 제목, 사람 줄, 작은 알약 버튼, 내 코드 카드, 코드 입력칸)을 시안(1080×2400) 좌표로 짓는다.
    /// 좌표는 고정 머리(<see cref="FriendsListView.CompactHeaderHeight"/>) 아래 스크롤 내용의 위 끝 기준이다.
    /// 상태를 갖지 않는다. 버튼은 <c>register</c>로 프레젠터에 알린다.
    /// </summary>
    public static class FriendsPagesView
    {
        /// <summary>구역 제목 아래 첫 줄까지(제목 위 끝 기준).</summary>
        public const float SectionGap = 70;
        /// <summary>줄 목록 끝에서 다음 구역 제목 위 끝까지.</summary>
        public const float SectionSpacing = 54;
        /// <summary>목록 끝 아래 여백.</summary>
        public const float BottomMargin = 60;
        /// <summary>줄 안 버튼의 크기와, 오른쪽 버튼·그 왼쪽 버튼의 왼쪽 끝(줄 기준).</summary>
        public const float ButtonWidth = 180;
        public const float ButtonHeight = 88;
        public const float RightButton = 786;
        public const float LeftButton = 590;
        /// <summary>빈 목록 안내 한 줄의 높이.</summary>
        public const float EmptyHeight = 110;

        private static readonly Color Text = new Color32(56, 56, 56, 255);        // #383838
        private static readonly Color Hint = new Color32(112, 105, 105, 255);     // #706969
        private static readonly Color Green = new Color32(43, 128, 110, 255);     // #2b806e
        private static readonly Color Card = new Color32(244, 243, 243, 255);     // #f4f3f3
        private static readonly Color Line = new Color32(220, 216, 216, 255);     // #dcd8d8
        private static readonly Color InputEdge = new Color32(112, 105, 105, 110); // #706969 43%
        private static readonly Color Placeholder = new Color32(188, 188, 188, 255);
        // 누를 수 없는 버튼의 글자 투명도.
        private const float OffAlpha = .35f;

        /// <summary>버튼 글자 색.</summary>
        public enum Ink
        {
            /// <summary>초록(요청·수락·복사·찾기).</summary>
            Accept,
            /// <summary>회색(거절·취소·해제).</summary>
            Quiet
        }

        // ---------- 구역 ----------

        /// <summary>"받은 요청 3"처럼 왼쪽에 굵은 제목과 옅은 수, 오른쪽에 작은 안내를 둔다.</summary>
        /// <param name="top">제목 줄(높이 50)의 위 끝.</param>
        /// <param name="count">제목 뒤 옅은 수. null이면 쓰지 않는다.</param>
        /// <param name="note">오른쪽 안내. 비면 쓰지 않는다.</param>
        public static void Section(RectTransform content, FriendsArt art, string title, int? count, string note, float top)
        {
            if (!content) throw new ArgumentNullException(nameof(content));
            TMP_FontAsset font = BodyFont(art);
            string text = count.HasValue ? $"{title}<color=#B3ADAD> {count.Value}</color>" : title;
            FriendsListView.Label("Section", content, font, text, 42, Text, 60, top + 25, 600, TextAlignmentOptions.Left)
                .fontWeight = FontWeight.SemiBold;
            if (!string.IsNullOrEmpty(note))
                FriendsListView.Label("Note", content, font, note, 30, Hint, DesignUI.Width - 60, top + 25, 600,
                    TextAlignmentOptions.Right);
        }

        /// <summary>목록이 비었을 때 줄 자리에 회색 안내 한 줄.</summary>
        /// <returns>차지한 높이(<see cref="EmptyHeight"/>).</returns>
        public static float Empty(RectTransform content, FriendsArt art, string message, float top)
        {
            if (!content) throw new ArgumentNullException(nameof(content));
            FriendsListView.Label("Empty", content, BodyFont(art), message ?? "", 32, Hint, DesignUI.Width / 2, top + EmptyHeight / 2,
                900, TextAlignmentOptions.Center);
            return EmptyHeight;
        }

        // ---------- 사람 줄 ----------

        /// <summary>
        /// 흰 알약 줄 하나: 프로필, 이름, 그 아래 한 줄. 줄 자체는 누르지 않는다(버튼은 <see cref="RowButton"/>으로 단다).
        /// </summary>
        /// <param name="subtitle">이름 아래 회색 글. null이면 친구 목록과 같은 연속 출석·수집률을 쓴다.</param>
        public static RectTransform PersonRow(RectTransform content, FriendsArt art, Func<int?, AvatarLook> looks,
            FriendProfile profile, float top, string subtitle)
        {
            if (!content) throw new ArgumentNullException(nameof(content));
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            Image pill = FriendsListView.Pill("Row_" + profile.Code, content, art ? art.Pill : null, Color.white,
                FriendsListView.RowLeft, top, FriendsListView.RowWidth, FriendsListView.RowHeight);
            pill.raycastTarget = false;
            RectTransform row = pill.rectTransform;
            FriendsListView.Avatar(row, art, looks, profile.SpiritId, 14, 14);
            TMP_Text name = FriendsListView.Label("Name", row, art && art.Popup ? art.Popup.NameFont : null, profile.Name, 44, Text,
                164, 58, 400, TextAlignmentOptions.Left);
            name.overflowMode = TextOverflowModes.Ellipsis;
            if (subtitle == null) FriendsListView.Stats(row, art, profile);
            else FriendsListView.Label("Subtitle", row, BodyFont(art), subtitle, 30, Hint, 164, 104, 400, TextAlignmentOptions.Left);
            return row;
        }

        /// <summary>줄 오른쪽의 180×88 흰 알약 버튼. 누를 수 없으면 글자를 흐리게 한다.</summary>
        /// <param name="x">줄 왼쪽 끝 기준 버튼 왼쪽 끝(<see cref="RightButton"/>, <see cref="LeftButton"/>).</param>
        public static Button RowButton(RectTransform row, FriendsArt art, string id, string caption, float x, Ink ink, bool enabled,
            Action click, Action<string, Button> register) =>
            PillButton(row, art, id, caption, x, (FriendsListView.RowHeight - ButtonHeight) / 2, ButtonWidth, ButtonHeight, 36, ink,
                enabled, click, register);

        /// <summary>흰 알약 그림 위에 SemiBold 글자를 둔 버튼.</summary>
        public static Button PillButton(RectTransform parent, FriendsArt art, string id, string caption, float x, float y,
            float width, float height, float size, Ink ink, bool enabled, Action click, Action<string, Button> register)
        {
            if (!parent) throw new ArgumentNullException(nameof(parent));
            if (click == null) throw new ArgumentNullException(nameof(click));
            if (register == null) throw new ArgumentNullException(nameof(register));
            Image pill = FriendsListView.Pill(id, parent, art ? art.Pill : null, Color.white, x, y, width, height);
            Color color = ink == Ink.Accept ? Green : Hint;
            if (!enabled) color.a = OffAlpha;
            TMP_Text label = FriendsListView.Label("Caption", pill.rectTransform, BodyFont(art), caption, size, color, width / 2,
                height / 2, width, TextAlignmentOptions.Center);
            label.fontWeight = FontWeight.SemiBold;
            Button button = DesignUI.Button(pill, click);
            ColorBlock colors = button.colors;
            // 꺼진 버튼은 글자만 흐리게 하고 흰 알약은 그대로 둔다.
            colors.disabledColor = Color.white;
            button.colors = colors;
            button.interactable = enabled;
            register(id, button);
            return button;
        }

        /// <summary>다시 그리지 않고 알약 버튼을 켜거나 끈다. 꺼지면 글자를 흐리게 한다.</summary>
        public static void SetEnabled(Button button, bool enabled)
        {
            if (!button) return;
            button.interactable = enabled;
            var caption = button.transform.Find("Caption")?.GetComponent<TMP_Text>();
            if (!caption) return;
            Color color = caption.color;
            color.a = enabled ? 1 : OffAlpha;
            caption.color = color;
        }

        // ---------- 추가 탭 ----------

        /// <summary>내 친구 코드 카드(높이 150). 오른쪽에 복사 버튼.</summary>
        public static void CodeCard(RectTransform content, FriendsArt art, string code, float top, Action copy,
            Action<string, Button> register)
        {
            if (!content) throw new ArgumentNullException(nameof(content));
            const float height = 150;
            Image edge = Rounded("My Code", content, Line, 40, top, 1000, height, 56);
            Rounded("Fill", edge.rectTransform, Card, 3, 3, 994, height - 6, 53);
            TMP_FontAsset font = BodyFont(art);
            FriendsListView.Label("Label", edge.rectTransform, font, "내 친구 코드", 27, Hint, 52, 44, 500, TextAlignmentOptions.Left)
                .fontWeight = FontWeight.SemiBold;
            TMP_Text own = FriendsListView.Label("Code", edge.rectTransform, font, string.IsNullOrEmpty(code) ? "-" : code, 52, Text,
                52, 92, 700, TextAlignmentOptions.Left);
            own.fontWeight = FontWeight.SemiBold;
            own.characterSpacing = 4;
            PillButton(edge.rectTransform, art, "Copy", "복사", 1000 - 22 - ButtonWidth, (height - ButtonHeight) / 2, ButtonWidth,
                ButtonHeight, 36, Ink.Accept, !string.IsNullOrEmpty(code), copy, register);
        }

        /// <summary>친구 코드 입력칸(776×112)과 찾기 버튼(204×112).</summary>
        /// <returns>입력칸. 찾기 버튼은 <c>register</c>로 "Lookup"에 알린다.</returns>
        public static TMP_InputField CodeSearch(RectTransform content, FriendsArt art, string code, bool canLookup, float top,
            Action lookup, Action<string, Button> register)
        {
            if (!content) throw new ArgumentNullException(nameof(content));
            const float height = 112;
            Image edge = Rounded("Code Input", content, InputEdge, 40, top, 776, height, height / 2);
            Rounded("Fill", edge.rectTransform, Color.white, 3, 3, 770, height - 6, height / 2 - 3);
            edge.raycastTarget = true;
            // 입력칸은 꺼 둔 채로 글자 칸을 다 연결한 뒤 켠다. 켜질 때 글자 칸이 있어야 커서·선택 표시를 만든다(계정 창과 같다).
            edge.gameObject.SetActive(false);
            RectTransform area = UIFactory.Rect("Text Area", edge.rectTransform, Vector2.zero, Vector2.one);
            area.offsetMin = new Vector2(44, 0);
            area.offsetMax = new Vector2(-30, 0);
            area.gameObject.AddComponent<RectMask2D>();
            TMP_FontAsset font = BodyFont(art);
            TMP_Text placeholder = FieldText("Placeholder", area, font, "친구 코드 8자리", Placeholder);
            TMP_Text text = FieldText("Text", area, font, string.Empty, Text);

            TMP_InputField input = edge.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.richText = false;
            input.characterLimit = 16;
            // 코드는 대문자다. 소문자로 쳐도 대문자로 받는다.
            input.onValidateInput = (_, _, c) => char.ToUpperInvariant(c);
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            input.transition = Selectable.Transition.None;
            // 친구 탭 위쪽이라 키보드에 가리지 않아 칸을 올리지는 않는다.
            MobileInput.Configure(input);
            edge.gameObject.SetActive(true);
            input.SetTextWithoutNotify(code ?? "");

            PillButton(content, art, "Lookup", "찾기", 836, top, 204, height, 40, Ink.Accept, canLookup, lookup, register);
            return input;
        }

        // ---------- 도우미 ----------

        private static TMP_FontAsset BodyFont(FriendsArt art) => art && art.Popup ? art.Popup.BodyFont : null;

        /// <summary>반지름을 정한 둥근 사각형.</summary>
        private static Image Rounded(string name, RectTransform parent, Color color, float x, float y, float width, float height,
            float radius)
        {
            Image image = DesignUI.Fill(name, parent, WorkbenchUI.PillSprite, color, x, y, width, height);
            image.color = color;
            if (image.sprite)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = WorkbenchUI.PillRadius / radius;
            }
            return image;
        }

        private static TMP_Text FieldText(string name, RectTransform area, TMP_FontAsset font, string text, Color color)
        {
            RectTransform rect = UIFactory.Rect(name, area, Vector2.zero, Vector2.one);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.text = text;
            label.fontSize = 40;
            label.color = color;
            label.alignment = TextAlignmentOptions.Left;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.richText = false;
            label.raycastTarget = false;
            return label;
        }
    }
}
