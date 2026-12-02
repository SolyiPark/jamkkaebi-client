using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    [Serializable]
    public class ProfileData
    {
        public string nickname = "닉네임";
        public int consecutiveDays = 12;
        // 오늘 정화에 성공해 연속 일수의 오늘 몫을 채웠는지. 아니면 프로필 바가 연속 일수를 흐리게 그린다.
        public bool succeededToday = true;
        public Sprite avatar;
    }
}
