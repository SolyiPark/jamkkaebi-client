using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>건물 상세 화면의 "함께 지내는 도깨비" 한 줄. 그 건물의 시대에 속한 유물과 그 유물의 도깨비다.</summary>
    public sealed class BuildingResident
    {
        /// <summary>서버 relicId. 유물 고정 정보에서 찾지 못했으면 0.</summary>
        public int RelicId { get; }

        /// <summary>도깨비 이름. 주인이 지어 준 이름을 알면 그것, 모르면 도감의 기본 이름.</summary>
        public string SpiritName { get; }

        /// <summary>연결된 유물의 이름.</summary>
        public string RelicName { get; }

        /// <summary>도깨비 그림. 도감에 없으면 null이고 화면은 색 판으로 대신한다.</summary>
        public Sprite Face { get; }

        /// <summary>유물 그림. 도감에 없으면 null.</summary>
        public Sprite RelicImage { get; }

        /// <summary>그림이 없을 때 대신 칠할 색.</summary>
        public Color Accent { get; }

        /// <exception cref="ArgumentException">도깨비 이름이나 유물 이름이 빈 경우.</exception>
        public BuildingResident(int relicId, string spiritName, string relicName, Sprite face, Sprite relicImage, Color accent)
        {
            if (string.IsNullOrWhiteSpace(spiritName)) throw new ArgumentException("도깨비 이름이 필요합니다.", nameof(spiritName));
            if (string.IsNullOrWhiteSpace(relicName)) throw new ArgumentException("유물 이름이 필요합니다.", nameof(relicName));
            RelicId = relicId; SpiritName = spiritName; RelicName = relicName;
            Face = face; RelicImage = relicImage; Accent = accent;
        }
    }

    /// <summary>
    /// 건물 상세 화면에 그릴 값: 이름, 시대, 획득일, 이야기, 함께 지내는 도깨비와 그 유물, 배치·회전 버튼을 보일지.
    /// 레벨과 전시 여부는 담지 않는다.
    /// </summary>
    public sealed class BuildingDetailData
    {
        /// <summary>값을 모를 때 보이는 글자.</summary>
        public const string Unknown = "–";

        /// <summary>서버의 답을 기다리는 동안 보이는 글자.</summary>
        public const string Waiting = "…";

        public int BuildingId { get; }
        public string Name { get; }

        /// <summary>시대 한 줄. 예: "삼국 · 기원전 57 ~ 935". 모르면 <see cref="Unknown"/>.</summary>
        public string EraLine { get; }

        /// <summary>획득일 한 줄. 예: "획득일 2026.12.04".</summary>
        public string AcquiredLine { get; }

        /// <summary>건물 이야기. 없으면 빈 글.</summary>
        public string Story { get; }

        public IReadOnlyList<BuildingResident> Residents { get; }

        /// <summary>배치(자리 옮기기)와 회전(좌우 뒤집기) 버튼을 보이는지. 배치를 고칠 수 없는 화면이면 false.</summary>
        public bool CanEdit { get; }

        /// <exception cref="ArgumentOutOfRangeException">buildingId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentException">이름·시대 줄·획득일 줄이 빈 경우.</exception>
        /// <exception cref="ArgumentNullException">residents가 null인 경우.</exception>
        public BuildingDetailData(int buildingId, string name, string eraLine, string acquiredLine, string story,
            IEnumerable<BuildingResident> residents, bool canEdit)
        {
            if (buildingId <= 0) throw new ArgumentOutOfRangeException(nameof(buildingId), "buildingId는 1부터 시작합니다.");
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("이름이 필요합니다.", nameof(name));
            if (string.IsNullOrEmpty(eraLine)) throw new ArgumentException("시대 줄이 필요합니다.", nameof(eraLine));
            if (string.IsNullOrEmpty(acquiredLine)) throw new ArgumentException("획득일 줄이 필요합니다.", nameof(acquiredLine));
            if (residents == null) throw new ArgumentNullException(nameof(residents));
            BuildingId = buildingId; Name = name; EraLine = eraLine; AcquiredLine = acquiredLine;
            Story = story ?? "";
            Residents = new List<BuildingResident>(residents).AsReadOnly();
            CanEdit = canEdit;
        }
    }
}
