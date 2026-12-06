using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 대사 모델 내려받기의 규칙을 확인한다: 언제 묻고 언제 건너뛰는지, 받던 파일을 이어 받는지, 크기가 다른 파일을 버리는지,
    /// 실패해도 받던 것을 남기는지. 실제 네트워크는 쓰지 않는다. 받는 길은 테스트가 정하는 대역이고 파일은 임시 폴더에 쓴다.
    /// 실제 주소에서 1.5GB를 받는 것, 기기의 저장 공간 읽기는 여기서 알 수 없다.
    /// </summary>
    public sealed class ModelDownloadTests
    {
        private const string Url = "https://example.invalid/model.gguf";
        private const long Size = 1000;

        private string _folder;
        private string _target;
        private FakeTransport _transport;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "jamkkaebi-model-test-" + Guid.NewGuid().ToString("N"));
            _target = Path.Combine(_folder, "model.gguf");
            _transport = new FakeTransport();
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private static ModelDownloadSituation Eligible() => new ModelDownloadSituation
        {
            Verdict = NpcDeviceSlmVerdict.ModelMissing,
            Choice = ModelDownloadChoice.Undecided,
            FreeBytes = 10L * 1024 * 1024 * 1024,
            PartBytes = 0,
            Online = true
        };

        private ModelDownloadJob Run()
        {
            var job = new ModelDownloadJob(Url, _target, Size, _transport);
            Drain(job.Run());
            Assert.That(job.Finished, Is.True);
            return job;
        }

        private static void Drain(IEnumerator routine)
        {
            while (routine.MoveNext())
                if (routine.Current is IEnumerator inner) Drain(inner);
        }

        private string Part => ModelDownloadJob.PartPathOf(_target);

        private void WritePart(int bytes)
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllBytes(Part, new byte[bytes]);
        }

        // ---------- 언제 묻는가 ----------

        [Test]
        public void EligibleDeviceWithoutTheModelIsAsked()
        {
            Assert.That(ModelDownloadOffer.Decide(Eligible()), Is.EqualTo(ModelDownloadStep.Ask));
        }

        [Test]
        public void DevicesThatCannotUseTheModelAreNeverAsked()
        {
            foreach (NpcDeviceSlmVerdict verdict in Enum.GetValues(typeof(NpcDeviceSlmVerdict)))
            {
                if (verdict == NpcDeviceSlmVerdict.ModelMissing) continue;
                ModelDownloadSituation situation = Eligible();
                situation.Verdict = verdict;
                situation.Choice = ModelDownloadChoice.Accepted;

                Assert.That(ModelDownloadOffer.Decide(situation), Is.EqualTo(ModelDownloadStep.Skip),
                    $"{verdict}: 스위치가 꺼졌거나, 기기가 조건에 못 미치거나, 이미 받은 기기에는 묻지도 받지도 않는다");
            }
        }

        [Test]
        public void ChoiceDecidesBetweenAskingResumingAndStayingQuiet()
        {
            ModelDownloadSituation situation = Eligible();

            situation.Choice = ModelDownloadChoice.Accepted;
            Assert.That(ModelDownloadOffer.Decide(situation), Is.EqualTo(ModelDownloadStep.Resume), "받기로 했으면 다시 묻지 않고 이어 받는다");
            situation.Choice = ModelDownloadChoice.NeverAsk;
            Assert.That(ModelDownloadOffer.Decide(situation), Is.EqualTo(ModelDownloadStep.Skip), "다시 묻지 않기를 골랐으면 조용히 넘어간다");
            situation.Choice = ModelDownloadChoice.Undecided;
            Assert.That(ModelDownloadOffer.Decide(situation), Is.EqualTo(ModelDownloadStep.Ask), "나중에를 골랐으면 다음에 또 묻는다");
        }

        [Test]
        public void TooLittleSpaceOrNoNetworkPutsItOffWithoutAsking()
        {
            ModelDownloadSituation situation = Eligible();
            situation.FreeBytes = ModelDownloadOffer.MinFreeBytes - 1;
            Assert.That(ModelDownloadOffer.Decide(situation), Is.EqualTo(ModelDownloadStep.NoSpace));

            situation.FreeBytes = ModelDownloadOffer.MinFreeBytes;
            Assert.That(ModelDownloadOffer.Decide(situation), Is.EqualTo(ModelDownloadStep.Ask));

            situation.FreeBytes = null;
            Assert.That(ModelDownloadOffer.Decide(situation), Is.EqualTo(ModelDownloadStep.Ask), "여유 공간을 모르면 공간을 따지지 않는다");

            situation.Online = false;
            Assert.That(ModelDownloadOffer.Decide(situation), Is.EqualTo(ModelDownloadStep.Offline));
            Assert.Throws<ArgumentNullException>(() => ModelDownloadOffer.Decide(null));
        }

        [Test]
        public void WifiOnlyWaitsForWifiOnMobileData()
        {
            ModelDownloadSituation situation = Eligible();
            situation.MobileData = true;
            Assert.That(ModelDownloadOffer.Decide(situation), Is.EqualTo(ModelDownloadStep.Ask), "Wi-Fi에서만 받기가 꺼져 있으면 모바일 데이터로도 묻는다");

            situation.WifiOnly = true;
            Assert.That(ModelDownloadOffer.Decide(situation), Is.EqualTo(ModelDownloadStep.WaitForWifi), "묻지도 받지도 않는다");
            situation.Choice = ModelDownloadChoice.Accepted;
            Assert.That(ModelDownloadOffer.Decide(situation), Is.EqualTo(ModelDownloadStep.WaitForWifi), "받기로 했어도 이어 받지 않는다");

            situation.MobileData = false;
            Assert.That(ModelDownloadOffer.Decide(situation), Is.EqualTo(ModelDownloadStep.Resume), "Wi-Fi에서는 이어 받는다");

            // 공간이 모자라거나 인터넷이 없으면 그 이유가 앞선다.
            situation.MobileData = true;
            situation.Online = false;
            Assert.That(ModelDownloadOffer.Decide(situation), Is.EqualTo(ModelDownloadStep.Offline));

            // 받는 도중에도 같은 조건으로 멈춘다.
            Assert.That(ModelDownloadOffer.WifiOnlyStop(true, NetworkReachability.ReachableViaCarrierDataNetwork), Is.Not.Null);
            Assert.That(ModelDownloadOffer.WifiOnlyStop(true, NetworkReachability.ReachableViaLocalAreaNetwork), Is.Null);
            Assert.That(ModelDownloadOffer.WifiOnlyStop(false, NetworkReachability.ReachableViaCarrierDataNetwork), Is.Null);

            // AI 대화를 끄면 연결과 상관없이 멈춘다.
            Assert.That(ModelDownloadOffer.SettingsStop(false, false, NetworkReachability.ReachableViaLocalAreaNetwork), Is.Not.Null);
            Assert.That(ModelDownloadOffer.SettingsStop(true, false, NetworkReachability.ReachableViaCarrierDataNetwork), Is.Null);
            Assert.That(ModelDownloadOffer.SettingsStop(true, true, NetworkReachability.ReachableViaCarrierDataNetwork), Is.Not.Null);
        }

        [Test]
        public void AlreadyDownloadedBytesCountTowardTheSpaceNeeded()
        {
            Assert.That(ModelDownloadOffer.RequiredFreeBytes(0), Is.EqualTo(ModelDownloadOffer.MinFreeBytes));
            Assert.That(ModelDownloadOffer.RequiredFreeBytes(1000), Is.EqualTo(ModelDownloadOffer.MinFreeBytes - 1000));
            Assert.That(ModelDownloadOffer.RequiredFreeBytes(-5), Is.EqualTo(ModelDownloadOffer.MinFreeBytes));
            Assert.That(ModelDownloadOffer.RequiredFreeBytes(long.MaxValue),
                Is.EqualTo(ModelDownloadOffer.MinFreeBytes - NpcDeviceSlm.ModelSizeBytes), "받은 것은 모델 크기까지만 센다");
            Assert.That(ModelDownloadOffer.MinFreeBytes, Is.GreaterThan(NpcDeviceSlm.ModelSizeBytes), "모델보다 넉넉해야 한다");

            ModelDownloadSituation halfway = Eligible();
            halfway.PartBytes = NpcDeviceSlm.ModelSizeBytes / 2;
            halfway.FreeBytes = ModelDownloadOffer.MinFreeBytes - NpcDeviceSlm.ModelSizeBytes / 2;
            Assert.That(ModelDownloadOffer.Decide(halfway), Is.EqualTo(ModelDownloadStep.Ask), "절반을 받았으면 남은 절반만큼만 있으면 된다");
        }

        [Test]
        public void QuestionMentionsTheSizeAndWarnsOnMobileData()
        {
            Assert.That(ModelDownloadOffer.Question(false), Does.Contain("1.5GB"));
            Assert.That(ModelDownloadOffer.Question(false), Does.Not.Contain("모바일 데이터"));
            Assert.That(ModelDownloadOffer.Question(true), Does.Contain("1.5GB").And.Contain("모바일 데이터"));
        }

        [Test]
        public void ChoiceIsKeptThroughTheStoreAndUnknownValuesAreUndecided()
        {
            ModelDownloadChoice stored = ModelDownloadChoice.Undecided;
            ModelDownloadOffer.ChoiceReader = () => stored;
            ModelDownloadOffer.ChoiceWriter = choice => stored = choice;
            try
            {
                ModelDownloadOffer.SaveChoice(ModelDownloadChoice.NeverAsk);
                Assert.That(ModelDownloadOffer.LoadChoice(), Is.EqualTo(ModelDownloadChoice.NeverAsk));
            }
            finally
            {
                ModelDownloadOffer.ChoiceReader = null;
                ModelDownloadOffer.ChoiceWriter = null;
            }
        }

        // ---------- 받기 ----------

        [Test]
        public void FreshDownloadLandsAtTheTargetAndLeavesNoPartFile()
        {
            ModelDownloadJob job = Run();

            Assert.That(job.Succeeded, Is.True, job.Failure);
            Assert.That(job.Progress, Is.EqualTo(1f));
            Assert.That(new FileInfo(_target).Length, Is.EqualTo(Size));
            Assert.That(File.Exists(Part), Is.False);
            Assert.That(_transport.ResumeFroms, Is.EqualTo(new[] { 0L }), "처음부터 받는다");
        }

        [Test]
        public void InterruptedDownloadKeepsThePartAndTheNextRunResumesFromIt()
        {
            _transport.StopAfter = 400;
            ModelDownloadJob first = Run();

            Assert.That(first.Succeeded, Is.False);
            Assert.That(first.Failure, Is.Not.Null.And.Not.Empty);
            Assert.That(File.Exists(_target), Is.False, "다 받기 전에는 모델 자리에 아무것도 놓지 않는다");
            Assert.That(new FileInfo(Part).Length, Is.EqualTo(400), "받던 것은 남긴다");
            Assert.That(first.Progress, Is.EqualTo(0.4f).Within(0.001f));

            _transport.StopAfter = null;
            ModelDownloadJob second = Run();

            Assert.That(second.Succeeded, Is.True, second.Failure);
            Assert.That(_transport.ResumeFroms, Is.EqualTo(new[] { 0L, 400L }), "받은 뒤부터 이어 받는다");
            Assert.That(new FileInfo(_target).Length, Is.EqualTo(Size));
        }

        [Test]
        public void FileOfTheWrongSizeIsDiscarded()
        {
            _transport.TotalBytes = Size - 10;

            ModelDownloadJob job = Run();

            Assert.That(job.Succeeded, Is.False);
            Assert.That(job.Failure, Does.Contain("크기"));
            Assert.That(File.Exists(_target), Is.False);
            Assert.That(File.Exists(Part), Is.False, "이어 받아도 고칠 수 없는 파일은 지운다");
        }

        [Test]
        public void PartLargerThanTheModelStartsOver()
        {
            WritePart((int)Size + 50);

            ModelDownloadJob job = Run();

            Assert.That(job.Succeeded, Is.True, job.Failure);
            Assert.That(_transport.ResumeFroms, Is.EqualTo(new[] { 0L }));
        }

        [Test]
        public void CompletePartIsMovedWithoutAskingTheNetwork()
        {
            WritePart((int)Size);

            ModelDownloadJob job = Run();

            Assert.That(job.Succeeded, Is.True, job.Failure);
            Assert.That(_transport.ResumeFroms, Is.Empty, "다 받아 둔 파일은 다시 받지 않는다");
            Assert.That(File.Exists(_target), Is.True);
        }

        [Test]
        public void ServerThatIgnoresResumeMakesThePartUnusable()
        {
            WritePart(300);
            _transport.RejectResume = true;

            ModelDownloadJob job = Run();

            Assert.That(job.Succeeded, Is.False);
            Assert.That(File.Exists(Part), Is.False, "이어 쓸 수 없는 파일은 지워, 다음에 처음부터 받는다");
        }

        [Test]
        public void ExistingModelFileIsReplacedByTheNewOne()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllBytes(_target, new byte[7]);

            ModelDownloadJob job = Run();

            Assert.That(job.Succeeded, Is.True, job.Failure);
            Assert.That(new FileInfo(_target).Length, Is.EqualTo(Size));
        }

        [Test]
        public void RejectsBadArguments()
        {
            Assert.Throws<ArgumentException>(() => new ModelDownloadJob("", _target, Size, _transport));
            Assert.Throws<ArgumentException>(() => new ModelDownloadJob(Url, "", Size, _transport));
            Assert.Throws<ArgumentException>(() => new ModelDownloadJob(Url, _target, 0, _transport));
            Assert.Throws<ArgumentNullException>(() => new ModelDownloadJob(Url, _target, Size, null));
            Assert.That(ModelDownloadJob.PartBytesOf(_target), Is.EqualTo(0), "받던 파일이 없으면 0이다");
        }

        // ---------- 응답 가리기 ----------

        [Test]
        public void OnlyTheExpectedStatusCountsAsModelContent()
        {
            Assert.That(UnityWebRequestModelTransport.Classify(false, 0), Is.EqualTo(ModelResponseKind.Unknown), "상태 줄을 받기 전");
            Assert.That(UnityWebRequestModelTransport.Classify(false, 200), Is.EqualTo(ModelResponseKind.Content));
            Assert.That(UnityWebRequestModelTransport.Classify(true, 206), Is.EqualTo(ModelResponseKind.Content));

            Assert.That(UnityWebRequestModelTransport.Classify(true, 200), Is.EqualTo(ModelResponseKind.WholeInsteadOfRange),
                "이어 받기를 청했는데 전체가 오면 받던 파일 뒤에 덧붙어 깨진다");
            Assert.That(UnityWebRequestModelTransport.Classify(true, 416), Is.EqualTo(ModelResponseKind.AlreadyComplete));

            // 오류 응답의 본문은 모델의 내용이 아니다. 파일에 남으면 다음에 그 뒤부터 이어 받아 깨진 모델이 놓인다.
            foreach (long status in new long[] { 403, 404, 429, 500, 503 })
            {
                Assert.That(UnityWebRequestModelTransport.Classify(false, status), Is.EqualTo(ModelResponseKind.Error), $"HTTP {status}");
                Assert.That(UnityWebRequestModelTransport.Classify(true, status), Is.EqualTo(ModelResponseKind.Error), $"HTTP {status} (이어 받기)");
            }
            Assert.That(UnityWebRequestModelTransport.Classify(false, 206), Is.EqualTo(ModelResponseKind.Error),
                "처음부터 청했는데 일부만 오면 받지 않는다");
            Assert.That(UnityWebRequestModelTransport.Classify(false, 416), Is.EqualTo(ModelResponseKind.Error));
        }

        [Test]
        public void ErrorBodyIsTakenBackOutOfThePartFile()
        {
            // 300바이트를 받아 둔 뒤, 오류 응답의 본문 80바이트가 뒤에 붙은 상황.
            WritePart(380);

            Assert.That(UnityWebRequestModelTransport.RestorePart(Part, 300), Is.True);
            Assert.That(new FileInfo(Part).Length, Is.EqualTo(300), "요청 전의 길이로 되돌린다");

            // 처음부터 받던 중이었으면 남길 것이 없다.
            Assert.That(UnityWebRequestModelTransport.RestorePart(Part, 0), Is.True);
            Assert.That(File.Exists(Part), Is.False);
            Assert.That(UnityWebRequestModelTransport.RestorePart(Part, 0), Is.True, "파일이 없어도 된다");
        }

        [Test]
        public void PartShorterThanBeforeCannotBeRestored()
        {
            WritePart(100);

            Assert.That(UnityWebRequestModelTransport.RestorePart(Part, 300), Is.False, "받아 둔 것이 사라졌으면 그 파일은 쓰지 못한다");
            Assert.That(UnityWebRequestModelTransport.RestorePart(Path.Combine(_folder, "none.part"), 300), Is.False);
        }

        [Test]
        public void TimeSpentInTheBackgroundIsNotCountedAsAStall()
        {
            // 평소: 앞 반복이 방금 전이면 마지막으로 받은 시각은 그대로다.
            Assert.That(UnityWebRequestModelTransport.AfterPause(100f, 119.98f, 120f), Is.EqualTo(100f));
            // 앱이 10분 동안 뒤에 있다 돌아왔다. 돌아온 지금부터 다시 센다.
            Assert.That(UnityWebRequestModelTransport.AfterPause(100f, 120f, 720f), Is.EqualTo(720f),
                "뒤에 있던 시간 때문에 돌아오자마자 끊김으로 보지 않는다");
            Assert.That(UnityWebRequestModelTransport.PauseGapSeconds, Is.LessThan(UnityWebRequestModelTransport.StallSeconds));
        }

        // ---------- 두 스위치 ----------

        [Test]
        public void DownloadOfferAndDeviceModelSwitchesAreSetTogetherInTheScenes()
        {
            // 로딩 화면의 "받을지 묻기"와 셸의 "기기 안의 모델 쓰기"는 서로 다른 씬에 있다. 한쪽만 켜면
            // 받아 놓고 쓰지 않거나, 쓰려는데 받을 길이 없다. 씬 파일에 값이 없으면 꺼짐(기본값)이다.
            bool offer = SceneFlag("Assets/Jamkkaebi/Scenes/Loading.unity", "_offerModelDownload");
            bool use = SceneFlag("Assets/Jamkkaebi/Scenes/UIPrototype.unity", "_deviceSlmEnabled");

            Assert.That(offer, Is.EqualTo(use), "두 스위치는 함께 켜고 끈다");
        }

        private static bool SceneFlag(string scenePath, string field)
        {
            Match match = Regex.Match(File.ReadAllText(scenePath), @"^\s*" + Regex.Escape(field) + @":\s*(\d+)\s*$", RegexOptions.Multiline);
            return match.Success && match.Groups[1].Value != "0";
        }

        /// <summary>정해 둔 크기만큼 파일에 써 주는 대역. 중간에 멈추거나 이어 받기를 거절하게 할 수 있다.</summary>
        private sealed class FakeTransport : IModelDownloadTransport
        {
            public long TotalBytes = Size;
            public long? StopAfter;
            public bool RejectResume;
            public readonly List<long> ResumeFroms = new List<long>();

            public IEnumerator Download(string url, string partPath, long resumeFrom, Action<long> received,
                Action<ModelTransferResult> done)
            {
                ResumeFroms.Add(resumeFrom);
                if (resumeFrom > 0 && RejectResume)
                {
                    done(ModelTransferResult.Failed("서버가 이어 받기를 받아 주지 않았습니다.", true));
                    yield break;
                }
                long until = StopAfter.HasValue ? Math.Min(StopAfter.Value, TotalBytes) : TotalBytes;
                using (var stream = new FileStream(partPath, resumeFrom > 0 ? FileMode.Append : FileMode.Create))
                {
                    long written = resumeFrom;
                    while (written < until)
                    {
                        int chunk = (int)Math.Min(100, until - written);
                        stream.Write(new byte[chunk], 0, chunk);
                        written += chunk;
                        received(written);
                        yield return null;
                    }
                }
                done(StopAfter.HasValue && until < TotalBytes
                    ? ModelTransferResult.Failed("연결이 끊겼습니다.")
                    : ModelTransferResult.Done());
            }
        }
    }
}
