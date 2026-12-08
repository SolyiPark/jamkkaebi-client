using System.Collections;
using System.Collections.Generic;
using System.Text;
using Jamkkaebi.Scripts.Gameplay.Diagnostics;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 디버그 기록(<see cref="DevLog"/>)을 화면 위쪽에 띄우는 로그 창. 개발 빌드에서 <see cref="DevMode.Begin"/>이 하나 만든다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>
    /// 게임의 Canvas·EventSystem과 따로 IMGUI로 그린다. 로딩 화면부터 셸까지 씬이 바뀌어도 남고, 게임 UI의 입력·정렬에 끼어들지 않는다.
    /// 그래서 창 위를 눌러도 그 아래의 게임 UI가 그대로 눌린다.
    /// </item>
    /// <item>맨 위 두 줄은 늘 보인다: 지금 상태(<see cref="DevMode.Status"/>)와 가장 최근에 띄운 대사가 나온 길.</item>
    /// <item>그 아래는 최근 기록이고 "접기"로 숨긴다. 설정의 디버그 표시를 끄면 창 전체가 사라진다(기록과 파일은 계속 남는다).</item>
    /// </list>
    /// </remarks>
    public sealed class DevLogOverlay : MonoBehaviour
    {
        /// <summary>
        /// 펼쳤을 때 본문에 넣는 최근 기록 줄 수의 한도. 본문은 화면 높이의 30%라 이 가운데 들어가는 만큼만 최근 것부터 보인다.
        /// 넘친 앞쪽 줄은 화면에서 넘겨 볼 수 없다. 기록 파일에서 본다.
        /// </summary>
        public const int VisibleEntries = 40;

        // 상태 한 줄을 다시 묻는 간격(초). 물을 때 보관한 대사 수의 변화가 기록에 남으므로 너무 길면 시간이 뭉툭해진다.
        private const float StatusInterval = .5f;

        private static DevLogOverlay _instance;
        private GUIStyle _text;
        private GUIStyle _pinned;
        private GUIStyle _button;
        private int _styleSize;
        private string _status = string.Empty;
        private string _body = string.Empty;
        private int _bodyVersion = -1;
        private float _nextStatus;

        /// <summary>최근 기록을 접었는지.</summary>
        public bool Collapsed { get; set; }

        // 도메인을 다시 읽지 않고 Play에 들어가도 앞 Play의 로그 창을 가리키지 않게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        /// <summary>로그 창이 없으면 만든다. 씬이 바뀌어도 남는다.</summary>
        public static void Ensure()
        {
            if (_instance) return;
            var host = new GameObject("Dev Log Overlay");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<DevLogOverlay>();
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextStatus) return;
            _nextStatus = Time.unscaledTime + StatusInterval;
            _status = DevMode.Status?.Invoke() ?? "셸이 아직 뜨지 않음";
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>IMGUI가 한 번 그려졌는지. 처음 그릴 때 Unity가 IMGUI의 기본 스킨과 글꼴을 읽는다.</summary>
        public bool Drawn { get; private set; }

        // 처음 그려지기를 기다리는 가장 긴 프레임 수. 그리지 않는 환경(그래픽 없는 배치 실행)에서 끝없이 기다리지 않는다.
        private const int WarmUpFrames = 10;

        /// <summary>
        /// 로그 창이 한 번 그려질 때까지 기다린다. 로그 창이 없으면 바로 끝난다.
        /// </summary>
        /// <remarks>
        /// 로딩 화면은 다음 씬을 뒤에서 읽으며 켜기를 미뤄 둔다(allowSceneActivation = false). 그동안 화면 스레드가 자산을 바로 읽으면
        /// 읽기가 끝나기를 서로 기다려 멈출 수 있다. IMGUI는 처음 그릴 때 기본 스킨을 그렇게 읽으므로, 씬을 읽기 전에 먼저 한 번 그려 둔다.
        /// 예방 조치다: 2026-12-09 기기의 검은 화면은 빌드 부산물이 원인이었고, 이 겹침으로 멈춘 것을 본 적은 없다.
        /// </remarks>
        public static IEnumerator WarmUp()
        {
            for (int i = 0; i < WarmUpFrames && _instance && !_instance.Drawn; i++) yield return null;
        }

        private void OnGUI()
        {
            if (!DevMode.Available) return;
            // 글자는 화면 높이에 맞춘다. 폰의 세로 화면에서 한 줄이 읽히는 크기다.
            int size = Mathf.Max(Mathf.RoundToInt(Screen.height / 75f), 11);
            // 화면에 띄우지 않을 때도 스킨은 여기서 읽어 둔다. 나중에 설정에서 켰을 때 다른 읽기와 겹치지 않는다.
            EnsureStyles(size);
            Drawn = true;
            if (!GameSettings.Current.DebugOverlay) return;

            Rect safe = Screen.safeArea;
            float left = safe.xMin;
            float top = Screen.height - safe.yMax;
            float width = safe.width;
            float line = size * 1.5f;
            float buttonWidth = size * 4.5f;
            float bodyHeight = Collapsed ? 0 : Screen.height * .3f;

            Color before = GUI.color;
            GUI.color = new Color(0, 0, 0, .72f);
            GUI.DrawTexture(new Rect(left, top, width, line * 2 + bodyHeight), Texture2D.whiteTexture);
            GUI.color = before;

            GUI.Label(new Rect(left + size * .5f, top, width - buttonWidth - size, line), _status, _pinned);
            if (GUI.Button(new Rect(left + width - buttonWidth, top, buttonWidth, line), Collapsed ? "펴기" : "접기", _button))
                Collapsed = !Collapsed;
            DevLogEntry last = DevLog.Last(DevLog.Dialogue);
            GUI.Label(new Rect(left + size * .5f, top + line, width - size, line),
                last != null ? "최근 대사: " + last.Message : "최근 대사: 아직 없음", _pinned);
            if (Collapsed) return;

            RefreshBody();
            GUI.Label(new Rect(left + size * .5f, top + line * 2, width - size, bodyHeight), _body, _text);
        }

        // 기록이 늘었을 때만 본문 글을 다시 만든다.
        private void RefreshBody()
        {
            if (_bodyVersion == DevLog.Version) return;
            _bodyVersion = DevLog.Version;
            IReadOnlyList<DevLogEntry> entries = DevLog.Snapshot();
            var text = new StringBuilder();
            for (int i = Mathf.Max(0, entries.Count - VisibleEntries); i < entries.Count; i++)
            {
                if (text.Length > 0) text.Append('\n');
                text.Append(entries[i]);
            }
            _body = text.ToString();
        }

        private void EnsureStyles(int size)
        {
            if (_text != null && _styleSize == size) return;
            _styleSize = size;
            // 최근 줄이 아래에 오도록 아래 맞춤으로 그리고, 넘치는 위쪽은 잘라 낸다.
            _text = new GUIStyle(GUI.skin.label)
            {
                fontSize = size, wordWrap = true, richText = false, alignment = TextAnchor.LowerLeft, clipping = TextClipping.Clip
            };
            _text.normal.textColor = Color.white;
            _pinned = new GUIStyle(_text) { wordWrap = false, alignment = TextAnchor.MiddleLeft };
            _pinned.normal.textColor = new Color(1, .9f, .4f);
            _button = new GUIStyle(GUI.skin.button) { fontSize = size };
        }
    }
}
