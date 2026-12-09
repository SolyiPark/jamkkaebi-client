using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Collection;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>셸의 공유 기록이 NPC 대사 생성기를 붙인 대사 요청 경계를 내주는지 확인한다.</summary>
    public sealed class SharedRecordsDialogueTests
    {
        private CollectionCatalog _catalog;
        private GameObject _shell;

        [SetUp]
        public void SetUp()
        {
            _catalog = CollectionCatalogData.CreateCatalog();
            _shell = new GameObject("Shared Records");
            _shell.SetActive(false);
            var shared = _shell.AddComponent<SharedRecords>();
            typeof(SharedRecords).GetField("_collectionCatalog", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(shared, _catalog);
            // 편집 모드에서는 Unity가 Awake를 부르지 않는다.
            typeof(SharedRecords).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(shared, null);
            Assume.That(SharedRecords.Current, Is.SameAs(shared));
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

        [Test]
        public void DeviceModelStaysOffWhileThePreviousOneIsStillUnloading()
        {
            Assert.That(SharedRecords.UsesDeviceModel(true, true), Is.True);
            Assert.That(SharedRecords.UsesDeviceModel(true, false), Is.False, "앞 모델이 남아 있으면 이번에는 올리지 않는다");
            Assert.That(SharedRecords.UsesDeviceModel(false, true), Is.False);
            Assert.That(SharedRecords.UsesDeviceModel(false, false), Is.False);
        }

        [Test]
        public void ShellOffersTheNpcDialogueSourceWithRuleBasedLines()
        {
            ISpiritDialogueSource dialogue = SharedRecords.Current.Dialogue;

            Assert.That(dialogue, Is.InstanceOf<NpcSpiritDialogueSource>(), "자리표시나 빈 구현이 아니라 생성기가 붙어 있어야 한다");
            Assert.That(dialogue.HasStories(2), Is.True, "모의 모드의 정령 2는 이야기 자료가 있다");

            SpiritDialogueLine received = null;
            bool waited = dialogue.Request(2, SpiritDialogueInput.Tap, SpiritDialogueState.Unknown,
                line => { received = line; return true; }).MoveNext();

            Assert.That(waited, Is.False, "기본 대사는 그 자리에서 온다");
            Assert.That(received, Is.Not.Null);
            Assert.That(received.IsSilent, Is.False);
        }
    }
}
