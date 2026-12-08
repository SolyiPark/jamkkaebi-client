using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 플레이어가 설정창에서 고르는 값. 계정이 아니라 기기에 남는다(로그아웃·다른 계정 로그인 뒤에도 그대로).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>값을 바꾸면 곧바로 <see cref="Apply"/>로 적용한 뒤 <see cref="Changed"/>로 알린다. 켜기/끄기는 곧바로 기기에 저장한다.
    /// 음량은 슬라이더를 끄는 동안 자주 바뀌므로 디스크 저장은 <see cref="Save"/>(설정창을 닫을 때·앱이 뒤로 갈 때)로 미룬다.</item>
    /// <item>소리는 전체·배경음·효과음마다 음량(0~1)과 켜기/끄기가 따로 있다. 끄면 음량은 그대로 두고 소리만 낸다/안 낸다.</item>
    /// <item>전체는 <see cref="AudioListener.volume"/>에 적용한다(끄면 0). 배경음·효과음은 값만 남긴다.
    /// 배경음·효과음은 <see cref="Audio.SoundManager"/>가 <see cref="MusicOutput"/>·<see cref="EffectsOutput"/>를 음량으로 쓴다.</item>
    /// <item>절전 모드는 목표 프레임을 <see cref="NormalFrameRate"/>에서 <see cref="PowerSaveFrameRate"/>로 낮춘다.</item>
    /// <item>AI 대화와 Wi-Fi에서만 받기는 대사 모델(LLMUnity)을 다루는 셸·로딩 화면이 읽는다. AI 대화는 다음에 앱을 켤 때부터 적용된다.</item>
    /// <item>진동은 <see cref="Haptics"/>가 읽는다.</item>
    /// </list>
    /// </remarks>
    public sealed class GameSettings
    {
        /// <summary>보통 목표 프레임.</summary>
        public const int NormalFrameRate = 60;

        /// <summary>절전 모드의 목표 프레임.</summary>
        public const int PowerSaveFrameRate = 30;

        private const string Prefix = "jamkkaebi.settings.";
        internal const string MasterVolumeKey = Prefix + "masterVolume";
        internal const string MasterKey = Prefix + "master";
        internal const string MusicVolumeKey = Prefix + "musicVolume";
        internal const string MusicKey = Prefix + "music";
        internal const string EffectsVolumeKey = Prefix + "effectsVolume";
        internal const string EffectsKey = Prefix + "effects";
        internal const string VibrationKey = Prefix + "vibration";
        internal const string PowerSaveKey = Prefix + "powerSave";
        internal const string AiDialogueKey = Prefix + "aiDialogue";
        internal const string ModelWifiOnlyKey = Prefix + "modelWifiOnly";
        internal const string DebugOverlayKey = Prefix + "debugOverlay";

        private static GameSettings _current;
        private readonly IPreferenceStore _store;
        private bool _unsaved;

        /// <summary>
        /// 앱 전체가 함께 쓰는 설정. 처음 읽을 때 기기의 PlayerPrefs에서 읽고 곧바로 적용한다.
        /// 그래서 셸보다 먼저 뜨는 화면(타이틀)에서 소리를 내도 저장된 전체 음량·끄기를 따른다.
        /// </summary>
        public static GameSettings Current
        {
            get
            {
                if (_current != null) return _current;
                _current = new GameSettings(new PlayerPrefsStore());
                _current.Apply();
                return _current;
            }
        }

        /// <summary>검증용. 앱 전체가 쓸 설정을 바꿔 끼운다. null이면 다음에 읽을 때 기기에서 다시 읽는다.</summary>
        internal static void UseForTests(GameSettings settings) => _current = settings;

        /// <summary>값이 바뀌었다.</summary>
        public event Action Changed;

        /// <summary>전체 음량(0~1).</summary>
        public float MasterVolume { get; private set; }

        /// <summary>소리를 낼지. 끄면 배경음·효과음 모두 나지 않는다.</summary>
        public bool Master { get; private set; }

        /// <summary>배경음 음량(0~1).</summary>
        public float MusicVolume { get; private set; }

        /// <summary>배경음을 켤지.</summary>
        public bool Music { get; private set; }

        /// <summary>효과음 음량(0~1).</summary>
        public float EffectsVolume { get; private set; }

        /// <summary>효과음을 켤지.</summary>
        public bool Effects { get; private set; }

        /// <summary>배경음 소리에 줄 음량. 꺼져 있으면 0이다. 전체 음량은 <see cref="AudioListener"/>가 따로 곱한다.</summary>
        public float MusicOutput => Music ? MusicVolume : 0f;

        /// <summary>효과음 소리에 줄 음량. 꺼져 있으면 0이다. 전체 음량은 <see cref="AudioListener"/>가 따로 곱한다.</summary>
        public float EffectsOutput => Effects ? EffectsVolume : 0f;

        /// <summary>진동을 쓸지.</summary>
        public bool Vibration { get; private set; }

        /// <summary>절전 모드(낮은 프레임).</summary>
        public bool PowerSave { get; private set; }

        /// <summary>도깨비 대사를 기기 안의 언어 모델로 만들지. 끄면 규칙 기반 기본 대사만 쓴다.</summary>
        public bool AiDialogue { get; private set; }

        /// <summary>대사 모델을 Wi-Fi에서만 받을지. 켜져 있으면 모바일 데이터로는 받지 않고 묻지도 않는다.</summary>
        public bool ModelWifiOnly { get; private set; }

        /// <summary>
        /// 개발용. 디버그 기록을 화면에 띄울지. 개발 빌드(<see cref="DevMode.Available"/>)에서만 읽고, 설치 뒤 첫 로딩부터 보이도록 기본은 켬이다.
        /// </summary>
        public bool DebugOverlay { get; private set; }

        /// <summary>지금 값의 목표 프레임.</summary>
        public int TargetFrameRate => PowerSave ? PowerSaveFrameRate : NormalFrameRate;

        /// <exception cref="ArgumentNullException">store가 null인 경우.</exception>
        public GameSettings(IPreferenceStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            MasterVolume = ReadVolume(MasterVolumeKey);
            Master = ReadFlag(MasterKey, true);
            MusicVolume = ReadVolume(MusicVolumeKey);
            Music = ReadFlag(MusicKey, true);
            EffectsVolume = ReadVolume(EffectsVolumeKey);
            Effects = ReadFlag(EffectsKey, true);
            Vibration = ReadFlag(VibrationKey, true);
            PowerSave = ReadFlag(PowerSaveKey, false);
            AiDialogue = ReadFlag(AiDialogueKey, true);
            ModelWifiOnly = ReadFlag(ModelWifiOnlyKey, true);
            DebugOverlay = ReadFlag(DebugOverlayKey, true);
        }

        public void SetMasterVolume(float volume)
        {
            if (TryChangeVolume(MasterVolumeKey, MasterVolume, ref volume)) MasterVolume = volume;
            else return;
            CommitVolume();
        }

        public void SetMaster(bool on)
        {
            if (Master == on) return;
            Master = on;
            WriteFlag(MasterKey, on);
        }

        public void SetMusicVolume(float volume)
        {
            if (TryChangeVolume(MusicVolumeKey, MusicVolume, ref volume)) MusicVolume = volume;
            else return;
            CommitVolume();
        }

        public void SetEffectsVolume(float volume)
        {
            if (TryChangeVolume(EffectsVolumeKey, EffectsVolume, ref volume)) EffectsVolume = volume;
            else return;
            CommitVolume();
        }

        public void SetMusic(bool on)
        {
            if (Music == on) return;
            Music = on;
            WriteFlag(MusicKey, on);
        }

        public void SetEffects(bool on)
        {
            if (Effects == on) return;
            Effects = on;
            WriteFlag(EffectsKey, on);
        }

        public void SetVibration(bool on)
        {
            if (Vibration == on) return;
            Vibration = on;
            WriteFlag(VibrationKey, on);
        }

        public void SetPowerSave(bool on)
        {
            if (PowerSave == on) return;
            PowerSave = on;
            WriteFlag(PowerSaveKey, on);
        }

        public void SetAiDialogue(bool on)
        {
            if (AiDialogue == on) return;
            AiDialogue = on;
            WriteFlag(AiDialogueKey, on);
        }

        public void SetModelWifiOnly(bool on)
        {
            if (ModelWifiOnly == on) return;
            ModelWifiOnly = on;
            WriteFlag(ModelWifiOnlyKey, on);
        }

        public void SetDebugOverlay(bool on)
        {
            if (DebugOverlay == on) return;
            DebugOverlay = on;
            WriteFlag(DebugOverlayKey, on);
        }

        /// <summary>음량과 목표 프레임을 지금 값으로 적용한다. 셸이 뜰 때 한 번 부르고, 값이 바뀔 때마다 스스로 부른다.</summary>
        public void Apply()
        {
            AudioListener.volume = Master ? MasterVolume : 0f;
            Application.targetFrameRate = TargetFrameRate;
        }

        // 손상된 값(NaN·범위 밖)은 기본값(1)이나 가까운 끝으로 고친다.
        private float ReadVolume(string key)
        {
            float volume = _store.GetFloat(key, 1f);
            return float.IsNaN(volume) ? 1f : Mathf.Clamp01(volume);
        }

        // NaN은 무시하고 범위 밖은 끝으로 맞춘다. 값이 바뀌면 기기에 쓰고 true를 돌려준다(저장·알림은 부르는 쪽이 한다).
        private bool TryChangeVolume(string key, float current, ref float volume)
        {
            volume = float.IsNaN(volume) ? current : Mathf.Clamp01(volume);
            if (Mathf.Approximately(volume, current)) return false;
            _store.SetFloat(key, volume);
            return true;
        }

        private bool ReadFlag(string key, bool fallback) => _store.GetInt(key, fallback ? 1 : 0) != 0;

        private void WriteFlag(string key, bool on)
        {
            _store.SetInt(key, on ? 1 : 0);
            Commit();
        }

        /// <summary>아직 디스크에 쓰지 않은 값(음량)을 저장한다. 쓸 것이 없으면 아무 일도 하지 않는다.</summary>
        public void Save()
        {
            if (!_unsaved) return;
            _store.Save();
            _unsaved = false;
        }

        private void Commit()
        {
            _store.Save();
            _unsaved = false;
            Apply();
            Changed?.Invoke();
        }

        // 음량은 적용·알림만 바로 하고 디스크 저장은 Save로 미룬다.
        private void CommitVolume()
        {
            _unsaved = true;
            Apply();
            Changed?.Invoke();
        }
    }
}
