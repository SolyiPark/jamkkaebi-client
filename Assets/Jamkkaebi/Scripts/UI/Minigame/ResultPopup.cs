using System;
using System.Globalization;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Minigame
{
    /// <summary>
    /// 한 판이 끝났을 때 띄우는 결과 창. 성공·실패에 따라 패널 그림, 내용, 버튼을 바꾼다.
    /// </summary>
    /// <remarks>
    /// <see cref="UILoader"/>가 프리팹에서 만든다.
    /// - 성공: 결과 수치(손상도 또는 완벽 보너스 안내·보너스 정성) + [다음 단계](다음 페이즈가 있을 때) + [확인]
    /// - 실패: 안내 문구와 떠다니는 위협 아이콘 + [다시 하기](CanRetry일 때만) + [확인]
    /// 버튼을 눌러도 직접 판을 바꾸지 않고 이벤트로 알리기만 한다. 어떻게 처리할지는 받는 쪽이 정한다.
    /// </remarks>
    public class ResultPopup : UIPopup
    {
        [Header("패널")]
        [SerializeField] private Image _panelImage;
        [SerializeField] private Sprite _successPanelSprite;
        [SerializeField] private Sprite _failPanelSprite;

        [Header("결과별 내용")]
        [Tooltip("성공했을 때만 켜는 묶음. 제목, 수치, 정성 그림.")]
        [SerializeField] private GameObject _successContent;
        [Tooltip("실패했을 때만 켜는 묶음. 제목, 안내 문구, 위협 아이콘.")]
        [SerializeField] private GameObject _failContent;
        [Tooltip("성공했을 때만 켜는 연출. 패널 앞 반짝임처럼 패널 밖에 따로 둔 오브젝트.")]
        [SerializeField] private GameObject[] _successEffects = Array.Empty<GameObject>();

        [Header("성공 수치")]
        [SerializeField] private TMP_Text _damageText;
        [SerializeField] private TMP_Text _bonusText;
        [SerializeField] private Color _damageValueColor = new Color32(171, 77, 80, 255);
        [SerializeField] private Color _bonusValueColor = new Color32(205, 139, 0, 255);

        [Header("버튼")]
        [Tooltip("성공했고 다음 페이즈가 있을 때만 보인다.")]
        [SerializeField] private Button _nextButton;
        [Tooltip("실패했을 때만 보인다.")]
        [SerializeField] private Button _retryButton;
        [SerializeField] private Button _exitButton;

        /// <summary>다음 단계를 눌렀을 때.</summary>
        public event Action NextRequested;
        /// <summary>다시 하기를 눌렀을 때.</summary>
        public event Action RetryRequested;
        /// <summary>확인(나가기)을 눌렀을 때.</summary>
        public event Action ExitRequested;

        // 마지막으로 채운 결과가 성공인지. 열 때 소리를 고른다.
        private bool _succeeded;

        /// <summary>결과 창이 열릴 때 낼 소리. 팝업 소리 대신 성공·실패 소리로 연다.</summary>
        public static SoundEffect SoundFor(bool succeeded) =>
            succeeded ? SoundEffect.MinigameClear : SoundEffect.MinigameFail;

        protected override SoundEffect OpenSound => SoundFor(_succeeded);

        private void Awake()
        {
            if (_nextButton != null) _nextButton.onClick.AddListener(OnNextClicked);
            if (_retryButton != null) _retryButton.onClick.AddListener(OnRetryClicked);
            if (_exitButton != null) _exitButton.onClick.AddListener(OnExitClicked);
            // 프리팹의 버튼이라 소리는 여기서 붙인다
            if (_nextButton != null) ButtonSound.Attach(_nextButton);
            if (_retryButton != null) ButtonSound.Attach(_retryButton);
            if (_exitButton != null) ButtonSound.Attach(_exitButton);
        }

        private void OnDestroy()
        {
            if (_nextButton != null) _nextButton.onClick.RemoveListener(OnNextClicked);
            if (_retryButton != null) _retryButton.onClick.RemoveListener(OnRetryClicked);
            if (_exitButton != null) _exitButton.onClick.RemoveListener(OnExitClicked);
        }

        /// <summary>결과를 창에 채운다. 열기 전에 부른다.</summary>
        public void Bind(ResultPopupData data)
        {
            bool succeeded = data.Succeeded;
            _succeeded = succeeded;

            if (_panelImage != null)
            {
                Sprite panel = succeeded ? _successPanelSprite : _failPanelSprite;
                if (panel != null) _panelImage.sprite = panel;
            }
            if (_successContent != null) _successContent.SetActive(succeeded);
            if (_failContent != null) _failContent.SetActive(!succeeded);
            foreach (GameObject effect in _successEffects)
            {
                if (effect != null) effect.SetActive(succeeded);
            }

            // 숫자만 색을 바꾸려고 TMP 리치 텍스트의 <color> 태그를 쓴다
            // 완벽 정화면 손상도 0% 대신 받을 보너스를 알린다. 배율은 서버와 같은 값(PlayReport.PerfectMultiplier)을 쓴다.
            if (_damageText != null)
                _damageText.text = succeeded && data.Perfect
                    ? $"완벽한 정화! 정성 보상 {Colorize($"{PerfectMultiplierText}배", _bonusValueColor)}"
                    : $"손상도 {Colorize($"{data.DamagePercent}%", _damageValueColor)}";
            if (_bonusText != null)
                _bonusText.text = $"보너스 정성 {Colorize($"{data.BonusCount}개", _bonusValueColor)}";

            if (_nextButton != null) _nextButton.gameObject.SetActive(succeeded && data.HasNextPhase);
            if (_retryButton != null) _retryButton.gameObject.SetActive(data.CanRetry && !data.Succeeded);
        }

        private static string PerfectMultiplierText =>
            PlayReport.PerfectMultiplier.ToString("0.##", CultureInfo.InvariantCulture);

        private static string Colorize(string text, Color color) =>
            $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";

        private void OnNextClicked() => NextRequested?.Invoke();
        private void OnRetryClicked() => RetryRequested?.Invoke();
        private void OnExitClicked() => ExitRequested?.Invoke();
    }
}
