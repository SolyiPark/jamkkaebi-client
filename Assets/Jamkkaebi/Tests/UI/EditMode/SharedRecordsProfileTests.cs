using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Collection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>모의 모드의 셸이 모의 백엔드의 정성 잔액을 프로필 바 값에 넣는지 확인한다.</summary>
    public sealed class SharedRecordsProfileTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private CollectionCatalog _catalog;
        private GameObject _shell;
        private SharedRecords _shared;
        private ProfileDataSource _profile;
        private ProfileData _defaults;

        [SetUp]
        public void SetUp()
        {
            _catalog = CollectionCatalogData.CreateCatalog();
            _shell = new GameObject("Shared Records");
            _shell.SetActive(false);
            _profile = _shell.AddComponent<ProfileDataSource>();
            _defaults = new ProfileData { nickname = "기본 이름", consecutiveDays = 4, succeededToday = false };
            _profile.SetProfile(_defaults);
            _shared = _shell.AddComponent<SharedRecords>();
            typeof(SharedRecords).GetField("_collectionCatalog", Private).SetValue(_shared, _catalog);
            typeof(SharedRecords).GetField("_profile", Private).SetValue(_shared, _profile);
            // 편집 모드에서는 Unity가 Awake를 부르지 않는다.
            typeof(SharedRecords).GetMethod("Awake", Private).Invoke(_shared, null);
            Assume.That(SharedRecords.Current, Is.SameAs(_shared));
            Assume.That(_shared.UsesServer, Is.False, "서버 주소가 없으면 모의 모드다");
        }

        [TearDown]
        public void TearDown()
        {
            // 직접 부른 Awake는 OnDestroy가 따라 불리지 않으므로 공유 기록을 직접 비운다.
            typeof(SharedRecords).GetProperty(nameof(SharedRecords.Current), BindingFlags.Static | BindingFlags.Public)
                .SetValue(null, null);
            Object.DestroyImmediate(_shell);
            Object.DestroyImmediate(_catalog);
        }

        /// <summary>시작할 때 모의 잔액을 그리고, 씬 기본값의 다른 칸은 그대로 두며, 기본값 객체는 바꾸지 않는지 검사합니다.</summary>
        [Test]
        public void MockMode_ShowsStartingJeongseong()
        {
            ProfileData shown = _profile.Current;
            Assert.That(shown.JeongseongKnown, Is.True);
            Assert.That(shown.Jeongseong, Is.EqualTo(MockWorkbenchBackend.DefaultStartingJeongseong));
            Assert.That(shown.nickname, Is.EqualTo("기본 이름"));
            Assert.That(shown.consecutiveDays, Is.EqualTo(4));
            Assert.That(shown.succeededToday, Is.False);
            Assert.That(shown, Is.Not.SameAs(_defaults));
            Assert.That(_defaults.JeongseongKnown, Is.False, "기본값은 로그아웃 때 되돌릴 값이라 바꾸지 않는다");
        }

        /// <summary>모의 잔액이 바뀌면 프로필 값도 바뀌고, 셸이 사라진 뒤에는 따라가지 않는지 검사합니다.</summary>
        [Test]
        public void MockMode_FollowsJeongseongChanges_UntilDestroyed()
        {
            var mock = (MockWorkbenchBackend)_shared.Workbench;
            mock.Jeongseong = 40;
            Assert.That(_profile.Current.Jeongseong, Is.EqualTo(40));

            typeof(SharedRecords).GetMethod("OnDestroy", Private).Invoke(_shared, null);
            mock.Jeongseong = 10;
            Assert.That(_profile.Current.Jeongseong, Is.EqualTo(40), "구독을 풀었다");
        }

        /// <summary>정성만 바꾼 새 프로필을 만들고, 음수는 거부하는지 검사합니다.</summary>
        [Test]
        public void WithJeongseong_CopiesDefaults()
        {
            ProfileData made = AccountProfile.WithJeongseong(_defaults, 7);
            Assert.That(made.Jeongseong, Is.EqualTo(7));
            Assert.That(made.nickname, Is.EqualTo(_defaults.nickname));
            Assert.That(AccountProfile.WithJeongseong(null, 0).JeongseongKnown, Is.True);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => AccountProfile.WithJeongseong(_defaults, -1));
        }
    }
}
