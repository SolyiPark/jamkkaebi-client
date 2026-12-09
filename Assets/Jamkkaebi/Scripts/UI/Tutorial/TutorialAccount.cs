using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 지금 계정의 튜토리얼 기록을 어디에 어떤 열쇠로 두는지 정한다. 셸의 안내와 미니게임 팁이 같은 기록을 쓴다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>서버 계정은 친구 코드가 드러나지 않는 파일 열쇠(<see cref="ServerAccount.FileKey"/>)로 PlayerPrefs에 둔다. 토큰은 남기지 않는다.</item>
    /// <item>모의 모드는 <see cref="MockOwner"/> 열쇠로 메모리에 둔다. Play를 시작할 때마다 비운다.</item>
    /// </list>
    /// </remarks>
    public static class TutorialAccount
    {
        /// <summary>모의 모드 계정 열쇠.</summary>
        public const string MockOwner = "mock";

        /// <summary>검증용. 기록을 둘 곳을 바꾼다. null이면 서버 계정은 PlayerPrefs, 모의 모드는 메모리다.</summary>
        internal static IPreferenceStore StoreOverride { get; set; }

        private static MemoryPreferenceStore _mockStore;

        // 도메인을 다시 읽지 않고 Play에 들어가도 앞 Play의 모의 기록이 남지 않게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => _mockStore = null;

        /// <summary>계정 열쇠. 서버 계정은 파일 열쇠, 모의 모드는 <see cref="MockOwner"/>. 아직 모르면 null.</summary>
        public static string OwnerOf(SharedRecords records)
        {
            if (!records) return null;
            if (!records.UsesServer) return MockOwner;
            return ServerAccount.FileKey(records.Api.AccountSubject);
        }

        /// <summary>그 계정의 기록을 둘 곳.</summary>
        public static IPreferenceStore StoreFor(SharedRecords records)
        {
            if (StoreOverride != null) return StoreOverride;
            if (records && records.UsesServer) return new PlayerPrefsStore();
            return _mockStore ?? (_mockStore = new MemoryPreferenceStore());
        }

        /// <summary>지금 계정의 기록. 셸이 없거나 계정을 아직 모르면 null.</summary>
        public static TutorialRecord RecordOf(SharedRecords records)
        {
            string owner = OwnerOf(records);
            return owner != null ? new TutorialRecord(StoreFor(records), owner) : null;
        }

        /// <summary>
        /// 상황 팁을 보일 계정인지. 빈 계정으로 들어와 튜토리얼을 시작한 계정만 보인다.
        /// 이미 게임을 진행하던 계정(튜토리얼을 건너뛴 계정)에는 팁을 띄우지 않는다.
        /// </summary>
        public static bool ShowsTips(TutorialRecord record) => record != null && record.Has(TutorialMilestone.Began);
    }
}
