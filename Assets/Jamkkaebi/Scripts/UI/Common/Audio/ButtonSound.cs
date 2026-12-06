using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Common.Audio
{
    /// <summary>
    /// 버튼을 누를 때 효과음을 낸다. 씬·프리팹의 버튼에는 인스펙터에서 붙이고, 코드로 짓는 버튼에는 <see cref="Attach"/>로 붙인다.
    /// </summary>
    /// <remarks>버튼이 눌리지 않는 상태(interactable이 꺼짐)에서는 onClick이 오지 않으므로 소리도 나지 않는다.</remarks>
    [RequireComponent(typeof(Button))]
    public sealed class ButtonSound : MonoBehaviour
    {
        [Tooltip("누를 때 낼 효과음.")]
        [SerializeField] private SoundEffect _sound = SoundEffect.UiTap;

        private Button _button;

        public SoundEffect Sound
        {
            get => _sound;
            set => _sound = value;
        }

        /// <summary>코드로 지은 버튼에 누르는 소리를 붙인다. 이미 붙어 있으면 소리만 바꾼다.</summary>
        public static ButtonSound Attach(Button button, SoundEffect sound = SoundEffect.UiTap)
        {
            ButtonSound found = button.GetComponent<ButtonSound>();
            if (!found) found = button.gameObject.AddComponent<ButtonSound>();
            found._sound = sound;
            return found;
        }

        private void Awake()
        {
            _button = GetComponent<Button>();
            _button.onClick.AddListener(PlaySound);
        }

        private void OnDestroy()
        {
            if (_button) _button.onClick.RemoveListener(PlaySound);
        }

        private void PlaySound() => SoundManager.Play(_sound);
    }
}
