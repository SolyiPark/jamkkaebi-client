using System;
using Jamkkaebi.Scripts.UI.Common.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 어느 화면에서나 쓰는 범용 팝업. 화면 전체를 어둡게 가리고, 가운데에 틀(흰 테·#706969 테·밝은 바탕)을 띄운다.
    /// 틀 위쪽에는 테두리와 같은 색의 제목 띠가 있고, 띠 가운데에 제목, 오른쪽에 닫기(X)가 있다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>작업대에서 처음 만들어(난이도 선택·이름 바꾸기·건물 알림·건물 강화) 홈의 상자 팝업과 함께 쓴다. 그림과 글꼴은 <see cref="CommonPopupArt"/>다.</item>
    /// <item>내용은 <see cref="Panel"/>에 틀 왼쪽 위를 원점으로 하는 좌표(시안 px, 아래로 +)로 놓는다(<see cref="DesignUI"/>).
    /// 제목 띠 아래(<see cref="HeaderHeight"/>)부터 쓴다. 부모가 시안 px로 그려지지 않으면 Panel의 localScale로 맞춘다.</item>
    /// <item>X를 누르면 만든 쪽이 준 닫기 동작을 부른다. 어두운 바깥도 닫기로 쓸지는 만든 쪽이 고른다(<c>closeOnDim</c>).
    /// 바깥을 닫기로 쓰지 않아도 어두운 바탕은 누르기를 막아 뒤의 화면이 눌리지 않는다. 지우기는 만든 쪽이 <see cref="Destroy"/>로 한다.</item>
    /// <item>틀 안을 누르면 바깥 누르기로 새지 않도록 틀과 어두운 바탕을 형제로 둔다(부모로 두면 누르기가 부모의 버튼까지 올라간다).</item>
    /// </list>
    /// </remarks>
    public sealed class CommonPopup
    {
        /// <summary>틀 너비. 시안(1080)의 양옆에 48씩 남긴다.</summary>
        public const float Width = 984;

        /// <summary>제목 띠 높이(틀 위 끝부터).</summary>
        public const float HeaderHeight = 150;

        /// <summary>내용 글자의 양옆 여백. 틀의 겹 테두리(72) 안쪽이다.</summary>
        public const float SideMargin = 72;

        /// <summary>공용 버튼(흰 알약) 크기. 그림(325×114)을 9칸 경계로 늘려 양 끝을 반원으로 지킨다(친구 탭 확인 창 기준).</summary>
        public const float ButtonWidth = 340;
        public const float ButtonHeight = 114;
        /// <summary>나란히 놓은 공용 버튼 사이 간격.</summary>
        public const float ButtonGap = 40;

        /// <summary>문장형 팝업(<see cref="AddMessage"/>)의 본문 위 끝. 틀 테두리 72 + 138.</summary>
        public const float MessageTop = 210;
        /// <summary>문장형 팝업에서 본문이 두 줄 이하일 때 버튼 위 끝과 틀 높이. 더 길면 본문을 재어 아래로 민다.</summary>
        public const float MessageButtonTop = 354;
        public const float MessageHeight = 530;

        /// <summary>안내 문장 색 #706969(제목 띠와 같은 색).</summary>
        public static readonly Color HintInk = new Color32(112, 105, 105, 255);
        /// <summary>본문 글자 색 #383838.</summary>
        public static readonly Color TextInk = new Color32(56, 56, 56, 255);
        /// <summary>하겠다는 버튼의 글자 색 #2b806e(미니게임 결과 팝업의 '다음 단계').</summary>
        public static readonly Color ConfirmInk = new Color32(43, 128, 110, 255);

        /// <summary>어두운 바깥의 투명도. 셸의 바를 같은 세기로 어둡게 할 때도 쓴다.</summary>
        public const float DimAlpha = .7f;
        private const float TitleSize = 62.5f;
        // 글자(외곽선 포함)의 위아래 가운데가 어두운 띠(틀의 어두운 테 위 끝 7 ~ 띠 아래 150)의 가운데 78.5에 오는 기준선.
        private const float TitleBaseline = 107.5f;
        // 닫기: X 그림(72×72)을 띠 오른쪽에 두고, 누르는 자리는 사방 26씩 넓힌다.
        private const float CloseLeft = 872;
        private const float CloseTop = 39;
        private const float CloseSize = 72;
        private const float CloseHitMargin = 26;
        /// <summary>공용 버튼 글자 크기: 미니게임 결과 팝업의 버튼과 같은 Pretendard SemiBold.</summary>
        public const float ButtonTextSize = 56;
        private const float ButtonBaseline = 77;
        private const float DisabledTextAlpha = .35f;
        // 버튼 그림(ResultButton)의 9칸 경계. 높이의 절반으로 맞춰 양 끝을 반원으로 둔다.
        private const float ButtonBorder = 57;
        /// <summary>문장형 본문 글자 크기(#383838)와 그 아래 작은 안내의 크기(#706969), 줄 간격.</summary>
        public const float MessageSize = 40;
        public const float MessageHintSize = 34;
        public const float MessageLineSpacing = 18;
        /// <summary>본문 아래 끝에서 버튼 위 끝까지의 최소 간격과 버튼 아래 여백(틀 아래 끝까지).</summary>
        public const float MessageButtonGap = 40;
        public const float MessageBottomMargin = 62;

        private static readonly Color FrameFallback = new Color32(244, 243, 243, 255); // #f4f3f3
        private static readonly Color HeaderFallback = new Color32(112, 105, 105, 255); // #706969

        /// <summary>어두운 바탕과 틀을 담은 층. 부모 전체를 덮는다.</summary>
        public RectTransform Root { get; }

        /// <summary>틀. 내용은 여기에 놓는다.</summary>
        public RectTransform Panel { get; }

        /// <summary>제목 띠의 글자.</summary>
        public TMP_Text Title { get; }

        public Button CloseButton { get; }

        /// <summary>어두운 바깥. closeOnDim이면 누르면 닫기와 같고, 아니면 누르기만 막고 아무 일도 하지 않는다.</summary>
        public Button DimButton { get; }

        private CommonPopup(RectTransform root, RectTransform panel, TMP_Text title, Button close, Button dim)
        {
            Root = root;
            Panel = panel;
            Title = title;
            CloseButton = close;
            DimButton = dim;
        }

        /// <summary>부모 맨 위에 팝업을 띄운다. 틀은 부모의 가운데에 놓인다.</summary>
        /// <param name="parent">팝업이 덮을 곳(캔버스 전체).</param>
        /// <param name="art">틀·띠·X 그림과 제목 글꼴. 없으면 단색 상자와 TMP 기본 글꼴로 그린다(EditMode 테스트).</param>
        /// <param name="name">층 오브젝트 이름.</param>
        /// <param name="title">제목 띠에 쓸 글자.</param>
        /// <param name="height">틀 높이(제목 띠 포함).</param>
        /// <param name="close">X를 눌렀을 때(closeOnDim이면 바깥을 눌렀을 때도) 부를 동작.</param>
        /// <param name="closeOnDim">어두운 바깥을 눌러도 닫을지. false면 X로만 닫힌다.</param>
        /// <param name="openSound">열릴 때 팝업 소리(<see cref="SoundEffect.PopupOpen"/>)를 낼지. false면 연 버튼의 소리만 난다.</param>
        /// <param name="pop">틀이 미니게임 팝업과 같은 팝 연출(<see cref="PopIn"/>)로 나타날지. 이미 떠 있던 팝업을 다시 그릴 때는 끈다.</param>
        /// <exception cref="ArgumentNullException">parent나 close가 null인 경우.</exception>
        public static CommonPopup Open(RectTransform parent, CommonPopupArt art, string name, string title, float height,
            Action close, bool closeOnDim = true, bool openSound = true, bool pop = true)
        {
            if (!parent) throw new ArgumentNullException(nameof(parent));
            if (close == null) throw new ArgumentNullException(nameof(close));

            RectTransform root = UIFactory.Rect(name, parent, Vector2.zero, Vector2.one);
            root.SetAsLastSibling();

            Image dim = UIFactory.Image("Dim", root, new Color(0, 0, 0, DimAlpha), Vector2.zero, Vector2.one);
            // 바깥으로 닫지 않는 팝업도 바탕이 누르기를 받아 뒤의 화면으로 새지 않게 한다.
            Button dimButton = DesignUI.Button(dim, closeOnDim ? close : () => { });
            dimButton.transition = Selectable.Transition.None;
            dimButton.navigation = new Navigation { mode = Navigation.Mode.None };
            // 바깥으로 닫히면 닫히는 소리, 닫히지 않으면 소리 없이 누르기만 막는다
            ButtonSound.Attach(dimButton, closeOnDim ? SoundEffect.PopupClose : SoundEffect.None);

            // 틀: 부모 가운데. 틀 그림이 누르기를 받아 바깥 누르기로 새지 않게 한다.
            Sprite frameSprite = art ? art.Frame : null;
            Image frame = UIFactory.Image("Frame", root, frameSprite ? Color.white : FrameFallback,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            frame.sprite = frameSprite;
            if (frame.sprite) frame.type = Image.Type.Sliced;
            frame.raycastTarget = true;
            RectTransform panel = frame.rectTransform;
            panel.pivot = new Vector2(.5f, .5f);
            panel.anchoredPosition = Vector2.zero;
            panel.sizeDelta = new Vector2(Width, height);

            Image header = DesignUI.Fill("Header", panel, art ? art.Header : null, HeaderFallback, 0, 0, Width, HeaderHeight);
            if (header.sprite) header.type = Image.Type.Sliced;
            header.raycastTarget = false;

            TMP_Text label = DesignUI.Text("Title", panel, art ? art.TitleFont : null, title, TitleSize, Color.white, Width / 2,
                TitleBaseline, Width - 2 * (Width - CloseLeft));
            if (art && art.TitleOutline) label.fontSharedMaterial = art.TitleOutline;

            // 닫기: 투명한 넓은 자리가 누르기를 받고, X 그림은 그 가운데에 있다.
            Image hit = DesignUI.Fill("Close", panel, null, Color.clear, CloseLeft - CloseHitMargin,
                CloseTop - CloseHitMargin, CloseSize + CloseHitMargin * 2, CloseSize + CloseHitMargin * 2);
            Image x = DesignUI.Fill("X", hit.rectTransform, art ? art.Close : null, Color.white, CloseHitMargin,
                CloseHitMargin, CloseSize, CloseSize);
            x.raycastTarget = false;
            Button closeButton = DesignUI.Button(hit, close);
            closeButton.targetGraphic = x;
            closeButton.navigation = new Navigation { mode = Navigation.Mode.None };
            ButtonSound.Attach(closeButton, SoundEffect.PopupClose);

            if (pop) PopIn.Attach(panel);
            if (openSound) SoundManager.Play(SoundEffect.PopupOpen);
            return new CommonPopup(root, panel, label, closeButton, dimButton);
        }

        /// <summary>
        /// 공용 버튼(흰 알약, <see cref="ButtonWidth"/>×<see cref="ButtonHeight"/>)을 틀 안 (left, top)에 놓는다.
        /// 글자는 미니게임 결과 팝업의 버튼과 같은 Pretendard SemiBold다.
        /// </summary>
        /// <param name="panel">버튼을 놓을 틀(<see cref="Panel"/>).</param>
        /// <param name="art">버튼 그림과 글꼴. 없으면 흰 상자와 TMP 기본 글꼴로 그린다.</param>
        /// <param name="id">버튼 오브젝트 이름.</param>
        /// <param name="caption">버튼 글자.</param>
        /// <param name="ink">글자 색. 하겠다는 버튼은 <see cref="ConfirmInk"/>, 그만두는 버튼은 <see cref="HintInk"/>를 쓴다.</param>
        /// <exception cref="ArgumentNullException">panel이나 click이 null인 경우.</exception>
        public static Button AddButton(RectTransform panel, CommonPopupArt art, string id, string caption, Color ink, float left,
            float top, Action click)
        {
            if (!panel) throw new ArgumentNullException(nameof(panel));
            if (click == null) throw new ArgumentNullException(nameof(click));
            Image image = DesignUI.Fill(id, panel, art ? art.Button : null, Color.white, left, top, ButtonWidth, ButtonHeight);
            if (image.sprite)
            {
                // 그림보다 넓게 늘려도 양 끝이 반원으로 남게 9칸 경계를 높이의 절반에 맞춘다.
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = ButtonBorder / (ButtonHeight / 2);
            }
            Button button = DesignUI.Button(image, click);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            TMP_Text label = DesignUI.Text("Caption", image.rectTransform, art ? art.BodyFont : null, caption, ButtonTextSize,
                ink, ButtonWidth / 2, ButtonBaseline, ButtonWidth);
            label.fontWeight = FontWeight.SemiBold;
            return button;
        }

        /// <summary>버튼 count개를 <see cref="ButtonGap"/> 간격으로 틀 가운데에 둘 때 첫 버튼의 왼쪽.</summary>
        public static float ButtonRowLeft(int count) => (Width - ButtonWidth * count - ButtonGap * (count - 1)) / 2;

        /// <summary>
        /// 문장형 팝업의 본문을 <see cref="MessageTop"/>부터 가운데 맞춰 쓴다(친구 탭 확인 창 기준).
        /// body는 본문(40, #383838), hint는 그 아래의 작은 안내(34, #706969)다. 둘 다 여러 줄이어도 되고, 틀 안 너비로 줄을 바꾼다.
        /// 글자 오브젝트 이름은 "Message"다. 버튼 자리는 <see cref="ButtonTopBelow"/>로 구한다.
        /// </summary>
        /// <param name="body">본문. 비우면 안내만 쓴다.</param>
        /// <param name="hint">작은 안내. 비우면 본문만 쓴다.</param>
        public static TMP_Text AddMessage(RectTransform panel, CommonPopupArt art, string body, string hint = null)
        {
            if (!panel) throw new ArgumentNullException(nameof(panel));
            bool hasBody = !string.IsNullOrEmpty(body), hasHint = !string.IsNullOrEmpty(hint);
            string text = hasBody ? body : string.Empty;
            if (hasHint)
            {
                string small = $"<size={MessageHintSize}><color=#{ColorUtility.ToHtmlStringRGB(HintInk)}>{hint}</color></size>";
                text = hasBody ? text + "\n" + small : small;
            }
            float width = Width - SideMargin * 2;
            TMP_Text message = DesignUI.Text("Message", panel, art ? art.BodyFont : null, text, MessageSize, TextInk, Width / 2,
                MessageTop, width);
            // 기준선 맞춤 상자를 위 끝 기준으로 바꿔 여러 줄을 아래로 늘어뜨린다.
            message.rectTransform.sizeDelta = new Vector2(width, MessageButtonTop - MessageTop);
            message.rectTransform.anchoredPosition = new Vector2(message.rectTransform.anchoredPosition.x, -MessageTop);
            message.alignment = TextAlignmentOptions.Top;
            message.lineSpacing = MessageLineSpacing;
            message.textWrappingMode = TextWrappingModes.Normal;
            return message;
        }

        /// <summary>
        /// <see cref="AddMessage"/>로 쓴 본문 아래의 버튼 위 끝. 두 줄 이하면 <see cref="MessageButtonTop"/>이고,
        /// 더 길면 본문 높이를 재어 아래로 민다. 글꼴이 없으면(테스트) 줄 수로 어림한다.
        /// </summary>
        public static float ButtonTopBelow(TMP_Text message)
        {
            if (!message) throw new ArgumentNullException(nameof(message));
            float width = message.rectTransform.sizeDelta.x;
            float height = message.font
                ? message.GetPreferredValues(message.text, width, 0).y
                : message.text.Split('\n').Length * MessageSize * 1.5f;
            return Mathf.Max(MessageButtonTop, MessageTop + Mathf.Ceil(height) + MessageButtonGap);
        }

        /// <summary>버튼 위 끝이 buttonTop일 때의 틀 높이(버튼 아래 여백 포함). 두 줄 이하면 <see cref="MessageHeight"/>다.</summary>
        public static float HeightForButtonTop(float buttonTop) => buttonTop + ButtonHeight + MessageBottomMargin;

        /// <summary>틀 높이를 바꾼다. 틀은 가운데 기준이라 위아래로 같이 늘어난다.</summary>
        public void SetHeight(float height) => Panel.sizeDelta = new Vector2(Width, height);

        /// <summary>공용 버튼을 켜고 끈다. 꺼지면 글자도 함께 흐려진다.</summary>
        public static void SetButtonEnabled(Button button, bool enabled)
        {
            if (!button) return;
            button.interactable = enabled;
            TMP_Text caption = button.GetComponentInChildren<TMP_Text>(true);
            if (caption) caption.alpha = enabled ? 1 : DisabledTextAlpha;
        }

        /// <summary>팝업을 지운다. 여러 번 불러도 된다.</summary>
        public void Destroy()
        {
            if (!Root) return;
            Root.gameObject.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(Root.gameObject);
            else UnityEngine.Object.DestroyImmediate(Root.gameObject);
        }
    }
}
