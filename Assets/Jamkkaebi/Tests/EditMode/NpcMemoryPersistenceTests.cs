using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Jamkkaebi.Npc;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.Gameplay.Npc.Memory;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Jamkkaebi.Tests.EditMode
{
    /// <summary>
    /// 대화 기억과 이야기 순서가 파일에 남고 앱을 다시 켠 뒤 이어지는지 확인한다: 저장하는 때, 되살리기,
    /// 예전 형식과 깨진 파일, 오래된 기억 정리, 읽기·쓰기 실패.
    /// 파일 대신 글을 들고 있는 대역을 쓰고, 실제 파일은 마지막 테스트 하나만 쓴다.
    /// </summary>
    public class NpcMemoryPersistenceTests
    {
        private const int StoryRelic = 2;
        private const int OtherRelic = 8;

        private DateTime _device;
        private GameClock _clock;
        private PersonaCatalog _personas;
        private DefaultLineCatalog _lines;
        private ActionCatalog _actions;
        private TextStore _file;

        [SetUp]
        public void SetUp()
        {
            // 한국 시간 2026-11-29 12시.
            _device = new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc);
            _clock = new GameClock(() => _device, () => TimeSpan.Zero);
            _personas = NpcContentLoader.FromResources<PersonaCatalog>("Npc/personas");
            _lines = NpcContentLoader.FromResources<DefaultLineCatalog>("Npc/default_lines");
            _actions = NpcContentLoader.FromResources<ActionCatalog>("Npc/actions");
            Assume.That(_lines.Find(StoryRelic).stories, Has.Count.EqualTo(3));
            Assume.That(_lines.Find(OtherRelic).stories, Has.Count.EqualTo(3));
            _file = new TextStore();
        }

        /// <summary>앱을 켠 것에 해당한다. 같은 파일을 읽어 새 서비스를 만든다.</summary>
        private NpcDialogueService Start() =>
            new NpcDialogueService(_personas, _lines, _actions, _clock, new NpcMemoryArchive(_file));

        /// <summary>이야기를 한 번 청하고 화면이 받은 대사를 돌려준다.</summary>
        private static string Listen(NpcDialogueService service, int relicId, bool show = true) =>
            Ask(service, relicId, SpiritDialogueInput.ListenStory, show);

        private static string Ask(NpcDialogueService service, int relicId, SpiritDialogueInput input, bool show = true)
        {
            string text = null;
            new NpcSpiritDialogueSource(service).Request(relicId, input, SpiritDialogueState.Unknown,
                line => { text = line.Text; return show; }).MoveNext();
            return text;
        }

        private NpcMemorySaveData Saved() => JsonUtility.FromJson<NpcMemorySaveData>(_file.Text);

        private static string FileWith(string spirits) => "{\"version\":2,\"spirits\":[" + spirits + "]}";

        private static string Memory(string savedOn, string summary) =>
            "{\"savedOn\":\"" + savedOn + "\",\"actionId\":\"tell_story\",\"summary\":\"" + summary + "\",\"recalled\":false}";

        // ---------- 다시 켠 뒤 이어짐 ----------

        [Test]
        public void StoriesContinueAfterRestartInsteadOfStartingOver()
        {
            List<string> stories = _lines.Find(StoryRelic).stories;
            string first = Listen(Start(), StoryRelic);

            NpcDialogueService restarted = Start();
            string second = Listen(restarted, StoryRelic);

            NpcDialogueService restartedAgain = Start();
            string third = Listen(restartedAgain, StoryRelic);

            Assert.That(new[] { first, second, third }, Is.EquivalentTo(stories),
                "앱을 다시 켜도 들려준 이야기를 되풀이하지 않고 다음 이야기를 들려준다");
        }

        [Test]
        public void MemoriesComeBackAfterRestartInTheSameOrder()
        {
            NpcDialogueService first = Start();
            Listen(first, StoryRelic);
            Listen(first, StoryRelic);
            Listen(first, OtherRelic);
            IReadOnlyList<NpcMemoryRecord> before = first.Memory.RecordsOf(StoryRelic);

            NpcDialogueService restarted = Start();

            IReadOnlyList<NpcMemoryRecord> after = restarted.Memory.RecordsOf(StoryRelic);
            Assert.That(after.Select(record => record.Summary), Is.EqualTo(before.Select(record => record.Summary)));
            Assert.That(after, Has.Count.EqualTo(2));
            Assert.That(after[0].SavedOn, Is.EqualTo(new DateTime(2026, 11, 29)));
            Assert.That(restarted.Memory.RecordsOf(OtherRelic), Has.Count.EqualTo(1));
        }

        [Test]
        public void SavedFileIsTheCurrentVersionWithToldStoriesPerSpirit()
        {
            NpcDialogueService service = Start();
            Listen(service, StoryRelic);
            Listen(service, StoryRelic);
            Listen(service, OtherRelic);

            NpcMemorySaveData data = Saved();

            Assert.That(data.version, Is.EqualTo(NpcMemorySaveData.CurrentVersion));
            Assert.That(data.spirits.Select(spirit => spirit.relicId), Is.EqualTo(new[] { StoryRelic, OtherRelic }));
            Assert.That(data.spirits[0].toldStories, Has.Count.EqualTo(2));
            Assert.That(data.spirits[0].toldStories, Is.Unique);
            Assert.That(data.spirits[0].memories, Has.Count.EqualTo(2));
            Assert.That(data.spirits[1].toldStories, Has.Count.EqualTo(1));
        }

        [Test]
        public void StoryOnlyReservedForOneSpiritIsNotSavedWhenAnotherSpiritIsShown()
        {
            List<string> stories = _lines.Find(StoryRelic).stories;
            NpcDialogueService service = Start();
            var source = new NpcSpiritDialogueSource(service);
            string first = null;
            source.Request(StoryRelic, SpiritDialogueInput.ListenStory, SpiritDialogueState.Unknown,
                line => { first = line.Text; return true; }).MoveNext();

            // 정령 2의 다음 이야기를 요청만 해 두었다(예약). 화면은 아직 띄우지 않았다.
            source.Request(StoryRelic, SpiritDialogueInput.ListenStory, SpiritDialogueState.Unknown, _ => true);
            // 그 사이 정령 8의 이야기를 띄워 파일을 남긴다.
            source.Request(OtherRelic, SpiritDialogueInput.ListenStory, SpiritDialogueState.Unknown, _ => true).MoveNext();

            NpcMemorySaveData.Spirit saved = Saved().spirits.Single(spirit => spirit.relicId == StoryRelic);
            Assert.That(saved.toldStories, Has.Count.EqualTo(1), "예약만 한 이야기는 들려준 것으로 남기지 않는다");
            Assert.That(stories[saved.toldStories[0]], Is.EqualTo(first));

            // 정령 2의 요청은 화면을 닫아 취소됐고, 앱을 다시 켰다.
            source.Cancel(StoryRelic);
            NpcDialogueService restarted = Start();
            string[] rest = { Listen(restarted, StoryRelic), Listen(restarted, StoryRelic) };

            Assert.That(rest, Is.EquivalentTo(stories.Where(story => story != first)),
                "듣지 못한 이야기를 건너뛰지 않는다");
        }

        [Test]
        public void RetoldStoryMovesToTheEndOfTheSavedOrder()
        {
            List<string> stories = _lines.Find(StoryRelic).stories;
            NpcDialogueService service = Start();
            var told = new List<string>();
            for (int i = 0; i < 4; i++) told.Add(Listen(service, StoryRelic));
            Assume.That(told[3], Is.EqualTo(told[0]), "다 들려준 뒤에는 가장 오래전에 들려준 것부터 다시 들려준다");

            List<int> saved = Saved().spirits[0].toldStories;

            Assert.That(saved, Is.EqualTo(new[] { stories.IndexOf(told[1]), stories.IndexOf(told[2]), stories.IndexOf(told[0]) }),
                "번호는 겹치지 않고, 다시 들려준 이야기가 맨 뒤로 간다");
            Assert.That(Listen(Start(), StoryRelic), Is.EqualTo(told[1]), "다시 켠 뒤에도 가장 오래전 것부터 이어진다");
        }

        // ---------- 저장하는 때 ----------

        [Test]
        public void OnlyShownReactionsAreSaved()
        {
            NpcDialogueService service = Start();

            Listen(service, StoryRelic, show: false);
            Assert.That(_file.Writes, Is.Zero, "화면이 버린 이야기는 남기지 않는다");
            Ask(service, StoryRelic, SpiritDialogueInput.Tap);
            Assert.That(_file.Writes, Is.Zero, "남길 것이 없는 인사는 파일을 쓰지 않는다");

            Listen(service, StoryRelic);
            Assert.That(_file.Writes, Is.EqualTo(1), "띄운 뒤에 바로 남긴다");
            Assert.That(Saved().spirits[0].toldStories, Has.Count.EqualTo(1), "버려진 이야기는 들려준 것으로 남지 않는다");

            Assert.That(service.Save(), Is.False, "바뀐 것이 없으면 다시 쓰지 않는다");
            Assert.That(_file.Writes, Is.EqualTo(1));
        }

        [Test]
        public void WithoutAnArchiveNothingIsWrittenAndTheGameStillTalks()
        {
            var service = new NpcDialogueService(_personas, _lines, _actions, _clock);

            Assert.That(Listen(service, StoryRelic), Is.Not.Empty);
            Assert.That(service.Save(), Is.False);
        }

        // ---------- 예전 형식과 깨진 파일 ----------

        [Test]
        public void VersionOneFileKeepsItsMemoriesAndStartsTheStoriesFresh()
        {
            _file.Text = "{\"version\":1,\"spirits\":[{\"relicId\":2,\"memories\":[" + Memory("2026-11-28", "옛 기억") + "]}]}";

            NpcDialogueService service = Start();

            Assert.That(service.Memory.RecordsOf(StoryRelic).Select(record => record.Summary), Is.EqualTo(new[] { "옛 기억" }));
            var told = new List<string>();
            for (int i = 0; i < 3; i++) told.Add(Listen(service, StoryRelic));
            Assert.That(told, Is.EquivalentTo(_lines.Find(StoryRelic).stories));
            Assert.That(Saved().version, Is.EqualTo(NpcMemorySaveData.CurrentVersion), "다시 남길 때는 지금 형식으로 쓴다");
            Assert.That(Saved().spirits[0].memories[0].summary, Is.EqualTo("옛 기억"), "예전 기억을 잃지 않는다");
        }

        [Test]
        public void BrokenFileStartsEmptyAndDoesNotStopTheGame()
        {
            _file.Text = "{\"version\":2,\"spirits\":[";
            LogAssert.Expect(LogType.Warning, new Regex("대화 기억 파일이 깨져"));

            NpcDialogueService service = Start();

            Assert.That(service.Memory.RelicIds, Is.Empty);
            Assert.That(_file.Writes, Is.Zero, "읽지 못했다는 이유만으로 파일을 덮어쓰지 않는다");
            Assert.That(Listen(service, StoryRelic), Is.Not.Empty, "게임은 그대로 진행한다");
            Assert.That(Saved().spirits, Has.Count.EqualTo(1), "새로 생긴 기억부터 다시 남긴다");
        }

        [Test]
        public void UnreadableOrOddEntriesAreSkippedWithoutLosingTheRest()
        {
            _file.Text = FileWith(
                "{\"relicId\":2,\"memories\":[" + Memory("날짜 아님", "버림") + "," + Memory("2026-11-28", "남김") + "]," +
                "\"toldStories\":[1,-4,1,0]}," +
                "{\"relicId\":8,\"toldStories\":[2]}");

            NpcDialogueService service = Start();

            Assert.That(service.Memory.RecordsOf(StoryRelic).Select(record => record.Summary), Is.EqualTo(new[] { "남김" }));
            // 정령 2는 1번과 0번을 들었다(음수와 겹친 번호는 버린다). 남은 것은 2번이다.
            Assert.That(Listen(service, StoryRelic), Is.EqualTo(_lines.Find(StoryRelic).stories[2]));
            // 정령 8은 기억 없이 들려준 이야기만 남아 있었다. 2번을 뺀 둘이 먼저 나온다.
            string[] next = { Listen(service, OtherRelic), Listen(service, OtherRelic) };
            Assert.That(next, Is.EquivalentTo(_lines.Find(OtherRelic).stories.Take(2)));
        }

        // ---------- 오래된 기억 정리 ----------

        [Test]
        public void MemoriesOlderThanThirtyDaysAreDroppedWhenSavingButToldStoriesStay()
        {
            Assume.That(NpcDialogueService.MemoryKeepDays, Is.EqualTo(30));
            // 서버가 알려 준 오늘은 2026-11-29다. 10-30이 30일 전, 10-29가 31일 전이다.
            _clock.Sync(new DateTime(2026, 11, 29), new DateTime(2026, 11, 29, 12, 0, 0), null);
            _file.Text = FileWith(
                "{\"relicId\":2,\"memories\":[" + Memory("2026-10-29", "31일 전") + "," + Memory("2026-10-30", "30일 전") + "," +
                Memory("2026-11-20", "9일 전") + "],\"toldStories\":[0]}," +
                "{\"relicId\":8,\"memories\":[" + Memory("2026-09-01", "아주 오래전") + "],\"toldStories\":[1,0]}");
            NpcDialogueService service = Start();
            Assert.That(service.Memory.RecordsOf(StoryRelic), Has.Count.EqualTo(3), "읽을 때는 버리지 않는다");

            Listen(service, StoryRelic);

            NpcMemorySaveData data = Saved();
            Assert.That(data.spirits[0].memories.Select(entry => entry.summary).Take(2), Is.EqualTo(new[] { "30일 전", "9일 전" }),
                "30일이 지난 기억만 버리고 순서는 그대로다");
            Assert.That(data.spirits[0].memories, Has.Count.EqualTo(3), "방금 들려준 이야기의 기억이 뒤에 붙는다");
            Assert.That(data.spirits[0].toldStories, Has.Count.EqualTo(2));
            Assert.That(data.spirits[1].relicId, Is.EqualTo(OtherRelic));
            Assert.That(data.spirits[1].memories, Is.Empty, "기억이 모두 빠진 정령도");
            Assert.That(data.spirits[1].toldStories, Is.EqualTo(new[] { 1, 0 }), "들려준 이야기 번호는 버리지 않는다");
        }

        [Test]
        public void NothingIsDroppedByTheDeviceClockBeforeTheServerDateArrives()
        {
            _file.Text = FileWith("{\"relicId\":2,\"memories\":[" + Memory("2026-10-01", "오래전") + "," +
                Memory("2026-11-27", "이틀 전") + "],\"toldStories\":[0]}");
            // 기기 시계가 두 달 앞서 있다. 서버 날짜는 아직 받지 못했다.
            _device = new DateTime(2027, 1, 29, 3, 0, 0, DateTimeKind.Utc);
            NpcDialogueService service = Start();

            Listen(service, StoryRelic);

            Assert.That(Saved().spirits[0].memories.Select(entry => entry.summary).Take(2), Is.EqualTo(new[] { "오래전", "이틀 전" }),
                "앞선 기기 날짜로는 기억을 버리지 않는다. 저장은 그대로 한다");
            Assert.That(Saved().spirits[0].toldStories, Has.Count.EqualTo(2));

            // 서버 날짜를 받은 뒤의 저장에서 그 날짜 기준으로 정리한다. 이틀 전의 기억은 남아 있다.
            _clock.Sync(new DateTime(2026, 11, 29), new DateTime(2026, 11, 29, 12, 0, 0), null);
            Listen(service, StoryRelic);

            List<string> kept = Saved().spirits[0].memories.Select(entry => entry.summary).ToList();
            Assert.That(kept, Does.Not.Contain("오래전"));
            Assert.That(kept, Does.Contain("이틀 전"), "기기 시계가 앞서 있던 동안에도 최근 기억을 잃지 않았다");
        }

        [Test]
        public void MemoryMadeWhileTheDeviceClockWasBehindSurvivesTheServerDate()
        {
            // 실제 오늘은 2026-11-29인데 기기 시계는 두 달 뒤처진 2026-09-29다. 서버 날짜는 아직 받지 못했다.
            _device = new DateTime(2026, 9, 29, 3, 0, 0, DateTimeKind.Utc);
            NpcDialogueService service = Start();

            Listen(service, StoryRelic);

            NpcMemorySaveData.Entry made = Saved().spirits[0].memories[0];
            Assert.That(made.savedOn, Is.EqualTo("2026-09-29"), "받기 전에는 기기 날짜로 적는다");
            Assert.That(made.deviceDated, Is.True, "기기 날짜로 적었다는 표시를 함께 남긴다");

            // 서버 날짜를 받은 뒤 다른 정령의 이야기로 저장이 한 번 더 일어난다.
            _clock.Sync(new DateTime(2026, 11, 29), new DateTime(2026, 11, 29, 12, 0, 0), null);
            Listen(service, OtherRelic);

            NpcMemorySaveData.Spirit spirit = Saved().spirits.Single(item => item.relicId == StoryRelic);
            Assert.That(spirit.memories, Has.Count.EqualTo(1), "방금 남긴 기억을 두 달 전의 것으로 보아 지우면 안 된다");
            Assert.That(spirit.memories[0].savedOn, Is.EqualTo("2026-11-29"), "기기 시계가 뒤처진 만큼 고쳐 적는다");
            Assert.That(spirit.memories[0].deviceDated, Is.False);
            Assert.That(service.Memory.For(StoryRelic, _clock.Today)[0].DaysAgo, Is.Zero, "오늘 들려준 이야기로 센다");
        }

        [Test]
        public void ServerDateArrivingAfterTheLastSaveIsStillWrittenWhenTheAppPauses()
        {
            _device = new DateTime(2026, 9, 29, 3, 0, 0, DateTimeKind.Utc);
            NpcDialogueService service = Start();
            Listen(service, StoryRelic);
            int writes = _file.Writes;

            // 이야기를 남긴 뒤에 서버 날짜를 받고, 다른 대화 없이 앱이 일시정지된다(셸이 Save만 부른다).
            _clock.Sync(new DateTime(2026, 11, 29), new DateTime(2026, 11, 29, 12, 0, 0), null);
            Assert.That(service.Save(), Is.True, "고쳐 적을 날짜가 있으면 그것만으로도 남긴다");

            Assert.That(_file.Writes, Is.EqualTo(writes + 1));
            NpcMemorySaveData.Entry entry = Saved().spirits[0].memories[0];
            Assert.That(entry.savedOn, Is.EqualTo("2026-11-29"));
            Assert.That(entry.deviceDated, Is.False, "파일에 기기 날짜가 남으면 다음 실행에서 시계가 바로잡힌 뒤 고칠 수 없다");
            Assert.That(service.Save(), Is.False, "더 남길 것이 없으면 쓰지 않는다");
        }

        [Test]
        public void FixingTheDeviceClockAfterTheServerDateArrivedDoesNotLoseTheMemory()
        {
            _device = new DateTime(2026, 9, 29, 3, 0, 0, DateTimeKind.Utc);
            NpcDialogueService service = Start();
            Listen(service, StoryRelic);

            // 서버 날짜를 받은 뒤, 기억을 고쳐 적기 전에 기기 시계가 바로잡힌다. 지금의 차이는 0이다.
            _clock.Sync(new DateTime(2026, 11, 29), new DateTime(2026, 11, 29, 12, 0, 0), null);
            _device = new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc);
            Assert.That(_clock.DeviceOffsetDays, Is.EqualTo(61), "받은 순간의 차이를 적어 둔다");
            // 서버 응답은 조회·저장마다 온다. 시계를 바로잡은 뒤의 응답이 처음의 차이를 0으로 덮으면 안 된다.
            _clock.Sync(new DateTime(2026, 11, 29), new DateTime(2026, 11, 29, 12, 5, 0), null);
            Assert.That(_clock.DeviceOffsetDays, Is.EqualTo(61), "처음 받을 때의 차이를 그대로 둔다");
            Listen(service, OtherRelic);

            NpcMemorySaveData.Spirit spirit = Saved().spirits.Single(item => item.relicId == StoryRelic);
            Assert.That(spirit.memories, Has.Count.EqualTo(1), "지금의 차이(0일)로 고치면 두 달 전의 기억으로 남아 지워진다");
            Assert.That(spirit.memories[0].savedOn, Is.EqualTo("2026-11-29"));
        }

        [Test]
        public void DeviceDatedMemoryFromAnEarlierRunIsRedatedOnceTheServerDateArrives()
        {
            _device = new DateTime(2026, 9, 29, 3, 0, 0, DateTimeKind.Utc);
            Listen(Start(), StoryRelic);

            // 앱을 다시 켠다. 표시가 파일에 남아 있어, 이번 실행에서 서버 날짜를 받으면 고쳐 적는다.
            NpcDialogueService service = Start();
            Assert.That(service.Memory.RecordsOf(StoryRelic)[0].DeviceDated, Is.True);
            _clock.Sync(new DateTime(2026, 11, 29), new DateTime(2026, 11, 29, 12, 0, 0), null);
            Listen(service, OtherRelic);

            NpcMemorySaveData.Spirit spirit = Saved().spirits.Single(item => item.relicId == StoryRelic);
            Assert.That(spirit.memories, Has.Count.EqualTo(1));
            Assert.That(spirit.memories[0].savedOn, Is.EqualTo("2026-11-29"));
            Assert.That(spirit.memories[0].deviceDated, Is.False);
        }

        [Test]
        public void RedateShiftsOnlyDeviceDatedMemoriesAndNeverPastToday()
        {
            DateTime today = new DateTime(2026, 11, 29);
            var store = new NpcMemoryStore();
            // 기기 시계가 61일 앞서 있을 때 남긴 기억, 서버 날짜로 남긴 기억.
            store.Add(1, new MemoryEntry(0, "tell_story", "앞선 시계"), new DateTime(2027, 1, 29), true);
            store.Add(1, new MemoryEntry(0, "tell_story", "서버 날짜"), new DateTime(2026, 11, 20));

            Assert.That(store.RemoveOlderThan(new DateTime(2027, 6, 1), 30), Is.EqualTo(1), "기기 날짜의 기억은 정리에서 빼 둔다");
            Assert.That(store.Redate(-61, today), Is.EqualTo(1));

            NpcMemoryRecord record = store.RecordsOf(1)[0];
            Assert.That(record.SavedOn, Is.EqualTo(today));
            Assert.That(record.DeviceDated, Is.False);
            Assert.That(store.Redate(-61, today), Is.Zero, "한 번 고쳐 적은 기억은 다시 옮기지 않는다");

            // 남길 때보다 서버 날짜를 받을 때의 차이가 커서 고쳐 적은 날이 오늘을 넘으면 오늘로 둔다.
            store.Add(2, new MemoryEntry(0, "tell_story", "넘침"), new DateTime(2026, 11, 28), true);
            store.Redate(9, today);
            Assert.That(store.RecordsOf(2)[0].SavedOn, Is.EqualTo(today));

            // 파일의 날짜나 시계의 차이가 터무니없어도 예외를 내지 않는다. 예외가 나면 대사 요청과 저장이 매번 막힌다.
            store.Add(3, new MemoryEntry(0, "tell_story", "맨 앞"), new DateTime(1, 1, 3), true);
            store.Add(3, new MemoryEntry(0, "tell_story", "맨 뒤"), new DateTime(9999, 12, 30), true);
            Assert.DoesNotThrow(() => store.Redate(-61, today));
            Assert.That(store.RecordsOf(3)[0].SavedOn, Is.EqualTo(DateTime.MinValue.Date));
            store.Add(4, new MemoryEntry(0, "tell_story", "맨 뒤"), new DateTime(9999, 12, 30), true);
            Assert.DoesNotThrow(() => store.Redate(int.MaxValue, today));
            Assert.That(store.RecordsOf(4)[0].SavedOn, Is.EqualTo(today));
        }

        [Test]
        public void StoreRemovesOnlyRecordsPastTheKeepWindow()
        {
            var store = new NpcMemoryStore();
            var today = new DateTime(2026, 11, 29);
            store.Add(1, new MemoryEntry(31, "tell_story", "31일 전"), today);
            store.Add(1, new MemoryEntry(30, "tell_story", "30일 전"), today);
            store.Add(1, new MemoryEntry(0, "tell_story", "오늘"), today);
            store.Add(5, new MemoryEntry(40, "tell_story", "40일 전"), today);

            Assert.That(store.RemoveOlderThan(today, 30), Is.EqualTo(2));

            Assert.That(store.RecordsOf(1).Select(record => record.Summary), Is.EqualTo(new[] { "30일 전", "오늘" }));
            Assert.That(store.RelicIds, Is.EquivalentTo(new[] { 1 }), "기억이 모두 빠진 정령은 목록에서도 빠진다");
            Assert.That(store.RemoveOlderThan(today, 30), Is.Zero);
            Assert.Throws<ArgumentOutOfRangeException>(() => store.RemoveOlderThan(today, -1));
        }

        // ---------- 읽기·쓰기 실패 ----------

        [Test]
        public void ReadFailureStartsEmptyAndWriteFailureIsRetriedLater()
        {
            _file.ReadFailure = new IOException("읽기 실패");
            LogAssert.Expect(LogType.Warning, new Regex("대화 기억 파일을 읽지 못했습니다"));
            NpcDialogueService service = Start();
            Assert.That(service.Memory.RelicIds, Is.Empty);

            _file.WriteFailure = new IOException("디스크가 가득 참");
            LogAssert.Expect(LogType.Warning, new Regex("대화 기억을 남기지 못했습니다"));
            Assert.That(Listen(service, StoryRelic), Is.Not.Empty, "쓰지 못해도 대사는 띄운다");
            Assert.That(_file.Text, Is.Null);

            // 앱이 일시정지될 때 다시 남긴다.
            _file.WriteFailure = null;
            Assert.That(service.Save(), Is.True);
            Assert.That(Saved().spirits[0].toldStories, Has.Count.EqualTo(1));
            Assert.That(service.Save(), Is.False);
        }

        // ---------- 보관 형식 ----------

        [Test]
        public void ArchiveKeepsToldStoriesOfSpiritsWithoutMemories()
        {
            var archive = new NpcMemoryArchive(_file);
            var store = new NpcMemoryStore();
            store.Add(5, new MemoryEntry(0, "tell_story", "기억"), new DateTime(2026, 11, 29));
            var told = new Dictionary<int, IReadOnlyList<int>>
            {
                [9] = new[] { 2, 0 }, [5] = new[] { 1 }, [3] = new int[0], [4] = null
            };

            archive.Save(store, told);
            Assert.That(archive.TryLoad(out NpcMemoryStore loaded, out IReadOnlyDictionary<int, IReadOnlyList<int>> loadedTold), Is.True);

            Assert.That(loaded.RelicIds, Is.EquivalentTo(new[] { 5 }));
            Assert.That(loadedTold.Keys, Is.EquivalentTo(new[] { 5, 9 }), "들려준 것이 없는 정령은 적지 않는다");
            Assert.That(loadedTold[9], Is.EqualTo(new[] { 2, 0 }), "들려준 순서를 지킨다");
            Assert.That(Saved().spirits.Select(spirit => spirit.relicId), Is.EqualTo(new[] { 5, 9 }));
            Assert.Throws<ArgumentNullException>(() => archive.Save(store, null));
            Assert.Throws<ArgumentNullException>(() => archive.Save(null, told));
        }

        // ---------- 실제 파일 ----------

        [Test]
        public void RealFileRoundTripsThroughTheShellEntryPoint()
        {
            string folder = Path.Combine(Application.temporaryCachePath, "npc-memory-test-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(folder, "npc_memory.json");
            try
            {
                NpcSpiritDialogueSource first = SpiritDialogueSources.CreateNpc(_clock, path);
                var told = new List<string>();
                first.Request(StoryRelic, SpiritDialogueInput.ListenStory, SpiritDialogueState.Unknown,
                    line => { told.Add(line.Text); return true; }).MoveNext();
                Assert.That(File.Exists(path), Is.True, "폴더가 없어도 만들어 남긴다");
                Assert.That(first.Save(), Is.False, "이미 남겼다");

                NpcSpiritDialogueSource restarted = SpiritDialogueSources.CreateNpc(_clock, path);
                for (int i = 0; i < 2; i++)
                    restarted.Request(StoryRelic, SpiritDialogueInput.ListenStory, SpiritDialogueState.Unknown,
                        line => { told.Add(line.Text); return true; }).MoveNext();

                Assert.That(told, Is.EquivalentTo(_lines.Find(StoryRelic).stories));
                Assert.That(File.Exists(path + ".tmp"), Is.False, "임시 파일을 남기지 않는다");
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        /// <summary>파일 대신 글을 들고 있는 대역. 쓴 횟수를 세고, 읽기·쓰기를 실패시킬 수 있다.</summary>
        private sealed class TextStore : INpcLineStore
        {
            public string Text { get; set; }
            public int Writes { get; private set; }
            public Exception ReadFailure { get; set; }
            public Exception WriteFailure { get; set; }

            public string Read()
            {
                if (ReadFailure != null) throw ReadFailure;
                return Text;
            }

            public void Write(string text)
            {
                if (WriteFailure != null) throw WriteFailure;
                Text = text;
                Writes++;
            }
        }
    }
}
