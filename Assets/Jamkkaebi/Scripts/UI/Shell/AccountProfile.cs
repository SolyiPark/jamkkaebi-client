using System;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>서버 세션의 지금 계정을 프로필 바가 그리는 값으로 바꾼다.</summary>
    public static class AccountProfile
    {
        /// <summary>
        /// 계정의 닉네임과 프로필 그림, 연속 기록으로 프로필 바의 값을 만든다. 계정이 주지 않는 값은 기본값을 그대로 둔다.
        /// </summary>
        /// <param name="account">지금 계정.</param>
        /// <param name="defaults">씬에 넣어 둔 기본값. 닉네임을 아직 모를 때의 글자, 연속 일수, 기본 그림을 여기서 가져온다.</param>
        /// <param name="catalog">도깨비 그림을 찾을 도감 카탈로그.</param>
        /// <param name="relics">서버의 유물 번호를 도감 종류 ID로 바꾸는 목록.</param>
        /// <exception cref="ArgumentNullException">account나 defaults가 null인 경우.</exception>
        public static ProfileData Create(AccountIdentity account, ProfileData defaults, CollectionCatalog catalog,
            IWorkbenchRelicCatalog relics)
        {
            if (account == null) throw new ArgumentNullException(nameof(account));
            if (defaults == null) throw new ArgumentNullException(nameof(defaults));

            Sprite avatar = FindAvatar(account.SpiritId, catalog, relics);
            return new ProfileData
            {
                nickname = account.Nickname ?? defaults.nickname,
                // 연속 기록을 모르면(아직 받지 못했거나 서버가 주지 않음) 씬의 값을 그대로 둔다.
                consecutiveDays = account.SuccessStreak?.Days ?? defaults.consecutiveDays,
                succeededToday = account.SuccessStreak?.SucceededToday ?? defaults.succeededToday,
                avatar = avatar ? avatar : defaults.avatar,
                // 잔액은 기본값으로 메우지 않는다. 모르면 그리지 않는다.
                jeongseongKnown = account.Jeongseong.HasValue,
                jeongseong = account.Jeongseong ?? 0
            };
        }

        /// <summary>프로필 그림으로 고른 도깨비의 그림을 도감 카탈로그에서 찾는다.</summary>
        /// <returns>도깨비 그림. 고르지 않았거나, 모르는 번호이거나, 카탈로그에 그 도깨비의 그림이 없으면 null.</returns>
        public static Sprite FindAvatar(int? spiritId, CollectionCatalog catalog, IWorkbenchRelicCatalog relics)
        {
            if (!spiritId.HasValue || catalog == null || relics == null) return null;
            if (!relics.TryFind(spiritId.Value, out WorkbenchRelicInfo relic)) return null;
            CollectionRelicDefinition definition = catalog.FindRelic(relic.CollectionId);
            return definition?.SpiritIllustration;
        }
    }
}
