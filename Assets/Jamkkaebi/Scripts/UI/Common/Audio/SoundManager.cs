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
        // 버튼 소리와 팝업 소리가 같은 누르기에서 겹치지 않게, 이번 프레임에 낸 것을 기억한다.
        private int _buttonFrame = -1;
        // _buttonFrame에 낸 버튼 소리통 전부. 같은 프레임에 버튼 소리가 둘 이상 나도 팝업 소리가 모두 끊는다.
        private readonly List<AudioSource> _buttonVoices = new List<AudioSource>();
        private int _popupFrame = -1;
        // 되풀이 소리(StartLoop). 번호로 찾아 멈춘다. 효과음 소리통과 따로 두어 짧은 소리가 끊지 않게 한다.
        private readonly Dictionary<int, (AudioSource Source, SoundEffectEntry Entry)> _loops =
            new Dictionary<int, (AudioSource Source, SoundEffectEntry Entry)>();
        private int _lastLoop;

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

        /// <summary>
        /// 효과음을 한 번 낸다. 같은 프레임에 버튼 소리(<see cref="SoundEffect.UiTap"/>·<see cref="SoundEffect.UiBack"/>)와
        /// 팝업 소리(<see cref="SoundEffect.PopupOpen"/>·<see cref="SoundEffect.PopupClose"/>)나 <see cref="SoundEffect.Error"/>가
        /// 함께 오면 뒤의 것만 낸다.
        /// </summary>
        /// <param name="sound">낼 소리.</param>
        /// <param name="volumeScale">라이브러리 음량에 곱할 배율(0~1). 같은 소리를 자리마다 작게 낼 때 쓴다.</param>
        /// <param name="pitchScale">재생 피치에 곱할 배율. 같은 목소리를 도깨비마다 조금 높거나 낮게 낼 때 쓴다(1이면 그대로).</param>
        /// <returns>소리를 냈으면 true. 효과음이 꺼졌거나, 파일이 없거나, 방금 같은 소리를 냈거나, 팝업 소리에 자리를 내줬으면 false.</returns>
        public static bool Play(SoundEffect sound, float volumeScale = 1f, float pitchScale = 1f)
        {
            if (sound == SoundEffect.None) return false;
            SoundManager manager = GetOrCreate();
            return manager && manager.PlayEffect(sound, Mathf.Clamp01(volumeScale), pitchScale > 0f ? pitchScale : 1f);
        }

        /// <summary>
        /// 효과음을 멈출 때까지 되풀이해 낸다(예: 집어 든 도깨비가 버둥거리는 동안). 설정창의 효과음 음량을 계속 따른다.
        /// 효과음이 꺼져 있어도 시작해 두므로, 도중에 켜면 들린다.
        /// </summary>
        /// <returns><see cref="StopLoop"/>에 넘길 번호. 파일이 없거나 낼 수 없으면 0.</returns>
        public static int StartLoop(SoundEffect sound)
        {
            if (sound == SoundEffect.None) return 0;
            SoundManager manager = GetOrCreate();
            return manager ? manager.BeginLoop(sound) : 0;
        }

        /// <summary><see cref="StartLoop"/>으로 시작한 소리를 멈춘다. 0이나 이미 멈춘 번호는 무시한다.</summary>
        public static void StopLoop(int loop)
        {
            if (loop != 0 && _instance) _instance.EndLoop(loop);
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
        internal AudioSource LoopForTests(int loop) => _loops.TryGetValue(loop, out var found) ? found.Source : null;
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

        private bool PlayEffect(SoundEffect sound, float volumeScale, float pitchScale)
        {
            float output = GameSettings.Current.EffectsOutput;
            if (output <= 0f || !_library) return false;
            SoundEffectEntry entry = _library.Find(sound);
            AudioClip clip = entry?.PickClip(count => Random.Range(0, count));
            if (!clip) return false;

            // 같은 프레임에 팝업 소리가 이미 났으면 버튼 소리는 내지 않는다(팝업 소리가 그 누르기의 소리다).
            int frame = Time.frameCount;
            bool button = IsButtonSound(sound);
            if (button && _popupFrame == frame) return false;

            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(sound, out float last) && now - last < entry.MinInterval) return false;
            _lastPlayed[sound] = now;

            AudioSource voice = FreeVoice();
            voice.clip = clip;
            voice.volume = entry.Volume * output * volumeScale;
            voice.pitch = (1f + (entry.PitchJitter > 0f ? Random.Range(-entry.PitchJitter, entry.PitchJitter) : 0f)) * pitchScale;
            voice.Play();

            if (button)
            {
                if (_buttonFrame != frame) _buttonVoices.Clear();
                _buttonFrame = frame;
                _buttonVoices.Add(voice);
            }
            else if (ReplacesButtonSound(sound))
            {
                _popupFrame = frame;
                // 같은 프레임에 먼저 낸 버튼 소리는 모두 끊는다. 버튼의 onClick 순서와 상관없이 팝업 소리 하나만 들린다.
                if (_buttonFrame == frame)
                    foreach (AudioSource buttonVoice in _buttonVoices)
                        if (buttonVoice && buttonVoice != voice) buttonVoice.Stop();
                _buttonVoices.Clear();
            }
            return true;
        }

        /// <summary>버튼을 누를 때 나는 소리. 같은 누르기에서 팝업이 열리고 닫히면 팝업 소리에 자리를 내준다.</summary>
        private static bool IsButtonSound(SoundEffect sound) => sound == SoundEffect.UiTap || sound == SoundEffect.UiBack;

        /// <summary>같은 누르기의 버튼 소리를 대신하는 소리. 팝업이 열리고 닫히거나, 누른 일을 할 수 없을 때다.</summary>
        private static bool ReplacesButtonSound(SoundEffect sound) =>
            sound == SoundEffect.PopupOpen || sound == SoundEffect.PopupClose || sound == SoundEffect.Error;

        private int BeginLoop(SoundEffect sound)
        {
            if (!_library) return 0;
            SoundEffectEntry entry = _library.Find(sound);
            AudioClip clip = entry?.PickClip(count => Random.Range(0, count));
            if (!clip) return 0;

            AudioSource source = NewSource($"Loop {sound}", true);
            source.clip = clip;
            source.volume = entry.Volume * GameSettings.Current.EffectsOutput;
            source.pitch = 1f + (entry.PitchJitter > 0f ? Random.Range(-entry.PitchJitter, entry.PitchJitter) : 0f);
            source.Play();
            int loop = ++_lastLoop;
            if (loop == 0) loop = ++_lastLoop;   // 한 바퀴 돌아도 0은 "없음"으로 남긴다
            _loops[loop] = (source, entry);
            return loop;
        }

        private void EndLoop(int loop)
        {
            if (!_loops.TryGetValue(loop, out var found)) return;
            _loops.Remove(loop);
            if (found.Source) Destroy(found.Source.gameObject);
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
            // 되풀이 소리는 설정창의 효과음 음량·끄기를 다음 프레임부터 따른다
            float effects = GameSettings.Current.EffectsOutput;
            foreach (var loop in _loops.Values)
                if (loop.Source) loop.Source.volume = loop.Entry.Volume * effects;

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
