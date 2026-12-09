using System;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Friends
{
    /// <summary>목록 머리에 그릴 값. 프레젠터가 화면 상태에서 만든다.</summary>
    public readonly struct FriendsListHeader
    {
        /// <summary>받아 둔 선물 상자 수.</summary>
        public int Gifts { get; }
        /// <summary>가진 정성. 모르면 null이고 칩에 '-'를 쓴다.</summary>
        public int? Jeongseong { get; }
        /// <summary>고른 위 탭(0 친구, 1 추가, 2 요청, 3 차단).</summary>
        public int Tab { get; }
        /// <summary>요청 탭의 빨간 배지 수. 0이면 배지를 그리지 않는다.</summary>
        public int Requests { get; }
        public int Friends { get; }
        public int Limit { get; }
        public bool VisitClaimed { get; }
        public bool GiftSent { get; }

        public FriendsListHeader(int gifts, int? jeongseong, int tab, int requests, int friends, int limit,
            bool visitClaimed, bool giftSent)
        {
            Gifts = gifts;
            Jeongseong = jeongseong;
            Tab = tab;
            Requests = requests;
            Friends = friends;
            Limit = limit;
            VisitClaimed = visitClaimed;
            GiftSent = giftSent;
        }
    }

    /// <summary>
    /// 친구 탭의 목록 화면(제목·칩·위 탭·오늘 현황·친구 알약 줄)을 시안(1080×2400) 좌표로 짓는다.
    /// 상태를 갖지 않는다. 버튼은 <c>register</c>로 프레젠터에 알려 테스트와 다시 그리기가 이름으로 찾게 한다.
    /// </summary>
    public static class FriendsListView
    {
        /// <summary>고정된 머리(제목~오늘 현황)의 높이. 친구 줄은 이 아래에서 스크롤된다.</summary>
        public const float HeaderHeight = 584;
        /// <summary>추가·요청·차단 탭의 고정 머리(제목~위 탭) 높이. 친구 수와 오늘 현황은 친구 탭에만 있다.</summary>
        public const float CompactHeaderHeight = 354;
        /// <summary>친구 줄(알약)의 왼쪽·너비·높이와 줄 사이 간격(위 끝끼리).</summary>
        public const float RowLeft = 40;
        public const float RowWidth = 1000;
        public const float RowHeight = 154;
        public const float RowStep = 172;
        /// <summary>
        /// 알약 줄 이름 칸의 글자 크기와 너비. 이름이 길면(닉네임 최대 10자) 자르지 않고 <see cref="NameMinSize"/>까지 줄여
        /// 한 줄에 다 보인다. 오른쪽의 '방문함'·버튼 자리를 침범하지 않게 너비는 그대로 둔다.
        /// </summary>
        public const float NameSize = 44;
        public const float NameMinSize = 32;
        public const float NameWidth = 400;
        /// <summary>목록 끝 아래 여백.</summary>
        public const float BottomMargin = 40;
        /// <summary>위 탭의 페이지 이름. <see cref="FriendsListHeader.Tab"/>의 순서와 같다.</summary>
        public static readonly string[] TabPages = { "Friends", "Add", "Requests", "Blocked" };
        private static readonly string[] TabCaptions = { "친구", "추가", "요청", "차단" };

        /// <summary>목록 화면의 바탕색 #ebeaea.</summary>
        public static readonly Color Background = new Color32(235, 234, 234, 255);
        private static readonly Color Title = new Color32(48, 48, 48, 255);       // #303030
        private static readonly Color Text = new Color32(56, 56, 56, 255);        // #383838
        private static readonly Color Hint = new Color32(112, 105, 105, 255);     // #706969
        private static readonly Color Faint = new Color32(179, 173, 173, 255);    // #b3adad
        private static readonly Color Green = new Color32(43, 128, 110, 255);     // #2b806e
        private static readonly Color Card = new Color32(244, 243, 243, 255);     // #f4f3f3
        private static readonly Color Line = new Color32(220, 216, 216, 255);     // #dcd8d8
        private static readonly Color Segment = new Color32(74, 70, 70, 255);     // #4a4646
        private static readonly Color Badge = new Color32(201, 71, 58, 255);      // #c9473a
        private static readonly Color Chip = new Color(1, 1, 1, .72f);
        private static readonly Color Silhouette = new Color32(188, 188, 188, 255);
        private static readonly Color AvatarBack = new Color32(227, 225, 225, 255);
        // 꺼진 선물 상자와 0일 불꽃은 흑백으로 그리고 흐리게 한다. 흑백 재료가 없으면 이 회색을 곱한다.
        private static readonly Color OffFallback = new Color(.6f, .6f, .6f, 1);
        private const string StreakInk = "#C9573F";
        private const string FaintInk = "#B3ADAD";

        // 알약 그림(ResultButton)의 9칸 경계(px). 높이의 절반으로 늘려야 양 끝이 반원이 된다.
        private const float PillBorder = 57;
        // 프로필: 링 126 안에 지름 112의 그림. portrait는 발 너비·발 높이를 칸 크기의 비율로 맞춘다(계정 창과 같다).
        private const float AvatarRing = 126;
        private const float AvatarSize = 112;
        private const float PortraitFeetWidth = .52f;
        private const float PortraitFeetY = 1.28f;
        private const float FitPadding = .14f;

        // ---------- 머리 ----------

        /// <summary>제목·칩·위 탭·친구 수·오늘 현황을 짓는다(초기화까지 남은 시간은 쓰지 않는다). 탭을 누르면 <paramref name="tab"/>에 그 페이지 이름을 준다.</summary>
        /// <param name="summary">친구 수와 오늘 현황까지 그릴지(친구 탭). false면 위 탭까지만 그린다(<see cref="CompactHeaderHeight"/>).</param>
        /// <returns>정성 칩의 글자. 잔액이 바뀌면 부르는 쪽이 이 글자만 고친다.</returns>
        public static TMP_Text BuildHeader(RectTransform column, FriendsArt art, FriendsListHeader data, Action<string> tab,
            Action<string, Button> register, bool summary = true)
        {
            if (!column) throw new ArgumentNullException(nameof(column));
            if (tab == null) throw new ArgumentNullException(nameof(tab));
            if (register == null) throw new ArgumentNullException(nameof(register));
            RectTransform header = DesignUI.Rect("List Header", column, 0, 0, DesignUI.Width,
                summary ? HeaderHeight : CompactHeaderHeight);
            CommonPopupArt popup = art ? art.Popup : null;
            TMP_FontAsset body = popup ? popup.BodyFont : null;

            Label("Title", header, popup ? popup.TitleFont : null, "친구", 80, Title, 60, 130.5f, 500, TextAlignmentOptions.Left);

            // 오른쪽 위 칩: 선물 상자 수, 가진 정성. 셸 정성 알약과 같은 225×73, 글자 42 SemiBold.
            Image gift = Rounded("Gift Chip", header, Chip, 574, 94, 225, 73);
            DesignUI.Fill("Icon", gift.rectTransform, art ? art.Gift : null, Color.clear, 8, 2, 64, 66).preserveAspect = true;
            Label("Count", gift.rectTransform, body, data.Gifts.ToString(), 42, Title, 207, 36.5f, 130, TextAlignmentOptions.Right)
                .fontWeight = FontWeight.SemiBold;
            Image heart = DesignUI.Fill("Jeongseong Chip", header, art ? art.JeongseongPill : null, Chip, 815, 94, 225, 73);
            if (heart.sprite) heart.type = Image.Type.Sliced;
            string jeongseong = data.Jeongseong.HasValue ? ProfileBar.FormatJeongseong(data.Jeongseong.Value) : "-";
            TMP_Text amount = Label("Count", heart.rectTransform, body, jeongseong, 42, Title, 207, 36.5f, 130,
                TextAlignmentOptions.Right);
            amount.fontWeight = FontWeight.SemiBold;

            BuildTabs(header, body, data, tab, register);
            if (!summary) return amount;

            Label("Count", header, body, $"친구 {data.Friends}<color=#B3ADAD> / {data.Limit}</color>", 42, Text, 60, 401, 500,
                TextAlignmentOptions.Left).fontWeight = FontWeight.SemiBold;

            BuildToday(header, art, body, data);
            return amount;
        }

        /// <summary>어두운 알약 안에 친구/추가/요청/차단 네 칸. 고른 칸은 밝은 알약에 초록 글자다.</summary>
        private static void BuildTabs(RectTransform header, TMP_FontAsset font, FriendsListHeader data, Action<string> tab,
            Action<string, Button> register)
        {
            Rounded("Tabs", header, Segment, 40, 226, 1000, 112);
            const float cellWidth = (1000 - 16) / 4f;
            for (int i = 0; i < TabPages.Length; i++)
            {
                string page = TabPages[i];
                bool on = i == data.Tab;
                float x = 48 + i * cellWidth;
                Image cell = Rounded("Tab_" + page, header, on ? Line : Color.clear, x, 234, cellWidth, 96);
                if (on) Rounded("Fill", cell.rectTransform, Card, 3, 3, cellWidth - 6, 90);
                Label("Caption", cell.rectTransform, font, TabCaptions[i], 38, on ? Green : Card, cellWidth / 2, 48, cellWidth,
                    TextAlignmentOptions.Center).fontWeight = FontWeight.SemiBold;
                if (i == 2 && data.Requests > 0)
                {
                    string count = data.Requests > 99 ? "99+" : data.Requests.ToString();
                    float width = Mathf.Max(38, 18 + count.Length * 15);
                    Image badge = Rounded("Badge", cell.rectTransform, Badge, cellWidth - 44 - width, 14, width, 38);
                    Label("Count", badge.rectTransform, font, count, 24, Color.white, width / 2, 19, width,
                        TextAlignmentOptions.Center);
                }
                Button button = DesignUI.Button(cell, () => tab(page));
                // 고른 탭을 다시 눌러도 된다(목록을 맨 위로 다시 그린다). 누를 때만 조금 어두워진다.
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                register("Tab_" + page, button);
            }
        }

        /// <summary>오늘 현황 카드: 방문 보상과 선물 보내기 두 칸.</summary>
        private static void BuildToday(RectTransform header, FriendsArt art, TMP_FontAsset font, FriendsListHeader data)
        {
            Image edge = Rounded("Today", header, Line, 40, 448, 1000, 104);
            Rounded("Fill", edge.rectTransform, Card, 3, 3, 994, 98);
            DesignUI.Fill("Divider", edge.rectTransform, null, Line, 499, 3, 3, 98);
            TodayCell(edge.rectTransform, font, art ? art.Heart : null, 48, 44, "방문 보상",
                data.VisitClaimed ? "오늘 받음" : "받기 전", data.VisitClaimed ? Hint : Green);
            TodayCell(edge.rectTransform, font, art ? art.Gift : null, 56, 544, "선물 보내기",
                data.GiftSent ? "오늘 보냄" : "오늘 1번 남음", Text);
        }

        private static void TodayCell(RectTransform card, TMP_FontAsset font, Sprite icon, float iconHeight, float left,
            string label, string value, Color valueColor)
        {
            float iconWidth = icon ? iconHeight * icon.rect.width / icon.rect.height : 0;
            DesignUI.Fill("Icon", card, icon, Color.clear, left, 52 - iconHeight / 2, iconWidth, iconHeight);
            float x = left + iconWidth + 18;
            Label("Label", card, font, label, 27, Hint, x, 33, 380, TextAlignmentOptions.Left).fontWeight = FontWeight.SemiBold;
            Label("Value", card, font, value, 31, valueColor, x, 69, 380, TextAlignmentOptions.Left);
        }

        // ---------- 친구 줄 ----------

        /// <summary>
        /// 친구 한 명의 알약 줄. 프로필·이름·기록이 왼쪽, 접속·방문함·선물 상자가 오른쪽이고 모두 세로 가운데다.
        /// 줄을 누르면 <paramref name="visit"/>, 선물 상자를 누르면 <paramref name="gift"/>를 부른다.
        /// </summary>
        /// <param name="giftable">오늘 이 친구에게 선물할 수 있는지. 아니면 상자를 흑백으로 그리고 누르지 못하게 한다.</param>
        public static RectTransform BuildRow(RectTransform content, FriendsArt art, Func<int?, AvatarLook> looks,
            FriendProfile profile, float top, bool visited, bool giftable, Action visit, Action gift, Action<string, Button> register)
        {
            if (!content) throw new ArgumentNullException(nameof(content));
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            CommonPopupArt popup = art ? art.Popup : null;
            TMP_FontAsset body = popup ? popup.BodyFont : null;

            Image pill = Pill("Profile_" + profile.Code, content, art ? art.Pill : null, Color.white, RowLeft, top, RowWidth,
                RowHeight);
            RectTransform row = pill.rectTransform;
            register("Profile_" + profile.Code, DesignUI.Button(pill, visit));

            Avatar(row, art, looks, profile.SpiritId, 14, 14);

            // 이름(위)과 기록(아래)을 한 덩어리로 줄 가운데에 둔다.
            NameLabel(row, art, profile.Name);
            Stats(row, art, profile);

            // 오른쪽: 선물 상자 104칸(그림 96), 그 왼쪽 30에 구분선 3×96, 다시 30 왼쪽에 접속 글.
            DesignUI.Fill("Divider", row, null, Line, 829, 29, 3, 96);
            TMP_Text seen = Label("Seen", row, body, SeenLabel(profile.LastSeen), 32, Hint, 799, 77, 250,
                TextAlignmentOptions.Right);
            seen.fontWeight = FontWeight.SemiBold;
            if (visited)
            {
                float seenWidth = seen.GetPreferredValues(seen.text).x;
                // 테두리 2의 초록 알약 안에 글자 25, 좌우 여백 14. 접속 글 왼쪽 16에 둔다.
                Image tag = Rounded("Visited", row, Green, 0, 58, 0, 38);
                Image fill = Rounded("Fill", tag.rectTransform, Color.white, 2, 2, 0, 34);
                TMP_Text caption = Label("Caption", tag.rectTransform, body, "방문함", 25, Green, 0, 19, 200,
                    TextAlignmentOptions.Center);
                float tagWidth = caption.GetPreferredValues(caption.text).x + 28;
                tag.rectTransform.anchoredPosition = new Vector2(799 - seenWidth - 16 - tagWidth, -58);
                tag.rectTransform.sizeDelta = new Vector2(tagWidth, 38);
                fill.rectTransform.sizeDelta = new Vector2(tagWidth - 4, 34);
                caption.rectTransform.anchoredPosition = new Vector2(0, -19 + 25);
                caption.rectTransform.sizeDelta = new Vector2(tagWidth, 50);
            }

            Image hit = DesignUI.Fill("Gift_" + profile.Code, row, null, Color.clear, 862, 25, 104, 104);
            Image box = DesignUI.Fill("Box", hit.rectTransform, art ? art.Gift : null, Color.clear, 4, 4, 96, 96);
            box.preserveAspect = true;
            Button giftButton = DesignUI.Button(hit, gift);
            giftButton.targetGraphic = box;
            ColorBlock colors = giftButton.colors;
            // 꺼진 상자는 흑백 재료로 직접 칠한다. 버튼의 꺼진 색이 한 번 더 곱해지지 않게 한다.
            colors.disabledColor = Color.white;
            giftButton.colors = colors;
            giftButton.interactable = giftable;
            if (!giftable) Dim(box, art, .4f);
            register("Gift_" + profile.Code, giftButton);
            return row;
        }

        /// <summary>
        /// 알약 줄의 이름 칸(친구 목록·요청·차단 줄이 함께 쓴다). 길면 글자를 <see cref="NameSize"/>에서 <see cref="NameMinSize"/>까지
        /// 줄여 다 보이고, 그래도 넘치면 말줄임한다. 글 상자의 세로 가운데에 맞추므로 줄어도 줄 가운데 높이는 그대로다.
        /// </summary>
        internal static TMP_Text NameLabel(RectTransform row, FriendsArt art, string text)
        {
            TMP_Text name = Label("Name", row, art && art.Popup ? art.Popup.NameFont : null, text, NameSize, Text, 164, 58,
                NameWidth, TextAlignmentOptions.Left);
            name.enableAutoSizing = true;
            name.fontSizeMax = NameSize;
            name.fontSizeMin = NameMinSize;
            name.overflowMode = TextOverflowModes.Ellipsis;
            return name;
        }

        /// <summary>이름 아래 기록 줄: 불꽃과 연속 출석 날 수, 수집률. 0일이면 불꽃을 흑백으로 흐리게 한다.</summary>
        internal static void Stats(RectTransform row, FriendsArt art, FriendProfile profile)
        {
            bool streak = profile.Streak > 0;
            Image flame = DesignUI.Fill("Flame", row, art ? art.StreakFlame : null, Color.clear, 164, 88, 22.6f, 32);
            if (!streak) Dim(flame, art, .5f);
            flame.preserveAspect = true;
            string streakInk = streak ? StreakInk : FaintInk;
            Label("Stats", row, art && art.Popup ? art.Popup.BodyFont : null,
                $"<color={streakInk}><font-weight=600>{profile.Streak}일</font-weight></color><color={FaintInk}>  ·  </color>수집률 {profile.CollectionPercent}%",
                30, Hint, 193, 104, 400, TextAlignmentOptions.Left);
        }

        /// <summary>친구가 없을 때 목록 자리 가운데에 안내 글을 둔다.</summary>
        public static void BuildEmpty(RectTransform content, FriendsArt art, string message)
        {
            if (!content) throw new ArgumentNullException(nameof(content));
            TMP_Text text = Label("Empty", content, art && art.Popup ? art.Popup.BodyFont : null, message ?? "", 34, Hint,
                DesignUI.Width / 2, 160, 900, TextAlignmentOptions.Center);
            text.lineSpacing = 20;
        }

        /// <summary>"오늘 접속", "3일 전 접속"에서 '접속'을 뺀 짧은 글.</summary>
        public static string SeenLabel(string lastSeen)
        {
            if (string.IsNullOrEmpty(lastSeen)) return "";
            const string suffix = " 접속";
            return lastSeen.EndsWith(suffix, StringComparison.Ordinal) ? lastSeen.Substring(0, lastSeen.Length - suffix.Length) : lastSeen;
        }

        /// <summary>친구 수만큼 줄을 놓았을 때 스크롤 내용의 높이.</summary>
        public static float ContentHeight(int rows) => rows <= 0 ? RowStep : (rows - 1) * RowStep + RowHeight + BottomMargin;

        // ---------- 프로필 ----------

        /// <summary>
        /// 링 안의 동그란 프로필. 셸이 미리 동그랗게 구운 그림(<see cref="AvatarLook.Circle"/>, 프로필 바·계정 창과 같은 그림)이 있으면
        /// 그것을 마스크 없이 그린다. 없으면 도깨비는 portrait를 봉인 매개체의 깨어난 배경 위에, 기본 그림은 회색 실루엣을 두고 마스크로 자른다.
        /// </summary>
        /// <param name="looks">도깨비 번호(기본 그림이면 null)로 그릴 재료를 찾는 함수. null이면 기본 재료로 그린다.</param>
        internal static void Avatar(RectTransform parent, FriendsArt art, Func<int?, AvatarLook> looks, int? spiritId, float x,
            float y)
        {
            float inset = (AvatarRing - AvatarSize) / 2;
            RectTransform slot = DesignUI.Rect("Avatar", parent, x, y, AvatarRing, AvatarRing);
            // 링 그림은 안쪽까지 무늬로 찬 원이다. 먼저 깔고 그 위에 동그란 그림을 얹어 바깥 띠만 보이게 한다.
            DesignUI.Fill("Ring", slot, art ? art.AvatarRing : null, Color.clear, 0, 0, AvatarRing, AvatarRing);
            AvatarLook look = looks != null ? looks(spiritId) : default;
            // 구운 그림은 가장자리가 부드럽게 잘려 있다. 스텐실 마스크로 자르면 가장자리에 계단이 지므로 그림만 칸에 꽉 채운다.
            if (look.Circle)
            {
                DesignUI.Fill("Art", slot, look.Circle, Color.clear, inset, inset, AvatarSize, AvatarSize).preserveAspect = true;
                return;
            }
            Image clip = Rounded("Clip", slot, Color.white, inset, inset, AvatarSize, AvatarSize);
            clip.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            Image backdrop = DesignUI.Fill("Backdrop", clip.rectTransform, look.Backdrop,
                spiritId.HasValue ? AvatarBack : Card, 0, 0, AvatarSize, AvatarSize);
            if (look.HasPortrait)
            {
                Rect at = WorkbenchHomeView.PortraitRect(look.Portrait, AvatarSize / 2, AvatarSize * PortraitFeetY,
                    AvatarSize * PortraitFeetWidth);
                DesignUI.Fill("Art", clip.rectTransform, look.Portrait.sprite, Color.clear, at.x, at.y, at.width, at.height);
            }
            else
            {
                float padding = AvatarSize * FitPadding;
                Sprite fallback = art ? art.DefaultAvatar : null;
                Image silhouette = DesignUI.Fill("Art", clip.rectTransform, fallback, Color.clear, padding, padding,
                    AvatarSize - padding * 2, AvatarSize - padding * 2);
                silhouette.color = fallback ? Silhouette : Color.clear;
                silhouette.preserveAspect = true;
                // 도깨비를 골랐는데 그림을 못 찾았으면 바탕만 둔다.
                if (spiritId.HasValue) silhouette.enabled = false;
            }
            backdrop.raycastTarget = false;
        }

        // ---------- 도우미 ----------

        /// <summary>
        /// 한 줄 글자. centerY는 글자 줄의 세로 가운데다. x는 왼쪽 정렬이면 왼쪽 끝, 오른쪽 정렬이면 오른쪽 끝, 가운데 정렬이면 가운데다.
        /// </summary>
        internal static TMP_Text Label(string name, RectTransform parent, TMP_FontAsset font, string text, float size,
            Color color, float x, float centerY, float width, TextAlignmentOptions alignment)
        {
            float height = size * 2;
            float left = alignment == TextAlignmentOptions.Center ? x - width / 2
                : alignment == TextAlignmentOptions.Right ? x - width : x;
            RectTransform rect = DesignUI.Rect(name, parent, left, centerY - height / 2, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.richText = true;
            return label;
        }

        /// <summary>양 끝이 반원인 단색 알약(반지름 = 짧은 변/2). 너비를 나중에 정할 칩은 너비 0으로 만들면 높이로 반지름을 정한다.</summary>
        internal static Image Rounded(string name, RectTransform parent, Color color, float x, float y, float width, float height)
        {
            Image image = DesignUI.Fill(name, parent, WorkbenchUI.PillSprite, color, x, y, width, height);
            image.color = color;
            if (image.sprite)
            {
                image.type = Image.Type.Sliced;
                float side = width > 0 ? Mathf.Min(width, height) : height;
                image.pixelsPerUnitMultiplier = WorkbenchUI.PillRadius / (side / 2);
            }
            return image;
        }

        /// <summary>흰 알약 그림(ResultButton)을 양 끝이 반원이 되게 늘린다. 그림이 없으면 단색 알약이다.</summary>
        public static Image Pill(string name, RectTransform parent, Sprite sprite, Color fallback, float x, float y, float width,
            float height)
        {
            if (!sprite) return Rounded(name, parent, fallback, x, y, width, height);
            Image image = DesignUI.Fill(name, parent, sprite, fallback, x, y, width, height);
            image.type = Image.Type.Sliced;
            // 그림의 9칸 경계 57을 높이의 절반으로 키우거나 줄인다.
            image.pixelsPerUnitMultiplier = PillBorder / (height / 2);
            return image;
        }

        /// <summary>흑백으로 칠하고 흐리게 한다. 흑백 재료가 없으면 회색을 곱한다.</summary>
        private static void Dim(Image image, FriendsArt art, float alpha)
        {
            Material grayscale = art ? art.Grayscale : null;
            image.material = grayscale;
            Color color = grayscale ? Color.white : OffFallback;
            color.a = alpha;
            image.color = color;
        }
    }
}
