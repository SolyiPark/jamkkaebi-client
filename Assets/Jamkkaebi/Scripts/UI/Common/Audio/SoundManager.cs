using System.Collections.Generic;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common.Audio
{
    /// <summary>
    /// 효과음과 배경음을 내는 곳. 어디서든 <see cref="Play"/>·<see cref="PlayMusic"/>·<see cref="StopMusic"/>로 부른다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>씬에 두지 않는다. 처음 부를 때 한 번 만들고 씬이 바뀌어도 지우지 않는다(DontDestroyOnLoad).
    /// 소리 파일은 사운드 라이브러리(<see cref="SoundLibrary"/>, Resources/SoundLibrary)에서 읽는다.</item>
    /// <item>음량은 설정창 값(<see cref="GameSettings"/>)을 따른다. 효과음은 낼 때의 효과음 음량, 배경음은 매 프레임 배경음 음량을 쓴다.
    /// 전체 음량·전체 끄기는 <see cref="AudioListener"/>가 곱한다.</item>
    /// <item>소리 파일을 넣지 않은 이름은 불러도 아무 일도 하지 않는다. 코드는 파일이 오기 전에 미리 불러 둘 수 있다.</item>
    /// <item>배경음은 두 소리통을 번갈아 써서 바꿀 때 앞의 것이 잦아들며 뒤의 것이 커진다. 시간은 timeScale과 상관없이 흐른다.</item>
    /// <item>Play 중이 아니면(에디터 편집, EditMode 테스트) 아무 일도 하지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class SoundManager : MonoBehaviour
    {
        /// <summary>효과음을 한꺼번에 낼 수 있는 수. 다 차면 가장 먼저 낸 것을 끊고 낸다.</summary>
        public const int EffectVoices = 8;

        /// <summary>배경음을 바꾸거나 끌 때 기본으로 잦아드는 시간(초).</summary>
        public const float DefaultMusicFade = .6f;

        private static SoundManager _instance;
        private static SoundLibrary _libraryOverride;
        private static bool _missingReported;

        private SoundLibrary _library;
        private AudioSource[] _voices;
        private int _nextVoice;
        private readonly Dictionary<SoundEffect, float> _lastPlayed = new Dictionary<SoundEffect, float>();

        // 배경음 소리통 둘. _musicLevel은 잦아듦(0~1), _musicTarget은 향하는 값, _musicVolume은 줄의 크기다.
        private readonly AudioSource[] _music = new AudioSource[2];
        private readonly float[] _musicLevel = new float[2];
        private readonly float[] _musicTarget = new float[2];
        private readonly float[] _musicVolume = new float[2];
        private readonly float[] _musicFade = new float[2];
        private int _activeMusic;

        /// <summary>지금 흐르는(또는 커지는 중인) 배경음. 없으면 <see cref="MusicTrack.None"/>.</summary>
        public static MusicTrack CurrentMusic => _instance ? _instance.Current : MusicTrack.None;

        private MusicTrack Current { get; set; }

        /// <summary>효과음을 한 번 낸다.</summary>
        /// <returns>소리를 냈으면 true. 효과음이 꺼졌거나, 파일이 없거나, 방금 같은 소리를 냈으면 false.</returns>
        public static bool Play(SoundEffect sound)
        {
            if (sound == SoundEffect.None) return false;
            SoundManager manager = GetOrCreate();
            return manager && manager.PlayEffect(sound);
        }

        /// <summary>배경음을 바꾼다. 이미 그 배경음이면 그대로 둔다. 파일이 없거나 <see cref="MusicTrack.None"/>이면 흐르던 배경음을 잦아들게 한다.</summary>
        /// <param name="fade">잦아들고 커지는 시간(초). 0이면 바로 바꾼다.</param>
        public static void PlayMusic(MusicTrack track, float fade = DefaultMusicFade)
        {
            SoundManager manager = GetOrCreate();
            if (manager) manager.SwitchMusic(track, fade);
        }

        /// <summary>흐르던 배경음을 잦아들게 해 멈춘다.</summary>
        public static void StopMusic(float fade = DefaultMusicFade)
        {
            if (_instance) _instance.SwitchMusic(MusicTrack.None, fade);
        }

        /// <summary>검증용. 읽을 라이브러리를 바꿔 끼우고 지금 것을 지운다. null이면 다음에 Resources에서 다시 읽는다.</summary>
        internal static void UseLibraryForTests(SoundLibrary library)
        {
            _libraryOverride = library;
            _missingReported = false;
            if (_instance) DestroyImmediate(_instance.gameObject);
            _instance = null;
        }

        /// <summary>검증용. 만들어진 것. 없으면 null.</summary>
        internal static SoundManager InstanceForTests => _instance;

        internal IReadOnlyList<AudioSource> VoicesForTests => _voices;
        internal AudioSource ActiveMusicForTests => _music[_activeMusic];
        internal AudioSource FadingMusicForTests => _music[1 - _activeMusic];

        // Domain Reload를 끄고 Play해도 지난 Play의 오브젝트를 붙잡지 않게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _libraryOverride = null;
            _missingReported = false;
        }

        private static SoundManager GetOrCreate()
        {
            if (_instance) return _instance;
            if (!Application.isPlaying) return null;

            SoundLibrary library = _libraryOverride ? _libraryOverride : Resources.Load<SoundLibrary>(SoundLibrary.ResourcePath);
            if (!library && !_missingReported)
            {
                Debug.LogWarning($"{nameof(SoundManager)}: Resources/{SoundLibrary.ResourcePath} 라이브러리가 없어 소리를 내지 않습니다. " +
                                 "메뉴 Jamkkaebi/Audio/Setup Sound Library로 만드세요.");
                _missingReported = true;
            }

            var host = new GameObject("Sound Manager");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<SoundManager>();
            _instance._library = library;
            return _instance;
        }

        private void Awake()
        {
            _voices = new AudioSource[EffectVoices];
            for (int i = 0; i < _voices.Length; i++) _voices[i] = NewSource($"Effect {i + 1}", false);
            for (int i = 0; i < _music.Length; i++) _music[i] = NewSource($"Music {i + 1}", true);
        }

        private AudioSource NewSource(string name, bool loop)
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;   // 화면 소리라 자리와 상관없이 같은 크기로 들린다
            return source;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private bool PlayEffect(SoundEffect sound)
        {
            float output = GameSettings.Current.EffectsOutput;
            if (output <= 0f || !_library) return false;
            SoundEffectEntry entry = _library.Find(sound);
            AudioClip clip = entry?.PickClip(count => Random.Range(0, count));
            if (!clip) return false;

            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(sound, out float last) && now - last < entry.MinInterval) return false;
            _lastPlayed[sound] = now;

            AudioSource voice = FreeVoice();
            voice.clip = clip;
            voice.volume = entry.Volume * output;
            voice.pitch = 1f + (entry.PitchJitter > 0f ? Random.Range(-entry.PitchJitter, entry.PitchJitter) : 0f);
            voice.Play();
            return true;
        }

        // 쉬는 소리통을 먼저 쓰고, 모두 바쁘면 차례로 돌아가며 가장 먼저 낸 것을 끊는다.
        private AudioSource FreeVoice()
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                AudioSource candidate = _voices[(_nextVoice + i) % _voices.Length];
                if (candidate.isPlaying) continue;
                _nextVoice = (_nextVoice + i + 1) % _voices.Length;
                return candidate;
            }
            AudioSource oldest = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            oldest.Stop();
            return oldest;
        }

        private void SwitchMusic(MusicTrack track, float fade)
        {
            // 멈추기는 이미 멈추는 중이어도 다시 받는다(더 빨리 멈추게 할 수 있다).
            if (track == Current && track != MusicTrack.None) return;
            MusicEntry entry = track == MusicTrack.None || !_library ? null : _library.Find(track);
            fade = Mathf.Max(0f, fade);

            if (entry == null || !entry.Clip)
            {
                // 멈추거나 파일이 없는 곡이면, 바꾸는 중이라 잦아들던 앞의 곡까지 두 소리통 모두 새 시간으로 잦아들게 한다.
                for (int i = 0; i < _music.Length; i++)
                {
                    if (_musicTarget[i] > 0f || _musicLevel[i] > 0f || fade <= 0f) FadeTo(i, 0f, fade);
                    if (fade <= 0f) Silence(i);
                }
                Current = MusicTrack.None;
                return;
            }

            // 흐르던 것은 잦아든다.
            FadeTo(_activeMusic, 0f, fade);

            // 쉬던 소리통에서 새 배경음을 0부터 키운다.
            _activeMusic = 1 - _activeMusic;
            AudioSource source = _music[_activeMusic];
            source.Stop();
            source.clip = entry.Clip;
            _musicVolume[_activeMusic] = entry.Volume;
            _musicLevel[_activeMusic] = fade > 0f ? 0f : 1f;
            FadeTo(_activeMusic, 1f, fade);
            Current = track;
            ApplyMusicVolume(_activeMusic);
            source.Play();
        }

        // 바로 멈추고 소리통을 비운다.
        private void Silence(int index)
        {
            _musicLevel[index] = 0f;
            _music[index].Stop();
            _music[index].clip = null;
            ApplyMusicVolume(index);
        }

        private void FadeTo(int index, float target, float fade)
        {
            _musicTarget[index] = target;
            _musicFade[index] = fade;
            if (fade <= 0f) _musicLevel[index] = target;
        }

        private void Update()
        {
            float step = Time.unscaledDeltaTime;
            for (int i = 0; i < _music.Length; i++)
            {
                if (_musicFade[i] > 0f)
                    _musicLevel[i] = Mathf.MoveTowards(_musicLevel[i], _musicTarget[i], step / _musicFade[i]);
                ApplyMusicVolume(i);
                if (_musicTarget[i] <= 0f && _musicLevel[i] <= 0f && _music[i].clip)
                {
                    _music[i].Stop();
                    _music[i].clip = null;
                }
            }
        }

        // 설정창에서 배경음을 끄거나 줄이면 다음 프레임부터 바로 따른다. 끄더라도 멈추지 않아 다시 켜면 이어 들린다.
        private void ApplyMusicVolume(int index) =>
            _music[index].volume = _musicLevel[index] * _musicVolume[index] * GameSettings.Current.MusicOutput;
    }
}
