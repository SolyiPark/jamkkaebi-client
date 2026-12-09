using System;
using System.Collections;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈의 도깨비를 탭하면 그 도깨비로 확대하고 상세 화면을 띄운다. 교감 전용이며 나가는 길은 닫기 버튼 하나다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>열려 있는 동안 홈의 선택·길게 누르기·목록·끌기를 잠그고, 셸의 하단 탭 줄과 상단 프로필 바를 숨기고(배치 모드와 같다),
    /// 그 도깨비를 제자리에 세운다.</item>
    /// <item>수치는 셸의 작업대 백엔드로 유물 상세를 한 번 조회해 채운다. API 클라이언트를 따로 만들지 않는다.
    /// 실패하면 모의 값으로 바꾸지 않고 모르는 값으로 둔다.</item>
    /// <item>대사는 대사 요청 경계(<see cref="ISpiritDialogueSource"/>)에 요청한다. 셸이 NPC 대사 생성기를 붙여 둔다.
    /// 첫 대사는 상세 조회가 끝난 뒤에 요청하고, 재봉인이면 인사 대신 안부(닦아 달라는 부탁)를 고른다.</item>
    /// <item>닫은 뒤에 온 상세 조회·대사는 버린다. 컴포넌트만 꺼져도 코루틴이 계속 돌므로 닫을 때 직접 멈춘다.</item>
    /// <item>화면에 보이지 않는 일은 <see cref="DokkaebiDetailLog"/>로 콘솔에 남긴다.</item>
    /// </list>
    /// </remarks>
    public sealed class DokkaebiDetailScreen : MonoBehaviour
    {
        /// <summary>하우징이 도깨비 선택에 붙이는 대상 ID 머리말. 뒤에 relicId가 온다.</summary>
        public const string SelectionPrefix = "home-npc:";

        private const float MinimumFocusZoom = 1.5f;
        private const float MaximumFocusZoom = 8f;
        private const float DefaultBodyHeight = .45f;
        private const float DefaultAspect = 9f / 16f;
        private const float RevealSeconds = .15f;

        private ExhibitionHousing _housing;
        private MirrorSceneRoot _root;
        private ExhibitionSelectionController _selection;
        private DokkaebiDetailView _view;
        private IWorkbenchBackend _backend;
        private Func<DateTime> _clock;
        private ISpiritDialogueSource _dialogue;
        private Func<int, bool> _openWorkbench;
        private DokkaebiWanderer _target;
        private string _fallbackName;
        private RelicDetail _detail;
        // 화면을 열고 닫을 때마다 올린다. 앞선 화면의 늦은 상세 조회를 가려낸다.
        private int _session;
        // 대사를 요청할 때마다 올린다. 밀려난 요청의 늦은 대사를 가려낸다.
        private int _request;
        // 대사 경계에 보낸 요청이 아직 응답을 받지 않았는지. 첫 대사는 상세 조회를 기다리는 동안에도 기다리는 중이지만
        // 그때는 보낸 요청이 없다. 버릴 요청이 있을 때만 취소하려고 따로 둔다.
        private bool _lineRequested;
        private Coroutine _detailRoutine;
        private Coroutine _lineRoutine;
        private float _openedAt;

        public bool IsOpen { get; private set; }

        /// <summary>열려 있는 도깨비의 relicId. 닫혀 있으면 0.</summary>
        public int RelicId { get; private set; }

        /// <summary>대사 응답을 기다리는 중인지. 기다리는 동안 선택지 버튼은 잠긴다.</summary>
        public bool WaitingForLine { get; private set; }

        public DokkaebiDetailView View => _view;

        /// <summary>하우징이 화면을 만들 때 한 번 부른다. 도깨비 선택을 구독한다.</summary>
        /// <param name="canvas">홈의 카메라 캔버스(화면 전체). 셸의 바를 숨기므로 바가 덮던 곳까지 쓴다.</param>
        /// <param name="art">홈 그림 묶음. 없으면 단색과 TMP 기본 글꼴로 그린다.</param>
        /// <exception cref="ArgumentNullException">housing이나 canvas가 null인 경우.</exception>
        public void Configure(ExhibitionHousing housing, RectTransform canvas, HomeHudArt art = null)
        {
            if (!housing) throw new ArgumentNullException(nameof(housing));
            if (!canvas) throw new ArgumentNullException(nameof(canvas));
            if (_view != null) return;
            _housing = housing;
            _root = housing.GetComponent<MirrorSceneRoot>();
            _selection = housing.SelectionController;
            if (_selection) _selection.SelectionChanged += OnSelectionChanged;

            _view = new DokkaebiDetailView(canvas, art);
            _view.CloseClicked += Close;
            _view.AskStatusClicked += AskStatus;
            _view.ListenStoryClicked += ListenStory;
            _view.WorkbenchClicked += GoToWorkbench;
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

        /// <summary>검증용. 셸의 공유 기록 대신 쓸 백엔드와 시계(UTC)를 넣는다. 남은 시간은 그 시계로 센다.</summary>
        internal void SetBackend(IWorkbenchBackend backend, Func<DateTime> clock)
        {
            _backend = backend;
            _clock = clock;
        }

        /// <summary>검증용. 작업대 상세로 넘어가는 셸 중계 대신 부를 것을 넣는다. 넘어갔으면 true를 돌려준다.</summary>
        internal void SetWorkbenchNavigation(Func<int, bool> openWorkbench) => _openWorkbench = openWorkbench;

        private void OnSelectionChanged(ExhibitionSelectionTarget target)
        {
            // 화면을 열며 선택을 해제할 때도 이 알림(null)이 다시 온다. 닫힘으로 읽지 않는다.
            // 이 알림 안에서 선택을 해제하므로, 이 화면 뒤에 등록한 구독자는 해제(null)를 먼저 받고 선택을 나중에 받는다.
            // 지금 홈의 구독자는 이 화면뿐이다. 구독자를 더하면 열기를 알림 밖으로 옮겨야 한다.
            if (target == null || IsOpen || !isActiveAndEnabled) return;
            if (!target.Id.StartsWith(SelectionPrefix, StringComparison.Ordinal)) return;
            if (!int.TryParse(target.Id.Substring(SelectionPrefix.Length), out int relicId)) return;
            var wanderer = _housing.FindWanderer(relicId);
            if (wanderer) Open(wanderer);
        }

        /// <summary>그 도깨비의 상세 화면을 연다. 이미 열려 있으면 아무 일도 하지 않는다.</summary>
        /// <returns>열었으면 true.</returns>
        /// <exception cref="ArgumentNullException">wanderer가 null인 경우.</exception>
        public bool Open(DokkaebiWanderer wanderer)
        {
            if (!wanderer) throw new ArgumentNullException(nameof(wanderer));
            // 꺼져 있으면 열지 않는다. Update가 돌지 않아 화면이 투명한 채 남고, 꺼질 때의 닫기도 다시 오지 않아 잠금이 남는다.
            if (IsOpen || _view == null || wanderer.RelicId <= 0 || !isActiveAndEnabled) return false;

            _session++;
            IsOpen = true;
            _target = wanderer;
            RelicId = wanderer.RelicId;
            _detail = null;
            _fallbackName = _housing.SpiritNameOf(RelicId);

            // 잠금이 선택을 해제하며 포커스도 지운다. 포커스는 그 뒤에 건다. 도깨비 자리는 화면 배치가 정하므로 먼저 그린다.
            _housing.SetInteractionLocked(true);
            wanderer.SetHeld(true);
            if (_root)
            {
                _root.SetNavigationLocked(true);
                _root.SetHideShellBars(true);
            }

            Render();
            ApplyFocus();
            SoundManager.Play(SoundEffect.DokkaebiTap, pitchScale: VoicePitch(RelicId));
            _openedAt = Time.unscaledTime;
            _view.SetReveal(Application.isPlaying ? 0 : 1);
            DokkaebiDetailLog.Write($"열림 relicId={RelicId}");

            // 첫 대사는 유물 상세 조회가 끝난 뒤에 요청한다. 재봉인인지 알아야 인사 대신 부탁을 고를 수 있고,
            // 인사가 잠깐 떴다 바뀌지 않는다. 그동안 말풍선은 말줄임이고 선택지는 잠근다.
            WaitingForLine = true;
            _view.ShowWaiting();
            _view.SetChoicesInteractable(false);
            // 대사를 모델로 만드는 경우, 상세 조회를 기다리는 동안 그 도깨비의 말투를 미리 읽혀 둔다. 기다리지 않는다.
            Dialogue.Prepare(RelicId);
            if (!FetchDetail()) RequestLine(FirstInput(null, false, Dialogue.OwesAwakening(RelicId)));
            return true;
        }

        /// <summary>상세 화면을 닫고 시점·배회·입력 잠금·탭 줄을 되돌린다. 진행 중이던 상세 조회와 대사 요청은 버린다.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            int relicId = RelicId;
            IsOpen = false;
            RelicId = 0;
            _session++;
            _request++;
            WaitingForLine = false;
            _lineRequested = false;
            Stop(ref _detailRoutine);
            Stop(ref _lineRoutine);

            try
            {
                var camera = CameraController;
                if (camera) camera.ClearFocus();
                if (_target) _target.SetHeld(false);
                _target = null;
                _detail = null;
                if (_housing) _housing.SetInteractionLocked(false);
                if (_root)
                {
                    _root.SetNavigationLocked(false);
                    _root.SetHideShellBars(false);
                }
                _view.Hide();
                DokkaebiDetailLog.Write($"닫힘 relicId={relicId}");
            }
            finally
            {
                // 대사 경계는 바꿔 끼우는 구현이다. 취소가 실패해도 잠금·정지·탭 줄이 남지 않도록 되돌린 뒤에 부른다.
                Dialogue.Cancel(relicId);
            }
        }

        /// <summary>대사 요청 경계. 따로 넣지 않았으면 셸의 것을 쓰고, 셸이 없으면(홈 씬만 열었을 때) 대사 없는 빈 구현을 쓴다.</summary>
        private ISpiritDialogueSource Dialogue =>
            _dialogue ??= SharedRecords.Current?.Dialogue ?? new SilentSpiritDialogueSource();

        private ExhibitionCameraController CameraController => _housing ? _housing.GetComponent<ExhibitionCameraController>() : null;

        private void AskStatus() => RequestLine(SpiritDialogueInput.AskStatus, true);

        private void ListenStory() => RequestLine(SpiritDialogueInput.ListenStory, true);

        private void GoToWorkbench()
        {
            if (!IsOpen) return;
            int relicId = RelicId;
            // 탭 잠금이 걸려 있으면 탭 전환 요청이 무시된다. 먼저 닫아 잠금을 푼다.
            Close();
            bool opened = _openWorkbench != null ? _openWorkbench(relicId) : ShellNavigator.OpenWorkbenchDetail(relicId);
            DokkaebiDetailLog.Write(opened
                ? $"작업대 상세로 이동 relicId={relicId}"
                : $"작업대 상세로 이동하지 못함 relicId={relicId} (셸이나 작업대 화면을 찾지 못함)");
        }

        /// <summary>
        /// 도깨비가 화면 배치의 무대(칩과 판 사이 가운데)에 서도록 카메라를 맞춘다. 탭 줄이 숨겨지며 화면 비율이 바뀌므로 열려 있는 동안 계속 맞춘다.
        /// </summary>
        /// <remarks>화면은 셸의 바를 숨기고 카메라 화면 전체에 그리므로 비율도 화면 전체 기준이다.</remarks>
        private void ApplyFocus()
        {
            var controller = CameraController;
            if (!controller || !_target) return;
            var sceneCamera = controller.SceneCamera;
            float aspect = sceneCamera ? sceneCamera.aspect : DefaultAspect;
            float zoom = Mathf.Clamp(
                ExhibitionCameraController.ZoomToFit(aspect, BodyHeight(_target), DokkaebiDetailView.BodyFraction),
                MinimumFocusZoom, MaximumFocusZoom);
            // 도깨비가 그림 가장자리에 있어도 배경 그림 밖의 빈 곳이 드러나지 않게 한다(타이틀 화면과 같다).
            controller.SetFocus(_target.transform, zoom, new Vector2(.5f, 1 - _view.FeetFromTop), insideArtwork: true);
        }

        /// <summary>바닥 접점에서 터치 영역 위쪽 끝까지의 길이. 터치 영역이 없으면 더미 도깨비의 값. 타이틀 화면의 포커스도 쓴다.</summary>
        internal static float BodyHeight(DokkaebiWanderer wanderer)
        {
            var hitArea = wanderer.GetComponent<BoxCollider2D>();
            if (!hitArea) return DefaultBodyHeight;
            float height = (hitArea.offset.y + hitArea.size.y * .5f) * Mathf.Abs(wanderer.transform.lossyScale.y);
            return height > .01f ? height : DefaultBodyHeight;
        }

        private void Render()
        {
            // 들려줄 이야기가 없는 정령은 이야기 듣기를 내놓지 않는다. 자료가 있는지는 대사 경계가 안다.
            _view.Render(DokkaebiDetailDataBuilder.Build(RelicId, _fallbackName, _detail, hasStories: Dialogue.HasStories(RelicId)),
                Now());
        }

        /// <summary>남은 시간을 셀 지금 시각(UTC). 작업대 정령 상세처럼 기기 시계를 쓴다.</summary>
        private DateTime Now() => _clock != null ? _clock() : DateTime.UtcNow;

        /// <summary>유물 상세를 조회한다. 끝나면(성공이든 실패든) 첫 대사를 요청한다.</summary>
        /// <returns>조회를 보냈으면 true. 백엔드가 없어 보내지 못했으면 false.</returns>
        private bool FetchDetail()
        {
            var backend = _backend ?? SharedRecords.Current?.Workbench;
            if (backend == null)
            {
                DokkaebiDetailLog.Write($"상세 조회 생략 relicId={RelicId} (셸의 작업대 백엔드가 없음)");
                return false;
            }
            int session = _session;
            int relicId = RelicId;
            _detailRoutine = Run(backend.GetRelicDetail(relicId,
                detail =>
                {
                    if (session != _session) { DokkaebiDetailLog.Write($"늦은 상세 조회 버림 relicId={relicId}"); return; }
                    _detail = detail;
                    Render();
                    DokkaebiDetailLog.Write($"상세 조회 반영 relicId={relicId} 선명도={_view.ClarityLabel.text}");
                    RequestLine(FirstInput(detail, Dialogue.OwesThanks(relicId), Dialogue.OwesAwakening(relicId),
                        Dialogue.OwesNaming(relicId)));
                },
                error =>
                {
                    if (session != _session) return;
                    // 모의 값으로 바꾸지 않고 다시 보내지도 않는다. 수치 요약은 모르는 값으로 남는다.
                    DokkaebiDetailLog.Write($"상세 조회 실패 relicId={relicId} {error}");
                    RequestLine(FirstInput(null, false, Dialogue.OwesAwakening(relicId)));
                }));
            return true;
        }

        /// <summary>
        /// 화면을 열 때 도깨비가 먼저 건네는 대사의 입력. 위에서부터 처음 맞는 것을 고른다:
        /// 전하지 못한 처음 깨어남의 감사가 있으면 처음 깨어남, 보이지 못한 이름 짓기 반응이 있으면 이름 짓기 반응,
        /// 전하지 못한 관리 감사가 있으면 감사,
        /// 재봉인이면 닦아 달라는 부탁(안부), 그 밖에는 탭 인사.
        /// </summary>
        /// <param name="detail">
        /// 유물 상세. 조회가 실패했거나 없으면 null이다. 관리 감사는 관리 횟수를 알아야 주인을 어떻게 부를지 정해지므로,
        /// 상세를 모를 때는 전하지 않고 다음에 화면을 열 때로 미룬다.
        /// </param>
        /// <param name="owesThanks">그 정령이 아직 전하지 못한 관리 감사가 있는지.</param>
        /// <param name="owesAwakening">
        /// 그 정령이 아직 전하지 못한 처음 깨어남의 감사가 있는지. 정해진 대사라 정령의 상태가 필요 없어 상세를 몰라도 전한다.
        /// 관리 감사와 함께 남아 있으면 이것을 먼저 전하고, 관리 감사는 다음에 화면을 열 때 전한다.
        /// </param>
        /// <param name="owesNaming">
        /// 그 정령이 아직 보이지 못한 이름 짓기 반응이 있는지. 관리 감사처럼 관리 횟수로 주인을 부르는 말이 정해져,
        /// 상세를 모를 때는 보이지 않고 다음에 화면을 열 때로 미룬다. 관리 감사와 함께 남아 있으면 이것을 먼저 보인다.
        /// </param>
        internal static SpiritDialogueInput FirstInput(RelicDetail detail, bool owesThanks = false, bool owesAwakening = false,
            bool owesNaming = false)
        {
            if (owesAwakening) return SpiritDialogueInput.Awaken;
            if (detail == null || detail.Status != RelicStatus.Completed) return SpiritDialogueInput.Tap;
            if (owesNaming) return SpiritDialogueInput.Name;
            if (owesThanks) return SpiritDialogueInput.Care;
            return detail.Clarity == Clarity.Resealed ? SpiritDialogueInput.AskStatus : SpiritDialogueInput.Tap;
        }

        /// <summary>대사 요청에 함께 넘길, 화면이 아는 정령의 상태. 유물 상세가 없으면 모르는 값이다.</summary>
        private SpiritDialogueState State() =>
            _detail != null && _detail.Status == RelicStatus.Completed
                ? new SpiritDialogueState(_detail.Clarity, _detail.LastPurifiedAt, _detail.CareCount)
                : SpiritDialogueState.Unknown;

        /// <param name="byChoice">사용자가 선택지 버튼을 눌러 대사를 바꾸는지. 그때만 대사가 뜰 때 말소리를 낸다.</param>
        private void RequestLine(SpiritDialogueInput input, bool byChoice = false)
        {
            if (!IsOpen) return;
            // 같은 도깨비의 요청은 하나만 유지한다. 앞선 요청은 버린다.
            if (_lineRequested)
            {
                Stop(ref _lineRoutine);
                Dialogue.Cancel(RelicId);
            }
            int request = ++_request;
            int relicId = RelicId;
            WaitingForLine = true;
            // 응답이 그 자리에서 오면 아래 요청 안에서 OnLine이 이 표시를 내린다. 요청보다 먼저 올려 둔다.
            _lineRequested = true;
            _view.ShowWaiting();
            _view.SetChoicesInteractable(false);
            DokkaebiDetailLog.Write($"대사 요청 relicId={relicId} 입력={input}");
            _lineRoutine = Run(Dialogue.Request(relicId, input, State(),
                line => OnLine(request, relicId, input, line, byChoice), text => OnThinking(request, text)));
        }

        /// <returns>대사를 띄웠으면 true. 늦게 와서 버렸으면 false. 대사 경계가 띄운 것만 들려준 것으로 남긴다.</returns>
        private bool OnLine(int request, int relicId, SpiritDialogueInput input, SpiritDialogueLine line, bool byChoice = false)
        {
            if (request != _request || !IsOpen)
            {
                DokkaebiDetailLog.Write($"늦은 대사 버림 relicId={relicId} 입력={input}");
                return false;
            }
            WaitingForLine = false;
            _lineRequested = false;
            _lineRoutine = null;
            _view.ShowLine(line?.Text);
            _view.SetChoicesInteractable(true);
            SoundManager.Play(LineSound(line, byChoice), pitchScale: VoicePitch(relicId));
            DokkaebiDetailLog.Write(line == null || line.IsSilent
                ? $"대사 없음 relicId={relicId} 입력={input}"
                : $"대사 표시 relicId={relicId} 입력={input}");
            if (line != null) PlayAction(relicId, ReactionTrigger(line));
            return true;
        }

        /// <summary>대사를 만드느라 기다리는 동안 말줄임 대신 띄울 글("음...")을 받는다.</summary>
        private void OnThinking(int request, string text)
        {
            // 지금 요청이 아직 응답을 받지 않았을 때만 반영한다. 늦게 온 알림이 띄운 대사를 덮지 않게 한다.
            if (request != _request || !IsOpen || !_lineRequested || string.IsNullOrEmpty(text)) return;
            _view.ShowLine(text);
        }

        /// <summary>
        /// 도깨비 목소리(누르기·말소리·시무룩)의 피치 배율. 여자 도깨비는 조금 높게, 남자 도깨비는 조금 낮게 낸다.
        /// 원래 목소리가 듣기 좋으므로 1에서 ±20% 안에서만 나눈다. 모르는 번호면 1(그대로)이다.
        /// </summary>
        /// <remarks>키는 서버 relicId(1~9, <see cref="WorkbenchRelicSeed"/>와 같은 번호)다.</remarks>
        internal static float VoicePitch(int relicId)
        {
            switch (relicId)
            {
                // 여자
                case 1: return 1.08f;   // 거북이(거북이 모양 연적)
                case 2: return 1.11f;   // 향산이(금동대향로)
                case 6: return 1.14f;   // 밤바다(나전칠기)
                case 9: return 1.17f;   // 묘작이(묘작도)
                case 7: return 1.20f;   // 봉이(봉 뒤꽂이)
                // 남자
                case 3: return 0.92f;   // 개굴이(개구리 모양 토우)
                case 4: return 0.88f;   // 석류동이(청자 석류 모양 연적)
                case 5: return 0.84f;   // 구름결(상감 청자 매병)
                case 8: return 0.80f;   // 말발굽(마패)
                default: return 1f;
            }
        }

        /// <summary>대사를 띄울 때 낼 소리. 내지 않으면 <see cref="SoundEffect.None"/>.</summary>
        /// <remarks>
        /// 관리(정화)를 부탁하는 대사와 하려던 말을 까먹었다는 대사는 열 때의 첫 대사여도 시무룩한 목소리(<see cref="SoundEffect.DokkaebiSad"/>)를 낸다.
        /// 그 밖의 대사는 선택지를 눌러 바뀔 때만 말소리(<see cref="SoundEffect.DokkaebiTalk"/>)를 내고, 열 때의 첫 대사와 말없음은 소리가 없다.
        /// </remarks>
        internal static SoundEffect LineSound(SpiritDialogueLine line, bool byChoice)
        {
            if (line == null || line.IsSilent || string.IsNullOrEmpty(line.Text)) return SoundEffect.None;
            if (line.AsksForCare || line.IsForgotLine) return SoundEffect.DokkaebiSad;
            return byChoice ? SoundEffect.DokkaebiTalk : SoundEffect.None;
        }

        /// <summary>
        /// 대사와 함께 재생할 도깨비 애니메이터 트리거. 재생할 것이 없으면 null.
        /// </summary>
        /// <remarks>
        /// 관리(정화)를 부탁하는 대사는 시무룩(Negative)으로 재생한다. 인사처럼 다른 대사에서는 흐려진 도깨비여도 시무룩하지 않다.
        /// 하려던 말을 까먹었다는 대사도 패키지가 고른 몸짓과 상관없이 시무룩으로 재생한다(실망한 목소리와 맞춘다).
        /// 기뻐함(Positive)은 감사(Thankful)로 재생한다. 버둥거림(Struggle)은 리그에서 집어 들린 동안의 반복 동작이라
        /// 대사로는 재생하지 않는다.
        /// </remarks>
        internal static string ReactionTrigger(SpiritDialogueLine line)
        {
            if (line == null) return null;
            if (line.AsksForCare || line.IsForgotLine) return "Negative";
            return line.Action == SpiritDialogueAction.Positive ? "Thankful" : null;
        }

        private void PlayAction(int relicId, string trigger)
        {
            if (trigger == null) return;
            bool played = _target && _target.TryPlayReaction(trigger);
            DokkaebiDetailLog.Write(played
                ? $"행동 재생 relicId={relicId} 행동={trigger}"
                : $"행동 요청됨 relicId={relicId} 행동={trigger}, 애니메이터에 없어 재생 생략");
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
            // 서 있던 도깨비가 사라지면(씬 다시 로드 등) 화면도 닫는다.
            if (!_target || !_target.gameObject.activeInHierarchy) { Close(); return; }
            _view.Tick(Now(), Time.unscaledDeltaTime);
            ApplyFocus();
            _view.SetReveal((Time.unscaledTime - _openedAt) / RevealSeconds);
        }

        private void OnDisable() => Close();

        private void OnDestroy()
        {
            Close();
            if (_selection) _selection.SelectionChanged -= OnSelectionChanged;
            if (_view == null) return;
            _view.CloseClicked -= Close;
            _view.AskStatusClicked -= AskStatus;
            _view.ListenStoryClicked -= ListenStory;
            _view.WorkbenchClicked -= GoToWorkbench;
            _view.Destroy();
        }
    }
}
