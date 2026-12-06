using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 어느 화면에서나 쓰는 공용 로딩 화면. 넘어가기 전 화면을 어둡게 덮고, 오른쪽 아래 도깨비 실루엣에 흰 물이 물결치며 차오른다.
    /// 로딩이 끝나면 도깨비를 마저 채우고, 다음 화면을 연 뒤 그 위에서 사라진다.
    /// </summary>
    /// <remarks>
    /// <para>쓰는 법:</para>
    /// <code>
    /// LoadingTicket ticket = LoadingOverlay.Begin(this);
    /// // ... 불러오기 ...
    /// ticket.Complete(ShowNextScreen);   // 실패하면 ticket.Cancel()
    /// </code>
    /// <list type="bullet">
    /// <item>
    /// 프리팹(<c>Prefabs/UI/Resources/LoadingOverlay</c>)을 처음 쓸 때 한 번 만들고, 씬이 바뀌어도 지우지 않는다(DontDestroyOnLoad).
    /// 그래서 Single 모드로 씬을 바꾸는 동안에도 화면이 이어진다. 프리팹은 메뉴 <c>Jamkkaebi/Loading/Build Loading Overlay</c>로 만든다.
    /// </item>
    /// <item>자체 Overlay 캔버스를 다른 화면(셸 0, 미니게임 100)보다 위에 그리고, 로딩 중에는 아래 화면의 UI 입력을 막는다.</item>
    /// <item>진행 규칙은 <see cref="LoadingOverlayFlow"/>, 물높이는 <see cref="LoadingFillMotion"/>가 정한다. 이 클래스는 그 값을 화면에 옮긴다.</item>
    /// <item>게임이 멈춰 있어도(timeScale 0) 움직이도록 unscaledDeltaTime을 쓴다.</item>
    /// <item>
    /// 로딩을 시작한 화면이 꺼지거나 사라지면(탭을 숨김, 로그인이 풀려 씬이 바뀜) 그 로딩은 끝내 줄 곳이 없으므로 대신 취소한다.
    /// 그러지 않으면 로딩 화면이 입력을 막은 채로 남는다.
    /// </item>
    /// <item>Play 중이 아니면(에디터 테스트 등) 화면을 만들지 않고, 끝나는 즉시 다음 화면을 연다.</item>
    /// </list>
    /// </remarks>
    public sealed class LoadingOverlay : MonoBehaviour
    {
        /// <summary>프리팹을 불러올 Resources 경로.</summary>
        public const string ResourcePath = "LoadingOverlay";

        /// <summary>문구를 주지 않았을 때의 안내.</summary>
        public const string DefaultMessage = "로딩 중...";

        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int FillVisibilityId = Shader.PropertyToID("_FillVisibility");
        private static readonly int PhaseId = Shader.PropertyToID("_Phase");
        private static readonly int UVRectId = Shader.PropertyToID("_UVRect");

        private static LoadingOverlay _instance;
        private static bool _missingReported;

        [Header("구성")]
        [SerializeField] private Canvas _canvas;
        [Tooltip("화면 전체의 불투명도와 입력 막기를 맡는다.")]
        [SerializeField] private CanvasGroup _group;
        [Tooltip("물결 셰이더(Jamkkaebi/UI/WaveFill) 머티리얼을 쓰는 도깨비 실루엣.")]
        [SerializeField] private Image _dokkaebi;
        [SerializeField] private TMP_Text _message;

        [Header("보이기·사라지기(초)")]
        [Tooltip("로딩이 이보다 빨리 끝나면 화면을 띄우지 않고 바로 다음 화면으로 넘긴다. 짧은 로딩에 화면이 깜빡이지 않게 한다.")]
        [SerializeField] [Min(0f)] private float _showDelay = 0.2f;
        [Tooltip("화면이 나타나고 사라지는 시간.")]
        [SerializeField] [Min(0.01f)] private float _fadeSeconds = 0.15f;

        [Header("차오르기(초)")]
        [Tooltip("빈 실루엣이 가득 차는 시간.")]
        [SerializeField] [Min(0.01f)] private float _fillSeconds = 1.8f;
        [Tooltip("가득 찬 채로 머무는 시간.")]
        [SerializeField] [Min(0f)] private float _holdSeconds = 0.35f;
        [Tooltip("흰색이 검정으로 돌아가는 시간.")]
        [SerializeField] [Min(0.01f)] private float _resetSeconds = 0.25f;
        [Tooltip("로딩이 끝났을 때 빈 실루엣을 가득 채우는 시간. 남은 만큼만 채우므로 보통은 더 짧다.")]
        [SerializeField] [Min(0.01f)] private float _finishSeconds = 0.35f;

        [Header("물결")]
        [Tooltip("물결이 1초에 흐르는 파장 수. 물결 높이·개수는 도깨비 머티리얼에서 바꾼다.")]
        [SerializeField] [Min(0f)] private float _waveSpeed = 1.2f;

        private LoadingOverlayFlow _flow;
        private Material _material;
        // 끝나지 않은 로딩. 시작한 화면이 꺼졌는지 매 프레임 본다.
        private readonly List<LoadingTicket> _open = new List<LoadingTicket>();

        /// <summary>지금 하는 일. 로딩 화면을 아직 만들지 않았으면 <see cref="LoadingOverlayStage.Hidden"/>.</summary>
        public static LoadingOverlayStage CurrentStage =>
            _instance != null && _instance._flow != null ? _instance._flow.Stage : LoadingOverlayStage.Hidden;

        /// <summary>
        /// 로딩 하나를 시작한다. 지금 화면 위에 로딩 화면을 띄우고(짧게 끝나면 띄우지 않는다), 돌려준 표로 끝을 알린다.
        /// </summary>
        /// <param name="owner">
        /// 로딩을 시작한 화면. 이 화면이 꺼지거나 사라지면 로딩을 대신 취소한다. 씬을 넘어가며 다른 화면이 끝낼 로딩이면 null.
        /// </param>
        /// <param name="message">도깨비 아래 안내. 비우면 <see cref="DefaultMessage"/>.</param>
        public static LoadingTicket Begin(Behaviour owner, string message = null)
        {
            LoadingOverlay overlay = GetOrCreate();
            // Play 중이 아니거나 프리팹이 없어도 다음 화면은 열리게 한다. 로딩 화면만 빠진다.
            if (overlay == null) return new LoadingTicket(showNext => showNext?.Invoke());
            return overlay.Open(owner, message);
        }

        // Domain Reload를 끄고 Play해도 지난 Play의 오브젝트를 붙잡지 않게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _missingReported = false;
        }

        private static LoadingOverlay GetOrCreate()
        {
            if (_instance != null) return _instance;
            // Play 중이 아니면 Update가 돌지 않아 화면이 움직이지 않고, 씬에 오브젝트만 남는다
            if (!Application.isPlaying) return null;

            var prefab = Resources.Load<LoadingOverlay>(ResourcePath);
            if (prefab == null)
            {
                if (!_missingReported)
                    Debug.LogError($"{nameof(LoadingOverlay)}: Resources/{ResourcePath} 프리팹이 없습니다. 메뉴 Jamkkaebi/Loading/Build Loading Overlay로 만드세요.");
                _missingReported = true;
                return null;
            }

            _instance = Instantiate(prefab);
            _instance.name = prefab.name;   // 이름 뒤에 붙는 "(Clone)"을 뗀다
            DontDestroyOnLoad(_instance.gameObject);
            return _instance;
        }

        private void Awake()
        {
            var motion = new LoadingFillMotion(_fillSeconds, _holdSeconds, _resetSeconds, _finishSeconds, _waveSpeed);
            _flow = new LoadingOverlayFlow(motion, _showDelay, _fadeSeconds);

            if (_dokkaebi != null)
            {
                // 물높이를 매 프레임 바꾸므로 프리팹의 머티리얼 에셋을 직접 고치지 않게 복사해서 쓴다
                _material = new Material(_dokkaebi.material);
                _dokkaebi.material = _material;
                if (_dokkaebi.sprite != null)
                    _material.SetVector(UVRectId, UnityEngine.Sprites.DataUtility.GetOuterUV(_dokkaebi.sprite));
            }
            Apply();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            if (_material != null) Destroy(_material);
        }

        private void Update()
        {
            if (_flow.Stage == LoadingOverlayStage.Hidden) return;
            CancelAbandoned();
            _flow.Tick(Time.unscaledDeltaTime);
            RunReadyActions();
            Apply();
        }

        private LoadingTicket Open(Behaviour owner, string message)
        {
            if (_message != null) _message.text = string.IsNullOrEmpty(message) ? DefaultMessage : message;
            // 레이캐스트만 막으면 선택된 버튼(하단 탭 등)은 키보드의 Submit·방향키를 계속 받는다. 로딩 중에는 아무것도 고르지 않은 채로 둔다.
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            _flow.Begin();
            LoadingTicket ticket = null;
            ticket = new LoadingTicket(showNext =>
            {
                _open.Remove(ticket);
                // 다음 화면 열기는 도깨비가 다 찬 뒤에 돈다. 그사이 시작한 화면이 꺼지거나 사라졌으면 열지 않는다(취소와 같다).
                End(showNext == null ? null : () =>
                {
                    if (!ticket.OwnerGone) showNext();
                });
            }, owner);
            _open.Add(ticket);
            Apply();
            return ticket;
        }

        // 시작한 화면이 꺼지거나 사라진 로딩을 취소한다. 취소하며 다음 화면 열기가 돌아 새 로딩이 생길 수 있어 목록을 복사해 돈다.
        private void CancelAbandoned()
        {
            bool any = false;
            foreach (LoadingTicket ticket in _open)
                any |= ticket.OwnerGone;
            if (!any) return;
            foreach (LoadingTicket ticket in _open.ToArray())
                if (ticket.OwnerGone) ticket.Cancel();
        }

        private void End(Action showNext)
        {
            _flow.End(showNext);
            // 보이기 전에 끝났으면 다음 프레임을 기다리지 않고 바로 넘긴다
            RunReadyActions();
            Apply();
        }

        private void RunReadyActions()
        {
            foreach (Action action in _flow.TakeReadyActions())
            {
                // 다음 화면을 여는 일이 실패해도 로딩 화면이 입력을 막은 채로 남지 않게 한다
                try { action(); }
                catch (Exception exception) { Debug.LogException(exception, this); }
            }
        }

        private void Apply()
        {
            bool active = _flow.Stage != LoadingOverlayStage.Hidden;
            if (_canvas != null && _canvas.enabled != active) _canvas.enabled = active;
            if (_group != null)
            {
                _group.alpha = _flow.Opacity;
                _group.blocksRaycasts = _flow.BlocksInput;
            }
            if (_material != null)
            {
                LoadingFillMotion motion = _flow.Motion;
                _material.SetFloat(ProgressId, motion.Progress);
                _material.SetFloat(FillVisibilityId, motion.FillVisibility);
                _material.SetFloat(PhaseId, motion.WavePhase);
            }
        }
    }
}
