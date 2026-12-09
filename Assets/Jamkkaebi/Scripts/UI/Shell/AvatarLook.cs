using Jamkkaebi.Scripts.UI.Workbench;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>계정 창이 동그랗게 잘라 그리는 도깨비 한 마리의 재료. 도깨비 그림(portrait)과 그 뒤에 깔 봉인 매개체의 깨어난 배경이다.</summary>
    public readonly struct AvatarLook
    {
        /// <summary>도깨비 그림과 발 자리. 그림이 없으면 sprite가 null이다.</summary>
        public WorkbenchHomeArt.Portrait Portrait { get; }

        /// <summary>그림 뒤에 깔 봉인 매개체의 미니게임 깨어난 배경. 모르면 null.</summary>
        public Sprite Backdrop { get; }

        /// <summary>
        /// 미리 동그랗게 구운 프로필 그림(<see cref="SettingsPanelArt.AvatarCircle"/>, 프로필 바·계정 창과 같은 그림). 바탕까지 들어 있어
        /// 마스크 없이 칸에 꽉 채워 그린다. 모르면 null이고, 그때는 portrait와 바탕을 마스크로 잘라 그린다.
        /// </summary>
        public Sprite Circle { get; }

        /// <summary>도깨비 그림이 있는지.</summary>
        public bool HasPortrait => Portrait.sprite;

        public AvatarLook(WorkbenchHomeArt.Portrait portrait, Sprite backdrop, Sprite circle = null)
        {
            Portrait = portrait;
            Backdrop = backdrop;
            Circle = circle;
        }

        /// <summary>재료는 그대로 두고 구운 그림만 바꾼 값.</summary>
        public AvatarLook WithCircle(Sprite circle) => new AvatarLook(Portrait, Backdrop, circle);
    }
}
