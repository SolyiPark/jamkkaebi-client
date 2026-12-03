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
        // 정성(재화). 서버 값과 잇기 전까지는 씬에 넣어 둔 값을 그린다.
        public int jeongseong = 50;
        public Sprite avatar;
        // 프로필 그림 뒤에 까는 바탕(고른 도깨비의 봉인 매개체 타일). 비어 있으면 프로필 바가 씬에 넣어 둔 바탕을 그린다.
        public Sprite avatarBackdrop;
    }
}
