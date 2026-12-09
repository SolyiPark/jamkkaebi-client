using System;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.Gameplay.Relic;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>3단계 진행 표시 한 칸의 상태.</summary>
    public enum PhaseStepState
    {
        Done = 0,    // 체크 표시
        Current = 1, // 이번에 할 페이즈
        Locked = 2   // 자물쇠
    }

    /// <summary>3단계 진행 표시 한 칸.</summary>
    public readonly struct PhaseStep
    {
        public Phase Phase { get; }
        public string Name { get; }
        public PhaseStepState State { get; }

        public PhaseStep(Phase phase, PhaseStepState state)
        {
            Phase = phase;
            Name = WorkbenchText.PhaseName(phase);
            State = state;
        }
    }

    /// <summary>정령 상세의 선명도 단계 한 칸(재봉인 → 흐려짐 → 선명). 지금 선명도가 현재, 그 아래는 완료, 위는 잠김.</summary>
    public readonly struct ClarityStep
    {
        public Clarity Clarity { get; }
        public string Name { get; }
        public PhaseStepState State { get; }

        public ClarityStep(Clarity clarity, PhaseStepState state)
        {
            Clarity = clarity;
            Name = WorkbenchText.ClarityName(clarity);
            State = state;
        }
    }

    /// <summary>홈 상단의 진행 중 유물 한 칸.</summary>
    public sealed class SlotCardData
    {
        public int RelicId { get; }
        public RevealLevel RevealLevel { get; }

        /// <summary>카드에 보일 이름. 기억 회복 전에는 별칭, 뒤에는 실제 이름.</summary>
        public string Title { get; }

        public string EraName { get; }
        public Phase NextPhase { get; }
        public bool IsKnown { get; }

        public SlotCardData(int relicId, RevealLevel revealLevel, string title, string eraName, Phase nextPhase, bool isKnown)
        {
            RelicId = relicId;
            RevealLevel = revealLevel;
            Title = title;
            EraName = eraName;
            NextPhase = nextPhase;
            IsKnown = isKnown;
        }
    }

    /// <summary>홈 하단 정령 목록의 카드 한 장.</summary>
    public sealed class SpiritCardData
    {
        public int RelicId { get; }
        public string SpiritName { get; }
        public string RelicName { get; }
        public Clarity Clarity { get; }
        public string ClarityName { get; }

        /// <summary>시대 이름(삼국·고려·조선). 카드 아래 띠의 색을 고른다. 모르면 <see cref="WorkbenchText.UnknownEra"/>.</summary>
        public string EraName { get; }

        /// <summary>봉인 매개체. 카드 바탕 그림을 고른다. 모르면 null.</summary>
        public SealMedium? SealMedium { get; }

        public SpiritCardData(int relicId, string spiritName, string relicName, Clarity clarity, string eraName = null,
            SealMedium? sealMedium = null)
        {
            RelicId = relicId;
            SpiritName = spiritName;
            RelicName = relicName;
            Clarity = clarity;
            ClarityName = WorkbenchText.ClarityName(clarity);
            EraName = eraName ?? WorkbenchText.UnknownEra;
            SealMedium = sealMedium;
        }
    }

    /// <summary>작업대 홈 화면.</summary>
    public sealed class WorkbenchHomeData
    {
        public IReadOnlyList<SlotCardData> Slots { get; }
        public IReadOnlyList<SpiritCardData> Spirits { get; }

        /// <summary>"신규 미확인 유물 등록" 버튼을 보일지(빈 슬롯이 있을 때만).</summary>
        public bool CanRegister { get; }

        public string Guide { get; }
        public int LockedCount { get; }

        /// <summary>작업대 슬롯 수. 진행 중 유물이 없는 칸은 빈 슬롯으로 그린다. 진행 중 유물 수보다 작지 않다.</summary>
        public int Capacity { get; }

        /// <summary>건물 탭의 카드. 작업대 응답에 건물 목록이 없어 모르면 null이다(빈 목록과 다르다).</summary>
        public IReadOnlyList<BuildingCardData> Buildings { get; }

        /// <param name="capacity">작업대 슬롯 수. 0 이하면 진행 중 유물 수로 본다.</param>
        /// <param name="buildings">건물 카드. 모르면 null.</param>
        public WorkbenchHomeData(IReadOnlyList<SlotCardData> slots, IReadOnlyList<SpiritCardData> spirits,
            bool canRegister, string guide, int lockedCount, int capacity = 0,
            IReadOnlyList<BuildingCardData> buildings = null)
        {
            Buildings = buildings;
            Slots = slots;
            Spirits = spirits;
            CanRegister = canRegister;
            Guide = guide;
            LockedCount = lockedCount;
            Capacity = System.Math.Max(capacity, slots?.Count ?? 0);
        }
    }

    /// <summary>홈 건물 탭의 카드 한 장.</summary>
    public sealed class BuildingCardData
    {
        public int BuildingId { get; }
        public string Name { get; }

        /// <summary>건물의 시대. 모르면 <see cref="WorkbenchText.UnknownEra"/>.</summary>
        public string EraName { get; }

        public int Level { get; }

        public BuildingCardData(int buildingId, string name, string eraName, int level)
        {
            BuildingId = buildingId;
            Name = string.IsNullOrWhiteSpace(name) ? WorkbenchText.UnknownBuilding : name;
            EraName = eraName ?? WorkbenchText.UnknownEra;
            Level = level;
        }
    }

    /// <summary>강화 팝업의 레벨 한 줄: 그 레벨의 효과와 비용. 올린 레벨이면 밝게, 아직이면 어둡게 잠가 그린다.</summary>
    public sealed class BuildingLevelRow
    {
        public int Level { get; }

        /// <summary>효과 문구의 보통 글자. 예: "돋보기 사용 횟수 ".</summary>
        public string Text { get; }

        /// <summary>효과 문구 끝의 강조 글자. 예: "+1회". 없으면 빈 문자열.</summary>
        public string Emphasis { get; }

        /// <summary>그 레벨까지 올리는 정성. 모르면 null.</summary>
        public int? Cost { get; }

        /// <summary>이미 올린 레벨인지.</summary>
        public bool Unlocked { get; }

        public BuildingLevelRow(int level, string text, string emphasis, int? cost, bool unlocked)
        {
            Level = level;
            Text = text ?? "";
            Emphasis = emphasis ?? "";
            Cost = cost;
            Unlocked = unlocked;
        }
    }

    /// <summary>건물 강화 팝업(시안 WorkbenchTowerDetail_integrated.psd)에 그릴 것.</summary>
    public sealed class BuildingLevelUpData
    {
        public int BuildingId { get; }
        public string Name { get; }
        public string EraName { get; }

        /// <summary>지금 레벨. 이름 위의 별 중 이만큼 밝다.</summary>
        public int Level { get; }

        /// <summary>최대 레벨. 별과 레벨 줄의 수다.</summary>
        public int MaxLevel { get; }

        /// <summary>1레벨부터 최대 레벨까지의 줄.</summary>
        public IReadOnlyList<BuildingLevelRow> Rows { get; }

        /// <summary>다음 레벨 비용(강화 버튼의 정성 칸). 최대 레벨이거나 비용이 정해지지 않았으면 null이고 칸을 그리지 않는다.</summary>
        public int? NextCost { get; }

        /// <summary>올릴 수 없는 이유(최대 레벨·비용 미정·정성 부족). 꺼진 강화 버튼을 누르면 잠깐 띄운다. 올릴 수 있으면 null.</summary>
        public string Hint { get; }

        /// <summary>강화 버튼을 누를 수 있는지. 다음 레벨이 있고, 비용이 정해졌고, 정성이 넉넉할 때만.</summary>
        public bool CanLevelUp { get; }

        /// <summary>강화 요청에 실을 목표 레벨(지금 + 1). 최대 레벨이면 null.</summary>
        public int? TargetLevel { get; }

        public BuildingLevelUpData(int buildingId, string name, string eraName, int level, int maxLevel,
            IReadOnlyList<BuildingLevelRow> rows, int? nextCost, bool canLevelUp, int? targetLevel, string hint = null)
        {
            BuildingId = buildingId;
            Name = name;
            EraName = eraName;
            Level = level;
            MaxLevel = maxLevel;
            Rows = rows ?? Array.Empty<BuildingLevelRow>();
            NextCost = nextCost;
            CanLevelUp = canLevelUp;
            TargetLevel = targetLevel;
            Hint = hint;
        }
    }

    /// <summary>관리 플레이의 난이도 버튼 하나. 계획이 허용하지 않는 난이도도 회색 버튼으로 보인다.</summary>
    public readonly struct DifficultyOption
    {
        public MinigameDifficulty Difficulty { get; }
        public string Name { get; }
        public RestoreEffect Effect { get; }
        public string EffectText { get; }

        /// <summary>이번 판에 고를 수 있는지(계획이 허용하는지).</summary>
        public bool Enabled { get; }

        /// <summary>고를 수 없는 이유. 회색 버튼을 누르면 버튼 위에 띄운다. 고를 수 있으면 null.</summary>
        public string DisabledReason { get; }

        /// <summary>이 난이도로 성공하면 받는 정성(완벽·보너스 타일 제외). 모르면 null이고 카드에 보상 칸을 그리지 않는다.</summary>
        public int? Jeongseong { get; }

        public DifficultyOption(MinigameDifficulty difficulty, RestoreEffect effect, bool enabled = true, int? jeongseong = null)
        {
            Difficulty = difficulty;
            Name = WorkbenchText.DifficultyName(difficulty);
            Effect = effect;
            EffectText = WorkbenchText.RestoreEffectText(effect);
            Enabled = enabled;
            DisabledReason = enabled ? null : WorkbenchText.DifficultyLocked(difficulty, effect);
            Jeongseong = jeongseong;
        }
    }

    /// <summary>최초 정화 중인 유물의 상세.</summary>
    public sealed class RelicDetailData
    {
        public int RelicId { get; }
        public RevealLevel RevealLevel { get; }
        public string Title { get; }
        public string EraName { get; }

        /// <summary>패널 아래 안내 문구: 이번 페이즈(진행 중인 칸)를 마치면 생기는 변화. 진행 중인 칸이 없으면 빈 문자열.</summary>
        public string Notice { get; }

        public IReadOnlyList<PhaseStep> Steps { get; }
        public string PurifyButton { get; }

        /// <summary>이번 판을 성공하면 받는 정성(기획값, 완벽·보너스 타일 제외). 정화 버튼 글자 오른쪽에 "+N"으로 보인다. 모르면 null.</summary>
        public int? Jeongseong { get; }

        public RelicDetailData(int relicId, RevealLevel revealLevel, string title, string eraName,
            IReadOnlyList<PhaseStep> steps, string purifyButton, int? jeongseong = null)
        {
            RelicId = relicId;
            RevealLevel = revealLevel;
            Title = title;
            EraName = eraName;
            Steps = steps;
            PurifyButton = purifyButton;
            Jeongseong = jeongseong;
            // 진행 중인 칸은 steps가 이미 알려 주므로 페이즈를 따로 받지 않는다(둘이 어긋날 일이 없다).
            Notice = steps?.Where(step => step.State == PhaseStepState.Current)
                .Select(step => WorkbenchText.PhaseReward(step.Phase))
                .FirstOrDefault() ?? string.Empty;
        }
    }

    /// <summary>최초 정화를 마친 정령의 상세.</summary>
    public sealed class SpiritDetailData
    {
        public int RelicId { get; }
        public string SpiritName { get; }
        public string RelicName { get; }
        public string EraName { get; }
        public Clarity Clarity { get; }
        public string ClarityName { get; }
        public IntimacyGauge Intimacy { get; }

        /// <summary>복구 진행. 선명도 세 칸(재봉인 → 흐려짐 → 선명) 중 지금 선명도가 현재.</summary>
        public IReadOnlyList<ClarityStep> ClaritySteps { get; }

        /// <summary>반짝(선명)까지 남은 단계와 다음에 선명도가 바뀌는 때. 예: "반짝 상태까지 한 단계 남았어요 · 7일 뒤 깜깜해져요".</summary>
        public string ClarityNotice { get; }

        /// <summary>선명도가 한 단계 떨어지는 때(UTC). 화면이 남은 시간을 1초마다 센다. 재봉인이거나 모르면 null.</summary>
        public DateTime? ClarityChangesAt { get; }

        public string PurifyButton { get; }

        /// <summary>난이도 버튼(쉬운 순). 고를 수 없는 난이도는 <see cref="DifficultyOption.Enabled"/>가 false다.</summary>
        public IReadOnlyList<DifficultyOption> Difficulties { get; }

        /// <summary>고를 수 있는 난이도가 둘 이상인지. 하나뿐이면 시작할 때 난이도를 보내지 않는다(계획의 그 난이도로 시작).</summary>
        public bool DifficultySelectable => Difficulties.Count(option => option.Enabled) > 1;

        public SpiritDetailData(int relicId, string spiritName, string relicName, string eraName, Clarity clarity,
            IntimacyGauge intimacy, IReadOnlyList<ClarityStep> claritySteps, string clarityNotice,
            string purifyButton, IReadOnlyList<DifficultyOption> difficulties,
            DateTime? clarityChangesAt = null)
        {
            RelicId = relicId;
            SpiritName = spiritName;
            RelicName = relicName;
            EraName = eraName;
            Clarity = clarity;
            ClarityName = WorkbenchText.ClarityName(clarity);
            Intimacy = intimacy;
            ClaritySteps = claritySteps;
            ClarityNotice = clarityNotice;
            PurifyButton = purifyButton;
            Difficulties = difficulties;
            ClarityChangesAt = clarity == Clarity.Resealed ? null : clarityChangesAt;
        }
    }

    /// <summary>
    /// 상세 화면의 도깨비 모습. 최초 정화 중에는 공개 단계(검은 실루엣 → 흑백 → 원래 색),
    /// 정령은 선명도(원래 색 → 반투명 → 흑백 반투명)가 정한다.
    /// </summary>
    public enum DokkaebiLook
    {
        Silhouette = 0, // 봉인 해제 전: 검은 실루엣에 흰 빛
        Form = 1,       // 봉인 해제 뒤: 흑백
        Color = 2,      // 기억 회복 뒤·선명: 원래 색
        Faded = 3,      // 흐려짐: 반투명
        Resealed = 4    // 재봉인: 흑백 반투명
    }

    /// <summary>성공 화면: 어둡게 가린 화면에서 도깨비가 이전 모습에서 성공 후 모습으로 서서히 바뀌고, 제목·문장이 나타난다. 끝 모습에서 화면을 누르면 닫힌다.</summary>
    public sealed class SuccessShowData
    {
        public int RelicId { get; }
        public DokkaebiLook Before { get; }
        public DokkaebiLook After { get; }

        /// <summary>제목 아래 문장: 도깨비에게 생긴 변화. 없으면 null.</summary>
        public string Line { get; }

        /// <summary>
        /// 도장 연출에 쓸 매듭 줄의 차례. 첫 줄은 플레이 전, 마지막 줄은 성공 후이고, 사이 줄마다 지금 매듭에 도장을 하나 찍는다.
        /// 두 줄보다 적으면 도장 연출 없이 도깨비만 보인다.
        /// </summary>
        public IReadOnlyList<IReadOnlyList<KnotStep>> KnotStates { get; }

        /// <summary>
        /// 이번 판으로 얻은 정성. 가진 정성 알약 옆에서 "+N"으로 떠오른다(<see cref="Common.JeongseongGainFloat"/>).
        /// 서버가 알려 주지 않았거나 얻은 것이 없으면 0.
        /// </summary>
        public int Gained { get; }

        /// <summary>
        /// 가진 정성을 세어 올릴 처음 값(판을 시작할 때 가진 정성)과 끝 값(처음 값 + 이번 판으로 얻은 정성).
        /// 처음 값이나 얻은 양을 모르면 null이고, 성공 화면은 가진 정성을 그리지 않는다.
        /// </summary>
        public (int From, int To)? Jeongseong { get; }

        /// <exception cref="ArgumentOutOfRangeException">gained가 음수이거나, jeongseong의 처음 값이 음수이거나 끝 값이 처음 값보다 작은 경우.</exception>
        public SuccessShowData(int relicId, DokkaebiLook before, DokkaebiLook after, string line = null,
            IReadOnlyList<IReadOnlyList<KnotStep>> knotStates = null, int gained = 0, (int From, int To)? jeongseong = null)
        {
            if (gained < 0) throw new ArgumentOutOfRangeException(nameof(gained));
            if (jeongseong is { } range && (range.From < 0 || range.To < range.From))
                throw new ArgumentOutOfRangeException(nameof(jeongseong), "가진 정성은 0 이상이고 줄지 않아야 합니다.");
            RelicId = relicId;
            Before = before;
            After = after;
            Line = line;
            KnotStates = knotStates ?? Array.Empty<IReadOnlyList<KnotStep>>();
            Gained = gained;
            Jeongseong = jeongseong;
        }
    }

    /// <summary>성공 화면 도장 연출의 매듭 하나. 최초 정화의 페이즈와 관리의 선명도를 같은 모양으로 그린다.</summary>
    public readonly struct KnotStep
    {
        public string Id { get; }
        public string Name { get; }
        public PhaseStepState State { get; }

        public KnotStep(string id, string name, PhaseStepState state)
        {
            Id = id;
            Name = name;
            State = state;
        }
    }

    /// <summary>정화 한 판의 정산 결과 화면.</summary>
    /// <summary>건물 획득 알림 창에 그릴 값.</summary>
    public sealed class BuildingNoticeData
    {
        public int BuildingId { get; }
        public string Title { get; }

        /// <summary>건물 이름.</summary>
        public string Name { get; }
        public IReadOnlyList<string> Lines { get; }

        public BuildingNoticeData(int buildingId, string title, string name, IReadOnlyList<string> lines)
        {
            BuildingId = buildingId;
            Title = title;
            Name = name;
            Lines = lines;
        }
    }

    /// <summary>그날 처음 정화에 성공해 늘어난 연속 일수. 성공 화면을 닫은 뒤의 연출이 From에서 To로 올린다.</summary>
    public sealed class StreakShowData
    {
        /// <summary>늘기 전 일수. 끊겼다가 다시 시작하면 0.</summary>
        public int From { get; }

        /// <summary>늘어난 일수. From보다 크다.</summary>
        public int To { get; }

        /// <exception cref="ArgumentOutOfRangeException">From이 음수이거나 To가 From보다 크지 않은 경우.</exception>
        public StreakShowData(int from, int to)
        {
            if (from < 0) throw new ArgumentOutOfRangeException(nameof(from));
            if (to <= from) throw new ArgumentOutOfRangeException(nameof(to));
            From = from;
            To = to;
        }
    }

    public sealed class SettlementData
    {
        public int RelicId { get; }
        public bool Succeeded { get; }
        public string Title { get; }
        public IReadOnlyList<string> Lines { get; }

        /// <summary>더 할 판이 없는지(최초 정화 완료 또는 관리 완료). 확인을 누르면 홈으로 간다.</summary>
        public bool Finished { get; }

        public SettlementData(int relicId, bool succeeded, string title, IReadOnlyList<string> lines, bool finished)
        {
            RelicId = relicId;
            Succeeded = succeeded;
            Title = title;
            Lines = lines;
            Finished = finished;
        }
    }
}
