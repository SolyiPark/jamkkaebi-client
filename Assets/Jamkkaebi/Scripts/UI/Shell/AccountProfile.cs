using System;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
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
        /// <param name="mediums">프로필 그림 뒤에 깔 봉인 매개체 타일을 찾는 목록. null이면 기본 바탕을 둔다.</param>
        /// <param name="circles">
        /// 고른 도깨비(null이면 기본 그림)의 동그랗게 구운 프로필 그림(<see cref="SettingsPanelArt.AvatarCircle"/>)을 찾는 함수. 찾으면 계정 창과 같은 그림을
        /// 마스크 없이 그리고(<see cref="ProfileData.AvatarIsCircle"/>), 없거나 못 찾으면 도감 그림과 매개체 타일로 대신한다.
        /// </param>
        /// <exception cref="ArgumentNullException">account나 defaults가 null인 경우.</exception>
        public static ProfileData Create(AccountIdentity account, ProfileData defaults, CollectionCatalog catalog,
            IWorkbenchRelicCatalog relics, SealMediumCatalog mediums = null, Func<int?, Sprite> circles = null)
        {
            if (account == null) throw new ArgumentNullException(nameof(account));
            if (defaults == null) throw new ArgumentNullException(nameof(defaults));

            // 고르지 않은 계정(null)도 기본 그림을 구운 것으로 찾는다. 구운 그림이 없을 때만 씬의 기본 그림과 바탕을 그대로 둔다.
            Sprite circle = circles?.Invoke(account.SpiritId);
            Sprite avatar = circle ? circle : FindAvatar(account.SpiritId, catalog, relics);
            // 바탕은 그림과 짝을 맞춘다. 고른 도깨비의 도감 그림을 찾았을 때만 그 도깨비의 매개체 타일을 깐다(구운 그림에는 바탕이 들어 있다).
            Sprite backdrop = avatar && !circle ? FindBackdrop(account.SpiritId, relics, mediums) : null;
            return new ProfileData
            {
                AvatarIsCircle = circle,
                nickname = account.Nickname ?? defaults.nickname,
                // 연속 기록을 모르면(아직 받지 못했거나 서버가 주지 않음) 씬의 값을 그대로 둔다.
                consecutiveDays = account.SuccessStreak?.Days ?? defaults.consecutiveDays,
                succeededToday = account.SuccessStreak?.SucceededToday ?? defaults.succeededToday,
                avatar = avatar ? avatar : defaults.avatar,
                avatarBackdrop = backdrop ? backdrop : defaults.avatarBackdrop,
                // 잔액은 기본값으로 메우지 않는다. 모르면 그리지 않는다.
                JeongseongKnown = account.Jeongseong.HasValue,
                Jeongseong = account.Jeongseong ?? 0
            };
        }

        /// <summary>
        /// 기본 프로필을 건드리지 않고, 가진 정성만 아는 값으로 바꾼 새 프로필을 만든다. 모의 모드가 모의 백엔드의 잔액을 그릴 때 쓴다.
        /// </summary>
        /// <param name="defaults">씬에 넣어 둔 기본값. null이면 빈 기본값에서 시작한다.</param>
        /// <param name="jeongseong">가진 정성(0 이상).</param>
        /// <exception cref="ArgumentOutOfRangeException">jeongseong이 음수인 경우.</exception>
        public static ProfileData WithJeongseong(ProfileData defaults, int jeongseong)
        {
            if (jeongseong < 0) throw new ArgumentOutOfRangeException(nameof(jeongseong), "정성은 0 이상이어야 합니다.");
            defaults ??= new ProfileData();
            return new ProfileData
            {
                nickname = defaults.nickname,
                consecutiveDays = defaults.consecutiveDays,
                succeededToday = defaults.succeededToday,
                avatar = defaults.avatar,
                avatarBackdrop = defaults.avatarBackdrop,
                JeongseongKnown = true,
                Jeongseong = jeongseong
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

        /// <summary>
        /// 계정 창에 그릴 도깨비의 동그란 그림 재료를 찾는다. 도깨비 그림(portrait)은 작업대 그림 묶음에서, 바탕은 그 도깨비 봉인 매개체의 미니게임 깨어난(밝은) 배경이다.
        /// 타일은 그을음만 유난히 어두워, 매개체끼리 밝기가 더 고른 깨어난 배경을 쓴다.
        /// </summary>
        /// <param name="spiritId">도깨비의 유물 번호. null이면 기본 그림이라 빈 값을 준다.</param>
        /// <param name="portraits">도깨비 그림과 발 자리를 담은 작업대 그림 묶음. null이면 그림이 없다.</param>
        /// <param name="relics">유물 번호를 봉인 매개체로 바꾸는 목록.</param>
        /// <param name="mediums">봉인 매개체 목록. null이면 바탕이 없다.</param>
        public static AvatarLook FindLook(int? spiritId, WorkbenchHomeArt portraits, IWorkbenchRelicCatalog relics,
            SealMediumCatalog mediums)
        {
            if (!spiritId.HasValue) return default;
            WorkbenchHomeArt.Portrait portrait = default;
            if (portraits) portraits.TryGetPortrait(spiritId.Value, out portrait);
            SealMediumData medium = FindMedium(spiritId, relics, mediums);
            return new AvatarLook(portrait, medium ? medium.AwakenedBackgroundSprite : null);
        }

        /// <summary>프로필 그림으로 고른 도깨비의 봉인 매개체 타일을 찾는다. 프로필 그림 뒤의 바탕으로 쓴다.</summary>
        /// <returns>타일 그림. 고르지 않았거나, 모르는 번호이거나, 매개체 목록에 그 매개체나 타일 그림이 없으면 null.</returns>
        public static Sprite FindBackdrop(int? spiritId, IWorkbenchRelicCatalog relics, SealMediumCatalog mediums)
        {
            SealMediumData data = FindMedium(spiritId, relics, mediums);
            return data ? data.TileSprite : null;
        }

        /// <summary>도깨비의 봉인 매개체 자료를 찾는다. 고르지 않았거나, 모르는 번호이거나, 목록에 그 매개체가 없으면 null.</summary>
        private static SealMediumData FindMedium(int? spiritId, IWorkbenchRelicCatalog relics, SealMediumCatalog mediums)
        {
            if (!spiritId.HasValue || relics == null || mediums == null) return null;
            if (!relics.TryFind(spiritId.Value, out WorkbenchRelicInfo relic)) return null;
            try
            {
                return mediums.GetSealMediumData(relic.SealMedium);
            }
            catch (InvalidOperationException)
            {
                // 목록이 비었거나 그 매개체가 없으면 기본 바탕을 둔다. 프로필 바 때문에 셸이 멈추지 않게 한다.
                return null;
            }
        }
    }
}
