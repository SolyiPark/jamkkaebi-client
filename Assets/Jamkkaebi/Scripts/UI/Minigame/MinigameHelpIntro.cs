using System;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Minigame
{
    /// <summary>
    /// 미니게임에 처음 들어온 사용자에게 도움말 창을 한 번 자동으로 띄울지 정한다. 본 적이 있는지는 기기에 남긴다.
    /// </summary>
    /// <remarks>
    /// 기기 단위 기록이다. 같은 기기에서 다른 계정으로 들어와도 다시 뜨지 않고, 앱을 지웠다 깔면 다시 뜬다.
    /// 민감한 값이 아니라 <see cref="IPreferenceStore"/>(기기에서는 PlayerPrefs)에 둔다.
    /// 모의 모드를 빈 새 계정으로 시작했으면(<see cref="SharedRecords.StartsEmpty"/>, 개발용) 튜토리얼 기록처럼 그 Play 동안만
    /// 메모리에 둔다. 그래서 빈 계정으로 시작할 때마다 첫 미니게임에서 도움말이 뜨고, 기기의 기록은 건드리지 않는다.
    /// </remarks>
    public static class MinigameHelpIntro
    {
        /// <summary>도움말을 본 적이 있으면 1.</summary>
        public const string SeenKey = "Jamkkaebi.Minigame.HelpSeen";

        /// <summary>검증용. 비우면 기기의 PlayerPrefs를 쓴다.</summary>
        internal static IPreferenceStore StoreOverride { get; set; }

        private static MemoryPreferenceStore _emptyMockStore;

        // 도메인을 다시 읽지 않고 Play에 들어가도 앞 Play의 빈 계정 기록이 남지 않게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => _emptyMockStore = null;

        private static IPreferenceStore Store =>
            StoreOverride ?? StoreFor(SharedRecords.Current && SharedRecords.Current.StartsEmpty);

        /// <summary>
        /// 본 기록을 둘 곳. 모의 모드를 빈 새 계정으로 시작했으면 그 Play 동안만 쓰는 메모리, 아니면 기기의 PlayerPrefs다.
        /// </summary>
        internal static IPreferenceStore StoreFor(bool startsEmpty) =>
            startsEmpty ? _emptyMockStore ?? (_emptyMockStore = new MemoryPreferenceStore()) : new PlayerPrefsStore();

        /// <summary>도움말을 아직 본 적이 없어 자동으로 띄워야 하는지.</summary>
        public static bool ShouldShow() => ShouldShow(Store);

        /// <summary>도움말을 봤다고 남긴다. 자동으로 뜬 것이든 직접 연 것이든 같다.</summary>
        public static void MarkSeen() => MarkSeen(Store);

        /// <exception cref="ArgumentNullException">store가 null인 경우.</exception>
        public static bool ShouldShow(IPreferenceStore store)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            return store.GetInt(SeenKey, 0) == 0;
        }

        /// <exception cref="ArgumentNullException">store가 null인 경우.</exception>
        public static void MarkSeen(IPreferenceStore store)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            if (store.GetInt(SeenKey, 0) == 1) return;
            store.SetInt(SeenKey, 1);
            store.Save();
        }
    }
}
