using System;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Friends
{
    /// <summary>방문 화면 아래쪽 버튼 하나의 글과 상태.</summary>
    public readonly struct FriendsVisitAction
    {
        public string Title { get; }
        public string Hint { get; }
        public bool Enabled { get; }

        public FriendsVisitAction(string title, string hint, bool enabled)
        {
            Title = title;
            Hint = hint;
            Enabled = enabled;
        }
    }

    /// <summary>
    /// 친구 전시관 방문 화면의 HUD를 시안(1080×2400) 좌표로 짓는다. 위쪽은 뒤로 화살표·'OO의 전시관'·기록 칩···· 버튼,
    /// 아래쪽은 방문 보상 받기·상자 선물하기 버튼이다. ···를 누르면 아래에서 관리 패널(친구 삭제·차단하기·닫기)이 올라온다.
    /// </summary>
    /// <remarks>상태를 갖지 않는다. 버튼은 <c>register</c>로 프레젠터에 알린다.</remarks>
    public static class FriendsVisitView
    {
        /// <summary>아래쪽 버튼 줄의 높이와 화면 아래 끝까지의 여백.</summary>
        public const float ActionHeight = 150;
        public const float ActionBottom = 54;
        /// <summary>관리 패널이 화면 아래에서 차지하는 높이(시안 1700~2400).</summary>
        public const float PanelHeight = 700;

        private static readonly Color Ink = new Color32(48, 48, 48, 255);         // #303030
        private static readonly Color Text = new Color32(56, 56, 56, 255);        // #383838
        private static readonly Color Hint = new Color32(112, 105, 105, 255);     // #706969
        private static readonly Color Green = new Color32(43, 128, 110, 255);     // #2b806e
        private static readonly Color Warn = new Color32(184, 57, 46, 255);       // #b8392e
        private static readonly Color Chip = new Color(0, 0, 0, .45f);
        private static readonly Color PanelDim = new Color(0, 0, 0, .45f);
        private static readonly Color PanelFallback = new Color32(244, 243, 243, 255);
        private static readonly Color CloseFallback = new Color32(140, 140, 140, 255);
        private const float DisabledAlpha = .35f;

        // ---------- 위쪽 ----------

        /// <summary>뒤로 화살표, 'OO의 전시관', 연속 기록·수집률 칩, ··· 버튼.</summary>
        public static void BuildTop(RectTransform column, FriendsArt art, FriendProfile profile, Action back, Action menu,
            Action<string, Button> register)
        {
            if (!column) throw new ArgumentNullException(nameof(column));
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            CommonPopupArt popup = art ? art.Popup : null;
            TMP_FontAsset body = popup ? popup.BodyFont : null;

            Image arrow = DesignUI.Fill("VisitBack", column, art ? art.Back : null, Color.clear, 40, 96, 100, 92);
            arrow.preserveAspect = true;
            if (!arrow.sprite) arrow.color = new Color(1, 1, 1, .01f);
            register("VisitBack", Press(arrow, back));

            TMP_Text title = Label("Title", column, popup ? popup.NameFont : null, profile.Name + "의 전시관", 60, Color.white,
                540, 132, 760, TextAlignmentOptions.Center);
            // 이름이 길면(닉네임 최대 10자 + "의 전시관") 자르지 않고 글자를 줄여 한 줄에 다 보인다. 그래도 넘치면 말줄임한다.
            title.enableAutoSizing = true;
            title.fontSizeMax = 60;
            title.fontSizeMin = 40;
            title.overflowMode = TextOverflowModes.Ellipsis;
            if (art && art.TitleOutline) title.fontSharedMaterial = art.TitleOutline;

            // 칩: 불꽃(원본 그대로) + "N일 · 수집률 N%". 글 길이에 맞춰 가운데에 둔다.
            string stats = $"{profile.Streak}일 · 수집률 {profile.CollectionPercent}%";
            RectTransform chip = Rounded("Stats", column, Chip, 0, 184, 0, 52).rectTransform;
            TMP_Text text = Label("Text", chip, body, stats, 28, Color.white, 0, 26, 600, TextAlignmentOptions.Left);
            text.fontWeight = FontWeight.SemiBold;
            float textWidth = text.GetPreferredValues(stats).x;
            const float flameWidth = 21.2f, gap = 8, padding = 26;
            float width = padding * 2 + flameWidth + gap + textWidth;
            chip.anchoredPosition = new Vector2(540 - width / 2, -184);
            chip.sizeDelta = new Vector2(width, 52);
            DesignUI.Fill("Flame", chip, art ? art.StreakFlame : null, Color.clear, padding, 11, flameWidth, 30).preserveAspect = true;
            text.rectTransform.anchoredPosition = new Vector2(padding + flameWidth + gap, text.rectTransform.anchoredPosition.y);

            // ···: 흰 원에 7px 테두리, 지름 13 점 세 개(간격 9).
            Image edge = Rounded("VisitMenu", column, Ink, 944, 96, 96, 96);
            Rounded("Face", edge.rectTransform, Color.white, 7, 7, 82, 82).raycastTarget = false;
            for (int i = 0; i < 3; i++)
                Rounded("Dot", edge.rectTransform, Ink, 19.5f + i * 22, 41.5f, 13, 13).raycastTarget = false;
            register("VisitMenu", Press(edge, menu));
        }

        // ---------- 아래쪽 ----------

        /// <summary>방문 보상 받기(왼쪽)와 상자 선물하기(오른쪽). 화면 아래 끝에 붙는다.</summary>
        public static void BuildActions(RectTransform column, FriendsArt art, FriendsVisitAction reward, FriendsVisitAction gift,
            Action claim, Action send, Action<string, Button> register)
        {
            if (!column) throw new ArgumentNullException(nameof(column));
            RectTransform bottom = Bottom("Visit Actions", column, ActionBottom + ActionHeight);
            register("VisitReward", Action(bottom, art, "VisitReward", 40, art ? art.Heart : null, 64, reward, claim));
            register("VisitGift", Action(bottom, art, "VisitGift", 550, art ? art.Gift : null, 84, gift, send));
        }

        private static Button Action(RectTransform parent, FriendsArt art, string id, float x, Sprite icon, float iconHeight,
            FriendsVisitAction data, Action click)
        {
            TMP_FontAsset body = art && art.Popup ? art.Popup.BodyFont : null;
            Image pill = FriendsListView.Pill(id, parent, art ? art.Pill : null, Color.white, x, 0, 490, ActionHeight);
            RectTransform rect = pill.rectTransform;
            float iconWidth = icon ? iconHeight * icon.rect.width / icon.rect.height : 0;
            TMP_Text title = Label("Title", rect, body, data.Title ?? "", 40, Green, 0, 59, 360, TextAlignmentOptions.Left);
            title.fontWeight = FontWeight.SemiBold;
            TMP_Text hint = Label("Hint", rect, body, data.Hint ?? "", 26, Hint, 0, 99, 360, TextAlignmentOptions.Left);
            float textWidth = Mathf.Max(title.GetPreferredValues(title.text).x, hint.GetPreferredValues(hint.text).x);
            // 그림과 글을 한 덩어리로 알약 가운데에 둔다.
            float left = (490 - (iconWidth + 20 + textWidth)) / 2;
            Image image = DesignUI.Fill("Icon", rect, icon, Color.clear, left, (ActionHeight - iconHeight) / 2, iconWidth, iconHeight);
            Shift(title, left + iconWidth + 20);
            Shift(hint, left + iconWidth + 20);
            Button button = DesignUI.Button(pill, click);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.interactable = data.Enabled;
            if (!data.Enabled)
            {
                // 꺼진 버튼은 글과 그림까지 함께 흐리게 한다(버튼 색은 알약에만 곱해진다).
                title.alpha = hint.alpha = DisabledAlpha;
                image.color = new Color(1, 1, 1, DisabledAlpha);
            }
            return button;
        }

        // ---------- 가운데 안내 ----------

        /// <summary>전시가 비었거나 불러오지 못했을 때 화면 가운데의 안내. retry가 있으면 '다시 시도' 버튼을 둔다.</summary>
        public static void BuildStatus(RectTransform column, FriendsArt art, string message, Action retry,
            Action<string, Button> register)
        {
            if (!column) throw new ArgumentNullException(nameof(column));
            TMP_FontAsset body = art && art.Popup ? art.Popup.BodyFont : null;
            RectTransform box = Rounded("Visit Status", column, Chip, 90, 1040, 900, 120).rectTransform;
            TMP_Text text = Label("Message", box, body, message ?? "", 32, Color.white, 450, 60, 820, TextAlignmentOptions.Center);
            text.textWrappingMode = TextWrappingModes.Normal;
            float height = Mathf.Max(120, text.GetPreferredValues(text.text, 820, 0).y + 48);
            box.sizeDelta = new Vector2(900, height);
            text.rectTransform.anchoredPosition = new Vector2(text.rectTransform.anchoredPosition.x, -(height / 2 - 32));
            if (retry == null) return;
            Image pill = FriendsListView.Pill("VisitRetry", column, art ? art.Pill : null, Color.white, 370, 1040 + height + 30, 340,
                114);
            Label("Caption", pill.rectTransform, body, "다시 시도", 40, Green, 170, 57, 340, TextAlignmentOptions.Center)
                .fontWeight = FontWeight.SemiBold;
            register("VisitRetry", Press(pill, retry));
        }

        // ---------- 관리 패널 ----------

        /// <summary>
        /// ···로 여는 관리 패널. 작업대 매듭 틀이 화면 아래에서 올라오고, 안에 프로필·이름·코드, 친구 삭제·차단하기, 안내 한 줄, 닫기가 있다.
        /// 콘텐츠는 틀의 회색 선과 매듭에 닿지 않게 둔다. 어두운 바깥을 눌러도 닫힌다.
        /// </summary>
        /// <returns>패널 층(캔버스 전체). 닫을 때 부르는 쪽이 지운다. 올라오는 움직임은 <see cref="Slide"/>로 준다.</returns>
        public static RectTransform BuildManagePanel(RectTransform canvas, FriendsArt art, Func<int?, AvatarLook> looks,
            FriendProfile profile, Action remove, Action block, Action close, Action<string, Button> register,
            out RectTransform sheet)
        {
            if (!canvas) throw new ArgumentNullException(nameof(canvas));
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            CommonPopupArt popup = art ? art.Popup : null;
            TMP_FontAsset body = popup ? popup.BodyFont : null;
            TMP_FontAsset nameFont = popup ? popup.NameFont : null;
            WorkbenchHomeArt workbench = art ? art.Portraits : null;

            RectTransform layer = UIFactory.Rect("Manage Panel", canvas, Vector2.zero, Vector2.one);
            layer.SetAsLastSibling();
            Image dim = UIFactory.Image("Dim", layer, PanelDim, Vector2.zero, Vector2.one);
            Button dimButton = DesignUI.Button(dim, close);
            dimButton.transition = Selectable.Transition.None;
            dimButton.navigation = new Navigation { mode = Navigation.Mode.None };
            ButtonSound.Attach(dimButton, SoundEffect.PopupClose);

            RectTransform column = DesignUI.Column("Column", layer);
            sheet = Bottom("Sheet", column, PanelHeight);
            // 틀(1040×760)은 화면 아래로 60 넘친다. 아래 매듭이 화면 밖에 있어 콘텐츠가 선에 닿지 않는다.
            Image frame = DesignUI.Fill("Frame", sheet, workbench ? workbench.panel : null, PanelFallback, 20, 0, 1040, 760);
            if (frame.sprite) frame.type = Image.Type.Sliced;
            frame.raycastTarget = true;   // 틀을 눌러도 바깥 누르기(닫기)로 새지 않게 한다.

            // 프로필·이름·코드를 한 덩어리로 가운데에 둔다.
            TMP_Text name = Label("Name", sheet, nameFont, profile.Name, 52, Text, 0, 183, 600, TextAlignmentOptions.Left);
            TMP_Text code = Label("Code", sheet, body, profile.Code, 30, Hint, 0, 232, 600, TextAlignmentOptions.Left);
            float textWidth = Mathf.Min(600, Mathf.Max(name.GetPreferredValues(name.text).x, code.GetPreferredValues(code.text).x));
            float left = 540 - (126 + 28 + textWidth) / 2;
            FriendsListView.Avatar(sheet, art, looks, profile.SpiritId, left, 139);
            Shift(name, left + 154);
            Shift(code, left + 154);
            name.overflowMode = TextOverflowModes.Ellipsis;

            register("VisitRemove", Press(WidePill("VisitRemove", sheet, art, nameFont, "친구 삭제", Text, 180), remove));
            register("VisitBlock", Press(WidePill("VisitBlock", sheet, art, nameFont, "차단하기", Warn, 560), block));
            Label("Notice", sheet, body, "차단하면 서로 찾거나 요청을 보낼 수 없어요", 28, Hint, 540, 463, 900,
                TextAlignmentOptions.Center);

            // 닫기: 작업대 상세의 회색 닫기 그림과 글자 규격 그대로.
            Image closeImage = DesignUI.Fill("ManageClose", sheet, workbench ? workbench.closeButton : null, CloseFallback, 409.5f,
                527, 261, 92);
            TMP_Text caption = DesignUI.Text("Caption", closeImage.rectTransform, workbench ? workbench.titleFont : nameFont, "닫기",
                41.67f, Color.white, 131.2f, 58.8f, 240);
            caption.characterSpacing = -3.3f;
            register("ManageClose", Press(closeImage, close));
            return layer;
        }

        /// <summary>패널을 아래에서 올린다. t는 0(화면 밖)~1(제자리).</summary>
        public static void Slide(RectTransform sheet, float t)
        {
            if (!sheet) return;
            float eased = 1 - (1 - t) * (1 - t) * (1 - t);
            sheet.anchoredPosition = new Vector2(0, -PanelHeight * (1 - Mathf.Clamp01(eased)));
        }

        private static Image WidePill(string id, RectTransform parent, FriendsArt art, TMP_FontAsset font, string caption,
            Color ink, float x)
        {
            Image pill = FriendsListView.Pill(id, parent, art ? art.Pill : null, Color.white, x, 309, 340, 114);
            Label("Caption", pill.rectTransform, font, caption, 46, ink, 170, 57, 340, TextAlignmentOptions.Center);
            return pill;
        }

        // ---------- 도우미 ----------

        /// <summary>부모 아래 끝에 붙는 높이 height의 띠. 안의 좌표는 띠 위 끝 기준이다.</summary>
        private static RectTransform Bottom(string name, RectTransform parent, float height)
        {
            RectTransform rect = UIFactory.Rect(name, parent, Vector2.zero, new Vector2(1, 0));
            rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0, height);
            return rect;
        }

        private static Button Press(Image image, Action click)
        {
            Button button = DesignUI.Button(image, click);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        private static void Shift(TMP_Text label, float left) =>
            label.rectTransform.anchoredPosition = new Vector2(left, label.rectTransform.anchoredPosition.y);

        private static TMP_Text Label(string name, RectTransform parent, TMP_FontAsset font, string text, float size, Color color,
            float x, float centerY, float width, TextAlignmentOptions alignment) =>
            FriendsListView.Label(name, parent, font, text, size, color, x, centerY, width, alignment);

        private static Image Rounded(string name, RectTransform parent, Color color, float x, float y, float width, float height) =>
            FriendsListView.Rounded(name, parent, color, x, y, width, height);
    }
}
