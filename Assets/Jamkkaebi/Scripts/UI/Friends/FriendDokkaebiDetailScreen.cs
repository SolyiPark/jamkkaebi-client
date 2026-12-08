using System;
using System.Collections;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Friends
{
    /// <summary>
    /// 친구 전시관에서 친구의 도깨비를 탭하면 그 도깨비로 확대하고 손님으로 보는 상세 화면을 띄운다.
    /// 내 홈의 도깨비 상세 화면(<see cref="DokkaebiDetailScreen"/>)과 같은 표시를 쓰되 아래 판은 없고, 나가는 길은 뒤로 가기 하나다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>도깨비는 처음 온 친구를 반기고 최근 30일에 여러 번 온 친구는 알아본다(손님 관람, <see cref="ISpiritDialogueSource.RequestVisit"/>).
    /// 화면을 열 때 한 번 인사하고, 열려 있는 동안 그 도깨비를 누를 때마다 다시 인사한다. 대사를 기다리는 동안의 누름은 받지 않는다.
    /// 누름 소리는 열 때만 내고, 다시 눌러 받은 인사는 뜰 때 말소리를 낸다.</item>
    /// <item>친구의 도깨비이므로 선명도·친밀도·남은 시간을 보이지 않고 작업대로도 가지 않는다(아래 판이 없다). 유물 상세도 조회하지 않는다
    /// (서버의 유물 상세는 내 유물만 준다). 내 도깨비와의 대화 기억도 읽거나 남기지 않는다.</item>
    /// <item>열려 있는 동안 그 도깨비를 붙잡아 세우고(다른 도깨비도 새로 걷지 않는다), 뒤의 전시를 고르지 못하게 하고,
    /// 셸의 탭 이동과 상단 프로필 바를 숨긴다. 닫으면 열기 전의 값으로 되돌린다(방문이 이미 탭 이동을 잠가 두었다).</item>
    /// <item>방문을 그만두거나 다시 받아 방문 표현이 지워지면(<see cref="FriendExhibitionRebuilder.ViewsClearing"/>) 함께 닫는다.</item>
    /// <item>닫은 뒤에 온 대사는 버린다. 컴포넌트만 꺼져도 코루틴이 계속 돌므로 닫을 때 직접 멈춘다.</item>
    /// </list>
    /// </remarks>
    public sealed class FriendDokkaebiDetailScreen : MonoBehaviour
    {
        // 확대 배율과 등장 시간은 내 홈의 상세 화면과 같다.
        private const float MinimumFocusZoom = 1.5f;
        private const float MaximumFocusZoom = 8f;
        private const float DefaultBodyHeight = .45f;
        private const float DefaultAspect = 9f / 16f;
        private const float RevealSeconds = .15f;

        private FriendExhibitionRebuilder _rebuilder;
        private MirrorSceneRoot _root;
        private DokkaebiDetailView _view;
        private ISpiritDialogueSource _dialogue;
        private VisitObject _target;
        private Transform _targetView;
        private SpiritVisitor _visitor;
        // 열기 전의 셸 상태. 방문이 탭 이동을 잠가 두었으므로 닫을 때 풀지 않고 이 값으로 되돌린다.
        private bool _navigationWasLocked;
        private bool _barsWereHidden;
        // 대사를 요청할 때마다 올린다. 닫은 뒤에 온 늦은 대사를 가려낸다.
        private int _request;
        private Coroutine _lineRoutine;
        private float _openedAt;

        public bool IsOpen { get; private set; }

        /// <summary>열려 있는 도깨비의 relicId. 닫혀 있으면 0.</summary>
        public int RelicId { get; private set; }

        /// <summary>대사 응답을 기다리는 중인지. 기다리는 동안에는 도깨비를 눌러도 다시 청하지 않는다.</summary>
        public bool WaitingForLine { get; private set; }

        /// <summary>보고 있는 친구의 도깨비. 닫혀 있으면 null.</summary>
        public VisitObject Target => _target;

        public DokkaebiDetailView View => _view;

        /// <summary>열리거나 닫혔을 때. 열렸으면 true. 친구 화면이 방문 HUD를 숨기고 되돌린다.</summary>
        public event Action<bool> OpenChanged;

        /// <summary>친구 화면이 한 번 부른다. 방문 표현의 선택과 붙잡은 도깨비의 누름을 구독하고 화면을 짓는다.</summary>
        /// <param name="layer">화면을 그릴 층(친구 캔버스 전체를 덮는 자식). 친구 화면이 다시 그려도 지우지 않는 층이어야 한다.</param>
        /// <param name="arrange">배치 모드 그림 묶음(뒤로 가기·이름 글꼴·말풍선). 없으면 단색과 TMP 기본 글꼴로 그린다.</param>
        /// <exception cref="ArgumentNullException">rebuilder나 layer가 null인 경우.</exception>
        public void Configure(FriendExhibitionRebuilder rebuilder, MirrorSceneRoot root, RectTransform layer,
            ArrangeModeArt arrange = null)
        {
            if (!rebuilder) throw new ArgumentNullException(nameof(rebuilder));
            if (!layer) throw new ArgumentNullException(nameof(layer));
            if (_view != null) return;
            _rebuilder = rebuilder;
            _root = root;
            _rebuilder.ObjectSelected += OnObjectSelected;
            _rebuilder.HeldTapped += OnHeldTapped;
            _rebuilder.ViewsClearing += Close;

            // 손님 화면에는 선택지가 없으므로 공용 팝업 그림은 넘기지 않는다.
            _view = new DokkaebiDetailView(layer, arrange, null);
            _view.CloseClicked += Close;
        }

        /// <summary>대사 요청 경계를 바꾼다. 넣지 않으면 셸의 것을 쓴다. 검증에서 대역을 넣을 때 쓴다.</summary>
        /// <exception cref="ArgumentNullException">source가 null인 경우.</exception>
        /// <exception cref="InvalidOperationException">화면이 열려 있는 경우. 진행 중 요청의 주인이 바뀌면 취소할 수 없다.</exception>
        public void SetDialogueSource(ISpiritDialogueSource source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (IsOpen) throw new InvalidOperationException("상세 화면이 열려 있는 동안에는 대사 요청 경계를 바꿀 수 없습니다.");
            _dialogue = source;
        }

        private void OnObjectSelected(VisitObject selected)
        {
            // 화면을 열며 선택을 풀 때도 이 알림(null)이 다시 온다. 닫힘으로 읽지 않는다.
            if (selected == null || IsOpen || !isActiveAndEnabled) return;
            if (selected.Placement.IsSpirit) Open(selected);
        }

        /// <summary>그 친구 도깨비의 상세 화면을 연다. 이미 열려 있으면 아무 일도 하지 않는다.</summary>
        /// <returns>열었으면 true. 도깨비가 아니거나 지금 그려져 있지 않으면 false.</returns>
        /// <exception cref="ArgumentNullException">target이 null인 경우.</exception>
        public bool Open(VisitObject target)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            // 꺼져 있으면 열지 않는다. Update가 돌지 않아 화면이 투명한 채 남고, 꺼질 때의 닫기도 다시 오지 않아 잠금이 남는다.
            if (IsOpen || _view == null || !target.Placement.IsSpirit || target.Placement.Id <= 0 || !isActiveAndEnabled) return false;
            // 붙잡으며 선택을 풀고 포커스도 지운다. 포커스는 그 뒤에 건다.
            if (!_rebuilder.Hold(target)) return false;

            IsOpen = true;
            _target = target;
            _targetView = _rebuilder.ViewOf(target);
            RelicId = target.Placement.Id;
            _visitor = _rebuilder.Session.Scene?.Snapshot.Visitor ?? SpiritVisitor.Unknown;
            if (_root)
            {
                _navigationWasLocked = _root.NavigationLocked;
                _barsWereHidden = _root.HideShellBars;
                _root.SetNavigationLocked(true);
                _root.SetHideShellBars(true);
            }

            // 이름은 친구가 지어 준 이름(스냅샷의 이름)이다. 도깨비 자리는 화면 배치가 정하므로 먼저 그린다.
            _view.RenderVisit(target.Placement.Name, DokkaebiDetailDataBuilder.EraOf(RelicId));
            ApplyFocus();
            SoundManager.Play(SoundEffect.DokkaebiTap, pitchScale: DokkaebiDetailScreen.VoicePitch(RelicId));
            _openedAt = Time.unscaledTime;
            _view.SetReveal(Application.isPlaying ? 0 : 1);
            DokkaebiDetailLog.Write($"친구 도깨비 열림 relicId={RelicId}");
            OpenChanged?.Invoke(true);

            // 대사를 모델로 만드는 경우 그 도깨비의 말투를 미리 읽혀 둔다(말투는 주인·손님이 같다). 기다리지 않는다.
            Dialogue.Prepare(RelicId);
            RequestLine(false);
            return true;
        }

        /// <summary>상세 화면을 닫고 시점·붙잡기·셸 상태를 되돌린다. 진행 중이던 대사 요청은 버린다.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            int relicId = RelicId;
            IsOpen = false;
            RelicId = 0;
            _request++;
            WaitingForLine = false;
            Stop(ref _lineRoutine);

            try
            {
                var camera = _rebuilder ? _rebuilder.CameraController : null;
                if (camera) camera.ClearFocus();
                if (_rebuilder) _rebuilder.Release();
                _target = null;
                _targetView = null;
                _visitor = null;
                if (_root)
                {
                    _root.SetNavigationLocked(_navigationWasLocked);
                    _root.SetHideShellBars(_barsWereHidden);
                }
                _view.Hide();
                DokkaebiDetailLog.Write($"친구 도깨비 닫힘 relicId={relicId}");
                OpenChanged?.Invoke(false);
            }
            finally
            {
                // 대사 경계는 바꿔 끼우는 구현이다. 취소가 실패해도 붙잡기·잠금이 남지 않도록 되돌린 뒤에 부른다.
                Dialogue.Cancel(relicId);
            }
        }

        /// <summary>대사 요청 경계. 따로 넣지 않았으면 셸의 것을 쓰고, 셸이 없으면(친구 씬만 열었을 때) 대사 없는 빈 구현을 쓴다.</summary>
        private ISpiritDialogueSource Dialogue =>
            _dialogue ??= SharedRecords.Current?.Dialogue ?? new SilentSpiritDialogueSource();

        /// <summary>
        /// 열려 있는 동안 그 도깨비를 누르면 인사를 다시 청한다. 대사를 기다리는 동안은 받지 않는다.
        /// 누름 소리(<see cref="SoundEffect.DokkaebiTap"/>)는 열 때만 내고, 이때는 인사가 뜰 때 말소리를 낸다.
        /// </summary>
        private void OnHeldTapped(VisitObject tapped)
        {
            if (!IsOpen || tapped != _target || WaitingForLine) return;
            RequestLine(true);
        }

        /// <summary>
        /// 도깨비가 화면 배치의 무대(이름과 판 사이 가운데)에 서도록 카메라를 맞춘다. 셸의 바가 숨겨지며 화면 비율이 바뀌므로 열려 있는 동안 계속 맞춘다.
        /// </summary>
        private void ApplyFocus()
        {
            var controller = _rebuilder ? _rebuilder.CameraController : null;
            if (!controller || !_targetView) return;
            var sceneCamera = controller.SceneCamera;
            float aspect = sceneCamera ? sceneCamera.aspect : DefaultAspect;
            float zoom = Mathf.Clamp(
                ExhibitionCameraController.ZoomToFit(aspect, _rebuilder.BodyHeightOf(_target, DefaultBodyHeight),
                    DokkaebiDetailView.BodyFraction),
                MinimumFocusZoom, MaximumFocusZoom);
            // 도깨비가 그림 가장자리에 있어도 배경 그림 밖의 빈 곳이 드러나지 않게 한다(내 홈 상세 화면과 같다).
            controller.SetFocus(_targetView, zoom, new Vector2(.5f, 1 - _view.FeetFromTop), insideArtwork: true);
        }

        /// <summary>손님 인사를 청한다. 기다리는 동안에는 부르지 않으므로 앞선 요청을 버릴 일이 없다.</summary>
        /// <param name="byTap">열려 있는 도깨비를 다시 눌러 청했는지. 그렇다면 인사가 뜰 때 말소리를 낸다.</param>
        private void RequestLine(bool byTap)
        {
            if (!IsOpen) return;
            int request = ++_request;
            int relicId = RelicId;
            // 응답이 그 자리에서 오면 아래 요청 안에서 OnLine이 이 표시를 내린다. 요청보다 먼저 올려 둔다.
            WaitingForLine = true;
            _view.ShowWaiting();
            DokkaebiDetailLog.Write($"대사 요청 relicId={relicId} 입력={SpiritDialogueInput.Visit}");
            _lineRoutine = Run(Dialogue.RequestVisit(relicId, _visitor,
                line => OnLine(request, relicId, byTap, line), text => OnThinking(request, text)));
        }

        /// <returns>대사를 띄웠으면 true. 늦게 와서 버렸으면 false.</returns>
        private bool OnLine(int request, int relicId, bool byTap, SpiritDialogueLine line)
        {
            if (request != _request || !IsOpen)
            {
                DokkaebiDetailLog.Write($"늦은 대사 버림 relicId={relicId} 입력={SpiritDialogueInput.Visit}");
                return false;
            }
            WaitingForLine = false;
            _lineRoutine = null;
            _view.ShowLine(line?.Text);
            // 열 때의 첫 인사는 누름 소리를 이미 냈으므로 말소리를 더하지 않고, 다시 눌러 청한 인사는 말소리를 낸다
            // (내 홈의 상세 화면에서 열 때의 첫 대사와 선택지를 눌러 바뀐 대사와 같다).
            SoundManager.Play(DokkaebiDetailScreen.LineSound(line, byTap), pitchScale: DokkaebiDetailScreen.VoicePitch(relicId));
            DokkaebiDetailLog.Write(line == null || line.IsSilent
                ? $"대사 없음 relicId={relicId} 입력={SpiritDialogueInput.Visit}"
                : $"대사 표시 relicId={relicId} 입력={SpiritDialogueInput.Visit}");
            string trigger = DokkaebiDetailScreen.ReactionTrigger(line);
            if (trigger != null)
                DokkaebiDetailLog.Write(_rebuilder.TryPlayReaction(_target, trigger)
                    ? $"행동 재생 relicId={relicId} 행동={trigger}"
                    : $"행동 요청됨 relicId={relicId} 행동={trigger}, 애니메이터에 없어 재생 생략");
            return true;
        }

        /// <summary>대사를 만드느라 기다리는 동안 말줄임 대신 띄울 글("음...")을 받는다.</summary>
        private void OnThinking(int request, string text)
        {
            // 지금 요청이 아직 응답을 받지 않았을 때만 반영한다. 늦게 온 알림이 띄운 대사를 덮지 않게 한다.
            if (request != _request || !IsOpen || !WaitingForLine || string.IsNullOrEmpty(text)) return;
            _view.ShowLine(text);
        }

        /// <summary>
        /// 코루틴을 돌린다. Play가 아니면(에디터 테스트) Unity가 코루틴을 이어 돌리지 않으므로 첫 구간만 그 자리에서 돌린다.
        /// </summary>
        private Coroutine Run(IEnumerator routine)
        {
            if (Application.isPlaying) return StartCoroutine(routine);
            routine.MoveNext();
            return null;
        }

        private void Stop(ref Coroutine routine)
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
        }

        private void Update()
        {
            if (!IsOpen) return;
            // 서 있던 도깨비가 사라지면 화면도 닫는다. 방문 표현을 지울 때는 그 전에 알림으로 닫힌다.
            if (!_targetView || !_targetView.gameObject.activeInHierarchy) { Close(); return; }
            // 남은 시간을 보이지 않으므로 시각은 쓰이지 않는다.
            _view.Tick(DateTime.UtcNow, Time.unscaledDeltaTime);
            ApplyFocus();
            _view.SetReveal((Time.unscaledTime - _openedAt) / RevealSeconds);
        }

        private void OnDisable() => Close();

        private void OnDestroy()
        {
            Close();
            if (_rebuilder)
            {
                _rebuilder.ObjectSelected -= OnObjectSelected;
                _rebuilder.HeldTapped -= OnHeldTapped;
                _rebuilder.ViewsClearing -= Close;
            }
            if (_view == null) return;
            _view.CloseClicked -= Close;
            _view.Destroy();
        }
    }
}
