using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common.Audio
{
    /// <summary>사운드 라이브러리의 효과음 한 줄: 이름 하나에 소리 파일과 크기·흔들림을 정한다.</summary>
    [Serializable]
    public sealed class SoundEffectEntry
    {
        // 인스펙터 목록에 "Element 0" 대신 이름이 보이게 하는 칸. 첫 칸이 글이어야 Unity가 제목으로 쓴다.
        [SerializeField, HideInInspector] private string _name;

        [SerializeField] private SoundEffect _id;

        [Tooltip("소리 파일. 여러 개면 부를 때마다 하나를 골라 같은 소리가 단조롭게 반복되지 않게 한다. 비워 두면 부르더라도 소리가 나지 않는다.")]
        [SerializeField] private AudioClip[] _clips = Array.Empty<AudioClip>();

        [Tooltip("이 소리의 크기(0~1). 설정창의 효과음 음량과 곱한다.")]
        [SerializeField, UnityEngine.Range(0f, 1f)] private float _volume = 1f;

        [Tooltip("부를 때마다 높낮이를 1에서 이만큼 위아래로 흔든다. 0이면 늘 같은 높이.")]
        [SerializeField, UnityEngine.Range(0f, .5f)] private float _pitchJitter;

        [Tooltip("같은 소리를 다시 낼 수 있는 가장 짧은 간격(초). 한 프레임에 여러 번 불려도 겹쳐 커지지 않게 한다.")]
        [SerializeField, Min(0f)] private float _minInterval = .05f;

        public SoundEffectEntry(SoundEffect id)
        {
            _id = id;
            RefreshName();
        }

        public SoundEffect Id => _id;
        public IReadOnlyList<AudioClip> Clips => _clips ?? Array.Empty<AudioClip>();
        public float Volume => _volume;
        public float PitchJitter => _pitchJitter;
        public float MinInterval => _minInterval;

        /// <summary>넣은 소리 파일이 하나라도 있는지.</summary>
        public bool HasClip
        {
            get
            {
                foreach (AudioClip clip in Clips)
                    if (clip) return true;
                return false;
            }
        }

        /// <summary>넣은 소리 중 하나를 고른다. 빈 칸은 건너뛴다. 없으면 null.</summary>
        /// <param name="randomIndex">0 이상 count 미만의 수를 돌려주는 함수(count를 받는다).</param>
        public AudioClip PickClip(Func<int, int> randomIndex)
        {
            int count = 0;
            foreach (AudioClip clip in Clips)
                if (clip) count++;
            if (count == 0) return null;
            int pick = count == 1 ? 0 : Mathf.Clamp(randomIndex(count), 0, count - 1);
            foreach (AudioClip clip in Clips)
            {
                if (!clip) continue;
                if (pick-- == 0) return clip;
            }
            return null;
        }

        internal void RefreshName() =>
            _name = Enum.IsDefined(typeof(SoundEffect), _id) ? _id.ToString() : $"(없는 이름 {(int)_id})";
    }
}
