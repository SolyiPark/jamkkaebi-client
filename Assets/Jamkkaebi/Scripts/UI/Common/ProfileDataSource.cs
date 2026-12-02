using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    // 프로필 바가 그릴 값을 낸다. 씬에 넣어 둔 값이 기본이고, 서버 모드에서는 셸(SharedRecords)이 지금 계정의 값으로 SetProfile을 부른다.
    public class ProfileDataSource : MonoBehaviour
    {
        [SerializeField] private ProfileData profile = new ProfileData();
        public ProfileData Current => profile;
        public event Action<ProfileData> Changed;
        public void SetProfile(ProfileData value)
        {
            profile = value ?? new ProfileData();
            Changed?.Invoke(profile);
        }
        private void OnValidate() { if (Application.isPlaying) Changed?.Invoke(profile); }
    }
}
