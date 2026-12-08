using System;
using System.Collections.Generic;
using System.IO;
using Jamkkaebi.Scripts.Gameplay.Diagnostics;
using NUnit.Framework;

namespace Jamkkaebi.Tests.EditMode
{
    /// <summary>
    /// 디버그 기록이 켜기 전에는 아무것도 남기지 않는지, 켠 뒤에는 순서대로 남기고 최근 줄만 메모리에 두는지,
    /// 파일에 쓰고 오래된 파일을 지우는지 확인한다. 화면의 로그 창과 실제 기기의 저장 폴더는 여기서 알 수 없다.
    /// </summary>
    public sealed class DevLogTests
    {
        private string _directory;

        [SetUp]
        public void SetUp()
        {
            DevLog.Stop();
            DevLog.Mirror = null;
            _directory = Path.Combine(Path.GetTempPath(), "jamkkaebi_devlog_" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            DevLog.Stop();
            DevLog.Mirror = null;
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        [Test]
        public void Write_BeforeStart_KeepsNothing()
        {
            DevLog.Write(DevLog.Loading, "켜기 전");

            Assert.That(DevLog.Enabled, Is.False);
            Assert.That(DevLog.Snapshot(), Is.Empty);
            Assert.That(DevLog.Last(DevLog.Loading), Is.Null);
        }

        [Test]
        public void Last_SurvivesAfterTheEntryLeavesTheBuffer()
        {
            DevLog.Start(null, new DateTime(2026, 12, 9, 10, 0, 0));
            DevLog.Write(DevLog.Dialogue, "띄운 대사");
            for (int i = 0; i < DevLog.Capacity + 5; i++) DevLog.Write(DevLog.Prefetch, "비축 " + i);

            Assert.That(DevLog.Snapshot().Count, Is.EqualTo(DevLog.Capacity));
            Assert.That(DevLog.Snapshot()[0].Category, Is.EqualTo(DevLog.Prefetch), "대사 줄은 밀려 나갔다");
            Assert.That(DevLog.Last(DevLog.Dialogue).Message, Is.EqualTo("띄운 대사"));

            DevLog.Stop();
            Assert.That(DevLog.Last(DevLog.Dialogue), Is.Null, "끄면 함께 비운다");
        }

        [Test]
        public void Write_AfterStart_KeepsEntriesInOrderAndMirrorsThem()
        {
            var mirrored = new List<string>();
            DevLog.Mirror = mirrored.Add;
            DevLog.Start(null, new DateTime(2026, 12, 9, 10, 0, 0));
            int before = DevLog.Version;

            DevLog.Write(DevLog.Loading, "첫째");
            DevLog.Write(DevLog.Dialogue, "둘째");
            DevLog.Write(DevLog.Loading, "셋째");

            IReadOnlyList<DevLogEntry> entries = DevLog.Snapshot();
            Assert.That(entries.Count, Is.EqualTo(3));
            Assert.That(entries[0].Message, Is.EqualTo("첫째"));
            Assert.That(entries[2].Seconds, Is.GreaterThanOrEqualTo(entries[0].Seconds));
            Assert.That(DevLog.Last(DevLog.Loading).Message, Is.EqualTo("셋째"));
            Assert.That(DevLog.Last(DevLog.Dialogue).Message, Is.EqualTo("둘째"));
            Assert.That(DevLog.Last(DevLog.Model), Is.Null);
            Assert.That(DevLog.Version, Is.EqualTo(before + 3));
            Assert.That(mirrored, Has.Count.EqualTo(3));
            Assert.That(mirrored[1], Does.EndWith("대사 | 둘째"));
            Assert.That(DevLog.FilePath, Is.Null, "폴더를 주지 않으면 파일에 쓰지 않는다");
            Assert.Throws<ArgumentNullException>(() => DevLog.Write(null, "글"));
            Assert.Throws<ArgumentNullException>(() => DevLog.Write(DevLog.Loading, null));
        }

        [Test]
        public void Write_PastCapacity_DropsOldestEntries()
        {
            DevLog.Start(null, DateTime.Now);

            for (int i = 0; i < DevLog.Capacity + 5; i++) DevLog.Write(DevLog.Prefetch, i.ToString());

            IReadOnlyList<DevLogEntry> entries = DevLog.Snapshot();
            Assert.That(entries.Count, Is.EqualTo(DevLog.Capacity));
            Assert.That(entries[0].Message, Is.EqualTo("5"));
        }

        [Test]
        public void Start_WithDirectory_WritesEveryLineToANewFile()
        {
            DevLog.Start(_directory, new DateTime(2026, 12, 9, 10, 20, 30));

            DevLog.Write(DevLog.Model, "올리기 시작");
            DevLog.Write(DevLog.Model, "올리기 끝");

            string path = DevLog.FilePath;
            Assert.That(Path.GetFileName(path), Is.EqualTo("debug_log_20261209_102030.txt"));
            string[] lines = File.ReadAllLines(path);
            Assert.That(lines, Has.Length.EqualTo(2));
            Assert.That(lines[0], Does.EndWith("모델 | 올리기 시작"));
            Assert.That(lines[1], Does.EndWith("모델 | 올리기 끝"));
        }

        [Test]
        public void Start_WithManyOldFiles_KeepsOnlyTheNewest()
        {
            Directory.CreateDirectory(_directory);
            for (int i = 0; i < DevLog.KeptFiles + 3; i++)
                File.WriteAllText(Path.Combine(_directory, $"debug_log_20261201_0000{i:00}.txt"), "옛 기록");
            File.WriteAllText(Path.Combine(_directory, "npc_lines.txt"), "다른 파일");

            DevLog.Start(_directory, new DateTime(2026, 12, 9, 10, 0, 0));
            DevLog.Write(DevLog.Loading, "새 기록");

            string[] logs = Directory.GetFiles(_directory, "debug_log_*.txt");
            Assert.That(logs, Has.Length.EqualTo(DevLog.KeptFiles), "새 파일까지 더해 정한 수만 남는다");
            Assert.That(File.Exists(Path.Combine(_directory, "debug_log_20261201_000000.txt")), Is.False, "가장 오래된 것부터 지운다");
            Assert.That(File.Exists(Path.Combine(_directory, "npc_lines.txt")), Is.True, "기록 파일이 아닌 것은 건드리지 않는다");
        }

        [Test]
        public void Entry_FormatsSecondsCategoryAndMessage()
        {
            var entry = new DevLogEntry(12.5, DevLog.Loading, "셸 준비됨");

            Assert.That(entry.ToString(), Is.EqualTo("[  12.50] 로딩 | 셸 준비됨"));
            Assert.Throws<ArgumentNullException>(() => new DevLogEntry(0, null, "글"));
            Assert.Throws<ArgumentNullException>(() => new DevLogEntry(0, DevLog.Loading, null));
        }
    }
}
