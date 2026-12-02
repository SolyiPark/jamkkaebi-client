using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 화면 위쪽의 프로필 바. 닉네임·연속 일수·프로필 그림을 그리고, 누르면 <see cref="Clicked"/>로 알린다.
    /// 눌렀을 때 무엇을 여는지는 알지 못한다(셸이 계정 창을 잇는다).
    /// </summary>
    public class ProfileBar : MonoBehaviour, IPointerClickHandler
    {
        public ProfileDataSource source;
        public Text nickname;
        public Text streak;
        public Image avatar;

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
            avatar.sprite = data.avatar;
            avatar.color = data.avatar ? Color.white : new Color(0.85f, 0.88f, 0.85f);
        }

        /// <summary>바를 누른 것으로 알린다. 화면의 누르기가 부르고, 테스트도 이것으로 누른다.</summary>
        public void Click() => Clicked?.Invoke();

        void IPointerClickHandler.OnPointerClick(PointerEventData eventData) => Click();
    }
}
