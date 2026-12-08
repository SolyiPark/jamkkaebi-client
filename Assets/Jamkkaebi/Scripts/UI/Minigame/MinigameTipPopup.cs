using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Tutorial;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Minigame
{
    /// <summary>
    /// 미니게임 위에 튜토리얼 팁 한 줄을 띄우는 창. 화면 어디를 눌러도 닫힌다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>셸의 튜토리얼 말풍선(<see cref="TutorialSpotlight"/>)과 같은 모습이다. 흰 둥근 네모에 세종학당체, 아래에 "화면을 터치하세요".</item>
    /// <item>프리팹은 에디터 메뉴 Jamkkaebi/Minigame/Setup Tip Popup이 만들어 PopupRoot(<see cref="UILoader"/>)에 등록한다.</item>
    /// <item>팁이 뜨자마자 보드를 누르던 손가락에 닫히지 않도록 <see cref="CloseDelay"/> 동안은 누르기를 받지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class MinigameTipPopup : UIPopup
    {
        /// <summary>창이 뜬 뒤 누르기를 받기 시작하기까지의 시간(초).</summary>
        public const float CloseDelay = .4f;

        [Tooltip("말풍선(흰 둥근 네모). 그림이 비어 있으면 작업대의 둥근 그림을 쓴다.")]
        [SerializeField] private Image _bubble;
        [SerializeField] private TMP_Text _message;
        [Tooltip("말풍선 아래의 넘어가기 안내.")]
        [SerializeField] private TMP_Text _hint;
        [Tooltip("화면 전체를 덮는 어두운 막의 버튼. 누르면 닫힌다.")]
        [SerializeField] private Button _closeButton;

        private float _openedAt;

        /// <summary>지금 띄운 글.</summary>
        public string Message => _message ? _message.text : null;

        /// <summary>누르면 닫히는지(뜬 직후가 아닌지).</summary>
        public bool AcceptsClose => IsOpen && Time.unscaledTime - _openedAt >= CloseDelay;

        private void Awake()
        {
            if (_closeButton) _closeButton.onClick.AddListener(OnCloseClicked);
            if (_bubble && !_bubble.sprite)
            {
                _bubble.sprite = WorkbenchUI.PillSprite;
                _bubble.type = Image.Type.Sliced;
                _bubble.pixelsPerUnitMultiplier = WorkbenchUI.PillRadius / TutorialSpotlight.BubbleRadius;
            }
            if (_hint) _hint.text = TutorialSpotlight.ContinueHint;
        }

        private void OnDestroy()
        {
            if (_closeButton) _closeButton.onClick.RemoveListener(OnCloseClicked);
        }

        /// <summary>글을 넣고 창을 연다. 이미 열려 있으면 글만 바꾼다.</summary>
        public void Show(string message)
        {
            if (_message) _message.text = message ?? string.Empty;
            Layout();
            _openedAt = Time.unscaledTime;
            Open();
        }

        private void OnCloseClicked()
        {
            if (AcceptsClose) Close();
        }

        /// <summary>글 높이에 맞춰 말풍선 높이를 정하고, 안내를 말풍선 아래에 둔다.</summary>
        private void Layout()
        {
            if (!_bubble || !_message) return;
            RectTransform bubble = _bubble.rectTransform;
            float width = bubble.sizeDelta.x;
            float inner = width - TutorialSpotlight.BubblePadding * 2;
            float textHeight = _message.GetPreferredValues(_message.text, inner, 0).y;
            float height = Mathf.Max(textHeight + TutorialSpotlight.BubblePadding * 2, TutorialSpotlight.BubblePadding * 3);
            bubble.sizeDelta = new Vector2(width, height);
            if (!_hint) return;
            RectTransform hint = _hint.rectTransform;
            // 말풍선의 아래 끝에서 HintGap만큼 내려 안내의 위 끝을 둔다.
            float bubbleBottom = bubble.anchoredPosition.y - height * bubble.pivot.y;
            hint.anchoredPosition = new Vector2(hint.anchoredPosition.x,
                bubbleBottom - TutorialSpotlight.HintGap - hint.sizeDelta.y * (1 - hint.pivot.y));
        }
    }
}
