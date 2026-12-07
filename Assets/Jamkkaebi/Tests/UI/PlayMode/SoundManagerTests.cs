using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Common.Audio;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 사운드 매니저가 라이브러리의 파일을 설정창 음량대로 내는지, 파일이 없거나 꺼졌으면 조용한지,
    /// 배경음을 바꾸고 끄는지, 버튼·화면 컴포넌트가 부르는지 확인한다.
    /// </summary>
    /// <remarks>
    /// 소리가 실제로 들리는지는 보지 않는다(배치 실행에는 소리 장치가 없을 수 있다). 소리통에 실린 파일과 크기만 본다.
    /// 설정은 메모리에 두고, 라이브러리와 소리 파일은 테스트가 만든다.
    /// </remarks>
    public sealed class SoundManagerTests
    {
        private readonly List<Object> _created = new List<Object>();
        private GameSettings _settings;
        private SoundLibrary _library;
        private AudioClip _tap;
        private AudioClip _home;
        private AudioClip _workbench;

        [SetUp]
        public void SetUp()
        {
            _settings = new GameSettings(new MemoryPreferenceStore());
            GameSettings.UseForTests(_settings);
            _library = ScriptableObject.CreateInstance<SoundLibrary>();
            _created.Add(_library);
            _library.EnsureEntries();
            _tap = NewClip("tap");
            _home = NewClip("home");
            _workbench = NewClip("workbench");
            SetField(_library.Find(SoundEffect.UiTap), "_clips", new[] { _tap });
            SetField(_library.Find(SoundEffect.UiTap), "_volume", .5f);
            SetField(_library.Find(MusicTrack.MainTheme), "_clip", _home);
            SetField(_library.Find(MusicTrack.MainTheme), "_volume", .8f);
            SetField(_library.Find(MusicTrack.Workbench), "_clip", _workbench);
            SoundManager.UseLibraryForTests(_library);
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

        [Test]
        public void Play_UsesTheClipAndTheEffectsVolume()
        {
            _settings.SetEffectsVolume(.6f);

            Assert.That(SoundManager.Play(SoundEffect.UiTap), Is.True);
            AudioSource voice = SoundManager.InstanceForTests.VoicesForTests.Single(v => v.clip != null);
            Assert.That(voice.clip, Is.SameAs(_tap));
            Assert.That(voice.volume, Is.EqualTo(.5f * .6f).Within(.0001f), "줄의 크기와 설정창 효과음 음량을 곱한다");
            Assert.That(voice.spatialBlend, Is.EqualTo(0f));

            Assert.That(SoundManager.Play(SoundEffect.UiTap), Is.False, "바로 다시 부르면 겹쳐 내지 않는다");
            Assert.That(SoundManager.Play(SoundEffect.UiBack), Is.False, "파일이 없는 이름은 조용하다");
            Assert.That(SoundManager.Play(SoundEffect.None), Is.False);
        }

        [UnityTest]
        public IEnumerator Play_IsSilentWhenEffectsAreOff()
        {
            _settings.SetEffects(false);
            Assert.That(SoundManager.Play(SoundEffect.UiTap), Is.False);
            _settings.SetEffects(true);
            _settings.SetEffectsVolume(0f);
            Assert.That(SoundManager.Play(SoundEffect.UiTap), Is.False, "음량이 0이어도 내지 않는다");
            _settings.SetEffectsVolume(1f);
            yield return null;
            Assert.That(SoundManager.Play(SoundEffect.UiTap), Is.True);
        }

        [UnityTest]
        public IEnumerator Music_FadesInSwitchesFollowsTheSettingsAndStops()
        {
            SoundManager.PlayMusic(MusicTrack.MainTheme, 0f);
            Assert.That(SoundManager.CurrentMusic, Is.EqualTo(MusicTrack.MainTheme));
            SoundManager manager = SoundManager.InstanceForTests;
            AudioSource home = manager.ActiveMusicForTests;
            Assert.That(home.clip, Is.SameAs(_home));
            Assert.That(home.loop, Is.True);
            Assert.That(home.volume, Is.EqualTo(.8f).Within(.0001f));

            SoundManager.PlayMusic(MusicTrack.MainTheme);
            Assert.That(manager.ActiveMusicForTests, Is.SameAs(home), "같은 배경음은 처음부터 다시 틀지 않는다");

            // 설정창의 배경음 음량·끄기를 다음 프레임부터 따른다.
            _settings.SetMusicVolume(.5f);
            yield return null;
            Assert.That(home.volume, Is.EqualTo(.4f).Within(.0001f));
            _settings.SetMusic(false);
            yield return null;
            Assert.That(home.volume, Is.EqualTo(0f));
            Assert.That(home.clip, Is.SameAs(_home), "끄더라도 멈추지 않아 다시 켜면 이어 들린다");
            _settings.SetMusic(true);
            _settings.SetMusicVolume(1f);

            // 다른 배경음으로 바꾸면 앞의 것은 잦아들고 새 것이 커진다.
            SoundManager.PlayMusic(MusicTrack.Workbench, .2f);
            Assert.That(SoundManager.CurrentMusic, Is.EqualTo(MusicTrack.Workbench));
            AudioSource workbench = manager.ActiveMusicForTests;
            Assert.That(workbench, Is.Not.SameAs(home));
            Assert.That(workbench.clip, Is.SameAs(_workbench));
            Assert.That(workbench.volume, Is.EqualTo(0f), "0부터 커진다");
            yield return WaitSeconds(.4f);
            Assert.That(workbench.volume, Is.EqualTo(1f).Within(.0001f));
            Assert.That(home.clip, Is.Null, "다 잦아든 소리통은 비운다");

            // 파일이 없는 배경음을 부르면 흐르던 것만 잦아든다.
            SoundManager.PlayMusic(MusicTrack.Collection, 0f);
            Assert.That(SoundManager.CurrentMusic, Is.EqualTo(MusicTrack.None));
            yield return null;
            Assert.That(workbench.clip, Is.Null);

            SoundManager.PlayMusic(MusicTrack.MainTheme, 0f);
            SoundManager.StopMusic(0f);
            Assert.That(SoundManager.CurrentMusic, Is.EqualTo(MusicTrack.None));
        }

        [UnityTest]
        public IEnumerator StoppingDuringACrossfadeSilencesBothTracksAtOnce()
        {
            SoundManager.PlayMusic(MusicTrack.MainTheme, 0f);
            SoundManager manager = SoundManager.InstanceForTests;
            AudioSource home = manager.ActiveMusicForTests;
            SoundManager.PlayMusic(MusicTrack.Workbench, 1f);
            AudioSource workbench = manager.ActiveMusicForTests;
            yield return null;
            Assume.That(home.clip, Is.Not.Null, "앞의 곡은 아직 잦아드는 중");

            SoundManager.StopMusic(0f);
            Assert.That(SoundManager.CurrentMusic, Is.EqualTo(MusicTrack.None));
            Assert.That(home.clip, Is.Null, "잦아들던 앞의 곡도 바로 멈춘다");
            Assert.That(workbench.clip, Is.Null);

            // 잦아들며 멈추는 중에 바로 멈추기를 부르면 그것을 따른다.
            SoundManager.PlayMusic(MusicTrack.MainTheme, 0f);
            AudioSource again = manager.ActiveMusicForTests;
            SoundManager.StopMusic(1f);
            yield return null;
            Assume.That(again.clip, Is.Not.Null);
            SoundManager.StopMusic(0f);
            Assert.That(again.clip, Is.Null);
        }

        [UnityTest]
        public IEnumerator SceneMusicInsideATabWaitsForTheShellToShowIt()
        {
            var tab = new GameObject("Tab", typeof(TabHostStandIn));
            _created.Add(tab);
            tab.SetActive(false);
            var child = new GameObject("Root");
            child.transform.SetParent(tab.transform, false);
            var music = child.AddComponent<SceneMusic>();
            SetField(music, "_track", MusicTrack.Workbench);
            tab.SetActive(true);
            Assert.That(SoundManager.CurrentMusic, Is.EqualTo(MusicTrack.None), "숨은 채 켜진 탭은 곡을 바꾸지 않는다");

            music.Play();
            Assert.That(SoundManager.CurrentMusic, Is.EqualTo(MusicTrack.Workbench), "셸이 보일 때 부른다");
            yield return null;
        }

        private sealed class TabHostStandIn : MonoBehaviour, ISceneMusicHost
        {
        }

        [UnityTest]
        public IEnumerator Components_PlayTheirSounds()
        {
            var buttonObject = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
            _created.Add(buttonObject);
            ButtonSound sound = ButtonSound.Attach(buttonObject.GetComponent<Button>());
            Assert.That(sound.Sound, Is.EqualTo(SoundEffect.UiTap));
            Assert.That(ButtonSound.Attach(buttonObject.GetComponent<Button>(), SoundEffect.UiBack), Is.SameAs(sound), "두 번 붙이지 않는다");
            sound.Sound = SoundEffect.UiTap;
            buttonObject.GetComponent<Button>().onClick.Invoke();
            Assert.That(SoundManager.InstanceForTests.VoicesForTests.Any(v => v.clip == _tap), Is.True, "누르면 소리를 낸다");

            // 타이틀에서 틀어 둔 대표곡은 홈 화면의 SceneMusic이 같은 곡이라 다시 틀지 않고 이어진다.
            SoundManager.PlayMusic(MusicTrack.MainTheme, 0f);
            AudioSource title = SoundManager.InstanceForTests.ActiveMusicForTests;
            yield return null;
            float playedBefore = title.time;

            var screen = new GameObject("Screen");
            _created.Add(screen);
            screen.SetActive(false);
            var music = screen.AddComponent<SceneMusic>();
            SetField(music, "_track", MusicTrack.MainTheme);
            SetField(music, "_stopOnDisable", true);
            screen.SetActive(true);
            Assert.That(SoundManager.CurrentMusic, Is.EqualTo(MusicTrack.MainTheme), "화면이 켜지면 그 배경음으로 바꾼다");
            Assert.That(SoundManager.InstanceForTests.ActiveMusicForTests, Is.SameAs(title), "같은 곡이면 소리통을 바꾸지 않는다");
            Assert.That(title.time, Is.GreaterThanOrEqualTo(playedBefore), "처음부터 다시 틀지 않는다");
            screen.SetActive(false);
            Assert.That(SoundManager.CurrentMusic, Is.EqualTo(MusicTrack.None), "Stop On Disable이면 꺼질 때 멈춘다");
            yield return null;
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end) yield return null;
        }

        private AudioClip NewClip(string name)
        {
            AudioClip clip = AudioClip.Create(name, 44100, 1, 44100, false);
            _created.Add(clip);
            return clip;
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
