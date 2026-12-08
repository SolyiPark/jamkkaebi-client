using System;
using System.IO;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 개발용 "미리 만든 대사 비우기"가 표시만 남겼다가 다음 실행 때 대사 파일과 모델의 기억 폴더를 지우는지,
    /// 표시가 없으면 아무것도 지우지 않는지, 대화 기억과 모델 파일은 그대로 두는지 확인한다. 임시 폴더에서 한다.
    /// </summary>
    public sealed class PrefetchedLinesResetTests
    {
        private string _directory;
        private string _lines;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "jamkkaebi_reset_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _lines = Path.Combine(_directory, "npc_lines.txt");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        [Test]
        public void Apply_WithoutRequest_DeletesNothing()
        {
            File.WriteAllText(_lines, "대사");

            Assert.That(PrefetchedLinesReset.Pending(_directory), Is.False);
            Assert.That(PrefetchedLinesReset.Apply(_directory, _lines), Is.False);
            Assert.That(File.Exists(_lines), Is.True);
        }

        [Test]
        public void Request_ThenApply_DeletesLinesAndModelStateOnly()
        {
            File.WriteAllText(_lines, "대사");
            File.WriteAllText(_lines + ".tmp", "쓰다 만 대사");
            string states = Path.Combine(_directory, PrefetchedLinesReset.StateDirectoryName);
            Directory.CreateDirectory(states);
            File.WriteAllText(Path.Combine(states, "slot.bin"), "기억");
            string memory = Path.Combine(_directory, "npc_memory.json");
            File.WriteAllText(memory, "대화 기억");
            string model = Path.Combine(_directory, "model.gguf");
            File.WriteAllText(model, "모델");

            Assert.That(PrefetchedLinesReset.Request(_directory), Is.True);
            Assert.That(PrefetchedLinesReset.Pending(_directory), Is.True);
            Assert.That(File.Exists(_lines), Is.True, "누른 실행에서는 지우지 않는다");

            Assert.That(PrefetchedLinesReset.Apply(_directory, _lines), Is.True);

            Assert.That(File.Exists(_lines), Is.False);
            Assert.That(File.Exists(_lines + ".tmp"), Is.False);
            Assert.That(Directory.Exists(states), Is.False);
            Assert.That(File.Exists(memory), Is.True, "대화 기억은 그대로 둔다");
            Assert.That(File.Exists(model), Is.True, "대사 모델은 그대로 둔다");
            Assert.That(PrefetchedLinesReset.Pending(_directory), Is.False, "한 번만 비운다");
            Assert.That(PrefetchedLinesReset.Apply(_directory, _lines), Is.False);
        }

        [Test]
        public void Apply_WithNothingToDelete_StillClearsTheRequest()
        {
            PrefetchedLinesReset.Request(_directory);

            Assert.That(PrefetchedLinesReset.Apply(_directory, null), Is.True);
            Assert.That(PrefetchedLinesReset.Pending(_directory), Is.False);
        }

        [Test]
        public void UnknownDirectory_IsRefused()
        {
            Assert.That(PrefetchedLinesReset.Request(null), Is.False);
            Assert.That(PrefetchedLinesReset.Request(""), Is.False);
            Assert.That(PrefetchedLinesReset.Pending(null), Is.False);
            Assert.That(PrefetchedLinesReset.Apply(null, _lines), Is.False);
        }
    }
}
