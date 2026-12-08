using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Friends;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Tests.UI.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 실제 친구 씬에서 방문 중 친구의 도깨비를 누르면 상세 화면이 방문 HUD 위에 뜨고, 그 도깨비를 다시 누르면 인사를 다시 청하고,
    /// 친구 화면이 다시 그려져도 남으며, 닫거나 방문을 나가면 HUD와 셸 상태가 돌아오는지 확인한다.
    /// 누름 소리는 열 때만 나고, 다시 눌러 받은 인사에는 말소리가 나는지도 본다.
    /// </summary>
    /// <remarks>
    /// 친구 씬만 단독으로 연다(셸 없음, 모의 모드). 대사는 그 자리에서 답하는 대역으로 바꿔 끼운다.
    /// 소리는 테스트가 만든 라이브러리로 바꿔 끼우고, 소리통에 실린 파일만 본다(배치 실행에는 소리 장치가 없을 수 있다).
    /// 상세 화면 자체의 동작(기다리는 동안의 누름, 붙잡기, 늦은 대사)은 EditMode의 <c>FriendDokkaebiDetailScreenTests</c>가 본다.
    /// </remarks>
    public sealed class FriendDokkaebiDetailSceneTests
    {
        private const string FriendsScene = "Friends";
        private const string CanvasName = "Friends UI";
        private const string LayerName = "Dokkaebi Detail Layer";
        private const string ColumnName = "Column";

        private readonly List<Object> _created = new List<Object>();
        private FriendsPresenter _presenter;
        private MirrorSceneRoot _root;
        private AudioClip _tapSound;
        private AudioClip _talkSound;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_SERVER_URL")))
                Assert.Ignore("서버 주소가 설정돼 있습니다. 이 테스트는 모의 모드로 돕니다.");
            yield return SceneManager.LoadSceneAsync(FriendsScene, LoadSceneMode.Single);
            _presenter = Object.FindFirstObjectByType<FriendsPresenter>();
            Assert.That(_presenter, Is.Not.Null, "친구 씬에 FriendsPresenter가 있어야 한다");
            _root = _presenter.GetComponent<MirrorSceneRoot>();
            UseTestSounds();
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            SoundManager.UseLibraryForTests(null);
            GameSettings.UseForTests(null);
            foreach (Object created in _created)
                if (created) Object.Destroy(created);
            _created.Clear();
        }

        [UnityTest]
        public IEnumerator TappingAFriendsSpiritShowsTheDetailOverTheHiddenVisitHud()
        {
            FriendProfile friend = _presenter.State.Friends[0];
            bool lockedBeforeVisit = _root.NavigationLocked;
            _presenter.Visit(friend);
            yield return WaitFor(() => _presenter.Page == "Visit" && !_presenter.VisitSession.Loading && Spirit() != null,
                "방문 전시의 도깨비");
            yield return WaitFor(() => LoadingOverlay.CurrentStage == LoadingOverlayStage.Hidden, "로딩 화면이 사라짐");
            FriendDokkaebiDetailScreen detail = _presenter.DokkaebiDetail;
            var dialogue = new RecordingDialogueSource();
            detail.SetDialogueSource(dialogue);
            bool barsBeforeOpen = _root.HideShellBars;
            VisitObject spirit = Spirit();

            Assert.That(Tap(spirit), Is.True, "도깨비 몸통을 누르면 고른다");

            Assert.That(detail.IsOpen, Is.True);
            Assert.That(detail.RelicId, Is.EqualTo(spirit.Placement.Id));
            Assert.That(_presenter.Rebuilder.Held, Is.SameAs(spirit));
            Assert.That(detail.View.Panel.gameObject.activeSelf, Is.False, "아래 판은 없다");
            Assert.That(detail.View.WorkbenchButton.gameObject.activeInHierarchy, Is.False, "친구의 도깨비는 작업대로 가지 않는다");
            Assert.That(detail.View.BubbleLabel.text, Is.EqualTo("Visit"), "열면서 인사한다");
            Assert.That(LoadedSounds(), Has.Member(_tapSound), "열 때 누름 소리를 낸다");
            Assert.That(LoadedSounds(), Has.No.Member(_talkSound), "열 때의 첫 인사에는 말소리를 더하지 않는다");
            Assert.That(_root.NavigationLocked, Is.True);
            Assert.That(_root.HideShellBars, Is.True);
            AssertDetailOverTheHiddenHud(detail);

            // 카메라가 도깨비로 다가간 뒤에 그 도깨비를 다시 누르면 인사를 다시 청한다.
            yield return null;
            yield return null;
            ClearLoadedSounds();
            Assert.That(Tap(spirit), Is.True, "붙잡은 도깨비를 누르면 받는다");
            Assert.That(dialogue.Requests, Is.EqualTo(new[] { (spirit.Placement.Id, SpiritDialogueInput.Visit),
                (spirit.Placement.Id, SpiritDialogueInput.Visit) }));
            Assert.That(detail.IsOpen, Is.True);
            Assert.That(LoadedSounds(), Has.No.Member(_tapSound), "다시 누를 때는 누름 소리를 내지 않는다");
            Assert.That(LoadedSounds(), Has.Member(_talkSound), "다시 눌러 받은 인사에는 말소리를 낸다");

            // 친구 화면이 다시 그려져도(여기서는 방문 보상 요청과 응답) 상세 화면 층은 그대로 남고 HUD는 숨은 채다.
            Transform layer = Layer();
            Assert.That(_presenter.State.VisitClaimed, Is.False, "보상을 받기 전이어야 응답이 화면을 다시 그린다");
            _presenter.Buttons["VisitReward"].onClick.Invoke();
            yield return WaitFor(() => _presenter.State.VisitClaimed, "방문 보상 응답");
            yield return null;
            Assert.That(Layer(), Is.SameAs(layer), "다시 그려도 상세 화면 층을 지우지 않는다");
            Assert.That(detail.IsOpen, Is.True);
            AssertDetailOverTheHiddenHud(detail);

            detail.View.CloseButton.onClick.Invoke();
            Assert.That(detail.IsOpen, Is.False);
            Assert.That(detail.View.IsVisible, Is.False);
            Assert.That(Column().gameObject.activeSelf, Is.True, "닫으면 방문 HUD가 돌아온다");
            Assert.That(_presenter.Rebuilder.Held, Is.Null);
            Assert.That(_root.NavigationLocked, Is.True, "방문 중이므로 탭 이동은 잠긴 채 둔다");
            Assert.That(_root.HideShellBars, Is.EqualTo(barsBeforeOpen));

            // 열린 채 방문을 나가면 함께 닫히고, 셸은 방문 전의 값으로 돌아온다.
            Assert.That(Tap(Spirit()), Is.True);
            Assert.That(detail.IsOpen, Is.True);
            _presenter.Show("Friends");
            yield return WaitFor(() => _presenter.Page == "Friends", "방문 화면에서 나옴");
            Assert.That(detail.IsOpen, Is.False);
            Assert.That(_root.NavigationLocked, Is.EqualTo(lockedBeforeVisit));
            Assert.That(_root.HideShellBars, Is.EqualTo(barsBeforeOpen));
            yield return WaitFor(() => LoadingOverlay.CurrentStage == LoadingOverlayStage.Hidden, "로딩 화면이 사라짐");
        }

        private void AssertDetailOverTheHiddenHud(FriendDokkaebiDetailScreen detail)
        {
            Transform layer = Layer();
            RectTransform column = Column();
            Assert.That(layer, Is.Not.Null, "친구 캔버스에 상세 화면 층이 있다");
            Assert.That(detail.View.IsVisible, Is.True);
            Assert.That(detail.View.CloseButton.transform.IsChildOf(layer), Is.True, "상세 화면은 그 층에 그린다");
            Assert.That(column.gameObject.activeSelf, Is.False, "열려 있는 동안 방문 HUD(보상·선물·관리)를 숨긴다");
            Assert.That(layer.GetSiblingIndex(), Is.GreaterThan(column.GetSiblingIndex()), "상세 화면은 방문 HUD 위에 그린다");
        }

        /// <summary>효과음을 메모리 설정과 테스트가 만든 라이브러리(누름 소리·말소리만 있음)로 바꿔 끼운다.</summary>
        private void UseTestSounds()
        {
            GameSettings.UseForTests(new GameSettings(new MemoryPreferenceStore()));
            var library = ScriptableObject.CreateInstance<SoundLibrary>();
            _created.Add(library);
            library.EnsureEntries();
            _tapSound = NewClip("tap");
            _talkSound = NewClip("talk");
            SetField(library.Find(SoundEffect.DokkaebiTap), "_clips", new[] { _tapSound });
            SetField(library.Find(SoundEffect.DokkaebiTalk), "_clips", new[] { _talkSound });
            SoundManager.UseLibraryForTests(library);
        }

        /// <summary>지금 소리통에 실린 파일들. 아직 아무 소리도 내지 않았으면 비어 있다.</summary>
        private static AudioClip[] LoadedSounds()
        {
            SoundManager manager = SoundManager.InstanceForTests;
            return manager ? manager.VoicesForTests.Where(voice => voice.clip).Select(voice => voice.clip).ToArray()
                : Array.Empty<AudioClip>();
        }

        /// <summary>앞에서 낸 소리를 소리통에서 비운다. 그 뒤에 실린 파일만 보려고 쓴다.</summary>
        private static void ClearLoadedSounds()
        {
            SoundManager manager = SoundManager.InstanceForTests;
            if (!manager) return;
            foreach (AudioSource voice in manager.VoicesForTests)
            {
                voice.Stop();
                voice.clip = null;
            }
        }

        private AudioClip NewClip(string name)
        {
            AudioClip clip = AudioClip.Create(name, 44100, 1, 44100, false);
            _created.Add(clip);
            return clip;
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private VisitObject Spirit() =>
            _presenter.Rebuilder.Views.Keys.FirstOrDefault(obj => obj.Placement.IsSpirit && obj.Placement.Id > 0);

        /// <summary>그 도깨비의 몸통 가운데를 누른다. 친구 화면이 렌더 텍스처 좌표로 넘기는 것과 같은 좌표다.</summary>
        private bool Tap(VisitObject spirit)
        {
            FriendExhibitionRebuilder rebuilder = _presenter.Rebuilder;
            Transform view = rebuilder.ViewOf(spirit);
            Vector3 body = view.position + view.up * (rebuilder.BodyHeightOf(spirit, .45f) * .5f);
            return rebuilder.SelectAtTexturePoint(_root.sceneCamera.WorldToScreenPoint(body));
        }

        private Transform Canvas() => _presenter.transform.Find(CanvasName);

        private Transform Layer() => Canvas().Find(LayerName);

        /// <summary>지금의 방문 HUD 열. 다시 그리면 앞의 열은 그 프레임이 끝날 때 지워지므로 가장 뒤의 것을 고른다.</summary>
        private RectTransform Column() => Canvas().Cast<Transform>().Last(child => child.name == ColumnName) as RectTransform;

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            float until = Time.realtimeSinceStartup + 10f;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > until) Assert.Fail(what + "을(를) 기다리다 시간이 지났다");
                yield return null;
            }
        }
    }
}
