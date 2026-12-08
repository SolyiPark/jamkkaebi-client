using System;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈 촬영 모드의 화면: 위쪽의 「촬영 모드가 켜져 있어요」 띠와 나가기 X, 아래 가운데의 셔터, 찍은 뒤의 번쩍임과 결과 팝업.
    /// 언제 보일지와 무엇을 할지는 <see cref="ScreenshotMode"/>가 정한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>시안이 없어 시안 크기(1080 너비) px로 짓고 캔버스 너비에 맞춰 줄인다. 띠와 X는 화면 위 안전 영역 아래에, 셔터는 아래 안전 영역 위에 둔다.</item>
    /// <item>사진에 찍히면 안 되는 것(띠·X·셔터)은 <see cref="Chrome"/> 한 묶음이다. 찍는 동안 이 묶음만 끈다.</item>
    /// <item>결과 팝업은 공용 팝업 틀을 쓰지 않는다. 어두운 바탕 위에 흰 테두리를 두른 사진, 사진 오른쪽 위의 X,
    /// 사진 아래의 「공유」·「저장」 버튼이다. 버튼 모양만 공용 버튼(<see cref="CommonPopup.AddButton"/>)이다. 닫기는 X 하나다.</item>
    /// <item>저장 결과는 화면 아래의 토스트(<see cref="Toast"/>)로 알린다. 팝업과 띠 묶음 바깥이라 사진에 찍히지 않게 찍기 전에 걷는다.</item>
    /// </list>
    /// </remarks>
    public sealed class ScreenshotModeView
    {
        public const float DesignWidth = 1080;
        public const string BannerText = "촬영 모드가 켜져 있어요";
        public const string ShareLabel = "공유";
        public const string SaveLabel = "저장";

        // 위쪽 띠: 튀는 주황빨강 알약에 흰 굵은 글자. 앞의 흰 점이 깜빡인다(녹화 표시처럼).
        private const float BannerTop = 40;          // 위 안전 영역 아래에서
        private const float BannerHeight = 92;
        private const float BannerTextSize = 38;
        private const float BannerDot = 20;
        private const float BannerPadding = 56;
        private static readonly Color BannerColor = new Color32(255, 84, 52, 255);
        // 나가기 X: 띠 오른쪽, 어두운 반투명 원.
        private const float CloseSize = 96;
        private const float CloseRight = 40;
        private const float CloseIcon = 44;
        private static readonly Color CloseBack = new Color(0, 0, 0, .8f);    // 밝은 배경 위에서도 보이게 짙게
        // 셔터: 흰 고리 안에 흰 원과 카메라 그림. 아래 안전 영역 위에서 잰 가운데 높이.
        private const float ShutterBottom = 230;
        private const float ShutterRing = 180;
        private const float ShutterInner = 140;
        private const float ShutterIconWidth = 87 * 1.25f;
        private const float ShutterIconHeight = 72 * 1.25f;
        private static readonly Color RingColor = new Color(1, 1, 1, .9f);
        private static readonly Color InnerColor = Color.white;
        private static readonly Color IconFallback = new Color32(56, 56, 56, 255);
        // 찍은 뒤 번쩍임.
        private const float FlashLength = .35f;
        private const float FlashAlpha = .85f;
        // 결과 팝업(시안 px). 사진·글자·버튼을 세로로 쌓은 묶음(Card)을 화면 가운데에 둔다.
        private const float CardWidth = 900;
        private const float PreviewBorder = 20;      // 사진의 흰 테두리 두께
        private const float PreviewMaxWidth = CardWidth - 2 * PreviewBorder;
        private const float PreviewMaxHeight = 1500;
        private const float PhotoCloseSize = 88;     // 사진 오른쪽 위 X
        private const float PhotoCloseInset = 24;    // 사진 가장자리에서 X까지
        private const float PhotoCloseIcon = 40;
        private static readonly Color PhotoCloseBack = new Color(0, 0, 0, .8f);   // 밝은 사진 위에서도 보이게 짙게
        private const float ButtonGap = 64;          // 사진 아래에서 버튼 위까지
        private const float ColumnPitch = 420;
        private const float ScreenMargin = 60;
        // 토스트: 아래 안전 영역 위, 어두운 알약에 흰 글자. 시간이 다 되기 전 FadeLength 동안 흐려진다.
        private const float ToastBottom = 120;
        private const float ToastHeight = 96;
        private const float ToastTextSize = 40;
        private const float ToastPadding = 56;
        private const float FadeLength = .2f;
        private static readonly Color ToastBack = new Color(0, 0, 0, .8f);

        private readonly RectTransform _canvas;
        private readonly RectTransform _root;
        private readonly RectTransform _design;
        private readonly RectTransform _banner;
        private readonly Image _bannerDot;
        private readonly RectTransform _close;
        private readonly RectTransform _shutter;
        private readonly Image _flash;
        private readonly RectTransform _window;
        private readonly CommonPopupArt _popupArt;
        private readonly RectTransform _toast;
        private readonly CanvasGroup _toastGroup;
        private float _toastLeft;   // 남은 시간(초). 0 이하면 시간으로 걷지 않는다.
        private RectTransform _popup;
        private RectTransform _card;
        private float _cardHeight;
        private Vector2 _laidOutCanvas;
        private Rect _laidOutSafe;
        private float _time;
        private float _flashTime = -1;

        /// <summary>사진에 찍히면 안 되는 띠·X·셔터 묶음.</summary>
        public GameObject Chrome { get; }
        public TMP_Text Banner { get; }
        public Button CloseButton { get; }
        public Button ShutterButton { get; }
        /// <summary>결과 팝업의 사진. 팝업이 없으면 null.</summary>
        public RawImage Preview { get; private set; }
        /// <summary>저장 결과 등을 잠깐 알리는 토스트 글자. 떠 있는지는 <see cref="ToastVisible"/>.</summary>
        public TMP_Text Toast { get; }
        public bool ToastVisible => _toast && _toast.gameObject.activeSelf;
        public Button ShareButton { get; private set; }
        public Button SaveButton { get; private set; }
        /// <summary>사진 오른쪽 위의 X. 팝업이 없으면 null.</summary>
        public Button PopupX { get; private set; }
        /// <summary>사진의 흰 테두리. 팝업이 없으면 null.</summary>
        public Image PhotoFrame { get; private set; }
        /// <summary>사진·글자·버튼 묶음. 팝업이 없으면 null.</summary>
        public RectTransform Panel => _card;

        public bool Visible => _root && _root.gameObject.activeSelf;
        public bool PopupVisible => _popup;
        public bool Flashing => _flash && _flash.gameObject.activeSelf;

        public event Action CloseClicked;
        public event Action ShutterClicked;
        public event Action PopupCloseClicked;
        public event Action SaveClicked;
        public event Action ShareClicked;

        /// <param name="canvas">홈의 카메라 캔버스. 셸의 바가 덮는 곳까지 포함한 화면 전체다.</param>
        /// <param name="art">셔터의 카메라 그림과 공용 팝업 그림을 가져올 홈 그림 묶음. 없으면 단색과 TMP 기본 글꼴로 그린다.</param>
        /// <exception cref="ArgumentNullException">canvas가 null인 경우.</exception>
        public ScreenshotModeView(RectTransform canvas, HomeHudArt art = null)
        {
            _canvas = canvas ? canvas : throw new ArgumentNullException(nameof(canvas));
            _popupArt = art ? art.Popup : null;
            TMP_FontAsset bold = _popupArt ? _popupArt.BodyFont : null;

            _root = UIFactory.Rect("Screenshot Mode", canvas, Vector2.zero, Vector2.one);
            _root.SetAsLastSibling();
            // 시안 px 판: 캔버스 왼쪽 위에 붙이고 너비 1080에 맞춰 줄인다(Relayout).
            _design = UIFactory.Rect("Design", _root, Vector2.zero, Vector2.zero);
            _design.anchorMin = _design.anchorMax = new Vector2(0, 1);
            _design.pivot = new Vector2(0, 1);
            Chrome = _design.gameObject;

            // 위쪽 띠.
            Image banner = DesignUI.Fill("Banner", _design, WorkbenchUI.PillSprite, BannerColor, 0, 0, 10, BannerHeight);
            banner.color = BannerColor;
            Capsule(banner, BannerHeight);
            _banner = banner.rectTransform;
            _banner.pivot = new Vector2(.5f, 1);
            _bannerDot = DesignUI.Fill("Dot", _banner, WorkbenchUI.PillSprite, Color.white, 0, 0, BannerDot, BannerDot);
            _bannerDot.color = Color.white;
            Capsule(_bannerDot, BannerDot);
            Banner = DesignUI.Text("Text", _banner, bold, BannerText, BannerTextSize, Color.white, 0, 0, 800);
            Banner.fontWeight = FontWeight.Bold;
            Banner.alignment = TextAlignmentOptions.Center;
            Banner.richText = false;
            var bannerText = (RectTransform)Banner.transform;
            bannerText.anchorMin = Vector2.zero;
            bannerText.anchorMax = Vector2.one;
            bannerText.offsetMin = new Vector2(BannerPadding + BannerDot / 2, 0);
            bannerText.offsetMax = new Vector2(-BannerPadding / 2, 0);
            float textWidth = Banner.GetPreferredValues(BannerText).x;
            float bannerWidth = textWidth + BannerPadding * 1.5f + BannerDot;
            _banner.sizeDelta = new Vector2(bannerWidth, BannerHeight);
            var dot = _bannerDot.rectTransform;
            dot.anchorMin = dot.anchorMax = new Vector2(0, .5f);
            dot.pivot = new Vector2(0, .5f);
            dot.anchoredPosition = new Vector2(BannerPadding * .6f, 0);

            // 나가기 X.
            Image close = DesignUI.Fill("Close", _design, WorkbenchUI.PillSprite, CloseBack, 0, 0, CloseSize, CloseSize);
            close.color = CloseBack;
            Capsule(close, CloseSize);
            _close = close.rectTransform;
            _close.pivot = new Vector2(1, .5f);
            Sprite x = _popupArt ? _popupArt.Close : null;
            Image xIcon = DesignUI.Fill("X", _close, x, Color.white, (CloseSize - CloseIcon) / 2, (CloseSize - CloseIcon) / 2,
                CloseIcon, CloseIcon);
            xIcon.preserveAspect = true;
            if (!x) DesignUI.Text("Label", _close, bold, "X", 44, Color.white, CloseSize / 2, CloseSize * .68f, CloseSize);
            CloseButton = DesignUI.Button(close, () => CloseClicked?.Invoke());
            CloseButton.navigation = new Navigation { mode = Navigation.Mode.None };
            ButtonSound.Attach(CloseButton, SoundEffect.UiBack);

            // 셔터.
            Image ring = DesignUI.Fill("Shutter", _design, WorkbenchUI.PillSprite, RingColor, 0, 0, ShutterRing, ShutterRing);
            ring.color = RingColor;
            Capsule(ring, ShutterRing);
            _shutter = ring.rectTransform;
            _shutter.pivot = new Vector2(.5f, .5f);
            float inset = (ShutterRing - ShutterInner) / 2;
            Image inner = DesignUI.Fill("Inner", _shutter, WorkbenchUI.PillSprite, InnerColor, inset, inset, ShutterInner, ShutterInner);
            inner.color = InnerColor;
            Capsule(inner, ShutterInner);
            Sprite camera = art ? art.Screenshot : null;
            Image icon = DesignUI.Fill("Camera", _shutter, camera, IconFallback, (ShutterRing - ShutterIconWidth) / 2,
                (ShutterRing - ShutterIconHeight) / 2, ShutterIconWidth, ShutterIconHeight);
            icon.preserveAspect = true;
            ShutterButton = DesignUI.Button(ring, () => ShutterClicked?.Invoke());
            ShutterButton.navigation = new Navigation { mode = Navigation.Mode.None };
            ButtonSound.Attach(ShutterButton, SoundEffect.ScreenshotShutter);

            // 번쩍임과 팝업은 사진에 찍히지 않는다(찍은 뒤에만 뜬다). 띠 묶음 바깥에 둔다.
            _flash = UIFactory.Image("Flash", _root, new Color(1, 1, 1, 0), Vector2.zero, Vector2.one);
            _flash.raycastTarget = false;
            _flash.gameObject.SetActive(false);
            _window = UIFactory.Rect("Photo Window", _root, Vector2.zero, Vector2.one);
            _window.gameObject.SetActive(false);

            // 토스트: 팝업 위에 뜨도록 창 다음에 둔다. 크기와 자리는 Relayout이 시안 배율로 맞춘다.
            Image toast = UIFactory.Image("Toast", _root, ToastBack, new Vector2(.5f, 0), new Vector2(.5f, 0));
            toast.sprite = WorkbenchUI.PillSprite;
            toast.color = ToastBack;
            toast.raycastTarget = false;
            Capsule(toast, ToastHeight);
            _toast = toast.rectTransform;
            _toast.pivot = new Vector2(.5f, 0);
            _toast.sizeDelta = new Vector2(ToastPadding * 2, ToastHeight);
            _toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.blocksRaycasts = false;
            Toast = DesignUI.Text("Text", _toast, bold, "", ToastTextSize, Color.white, 0, 0, 800);
            Toast.fontWeight = FontWeight.SemiBold;
            Toast.alignment = TextAlignmentOptions.Center;
            Toast.richText = false;
            var toastText = (RectTransform)Toast.transform;
            toastText.anchorMin = Vector2.zero;
            toastText.anchorMax = Vector2.one;
            toastText.offsetMin = toastText.offsetMax = Vector2.zero;
            _toast.gameObject.SetActive(false);

            _root.gameObject.SetActive(false);
        }

        /// <summary>촬영 모드 화면을 보이거나 숨긴다. 숨기면 팝업과 번쩍임도 거둔다.</summary>
        public void SetVisible(bool visible)
        {
            if (!visible) HidePopup();
            if (!visible && _flash) _flash.gameObject.SetActive(false);
            if (!visible) HideToast();
            _flashTime = -1;
            if (_root.gameObject.activeSelf != visible) _root.gameObject.SetActive(visible);
            if (visible)
            {
                _root.SetAsLastSibling();
                _time = 0;
                Chrome.SetActive(true);
                Relayout(true);
            }
        }

        /// <summary>띠와 셔터를 보이거나 숨긴다. 결과 팝업이 떠 있는 동안 셔터를 숨기고, 찍는 순간 모두 끈다.</summary>
        public void SetShutterVisible(bool visible)
        {
            if (_shutter && _shutter.gameObject.activeSelf != visible) _shutter.gameObject.SetActive(visible);
        }

        /// <summary>토스트를 띄운다. 떠 있던 것은 글자를 바꾼다.</summary>
        /// <param name="text">알릴 글자.</param>
        /// <param name="seconds">떠 있을 시간(초). 0 이하면 다음 토스트나 <see cref="HideToast"/>까지 그대로 둔다.</param>
        public void ShowToast(string text, float seconds)
        {
            Toast.text = text ?? "";
            float width = Toast.GetPreferredValues(Toast.text).x + ToastPadding * 2;
            _toast.sizeDelta = new Vector2(Mathf.Min(DesignWidth - 2 * ScreenMargin, width), ToastHeight);
            _toastLeft = seconds;
            _toastGroup.alpha = 1;
            _toast.gameObject.SetActive(true);
            _toast.SetAsLastSibling();
        }

        public void HideToast()
        {
            _toastLeft = 0;
            if (_toast) _toast.gameObject.SetActive(false);
        }

        /// <summary>찍은 뒤 화면을 하얗게 번쩍였다가 걷는다.</summary>
        public void Flash()
        {
            _flashTime = 0;
            _flash.gameObject.SetActive(true);
            _flash.transform.SetAsLastSibling();
            _flash.color = new Color(1, 1, 1, FlashAlpha);
        }

        /// <summary>찍은 사진을 결과 팝업에 띄운다. 이미 떠 있으면 새로 짓는다. 사진의 소유는 부르는 쪽에 있다.</summary>
        /// <exception cref="ArgumentNullException">photo가 null인 경우.</exception>
        public void ShowPopup(Texture photo)
        {
            if (!photo) throw new ArgumentNullException(nameof(photo));
            HidePopup();
            _window.gameObject.SetActive(true);
            _window.SetAsLastSibling();
            if (_flash.gameObject.activeSelf) _flash.transform.SetAsLastSibling();

            // 어두운 바탕: 뒤의 촬영 화면으로 누르기가 새지 않게만 막는다. 실수로 사진을 버리지 않게 바깥을 눌러도 닫지 않는다.
            _popup = UIFactory.Rect("Photo Popup", _window, Vector2.zero, Vector2.one);
            Image dim = UIFactory.Image("Dim", _popup, new Color(0, 0, 0, CommonPopup.DimAlpha), Vector2.zero, Vector2.one);
            dim.raycastTarget = true;

            // 사진은 비율을 지켜 최대 크기 안에 넣는다.
            float aspect = photo.height > 0 ? (float)photo.width / photo.height : 1;
            float height = Mathf.Min(PreviewMaxHeight, PreviewMaxWidth / aspect);
            float width = height * aspect;
            float frameHeight = height + 2 * PreviewBorder;
            float buttonTop = frameHeight + ButtonGap;
            _cardHeight = buttonTop + CommonPopup.ButtonHeight;

            Image card = UIFactory.Image("Card", _popup, Color.clear, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            card.raycastTarget = false;
            _card = card.rectTransform;
            _card.pivot = new Vector2(.5f, .5f);
            _card.anchoredPosition = Vector2.zero;
            PopIn.Attach(_card);
            _card.sizeDelta = new Vector2(CardWidth, _cardHeight);

            const float center = CardWidth / 2;
            float frameLeft = center - width / 2 - PreviewBorder;
            PhotoFrame = DesignUI.Fill("Photo Frame", _card, null, Color.white, frameLeft, 0, width + 2 * PreviewBorder,
                frameHeight);
            PhotoFrame.raycastTarget = false;
            RectTransform previewRect = DesignUI.Rect("Preview", PhotoFrame.rectTransform, PreviewBorder, PreviewBorder, width, height);
            Preview = previewRect.gameObject.AddComponent<RawImage>();
            Preview.texture = photo;
            Preview.raycastTarget = false;

            // 사진 오른쪽 위의 X: 어두운 반투명 원에 흰 X.
            Image x = DesignUI.Fill("Close", PhotoFrame.rectTransform, WorkbenchUI.PillSprite, PhotoCloseBack,
                PreviewBorder + width - PhotoCloseInset - PhotoCloseSize, PreviewBorder + PhotoCloseInset, PhotoCloseSize, PhotoCloseSize);
            x.color = PhotoCloseBack;
            Capsule(x, PhotoCloseSize);
            Sprite xSprite = _popupArt ? _popupArt.Close : null;
            Image xIcon = DesignUI.Fill("X", x.rectTransform, xSprite, Color.white, (PhotoCloseSize - PhotoCloseIcon) / 2,
                (PhotoCloseSize - PhotoCloseIcon) / 2, PhotoCloseIcon, PhotoCloseIcon);
            xIcon.preserveAspect = true;
            if (!xSprite) DesignUI.Text("Label", x.rectTransform, null, "X", 40, Color.white, PhotoCloseSize / 2, PhotoCloseSize * .66f,
                PhotoCloseSize);
            PopupX = DesignUI.Button(x, () => PopupCloseClicked?.Invoke());
            PopupX.navigation = new Navigation { mode = Navigation.Mode.None };
            ButtonSound.Attach(PopupX, SoundEffect.PopupClose);

            float left = center - ColumnPitch / 2 - CommonPopup.ButtonWidth / 2;
            ShareButton = CommonPopup.AddButton(_card, _popupArt, "Share", ShareLabel, CommonPopup.HintInk, left, buttonTop,
                () => ShareClicked?.Invoke());
            SaveButton = CommonPopup.AddButton(_card, _popupArt, "Save", SaveLabel, CommonPopup.ConfirmInk, left + ColumnPitch,
                buttonTop, () => SaveClicked?.Invoke());
            _laidOutCanvas = Vector2.zero;
            Relayout(true);
        }

        /// <summary>저장 버튼을 켜거나 끈다(저장 중·저장한 뒤에는 끈다).</summary>
        public void SetSaveEnabled(bool enabled) => CommonPopup.SetButtonEnabled(SaveButton, enabled);

        public void HidePopup()
        {
            if (_popup)
            {
                _popup.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(_popup.gameObject);
                else UnityEngine.Object.DestroyImmediate(_popup.gameObject);
            }
            _popup = null;
            _card = null;
            PopupX = null;
            PhotoFrame = null;
            Preview = null;
            ShareButton = null;
            SaveButton = null;
            if (_window) _window.gameObject.SetActive(false);
        }

        /// <summary>띠의 점을 깜빡이고 번쩍임을 걷고, 화면 크기가 바뀌었으면 자리를 다시 잡는다. 매 프레임 부른다.</summary>
        public void Tick(float deltaTime)
        {
            if (!Visible) return;
            float dt = Mathf.Max(0, deltaTime);
            _time += dt;
            // 점: 1초에 한 번 켜졌다 꺼진다.
            Color dot = _bannerDot.color;
            dot.a = .35f + .65f * (.5f + .5f * Mathf.Cos(_time * Mathf.PI * 2));
            _bannerDot.color = dot;
            if (_flashTime >= 0)
            {
                _flashTime += dt;
                float k = Mathf.Clamp01(_flashTime / FlashLength);
                _flash.color = new Color(1, 1, 1, FlashAlpha * (1 - k) * (1 - k));
                if (k >= 1)
                {
                    _flashTime = -1;
                    _flash.gameObject.SetActive(false);
                }
            }
            if (_toastLeft > 0 && ToastVisible)
            {
                _toastLeft -= dt;
                _toastGroup.alpha = Mathf.Clamp01(_toastLeft / FadeLength);
                if (_toastLeft <= 0) HideToast();
            }
            Relayout(false);
        }

        /// <summary>캔버스 크기와 안전 영역에 맞춰 띠·X·셔터와 팝업의 자리를 잡는다.</summary>
        private void Relayout(bool force)
        {
            Vector2 size = _canvas.rect.size;
            Rect safe = Screen.safeArea;
            if (!force && size == _laidOutCanvas && safe == _laidOutSafe) return;
            _laidOutCanvas = size;
            _laidOutSafe = safe;
            float unit = size.x > 0 ? size.x / DesignWidth : 1;
            float height = size.y / unit;
            _design.localScale = new Vector3(unit, unit, 1);
            _design.anchoredPosition = Vector2.zero;
            _design.sizeDelta = new Vector2(DesignWidth, height);

            // 노치·홈 표시줄을 비킨다. 화면 px을 시안 px로 옮긴다.
            float screenHeight = Mathf.Max(1, Screen.height);
            float top = (screenHeight - safe.yMax) / screenHeight * height;
            float bottom = safe.yMin / screenHeight * height;
            _banner.anchoredPosition = new Vector2(DesignWidth / 2, -(top + BannerTop));
            _close.anchoredPosition = new Vector2(DesignWidth - CloseRight, -(top + BannerTop + BannerHeight / 2));
            _shutter.anchoredPosition = new Vector2(DesignWidth / 2, -(height - bottom - ShutterBottom));
            _toast.localScale = new Vector3(unit, unit, 1);
            _toast.anchoredPosition = new Vector2(0, (bottom + ToastBottom) * unit);

            if (!_card) return;
            // 노치·홈 표시줄 안쪽 높이에 맞추고, 그 가운데에 둔다.
            float safeHeight = (height - top - bottom) * unit;
            float fit = safeHeight > 0 ? safeHeight / (_cardHeight + 2 * ScreenMargin) : unit;
            float scale = Mathf.Min(unit, fit);
            _card.localScale = new Vector3(scale, scale, 1);
            _card.anchoredPosition = new Vector2(0, (bottom - top) * unit / 2);
        }

        /// <summary>알약 그림을 양 끝이 반원인 캡슐(정사각이면 원)로 늘린다.</summary>
        private static void Capsule(Image image, float height)
        {
            image.type = Image.Type.Sliced;
            Sprite pill = WorkbenchUI.PillSprite;
            if (pill && pill.border.x > 0) image.pixelsPerUnitMultiplier = pill.border.x / (height / 2);
        }

        public void Destroy()
        {
            HidePopup();
            if (!_root) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(_root.gameObject);
            else UnityEngine.Object.DestroyImmediate(_root.gameObject);
        }
    }
}
