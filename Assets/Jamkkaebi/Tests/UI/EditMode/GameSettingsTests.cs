using Jamkkaebi.Scripts.UI.Common;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 설정값의 기본값, 기기에 남기기·다시 읽기, 범위 밖 값 고치기, 바뀐 값의 적용(음량·목표 프레임)과 알림, 진동 설정을 확인한다.
    /// 기기의 PlayerPrefs 대신 메모리에 둔다. 실제 기기의 소리·진동은 여기서 알 수 없다.
    /// </summary>
    public sealed class GameSettingsTests
    {
        private float _volumeBefore;
        private int _frameRateBefore;

        [SetUp]
        public void SetUp()
        {
            _volumeBefore = AudioListener.volume;
            _frameRateBefore = Application.targetFrameRate;
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.UseForTests(null);
            Haptics.VibrateOverride = null;
            AudioListener.volume = _volumeBefore;
            Application.targetFrameRate = _frameRateBefore;
        }

        [Test]
        public void Defaults_TurnEverythingOnExceptPowerSave()
        {
            var settings = new GameSettings(new MemoryPreferenceStore());

            Assert.That(settings.MasterVolume, Is.EqualTo(1f));
            Assert.That(settings.Master, Is.True);
            Assert.That(settings.MusicVolume, Is.EqualTo(1f));
            Assert.That(settings.EffectsVolume, Is.EqualTo(1f));
            Assert.That(settings.Music, Is.True);
            Assert.That(settings.Effects, Is.True);
            Assert.That(settings.Vibration, Is.True);
            Assert.That(settings.PowerSave, Is.False);
            Assert.That(settings.AiDialogue, Is.True);
            Assert.That(settings.ModelWifiOnly, Is.True, "1.5GB를 모바일 데이터로 받지 않는 것이 기본이다");
            Assert.That(settings.DebugOverlay, Is.True, "개발 빌드는 설치 뒤 첫 로딩부터 기록을 화면에 띄운다");
            Assert.That(settings.TargetFrameRate, Is.EqualTo(GameSettings.NormalFrameRate));
            Assert.Throws<System.ArgumentNullException>(() => new GameSettings(null));
        }

        [Test]
        public void Changes_AreSavedAndReadBack()
        {
            var store = new MemoryPreferenceStore();
            var settings = new GameSettings(store);
            int changed = 0;
            settings.Changed += () => changed++;

            settings.SetMasterVolume(.25f);
            settings.SetMaster(false);
            settings.SetMusicVolume(.5f);
            settings.SetMusic(false);
            settings.SetEffectsVolume(.75f);
            settings.SetEffects(false);
            settings.SetVibration(false);
            settings.SetPowerSave(true);
            settings.SetAiDialogue(false);
            settings.SetModelWifiOnly(false);
            Assert.That(changed, Is.EqualTo(10));
            Assert.That(store.SaveCount, Is.EqualTo(7), "켜기/끄기는 바꿀 때마다 기기에 쓴다(앞서 바꾼 음량도 함께 쓴다)");

            // 같은 값은 다시 쓰거나 알리지 않는다.
            settings.SetMusic(false);
            settings.SetMasterVolume(.25f);
            settings.SetMusicVolume(.5f);
            Assert.That(changed, Is.EqualTo(10));

            var reread = new GameSettings(store);
            Assert.That(reread.MasterVolume, Is.EqualTo(.25f).Within(.0001f));
            Assert.That(reread.Master, Is.False);
            Assert.That(reread.MusicVolume, Is.EqualTo(.5f).Within(.0001f));
            Assert.That(reread.EffectsVolume, Is.EqualTo(.75f).Within(.0001f));
            Assert.That(reread.Music, Is.False);
            Assert.That(reread.Effects, Is.False);
            Assert.That(reread.Vibration, Is.False);
            Assert.That(reread.PowerSave, Is.True);
            Assert.That(reread.AiDialogue, Is.False);
            Assert.That(reread.ModelWifiOnly, Is.False);
        }

        [Test]
        public void VolumeIsAppliedAtOnceButWrittenToDiskOnSave()
        {
            var store = new MemoryPreferenceStore();
            var settings = new GameSettings(store);
            int changed = 0;
            settings.Changed += () => changed++;

            for (int i = 1; i <= 5; i++) settings.SetMusicVolume(i / 10f);
            Assert.That(changed, Is.EqualTo(5), "끄는 동안에도 바로 알린다");
            Assert.That(store.SaveCount, Is.EqualTo(0), "슬라이더를 끄는 동안 디스크에 쓰지 않는다");

            settings.Save();
            Assert.That(store.SaveCount, Is.EqualTo(1));
            settings.Save();
            Assert.That(store.SaveCount, Is.EqualTo(1), "쓸 것이 없으면 다시 쓰지 않는다");
            Assert.That(new GameSettings(store).MusicVolume, Is.EqualTo(.5f).Within(.0001f));
        }

        [Test]
        public void Volume_IsClampedAndBrokenValuesAreRepaired()
        {
            var store = new MemoryPreferenceStore();
            var settings = new GameSettings(store);
            settings.SetMasterVolume(3f);
            Assert.That(settings.MasterVolume, Is.EqualTo(1f));
            settings.SetMasterVolume(-1f);
            Assert.That(settings.MasterVolume, Is.EqualTo(0f));
            settings.SetMasterVolume(float.NaN);
            Assert.That(settings.MasterVolume, Is.EqualTo(0f), "NaN은 무시한다");

            store.SetFloat(GameSettings.MasterVolumeKey, float.NaN);
            Assert.That(new GameSettings(store).MasterVolume, Is.EqualTo(1f), "손상된 값은 기본값으로 읽는다");
            store.SetFloat(GameSettings.MasterVolumeKey, 7f);
            Assert.That(new GameSettings(store).MasterVolume, Is.EqualTo(1f));

            // 배경음·효과음 음량도 같은 규칙을 따른다.
            settings.SetMusicVolume(-2f);
            Assert.That(settings.MusicVolume, Is.EqualTo(0f));
            settings.SetEffectsVolume(float.NaN);
            Assert.That(settings.EffectsVolume, Is.EqualTo(1f), "NaN은 무시한다");
            store.SetFloat(GameSettings.EffectsVolumeKey, float.NaN);
            Assert.That(new GameSettings(store).EffectsVolume, Is.EqualTo(1f), "손상된 값은 기본값으로 읽는다");
        }

        [Test]
        public void Changes_ApplyTheVolumeAndTheFrameRate()
        {
            var settings = new GameSettings(new MemoryPreferenceStore());

            settings.SetMasterVolume(.4f);
            Assert.That(AudioListener.volume, Is.EqualTo(.4f).Within(.0001f));
            settings.SetMaster(false);
            Assert.That(AudioListener.volume, Is.EqualTo(0f), "전체를 끄면 소리가 나지 않는다");
            Assert.That(settings.MasterVolume, Is.EqualTo(.4f).Within(.0001f), "끄더라도 음량은 남는다");
            settings.SetMaster(true);
            Assert.That(AudioListener.volume, Is.EqualTo(.4f).Within(.0001f));

            // 배경음·효과음은 꺼지면 0을, 켜지면 음량을 내준다.
            settings.SetMusicVolume(.3f);
            Assert.That(settings.MusicOutput, Is.EqualTo(.3f).Within(.0001f));
            settings.SetMusic(false);
            Assert.That(settings.MusicOutput, Is.EqualTo(0f));
            settings.SetEffects(false);
            Assert.That(settings.EffectsOutput, Is.EqualTo(0f));

            settings.SetPowerSave(true);
            Assert.That(Application.targetFrameRate, Is.EqualTo(GameSettings.PowerSaveFrameRate));
            settings.SetPowerSave(false);
            Assert.That(Application.targetFrameRate, Is.EqualTo(GameSettings.NormalFrameRate));
        }

        [Test]
        public void Haptics_FollowTheVibrationSetting()
        {
            var settings = new GameSettings(new MemoryPreferenceStore());
            GameSettings.UseForTests(settings);
            int pulses = 0;
            HapticPattern? last = null;
            Haptics.VibrateOverride = pattern =>
            {
                pulses++;
                last = pattern;
            };

            Assert.That(Haptics.Pulse(), Is.True);
            Assert.That(pulses, Is.EqualTo(1));
            Assert.That(last, Is.EqualTo(HapticPattern.Medium), "Pulse는 보통 세기로 떤다");
            Assert.That(Haptics.Play(HapticPattern.Warning), Is.True);
            Assert.That(last, Is.EqualTo(HapticPattern.Warning), "고른 종류로 떤다");
            Assert.That(pulses, Is.EqualTo(2));

            settings.SetVibration(false);
            Assert.That(Haptics.Pulse(), Is.False);
            Assert.That(Haptics.Play(HapticPattern.Failure), Is.False);
            Assert.That(pulses, Is.EqualTo(2), "진동을 끄면 떨지 않는다");
        }
    }
}
