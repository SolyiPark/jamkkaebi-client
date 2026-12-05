using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>계정 창에서 프로필 그림으로 고를 수 있는 것 하나. 기본 그림이거나 깨운 도깨비다.</summary>
    public readonly struct AvatarChoice
    {
        /// <summary>도깨비의 유물 번호(서버의 spiritId). 기본 그림이면 null.</summary>
        public int? SpiritId { get; }

        /// <summary>보일 이름. 없으면 빈 글자.</summary>
        public string Name { get; }

        /// <summary>보일 그림. 도감 카탈로그에 그 도깨비의 그림이 없으면 null이고 이름만 보인다.</summary>
        public Sprite Art { get; }

        /// <exception cref="ArgumentOutOfRangeException">spiritId가 1보다 작은 경우.</exception>
        public AvatarChoice(int? spiritId, string name, Sprite art)
        {
            if (spiritId < 1) throw new ArgumentOutOfRangeException(nameof(spiritId), "유물 번호는 1 이상이어야 합니다.");
            SpiritId = spiritId;
            Name = name ?? string.Empty;
            Art = art;
        }
    }
}
