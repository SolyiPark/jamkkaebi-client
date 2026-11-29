using System;
using Jamkkaebi.Scripts.Gameplay.Data;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 도깨비 상세 화면에 그릴 값. 화면은 교감 전용이라 이름·선명도·수치 요약 한 줄과 버튼 구성만 담는다.
    /// 자세한 수치와 관리(정화)는 작업대 상세가, 도깨비·유물 정보는 도감이 맡는다.
    /// </summary>
    public sealed class DokkaebiDetailData
    {
        /// <summary>값을 모를 때 0 대신 보이는 글자.</summary>
        public const string Unknown = "–";

        public int RelicId { get; }
        public string Name { get; }

        /// <summary>선명도. 상세 조회가 아직 오지 않았거나 실패했으면 null.</summary>
        public Clarity? Clarity { get; }

        /// <summary>선명도 배지에 쓸 글자. 모르면 <see cref="Unknown"/>.</summary>
        public string ClarityLabel { get; }

        /// <summary>친밀도 단계·관리 횟수·마지막 관리 경과일을 한 줄로 적은 글.</summary>
        public string Summary { get; }

        /// <summary>안부 묻기 버튼을 보이는지. 재봉인이면 숨긴다.</summary>
        public bool ShowAskStatus { get; }

        /// <summary>이야기 듣기 버튼을 보이는지. 재봉인이면 숨긴다.</summary>
        public bool ShowListenStory { get; }

        /// <summary>작업대 상세로 버튼을 강조하는지. 흐려짐·재봉인이면 강조한다.</summary>
        public bool EmphasizeWorkbench { get; }

        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentException">이름·배지·요약이 비었거나 선명도가 정의되지 않은 값인 경우.</exception>
        public DokkaebiDetailData(int relicId, string name, Clarity? clarity, string clarityLabel, string summary,
            bool showAskStatus, bool showListenStory, bool emphasizeWorkbench)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("이름이 필요합니다.", nameof(name));
            if (clarity.HasValue && !Enum.IsDefined(typeof(Clarity), clarity.Value))
                throw new ArgumentException($"선명도 {clarity}는 정의되지 않았습니다.", nameof(clarity));
            if (string.IsNullOrEmpty(clarityLabel)) throw new ArgumentException("선명도 글자가 필요합니다.", nameof(clarityLabel));
            if (string.IsNullOrEmpty(summary)) throw new ArgumentException("수치 요약이 필요합니다.", nameof(summary));

            RelicId = relicId;
            Name = name;
            Clarity = clarity;
            ClarityLabel = clarityLabel;
            Summary = summary;
            ShowAskStatus = showAskStatus;
            ShowListenStory = showListenStory;
            EmphasizeWorkbench = emphasizeWorkbench;
        }
    }
}
