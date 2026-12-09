using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Common;

namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 한 계정의 튜토리얼 기록(<see cref="TutorialMilestone"/>)을 읽고 쓴다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>계정마다 따로 남긴다. 같은 기기에서 다른 계정으로 들어오면 그 계정의 기록을 새로 본다.</item>
    /// <item>계정 열쇠는 친구 코드가 드러나지 않는 값(<see cref="ServerAccount"/>의 파일 열쇠)을 쓴다. 모의 모드는 메모리 저장소와 아무 열쇠를 쓴다.</item>
    /// <item>민감한 값이 아니라 <see cref="IPreferenceStore"/>(기기에서는 PlayerPrefs)에 둔다. 앱을 지우면 사라진다.</item>
    /// </list>
    /// </remarks>
    public sealed class TutorialRecord
    {
        /// <summary>저장 키의 앞부분. 뒤에 계정 열쇠와 기록 이름이 붙는다.</summary>
        public const string KeyPrefix = "Jamkkaebi.Tutorial.";

        private readonly IPreferenceStore _store;
        private readonly string _owner;

        /// <param name="store">기록을 둘 곳.</param>
        /// <param name="owner">계정 열쇠. 계정마다 달라야 한다.</param>
        /// <exception cref="ArgumentNullException">store가 null인 경우.</exception>
        /// <exception cref="ArgumentException">owner가 비어 있는 경우.</exception>
        public TutorialRecord(IPreferenceStore store, string owner)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            if (string.IsNullOrWhiteSpace(owner)) throw new ArgumentException("계정 열쇠가 비어 있습니다.", nameof(owner));

            _store = store;
            _owner = owner;
        }

        /// <summary>그 기록이 남아 있는지.</summary>
        public bool Has(TutorialMilestone milestone) => _store.GetInt(KeyOf(milestone), 0) == 1;

        /// <summary>기록을 남긴다. 이미 있으면 아무 일도 하지 않는다.</summary>
        public void Mark(TutorialMilestone milestone)
        {
            if (Has(milestone)) return;
            _store.SetInt(KeyOf(milestone), 1);
            _store.Save();
        }

        /// <summary>그 기록의 저장 키.</summary>
        /// <exception cref="ArgumentException">정의되지 않은 기록인 경우.</exception>
        public string KeyOf(TutorialMilestone milestone)
        {
            if (!Enum.IsDefined(typeof(TutorialMilestone), milestone))
                throw new ArgumentException($"튜토리얼 기록 {milestone}은 정의되지 않았습니다.", nameof(milestone));
            return KeyPrefix + _owner + "." + milestone;
        }

        /// <summary>그 팁을 본 적이 있는지.</summary>
        public bool Has(TutorialTip tip) => _store.GetInt(KeyOf(tip), 0) == 1;

        /// <summary>팁을 봤다고 남긴다. 이미 있으면 아무 일도 하지 않는다.</summary>
        public void Mark(TutorialTip tip)
        {
            if (Has(tip)) return;
            _store.SetInt(KeyOf(tip), 1);
            _store.Save();
        }

        /// <summary>튜토리얼 중 최초 정화 그 페이즈를 실패한 횟수(<see cref="TutorialMercy"/>가 센다).</summary>
        public int FailuresOf(Phase phase) => _store.GetInt(KeyOf(phase), 0);

        /// <summary>그 페이즈를 한 번 더 실패했다고 남긴다.</summary>
        public void AddFailure(Phase phase)
        {
            _store.SetInt(KeyOf(phase), FailuresOf(phase) + 1);
            _store.Save();
        }

        /// <summary>그 페이즈 실패 횟수의 저장 키. 기록·팁과 겹치지 않게 "Failures."를 붙인다.</summary>
        /// <exception cref="ArgumentException">정의되지 않은 페이즈인 경우.</exception>
        public string KeyOf(Phase phase)
        {
            if (!Enum.IsDefined(typeof(Phase), phase))
                throw new ArgumentException($"페이즈 {phase}는 정의되지 않았습니다.", nameof(phase));
            return KeyPrefix + _owner + ".Failures." + phase;
        }

        /// <summary>그 팁의 저장 키. 기록과 겹치지 않게 "Tip."을 붙인다.</summary>
        /// <exception cref="ArgumentException">정의되지 않은 팁인 경우.</exception>
        public string KeyOf(TutorialTip tip)
        {
            if (!Enum.IsDefined(typeof(TutorialTip), tip))
                throw new ArgumentException($"튜토리얼 팁 {tip}은 정의되지 않았습니다.", nameof(tip));
            return KeyPrefix + _owner + ".Tip." + tip;
        }
    }
}
