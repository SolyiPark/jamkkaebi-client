using System;
using Jamkkaebi.Scripts.UI.Common.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 화면 위쪽의 프로필 바. 프로필 그림(과 그 뒤의 봉인 매개체 바탕)·닉네임·연속 일수·가진 정성을 그리고,
    /// 설정 버튼을 누르면 <see cref="Clicked"/>로, 프로필 그림을 누르면 <see cref="ProfileClicked"/>로 알린다.
    /// 눌렀을 때 무엇을 여는지는 알지 못한다(셸이 설정 버튼에 설정창, 프로필 그림에 계정 창을 잇는다).
    /// </summary>
    /// <remarks>
    /// 바는 탭 화면 위에 겹쳐 그릴 수 있다. 바의 바탕이 누르기를 받아 바 아래의 탭 화면으로 입력이 가지 않는다.
    /// 연속 일수는 오늘 정화에 성공했으면 씬에 넣어 둔 글자색 그대로, 아직이면 흐리게 그린다.
    /// 가진 정성은 씬의 정성 칸(<see cref="jeongseong"/>)에 숫자만 그린다. 값을 모르면(프로필을 아직 받지 못함) 그 글자를 끈다. 모의 모드는 셸이 모의 백엔드의 잔액을 넣는다.
    /// </remarks>
    public class ProfileBar : MonoBehaviour
    {
        public ProfileDataSource source;
        public TMP_Text nickname;
        public TMP_Text streak;
        public TMP_Text jeongseong;
        public Image avatar;
        [Tooltip("프로필 그림 뒤의 바탕. 프로필 값에 바탕이 없으면 씬에 넣어 둔 그림을 그대로 둔다.")]
        public Image avatarBackdrop;
        [Tooltip("누르면 Clicked로 알리는 설정 톱니바퀴 버튼. 셸이 설정창을 잇습니다.")]
        public Button settings;
        [Tooltip("예전 계정 창(기본 Text)의 글꼴. 계정 창은 이제 공용 팝업(TMP)으로 지어 쓰지 않습니다.")]
        public Font panelFont;

        /// <summary>오늘 아직 성공하지 않았을 때 연속 일수 글자의 불투명도에 곱하는 값.</summary>
        public const float PendingAlpha = 0.5f;

        /// <summary>닉네임이 길 때 줄일 수 있는 가장 작은 글자 크기. 가장 긴 닉네임(10자)도 말줄임 없이 들어간다.</summary>
        public const float NicknameMinSize = 28;

        // 연속 일수 칸의 레이아웃. 칸의 최소 너비를 지금 숫자의 너비로 맞춰 닉네임에 자리를 남긴다.
        private LayoutElement _streakLayout;
        // 씬에 넣어 둔 연속 일수 글자색. 처음 그릴 때 한 번 기억한다.
        private Color _streakColor;
        private bool _streakColorKnown;
        // 씬에 넣어 둔 프로필 그림 바탕. 처음 그릴 때 한 번 기억한다.
        private Sprite _defaultBackdrop;
        private bool _defaultBackdropKnown;
        // 씬에 넣어 둔 프로필 그림의 자리. 동그랗게 구운 그림(ProfileData.AvatarIsCircle)이 아니면 이 자리로 되돌린다. 처음 놓을 때 한 번 기억한다.
        private bool _avatarRectKnown;
        private Vector2 _avatarAnchorMin, _avatarAnchorMax, _avatarPivot, _avatarPosition, _avatarSize;
        private bool _avatarPreserveAspect;

        /// <summary>설정 버튼을 눌렀다.</summary>
        public event Action Clicked;

        /// <summary>프로필 그림을 눌렀다.</summary>
        public event Action ProfileClicked;

        /// <summary>프로필 그림 위에 놓은 투명한 버튼. 프로필 그림이 없으면 null.</summary>
        public Button ProfileButton { get; private set; }

        private void Awake()
        {
            // 바의 바탕이 레이캐스트 대상이어야 바 아래 탭 화면으로 누르기가 가지 않는다. 씬에서는 꺼져 있을 수 있어 여기서 켠다.
            if (TryGetComponent(out Graphic background)) background.raycastTarget = true;
            if (settings)
            {
                settings.onClick.AddListener(Click);
                ButtonSound.Attach(settings);
            }
            ProfileButton = BuildProfileButton();
            // 닉네임 줄은 닉네임·불꽃·연속 일수를 한 줄에 잇는다. 닉네임이 길면 말줄임 대신 글자를 줄여 다 보인다.
            if (nickname)
            {
                nickname.fontSizeMax = nickname.fontSize;
                nickname.fontSizeMin = Mathf.Min(NicknameMinSize, nickname.fontSize);
                nickname.enableAutoSizing = true;
            }
            if (streak) streak.TryGetComponent(out _streakLayout);
        }

        private void OnDestroy()
        {
            if (settings) settings.onClick.RemoveListener(Click);
            if (ProfileButton) ProfileButton.onClick.RemoveListener(ClickProfile);
        }

        /// <summary>
        /// 프로필 그림을 누를 투명한 버튼을 놓는다. 그림은 원 모양 마스크 안에 있고 그 위로 둥근 테가 덮여 있어,
        /// 그림 자체에 버튼을 붙이면 테에 가려 눌리지 않는다. 그래서 마스크(그림의 부모)의 형제로 맨 위에 두고,
        /// 마스크의 앵커·피벗·자리·크기를 그대로 따라 화면 비율이 바뀌어도 그림 자리만 덮게 한다.
        /// </summary>
        private Button BuildProfileButton()
        {
            if (!avatar) return null;
            // 그림의 부모가 바 자신이면(마스크 없이 바로 놓은 경우) 바 전체가 아니라 그림 자리만 덮는다.
            RectTransform frame = avatar.transform.parent is RectTransform parent && parent != transform
                ? parent : avatar.rectTransform;
            Transform holder = frame.parent ? frame.parent : transform;
            RectTransform hit = UIFactory.Rect("Profile Button", holder, frame.anchorMin, frame.anchorMax);
            hit.pivot = frame.pivot;
            hit.anchoredPosition = frame.anchoredPosition;
            hit.sizeDelta = frame.sizeDelta;
            hit.localRotation = frame.localRotation;
            hit.localScale = frame.localScale;
            hit.SetAsLastSibling();
            Image image = hit.gameObject.AddComponent<Image>();
            image.color = Color.clear;
            image.raycastTarget = true;
            Button button = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(ClickProfile);
            ButtonSound.Attach(button);
            return button;
        }

        private void OnEnable()
        {
            if (!source) return;
            source.Changed += Display;
            Display(source.Current);
        }
        private void OnDisable()
        {
            if (source) source.Changed -= Display;
        }
        public void Display(ProfileData data)
        {
            if (nickname) nickname.text = data.nickname;
            if (streak)
            {
                streak.text = Mathf.Max(0, data.consecutiveDays).ToString();
                if (!_streakColorKnown)
                {
                    _streakColor = streak.color;
                    _streakColorKnown = true;
                }
                Color color = _streakColor;
                if (!data.succeededToday) color.a *= PendingAlpha;
                streak.color = color;
                // 연속 일수가 닉네임 때문에 줄지 않게 하되, 지금 숫자보다 넓게 잡아 닉네임 자리를 빼앗지 않는다.
                if (_streakLayout) _streakLayout.minWidth = Mathf.Ceil(streak.GetPreferredValues(streak.text).x);
            }
            DisplayJeongseong(data);
            if (avatar)
            {
                avatar.sprite = data.avatar;
                // 그림이 없으면 초상을 감추고 둥근 바탕만 보인다.
                avatar.color = data.avatar ? Color.white : Color.clear;
                PlaceAvatar(data.avatar && data.AvatarIsCircle);
            }
            if (avatarBackdrop)
            {
                if (!_defaultBackdropKnown)
                {
                    _defaultBackdrop = avatarBackdrop.sprite;
                    _defaultBackdropKnown = true;
                }
                avatarBackdrop.sprite = data.avatarBackdrop ? data.avatarBackdrop : _defaultBackdrop;
            }
        }

        /// <summary>
        /// 프로필 그림을 둥근 칸에 놓는다. 미리 동그랗게 구운 그림(<paramref name="circle"/>)이면 칸(그림의 부모)을 꽉 채우고,
        /// 칸의 마스크를 꺼 그림의 부드러운 가장자리를 그대로 보이며, 씬의 바탕은 감춘다(그림에 바탕이 들어 있다).
        /// 아니면 씬에 넣어 둔 자리·마스크·바탕으로 되돌린다.
        /// </summary>
        private void PlaceAvatar(bool circle)
        {
            RectTransform rect = avatar.rectTransform;
            if (!_avatarRectKnown)
            {
                _avatarAnchorMin = rect.anchorMin;
                _avatarAnchorMax = rect.anchorMax;
                _avatarPivot = rect.pivot;
                _avatarPosition = rect.anchoredPosition;
                _avatarSize = rect.sizeDelta;
                _avatarPreserveAspect = avatar.preserveAspect;
                _avatarRectKnown = true;
            }
            Mask mask = rect.parent && rect.parent != transform ? rect.parent.GetComponent<Mask>() : null;
            if (mask) mask.enabled = !circle;
            if (avatarBackdrop) avatarBackdrop.enabled = !circle;
            if (circle && rect.parent != transform)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(.5f, .5f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                avatar.preserveAspect = true;
                return;
            }
            rect.anchorMin = _avatarAnchorMin;
            rect.anchorMax = _avatarAnchorMax;
            rect.pivot = _avatarPivot;
            rect.anchoredPosition = _avatarPosition;
            rect.sizeDelta = _avatarSize;
            avatar.preserveAspect = _avatarPreserveAspect;
        }

        // 모르는 잔액은 그리지 않는다. 앞 계정의 값을 남기지 않도록 글자를 끈다.
        private void DisplayJeongseong(ProfileData data)
        {
            if (!jeongseong) return;
            jeongseong.gameObject.SetActive(data.JeongseongKnown);
            if (data.JeongseongKnown) jeongseong.text = FormatJeongseong(data.Jeongseong);
        }

        /// <summary>
        /// 가진 정성을 프로필 바의 숫자로 바꾼다. 칸 옆에 정성 아이콘이 있어 "정성"은 붙이지 않는다. 음수는 0으로 그린다.
        /// <list type="bullet">
        /// <item>네 자리까지는 그대로 쓴다(세 자리마다 쉼표). 예: 50, 9,999.</item>
        /// <item>다섯 자리부터는 천 단위 k로 줄인다. 10만 미만은 소수 한 자리, 그 위는 정수. 예: 10k, 12.3k, 100k, 1,234k.</item>
        /// </list>
        /// 줄일 때는 내림한다. 반올림하면 실제보다 많아 보여, 가진 줄 알았던 정성이 모자랄 수 있다.
        /// </summary>
        public static string FormatJeongseong(int amount)
        {
            var invariant = System.Globalization.CultureInfo.InvariantCulture;
            amount = Mathf.Max(0, amount);
            if (amount < 10000) return amount.ToString("N0", invariant);
            int thousands = amount / 1000;
            if (amount >= 100000) return thousands.ToString("N0", invariant) + "k";
            int tenth = amount / 100 % 10;
            return tenth == 0 ? $"{thousands}k" : $"{thousands}.{tenth}k";
        }

        /// <summary>설정 버튼을 누른 것으로 알린다. 버튼이 부르고, 테스트도 이것으로 누른다.</summary>
        public void Click() => Clicked?.Invoke();

        /// <summary>프로필 그림을 누른 것으로 알린다. 버튼이 부르고, 테스트도 이것으로 누른다.</summary>
        public void ClickProfile() => ProfileClicked?.Invoke();
    }
}
