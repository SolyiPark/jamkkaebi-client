using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Relic;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 도깨비 상세 화면에 그릴 값. 화면은 교감 전용이라 이름·시대·선명도, 작업대와 같은 친밀도 게이지와 남은 시간 줄, 버튼 구성만 담는다.
    /// 자세한 관리(정화)는 작업대 상세가, 도깨비·유물 정보는 도감이 맡는다.
    /// </summary>
    public sealed class DokkaebiDetailData
    {
        /// <summary>값을 모를 때 0 대신 보이는 글자.</summary>
        public const string Unknown = "–";

        public int RelicId { get; }
        public string Name { get; }

        /// <summary>시대 번호(삼국·고려·조선 = 0·1·2). 이름 외곽선 색을 고른다. 모르면 -1.</summary>
        public int Era { get; }

        /// <summary>선명도. 상세 조회가 아직 오지 않았거나 실패했으면 null.</summary>
        public Clarity? Clarity { get; }

        /// <summary>선명도 칩에 쓸 글자. 모르면 <see cref="Unknown"/>.</summary>
        public string ClarityLabel { get; }

        /// <summary>친밀도 게이지(작업대 정령 상세와 같은 값). 모르면 null.</summary>
        public IntimacyGauge? Intimacy { get; }

        /// <summary>선명도가 한 단계 떨어지는 때(UTC). 화면이 작업대처럼 남은 시간을 센다. 재봉인이거나 모르면 null.</summary>
        public DateTime? ClarityChangesAt { get; }

        /// <summary>안부 묻기 버튼을 보이는지. 재봉인이면 숨긴다.</summary>
        public bool ShowAskStatus { get; }

        /// <summary>이야기 듣기 버튼을 보이는지. 재봉인이면 숨긴다.</summary>
        public bool ShowListenStory { get; }

        /// <summary>작업대로 가는 버튼을 강조하는지. 흐려짐·재봉인이면 강조한다.</summary>
        public bool EmphasizeWorkbench { get; }

        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작거나 시대 번호가 -1~2가 아닌 경우.</exception>
        /// <exception cref="ArgumentException">이름·칩 글자가 비었거나 선명도가 정의되지 않은 값인 경우.</exception>
        public DokkaebiDetailData(int relicId, string name, int era, Clarity? clarity, string clarityLabel, IntimacyGauge? intimacy,
            DateTime? clarityChangesAt, bool showAskStatus, bool showListenStory, bool emphasizeWorkbench)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("이름이 필요합니다.", nameof(name));
            if (era < -1 || era > 2) throw new ArgumentOutOfRangeException(nameof(era), "시대 번호는 -1~2입니다.");
            if (clarity.HasValue && !Enum.IsDefined(typeof(Clarity), clarity.Value))
                throw new ArgumentException($"선명도 {clarity}는 정의되지 않았습니다.", nameof(clarity));
            if (string.IsNullOrEmpty(clarityLabel)) throw new ArgumentException("선명도 글자가 필요합니다.", nameof(clarityLabel));

            RelicId = relicId;
            Name = name;
            Era = era;
            Clarity = clarity;
            ClarityLabel = clarityLabel;
            Intimacy = intimacy;
            ClarityChangesAt = clarityChangesAt;
            ShowAskStatus = showAskStatus;
            ShowListenStory = showListenStory;
            EmphasizeWorkbench = emphasizeWorkbench;
        }
    }
}
