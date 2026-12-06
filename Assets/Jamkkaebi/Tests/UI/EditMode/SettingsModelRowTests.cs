using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>설정창의 추가 파일 줄이 기기 판정에 따라 받기·지우기를 보이는지, 받기를 못 하는 이유를 알리는지 확인한다.</summary>
    public sealed class SettingsModelRowTests
    {
        [Test]
        public void Verdict_DecidesTheStatusAndTheButton()
        {
            SettingsModelRow ready = SettingsModelRow.Create(NpcDeviceSlmVerdict.Ready, null);
            Assert.That(ready.Status, Is.EqualTo(NpcModelStatus.Ready));
            Assert.That(ready.Action, Is.EqualTo("지우기"));

            SettingsModelRow missing = SettingsModelRow.Create(NpcDeviceSlmVerdict.ModelMissing, null);
            Assert.That(missing.Status, Is.EqualTo(NpcModelStatus.Missing));
            Assert.That(missing.Action, Is.EqualTo("받기"));

            foreach (NpcDeviceSlmVerdict verdict in new[]
                     {
                         NpcDeviceSlmVerdict.SwitchedOff, NpcDeviceSlmVerdict.NoRuntime, NpcDeviceSlmVerdict.UnsupportedPlatform,
                         NpcDeviceSlmVerdict.LowMemory
                     })
            {
                SettingsModelRow row = SettingsModelRow.Create(verdict, null);
                Assert.That(row.Status, Is.EqualTo(NpcModelStatus.Unavailable), verdict.ToString());
                Assert.That(row.Action, Is.Null, "쓸 수 없는 기기에서는 받기·지우기를 보이지 않는다");
                Assert.That(row.Line, Is.Not.Empty);
            }
        }

        [Test]
        public void AiDialogueOff_HidesDownloadButKeepsDelete()
        {
            SettingsModelRow missing = SettingsModelRow.Create(NpcDeviceSlmVerdict.ModelMissing, null, aiDialogue: false);
            Assert.That(missing.Status, Is.EqualTo(NpcModelStatus.Unavailable), "AI 대화를 끄면 받지 않는다");
            Assert.That(missing.Action, Is.Null);
            Assert.That(missing.Line, Is.EqualTo(SettingsModelRow.AiDialogueOffLine));

            var running = new ModelDownloadJob("https://example.invalid/model.gguf", "/nonexistent/model.gguf", 100,
                new UnityWebRequestModelTransport());
            SettingsModelRow stopped = SettingsModelRow.Create(NpcDeviceSlmVerdict.ModelMissing, running, aiDialogue: false);
            Assert.That(stopped.Status, Is.EqualTo(NpcModelStatus.Unavailable), "받는 중이던 것도 멈추므로 받는 중으로 보이지 않는다");
            Assert.That(stopped.Line, Is.EqualTo(SettingsModelRow.AiDialogueOffLine));

            SettingsModelRow ready = SettingsModelRow.Create(NpcDeviceSlmVerdict.Ready, null, aiDialogue: false);
            Assert.That(ready.Status, Is.EqualTo(NpcModelStatus.Ready), "받아 둔 것은 꺼도 지울 수 있다");
            Assert.That(ready.Action, Is.EqualTo("지우기"));
        }

        [Test]
        public void RunningJob_ShowsProgressWithoutAButton()
        {
            var job = new ModelDownloadJob("https://example.invalid/model.gguf", "/nonexistent/model.gguf", 100,
                new UnityWebRequestModelTransport());
            SettingsModelRow row = SettingsModelRow.Create(NpcDeviceSlmVerdict.ModelMissing, job);
            Assert.That(row.Status, Is.EqualTo(NpcModelStatus.Downloading));
            Assert.That(row.Line, Does.Contain("0%"));
            Assert.That(row.Action, Is.Null);
        }

        [Test]
        public void BlockedNotice_ExplainsWhyItCannotStart()
        {
            Assert.That(SettingsModelRow.BlockedNotice(ModelDownloadStep.Resume), Is.Null, "받을 수 있으면 알리지 않는다");
            foreach (ModelDownloadStep step in new[]
                     {
                         ModelDownloadStep.NoSpace, ModelDownloadStep.Offline, ModelDownloadStep.WaitForWifi, ModelDownloadStep.Skip
                     })
                Assert.That(SettingsModelRow.BlockedNotice(step), Is.Not.Empty, step.ToString());
            Assert.That(SettingsModelRow.BlockedNotice(ModelDownloadStep.WaitForWifi), Does.Contain("Wi-Fi"));
        }
    }
}
