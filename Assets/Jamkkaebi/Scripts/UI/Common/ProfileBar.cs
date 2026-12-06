using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 화면 위쪽의 프로필 바. 프로필 그림(과 그 뒤의 봉인 매개체 바탕)·닉네임·연속 일수·가진 정성을 그리고, 설정 버튼을 누르면 <see cref="Clicked"/>로 알린다.
    /// 눌렀을 때 무엇을 여는지는 알지 못한다(셸이 계정 창을 잇는다. 설정 창이 생기면 그것으로 바꾼다).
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
        /// <summary>정성 칸. 숫자 글자의 부모로, 바탕 알약과 하트 그림이다. 숫자가 없으면 null.</summary>
        public Transform JeongseongSlot => jeongseong ? jeongseong.transform.parent : null;
        public Image avatar;
        [Tooltip("프로필 그림 뒤의 바탕. 프로필 값에 바탕이 없으면 씬에 넣어 둔 그림을 그대로 둔다.")]
        public Image avatarBackdrop;
        [Tooltip("누르면 Clicked로 알리는 버튼. 지금은 설정 톱니바퀴이고 계정 창을 엽니다.")]
        public Button settings;
        [Tooltip("이 바에서 여는 창(계정 창)의 글꼴. 창은 아직 기본 Text로 짓습니다.")]
        public Font panelFont;

        /// <summary>오늘 아직 성공하지 않았을 때 연속 일수 글자의 불투명도에 곱하는 값.</summary>
        public const float PendingAlpha = 0.5f;

        // 씬에 넣어 둔 연속 일수 글자색. 처음 그릴 때 한 번 기억한다.
        private Color _streakColor;
        private bool _streakColorKnown;
        // 씬에 넣어 둔 프로필 그림 바탕. 처음 그릴 때 한 번 기억한다.
        private Sprite _defaultBackdrop;
        private bool _defaultBackdropKnown;

        /// <summary>설정 버튼을 눌렀다.</summary>
        public event Action Clicked;

        private void Awake()
        {
            // 바의 바탕이 레이캐스트 대상이어야 바 아래 탭 화면으로 누르기가 가지 않는다. 씬에서는 꺼져 있을 수 있어 여기서 켠다.
            if (TryGetComponent(out Graphic background)) background.raycastTarget = true;
            if (settings) settings.onClick.AddListener(Click);
        }

        private void OnDestroy()
        {
            if (settings) settings.onClick.RemoveListener(Click);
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
            }
            DisplayJeongseong(data);
            if (avatar)
            {
                avatar.sprite = data.avatar;
                // 그림이 없으면 초상을 감추고 둥근 바탕만 보인다.
                avatar.color = data.avatar ? Color.white : Color.clear;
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
    }
}
