using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common.Audio
{
    /// <summary>
    /// 이 오브젝트가 켜져 있는 동안 흐를 배경음. 화면(씬·탭)의 뿌리 오브젝트에 붙여 두면, 그 화면이 켜질 때 배경음이 그것으로 바뀐다.
    /// </summary>
    /// <remarks>
    /// 꺼질 때는 기본으로 그대로 둔다. 다음에 켜지는 화면의 SceneMusic이 바꾸기 때문이다. 이 화면을 떠나면 배경음이 없어야 하면
    /// <c>Stop On Disable</c>을 켠다(그때도 다른 화면이 이미 다른 배경음으로 바꿨다면 건드리지 않는다).
    /// </remarks>
    public sealed class SceneMusic : MonoBehaviour
    {
        [Tooltip("이 화면의 배경음. None이면 켜질 때 배경음을 잦아들게 한다.")]
        [SerializeField] private MusicTrack _track;

        [Tooltip("바꿀 때 잦아들고 커지는 시간(초).")]
        [SerializeField, Min(0f)] private float _fade = SoundManager.DefaultMusicFade;

        [Tooltip("꺼질 때 이 배경음을 멈출지.")]
        [SerializeField] private bool _stopOnDisable;

        public MusicTrack Track => _track;

        private void OnEnable() => SoundManager.PlayMusic(_track, _fade);

        private void OnDisable()
        {
            if (_stopOnDisable && SoundManager.CurrentMusic == _track) SoundManager.StopMusic(_fade);
        }
    }
}
