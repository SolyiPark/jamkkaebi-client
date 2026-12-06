using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common.Audio
{
    /// <summary>사운드 라이브러리의 배경음 한 줄: 이름 하나에 소리 파일과 크기를 정한다. 배경음은 늘 되풀이한다.</summary>
    [Serializable]
    public sealed class MusicEntry
    {
        // 인스펙터 목록에 "Element 0" 대신 이름이 보이게 하는 칸. 첫 칸이 글이어야 Unity가 제목으로 쓴다.
        [SerializeField, HideInInspector] private string _name;

        [SerializeField] private MusicTrack _id;

        [Tooltip("소리 파일. 비워 두면 이 배경음을 부를 때 흐르던 배경음만 잦아든다.")]
        [SerializeField] private AudioClip _clip;

        [Tooltip("이 배경음의 크기(0~1). 설정창의 배경음 음량과 곱한다.")]
        [SerializeField, UnityEngine.Range(0f, 1f)] private float _volume = 1f;

        public MusicEntry(MusicTrack id)
        {
            _id = id;
            RefreshName();
        }

        public MusicTrack Id => _id;
        public AudioClip Clip => _clip;
        public float Volume => _volume;

        internal void RefreshName() =>
            _name = Enum.IsDefined(typeof(MusicTrack), _id) ? _id.ToString() : $"(없는 이름 {(int)_id})";
    }
}
