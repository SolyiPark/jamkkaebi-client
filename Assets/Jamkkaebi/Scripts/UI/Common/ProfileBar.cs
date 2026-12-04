using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 화면 위쪽의 프로필 바. 닉네임·연속 일수·프로필 그림·가진 정성을 그리고, 누르면 <see cref="Clicked"/>로 알린다.
    /// 눌렀을 때 무엇을 여는지는 알지 못한다(셸이 계정 창을 잇는다).
    /// </summary>
    /// <remarks>
    /// 연속 일수는 오늘 정화에 성공했으면 씬에 넣어 둔 글자색 그대로, 아직이면 흐리게 그린다.
    /// 임시 표시다. 화면 기획이 정해지면 바꾼다.
    /// 가진 정성은 연속 일수와 같은 줄의 오른쪽에 그린다. 씬에 글자가 없으면(<see cref="Jeongseong"/>) 연속 일수 글자를 본떠 만들고,
    /// 값을 모르면 그 글자를 끈다.
    /// </remarks>
    public class ProfileBar : MonoBehaviour, IPointerClickHandler
    {
        public ProfileDataSource source;
        public Text nickname;
        public Text streak;
        public Image avatar;
        /// <summary>가진 정성 글자. 씬에서 비워 두면 처음 그릴 때 연속 일수 글자를 본떠 만든다.</summary>
        public Text Jeongseong;

        /// <summary>오늘 아직 성공하지 않았을 때 연속 일수 글자의 불투명도에 곱하는 값.</summary>
        public const float PendingAlpha = 0.5f;

        // 씬에 넣어 둔 연속 일수 글자색. 처음 그릴 때 한 번 기억한다.
        private Color _streakColor;
        private bool _streakColorKnown;

        /// <summary>바를 눌렀다.</summary>
        public event Action Clicked;

        private void Awake()
        {
            // 누르기를 받으려면 바의 바탕이 레이캐스트 대상이어야 한다. 씬에서는 꺼져 있어 여기서 켠다.
            // 바는 탭 화면(미러)과 겹치지 않는 자리에 있어 탭 화면의 입력을 가로채지 않는다.
            if (TryGetComponent(out Graphic background)) background.raycastTarget = true;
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
            nickname.text = data.nickname;
            streak.text = $"연속 {Mathf.Max(0, data.consecutiveDays)}일";
            if (!_streakColorKnown)
            {
                _streakColor = streak.color;
                _streakColorKnown = true;
            }
            Color color = _streakColor;
            if (!data.succeededToday) color.a *= PendingAlpha;
            streak.color = color;
            DisplayJeongseong(data);
            avatar.sprite = data.avatar;
            avatar.color = data.avatar ? Color.white : new Color(0.85f, 0.88f, 0.85f);
        }

        private void DisplayJeongseong(ProfileData data)
        {
            if (!data.JeongseongKnown)
            {
                if (Jeongseong) Jeongseong.gameObject.SetActive(false);
                return;
            }

            if (!Jeongseong) Jeongseong = CreateJeongseong();
            Jeongseong.text = FormatJeongseong(data.Jeongseong);
            Jeongseong.gameObject.SetActive(true);
        }

        /// <summary>가진 정성을 프로필 바의 글자로 바꾼다(세 자리마다 쉼표).</summary>
        public static string FormatJeongseong(int amount) =>
            "정성 " + Mathf.Max(0, amount).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        // 연속 일수 글자와 같은 자리·글꼴로 만들고 오른쪽에 붙인다. 색은 닉네임 것을 쓴다(연속 일수는 오늘 성공 여부로 흐려진다).
        private Text CreateJeongseong()
        {
            Text created = Instantiate(streak, streak.transform.parent);
            created.name = "Jeongseong";
            created.alignment = TextAnchor.MiddleRight;
            created.color = nickname.color;
            created.raycastTarget = false;
            return created;
        }

        /// <summary>바를 누른 것으로 알린다. 화면의 누르기가 부르고, 테스트도 이것으로 누른다.</summary>
        public void Click() => Clicked?.Invoke();

        void IPointerClickHandler.OnPointerClick(PointerEventData eventData) => Click();
    }
}
