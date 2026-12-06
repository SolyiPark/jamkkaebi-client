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

        /// <summary>도깨비 그림이 있는지.</summary>
        public bool HasPortrait => Portrait.sprite;

        public AvatarLook(WorkbenchHomeArt.Portrait portrait, Sprite backdrop)
        {
            Portrait = portrait;
            Backdrop = backdrop;
        }
    }
}
