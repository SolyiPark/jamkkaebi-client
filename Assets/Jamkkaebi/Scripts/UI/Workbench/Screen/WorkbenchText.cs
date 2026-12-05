using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>작업대 화면에 보이는 고정 문구. enum 이름을 화면에 그대로 쓰지 않는다.</summary>
    public static class WorkbenchText
    {
        public const string UnknownRelic = "알 수 없는 유물";
        public const string UnknownEra = "시대 미상";
        public const string UnknownBuilding = "건물";
        public const string BuildingAwardedTitle = "새 건물을 얻었어요";
        public const string NoticeConfirm = "확인";
        public const string ChooseRelic = "복원을 진행할 유물을 선택하세요.";
        public const string RegisterNewRelic = "전시관의 상자를 열어 미확인 유물을 얻으세요.";
        public const string WorkbenchFull = "작업대가 가득 찼어요. 진행 중인 유물을 먼저 정화하세요.";
        public const string GachaUnavailable = "상자는 전시관에서 열 수 있어요.";
        public const string RewardPerfect = "완벽한 정화! 손상 없이 마쳤어요.";

        /// <summary>결과 화면에 보일, 이번 판으로 얻은 정성.</summary>
        public static string RewardJeongseong(int amount) => $"정성 +{amount}";

        /// <summary>결과 화면에 보일, 이 도깨비의 연속 완벽 정화 수.</summary>
        public static string RewardPerfectStreak(int count) => $"완벽 정화 연속 {count}회";

        public const string UnsentResend = "다시 보내기";
        public const string UnsentDiscard = "버리기";
        public const string UnsentBlocksStart = "보내지 못한 정화 결과가 있어요. 홈에서 다시 보내거나 버려 주세요.";
        public const string UnsentDiscarded = "보내지 못한 정화 결과를 버렸어요.";
        public const string UnsentGone = "다시 보낼 수 없는 판이라 지웠어요.";

        /// <summary>작업대 홈에 보일, 보내지 못한 결과의 안내.</summary>
        public static string UnsentCaption(string relicTitle) => "보내지 못한 정화 결과가 있어요\n" + relicTitle;
        public const string CompleteAllToDisplay = "모든 단계를 완료하면 전시관에 배치할 수 있습니다.";
        public const string PurifyButton = "유물 정화하기";

        /// <summary>성공 화면의 제목.</summary>
        public const string SuccessTitle = "정화 성공";

        /// <summary>성공 연출 중 아래에 깜빡이는 건너뛰기 안내. 미니게임 족자 연출의 안내와 같은 문장이다.</summary>
        public const string SkipHint = "화면을 터치하면 넘어가요";

        /// <summary>성공 연출이 끝 모습까지 간 뒤 같은 자리에 깜빡이는 안내. 이제 누르면 넘어가지 않고 화면을 닫는다.</summary>
        public const string TapHint = "화면을 터치하세요";

        /// <summary>정화에 실패해 상세로 돌아왔을 때 화면 가운데에 잠깐 띄우는 문장.</summary>
        public const string PurifyFailed = "정화에 실패했어요. 다시 도전해 보세요";

        // ---------- 건물 탭과 건물 강화 ----------

        /// <summary>건물 탭에 건물이 하나도 없을 때.</summary>
        public const string BuildingsEmpty = "한 시대의 유물을 모두 깨우면 건물을 얻어요.";

        /// <summary>작업대 응답에 건물 목록이 없어 가진 건물을 모를 때.</summary>
        public const string BuildingsUnknown = "건물 목록을 불러오지 못했어요.";

        public const string LevelUpTitle = "건물 강화";
        public const string LevelUpButton = "강화하기";
        public const string LevelingUp = "강화하는 중…";
        public const string BuildingMaxLevel = "최대 레벨이에요.";
        public const string NextCostUndecided = "다음 레벨 비용이 아직 정해지지 않았어요.";

        /// <summary>건물 카드 왼쪽 위 칩.</summary>
        public static string LevelChip(int level) => $"Lv.{level}";

        /// <summary>건물 상세의 레벨 줄. 예: "고려 · Lv.2 / 3".</summary>
        public static string BuildingLevel(string eraName, int level, int maxLevel) =>
            $"{eraName ?? UnknownEra} · Lv.{level} / {maxLevel}";

        /// <summary>가진 정성. 예: "가진 정성 45".</summary>
        public static string JeongseongBalance(int amount) => $"가진 정성 {amount:N0}";

        /// <summary>다음 레벨 비용. 모자라면 얼마나 모자란지 덧붙인다. 예: "Lv.2 강화에 정성 50 필요 (5 부족)".</summary>
        public static string NextLevelCost(int level, int cost, int balance) => balance >= cost
            ? $"Lv.{level} 강화에 정성 {cost:N0} 필요"
            : $"Lv.{level} 강화에 정성 {cost:N0} 필요 ({cost - balance:N0} 부족)";

        /// <summary>그 레벨이 되면 새로 생기는 효과(<see cref="BuildingLevelEffects"/>). 효과가 없는 레벨이면 null.</summary>
        public static string BuildingEffectName(int level)
        {
            if (level == BuildingLevelEffects.DamageReliefLevel) return $"위협 타일 손상도 {BuildingLevelEffects.DamageReliefPercent}% 완화";
            if (level == BuildingLevelEffects.ScoutBonusLevel) return $"관리 플레이 돋보기 +{BuildingLevelEffects.ScoutBonus}";
            if (level == BuildingLevelEffects.ClarityBonusLevel) return $"선명 유지 +{BuildingLevelEffects.ClarityBonus.TotalDays:0}일";
            return null;
        }

        /// <summary>
        /// 지금 레벨까지 쌓인 효과 줄들. 첫 줄은 효과를 받는 도깨비(그 시대 도깨비에게만 적용된다), 다음 줄부터 효과 하나씩이다.
        /// 효과가 셋까지 쌓이면 한 줄에 다 들어가지 않아 나눈다.
        /// 예: { "조선 도깨비 효과", "· 위협 타일 손상도 25% 완화", "· 관리 플레이 돋보기 +1" }. 아직 효과가 없으면 빈 배열.
        /// </summary>
        public static string[] BuildingEffects(string eraName, int level)
        {
            var lines = new System.Collections.Generic.List<string>();
            for (int at = 1; at <= level; at++)
                if (BuildingEffectName(at) is string effect) lines.Add("· " + effect);
            if (lines.Count == 0) return Array.Empty<string>();
            lines.Insert(0, $"{(eraName == null ? "이 시대" : eraName)} 도깨비 효과");
            return lines.ToArray();
        }

        /// <summary>다음 레벨이 되면 생기는 효과 줄. 예: "Lv.2 효과: 관리 플레이 돋보기 +1". 그 레벨에 효과가 없으면 null.</summary>
        public static string NextBuildingEffect(int nextLevel) =>
            BuildingEffectName(nextLevel) is string effect ? $"Lv.{nextLevel} 효과: {effect}" : null;

        /// <summary>강화가 끝났을 때 상태 줄.</summary>
        public static string LeveledUp(int level) => $"Lv.{level}이 되었어요!";

        /// <summary>페이즈 화면 이름. 3페이즈는 "오염 관리"(enum은 서버와 같은 Guard).</summary>
        public static string PhaseName(Phase phase) => phase switch
        {
            Phase.Unseal => "봉인 해제",
            Phase.Recall => "기억 회복",
            Phase.Guard => "오염 관리",
            _ => phase.ToString()
        };

        /// <summary>
        /// 이번 페이즈를 마치면 도깨비에게 생기는 변화. 최초 정화 상세의 패널 아래 안내 문구다.
        /// 봉인 해제는 흑백 형태, 기억 회복은 원래 색, 오염 관리(최초 정화 완료)는 정령 이름이다. 모르는 페이즈면 null.
        /// </summary>
        public static string PhaseReward(Phase phase) => phase switch
        {
            Phase.Unseal => "완료하면 도깨비의 모습이 나타나요",
            Phase.Recall => "완료하면 도깨비의 색이 돌아와요",
            Phase.Guard => "완료하면 도깨비가 이름을 알려 줘요",
            _ => null
        };

        /// <summary>성공 화면의 문장: 이번 페이즈를 마쳐 도깨비에게 생긴 변화(<see cref="PhaseReward"/>의 완료형). 모르는 페이즈면 null.</summary>
        public static string PhaseDone(Phase phase) => phase switch
        {
            Phase.Unseal => "도깨비의 모습이 나타났어요",
            Phase.Recall => "도깨비의 색이 돌아왔어요",
            Phase.Guard => "도깨비가 이름을 알려 줬어요",
            _ => null
        };

        /// <summary>관리 플레이 성공 화면의 문장: 오른 선명도로 도깨비에게 생긴 변화. 재봉인이면 null.</summary>
        public static string ClarityRestored(Clarity clarity) => clarity switch
        {
            Clarity.Faded => "도깨비의 색이 돌아왔어요",
            Clarity.Clear => "도깨비가 다시 반짝여요",
            _ => null
        };

        /// <summary>선명도 칩·매듭 이름. 빛에 빗대 반짝(선명) → 흐릿(흐려짐) → 깜깜(재봉인)으로 어두워진다.</summary>
        public static string ClarityName(Clarity clarity) => clarity switch
        {
            Clarity.Clear => "반짝",
            Clarity.Faded => "흐릿",
            Clarity.Resealed => "깜깜",
            _ => clarity.ToString()
        };

        /// <summary>그 선명도가 되는 것을 말하는 동사. "3일 뒤 흐릿해져요"처럼 문장에 쓴다.</summary>
        private static string Becomes(Clarity clarity) => clarity switch
        {
            Clarity.Clear => "반짝여요",
            Clarity.Faded => "흐릿해져요",
            Clarity.Resealed => "깜깜해져요",
            _ => $"{clarity} 상태가 돼요"
        };

        public static string DifficultyName(MinigameDifficulty difficulty) => difficulty switch
        {
            MinigameDifficulty.Easy => "쉬움",
            MinigameDifficulty.Normal => "보통",
            MinigameDifficulty.Hard => "어려움",
            _ => difficulty.ToString()
        };

        public static string RestoreEffectText(RestoreEffect effect) => effect switch
        {
            RestoreEffect.RefreshOnly => "흐릿해질 때까지 시간 초기화",
            RestoreEffect.OneStep => "한 단계 복구",
            RestoreEffect.Full => "전체 복구",
            _ => effect.ToString()
        };

        /// <summary>난이도 선택 카드의 효과. 카드가 좁아 "시간 초기화"처럼 짧게 쓴다.</summary>
        public static string CardEffectText(RestoreEffect effect) =>
            effect == RestoreEffect.RefreshOnly ? "시간 초기화" : RestoreEffectText(effect);

        /// <summary>고를 수 없는 난이도 카드에 쓰는 이유(두 줄). 선명도만 회복하는 난이도는 복구 중(흐릿·깜깜)에 고를 수 없다.</summary>
        public static string CardLocked(RestoreEffect effect) =>
            effect == RestoreEffect.RefreshOnly ? "복구 중에는\n고를 수 없어요" : "지금은\n고를 수 없어요";

        /// <summary>팝업 제목.</summary>
        public const string DifficultyPopupTitle = "난이도 선택";

        /// <summary>유물·정령 상세의 정화 버튼 아래 버튼.</summary>
        public const string BackButton = "돌아가기";

        /// <summary>이름 바꾸기 팝업의 제목과 버튼. 닫기는 X가 맡아 취소 버튼은 없다.</summary>
        public const string RenamePopupTitle = "새 별명 짓기";
        public const string RenameSave = "저장";

        /// <summary>
        /// 고를 수 없는 난이도를 눌렀을 때의 이유. 선명도만 회복하는 난이도(쉬움)는 복구 중(흐려짐·재봉인)에 고를 수 없다.
        /// </summary>
        public static string DifficultyLocked(MinigameDifficulty difficulty, RestoreEffect effect) =>
            effect == RestoreEffect.RefreshOnly
                ? $"복구 중에는 {DifficultyName(difficulty)}을 고를 수 없어요"
                : "지금은 이 난이도를 고를 수 없어요";

        /// <summary>"깜깜 상태까지 3일 04:12"처럼 다음 선명도까지 남은 시간.</summary>
        public static string ClarityCountdown(Clarity next, TimeSpan remaining) => $"{ClarityName(next)} 상태까지 {Countdown(remaining)}";

        /// <summary>
        /// 남은 시간. 하루 이상이면 "N일 HH:MM", 하루 안이면 "HH:MM:SS". 초는 올림이라 0이 되는 순간에만 "00:00:00"이다.
        /// 지난 시각이면 "00:00:00".
        /// </summary>
        public static string Countdown(TimeSpan remaining)
        {
            long seconds = remaining <= TimeSpan.Zero ? 0 : (long)Math.Ceiling(remaining.TotalSeconds);
            long days = seconds / 86400;
            long hours = seconds / 3600 % 24;
            long minutes = seconds / 60 % 60;
            return days > 0 ? $"{days}일 {hours:00}:{minutes:00}" : $"{hours:00}:{minutes:00}:{seconds % 60:00}";
        }

        /// <summary>한 단계 위 선명도까지 남았다는 안내. 깜깜이면 흐릿, 흐릿이면 반짝까지다. 반짝이면 null.</summary>
        public static string StepsToClear(Clarity clarity) => clarity switch
        {
            Clarity.Resealed => "흐릿 상태까지 한 단계 남았어요",
            Clarity.Faded => "반짝 상태까지 한 단계 남았어요",
            _ => null
        };

        /// <summary>"n일 뒤 흐릿해져요". 하루가 안 남았으면(0) "하루 안에".</summary>
        public static string ClarityChangeIn(int days, Clarity next) =>
            days <= 0 ? $"하루 안에 {Becomes(next)}" : $"{days}일 뒤 {Becomes(next)}";
    }
}
