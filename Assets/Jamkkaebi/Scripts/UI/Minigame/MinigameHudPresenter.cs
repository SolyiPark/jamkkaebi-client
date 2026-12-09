using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Minigame.Core;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Tutorial;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Minigame
{
    /// <summary>
    /// 미니게임 화면의 HUD를 세션 상태에 맞춰 갱신하고, 버튼 입력을 어댑터에 전달한다.
    /// </summary>
    /// <remarks>
    /// 상태는 매 프레임 세션에서 직접 읽는다. 도움 타일 연쇄처럼 한 번의 입력으로 여러 값이 바뀌어도
    /// 이벤트를 하나하나 구독하지 않고 화면이 항상 세션과 같아진다.
    /// </remarks>
    public class MinigameHudPresenter : MonoBehaviour
    {
        [SerializeField] private MinigameSessionAdapter _adapter;

        [Header("도구 남은 횟수")]
        [SerializeField] private TMP_Text _destructiveCountText;
        [SerializeField] private TMP_Text _scoutCountText;

        [Header("손상도")]
        [Tooltip("게이지 배경. 채움 폭의 기준이 된다.")]
        [SerializeField] private RectTransform _damageGaugeBackground;
        [Tooltip("왼쪽 기준으로 폭이 늘어나는 채움 막대.")]
        [SerializeField] private RectTransform _damageGaugeFill;
        [SerializeField] private TMP_Text _damageLabelText;
        [SerializeField] private TMP_Text _damagePercentText;
        [Tooltip("선택. 게이지 끝을 따라 움직이는 유물 도깨비 그림. 유물이 없으면 숨긴다.")]
        [SerializeField] private Image _damageGaugeRider;
        [SerializeField] private Color _damageLabelOnFillColor = Color.white;
        [SerializeField] private Color _damageLabelOnEmptyColor = new Color(0.61f, 0.25f, 0.25f);
        [Tooltip("게이지가 1초에 움직이는 양(1 = 게이지 전체). 매 프레임 같은 속도로 차오른다. 0이면 바로 바뀐다.")]
        [SerializeField] [Min(0f)] private float _damageGaugeFillSpeed = 0.5f;
        [Tooltip("손상도가 오를 때 게이지 위 도깨비가 움찔하는 폭(캔버스 단위)과 시간(초).")]
        [SerializeField] private float _riderFlinchDistance = 14f;
        [SerializeField] [Min(0.01f)] private float _riderFlinchDuration = 0.3f;

        [Header("찾을 형상")]
        [Tooltip("형상 미리보기를 가로로 늘어놓을 영역.")]
        [SerializeField] private RectTransform _shapePreviewContainer;
        [Tooltip("미리보기 한 칸의 최대 크기(px). 형상이 많으면 영역에 맞게 줄인다.")]
        [SerializeField] private float _previewCellSize = 94f;
        [SerializeField] private float _previewSpacing = 60f;
        [Tooltip("다 찾은 형상에 곱할 색.")]
        [SerializeField] private Color _foundShapeTint = new Color(0.35f, 0.35f, 0.35f);

        [Header("도구 버튼 (SafeDestroy, AttackDestroy, Scout 순서)")]
        [SerializeField] private Button[] _toolButtons = new Button[3];
        [SerializeField] private Color _unselectedToolTint = new Color(0.78f, 0.78f, 0.78f);
        [SerializeField] private Color _disabledToolTint = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        [SerializeField] [Range(0.5f, 1f)] private float _unselectedToolScale = 0.92f;

        [Header("기타 버튼")]
        [SerializeField] private Button _quitButton;
        [SerializeField] private Button _infoButton;
        [Tooltip("새 판이 시작될 때 이번 페이즈를 알리는 족자 연출.")]
        [SerializeField] private PhaseIntroPanel _phaseIntroPanel;

        [Header("팝업")]
        [Tooltip("도움말 창(InfoPanel)과 결과 창(ResultPopup)을 꺼내 띄울 UILoader.")]
        [SerializeField] private UILoader _uiLoader;

        [Header("튜토리얼 팁")]
        [Tooltip("일이 일어난 뒤 팁 창을 띄우기까지 기다리는 시간(초). 깨짐·흔들림 연출을 먼저 보이게 한다.")]
        [SerializeField] [Min(0f)] private float _tipDelay = 0.8f;
        [Tooltip("팁 창을 닫은 뒤 다음 팁을 띄우기까지 기다리는 시간(초).")]
        [SerializeField] [Min(0f)] private float _tipGap = 0.3f;

        private readonly List<(PolyominoGroup Group, Image Image)> _shapePreviews = new List<(PolyominoGroup, Image)>();
        private MinigameSession _shownSession;
        private float _builtPreviewWidth = -1f;
        private float _displayedDamage;   // 화면에 보이는 손상도. 실제 값을 일정한 속도로 따라간다
        private float _riderFlinchTime;   // 도깨비 움찔임이 남은 시간
        // 보드 입력은 창이 하나라도 떠 있으면 막는다. 창마다 따로 켜고 끄면 한쪽이 닫힐 때 다른 쪽 막음까지 풀린다
        private bool _isInfoPanelOpen;
        private bool _isPhaseIntroPlaying;
        // 팝업은 처음 쓸 때 UILoader에서 받아 와 계속 쓴다
        private InfoPanel _infoPanel;
        private ResultPopup _resultPopup;
        private string _mercyMessage; // 튜토리얼 봐주기로 넘긴 판이면 결과 창 대신 띄울 글
        private bool _mercyShown;     // 봐주기 글을 띄웠는지. 닫으면 나간다.
        private bool _exitRequested;
        // 미니게임에 처음 들어왔으면 첫 판의 페이즈 연출이 끝난 뒤 도움말을 한 번 띄운다
        private bool _helpOnStart;
        // 띄울 때가 됐다. 화면이 꺼져 있으면 다시 켜질 때까지 기다린다(LateUpdate는 켜져 있을 때만 돈다)
        private bool _helpDue;
        // 처음 마주친 일에 맞춰 띄울 튜토리얼 팁. 빈 계정으로 들어와 튜토리얼을 시작한 계정에만 내준다
        private MinigameTips _tips;
        private MinigameTipPopup _tipPopup;
        private bool _isTipOpen;
        private float _tipDueAt;
        
        /// <summary>작업대에서 연 판을 끝내고 나가려 할 때(결과창의 나가기, 또는 포기). 실행기가 씬을 내린다.</summary>
        public event Action ExitRequested;

        private void Awake()
        {
            if (_adapter == null)
            {
                Debug.LogError($"{nameof(MinigameHudPresenter)}: _adapter가 연결되지 않았습니다.", this);
                enabled = false;
                return;
            }

            for (int i = 0; i < _toolButtons.Length; i++)
            {
                if (_toolButtons[i] == null) continue;
                ToolMode mode = (ToolMode)i;   // 람다가 반복 변수 대신 이 값을 붙잡도록 지역 변수에 복사한다
                _toolButtons[i].onClick.AddListener(() => _adapter.SelectTool(mode));
            }

            // 결과 화면 연출이 정해지기 전까지 포기는 새 판 시작으로 처리한다
            if (_quitButton != null) _quitButton.onClick.AddListener(QuitClicked);
            // 씬의 버튼이라 소리는 여기서 붙인다. 도구 버튼은 도구가 바뀔 때 MinigameSounds가 소리를 낸다
            if (_quitButton != null) ButtonSound.Attach(_quitButton, SoundEffect.UiBack);
            if (_uiLoader == null) Debug.LogWarning($"{nameof(MinigameHudPresenter)}: _uiLoader가 없어 도움말·결과 창을 띄우지 않습니다.", this);

            if (_infoButton != null) _infoButton.onClick.AddListener(OpenInfoPanel);
            if (_infoButton != null) ButtonSound.Attach(_infoButton);
            if (_phaseIntroPanel != null) _phaseIntroPanel.Finished += OnPhaseIntroFinished;
            _helpOnStart = _uiLoader != null && MinigameHelpIntro.ShouldShow();
            _tips = new MinigameTips(_uiLoader != null ? TutorialAccount.RecordOf(SharedRecords.Current) : null);
        }

        private void OpenInfoPanel()
        {
            if (_uiLoader == null) return;
            if (_infoPanel == null)
            {
                _infoPanel = _uiLoader.Get<InfoPanel>();
                if (_infoPanel == null) return;
                // 도움말을 읽는 동안에는 뒤의 보드를 누를 수 없게 한다
                _infoPanel.Opened += OnInfoPanelOpened;
                _infoPanel.Closed += OnInfoPanelClosed;
            }
            _infoPanel.Open();
        }

        private void OnInfoPanelOpened()
        {
            // 직접 연 경우도 본 것으로 친다. 이후로는 자동으로 띄우지 않는다
            _helpOnStart = false;
            _helpDue = false;
            MinigameHelpIntro.MarkSeen();
            _isInfoPanelOpen = true;
            RefreshInputBlock();
        }

        private void OnInfoPanelClosed()
        {
            _isInfoPanelOpen = false;
            RefreshInputBlock();
        }

        private void OnPhaseIntroFinished()
        {
            _isPhaseIntroPlaying = false;
            RefreshInputBlock();
            ShowHelpOnFirstVisit();
        }

        /// <summary>
        /// 미니게임에 처음 들어왔으면 도움말을 띄울 때가 됐다고 표시한다. 페이즈 연출을 가리지 않게 연출이 끝난 뒤(연출이 없으면 판 시작 때) 부른다.
        /// </summary>
        /// <remarks>
        /// 연출은 화면이 꺼져 끊겨도 Finished를 낸다. 그때 바로 열면 보이지 않는 창이 "봤음"으로 남으므로, 실제로 여는 일은
        /// 화면과 팝업 층이 켜져 있을 때 <see cref="ShowDueHelp"/>가 한다.
        /// </remarks>
        private void ShowHelpOnFirstVisit()
        {
            if (_helpOnStart) _helpDue = true;
        }

        /// <summary>띄울 때가 된 도움말을, HUD와 팝업 층이 켜져 있고 연출이 끝났을 때 연다.</summary>
        private void ShowDueHelp()
        {
            if (!_helpDue || _isPhaseIntroPlaying || _uiLoader == null || !_uiLoader.isActiveAndEnabled) return;
            _helpDue = false;
            OpenInfoPanel();
        }

        private void RefreshInputBlock() => _adapter.IsInputBlocked = _isInfoPanelOpen || _isPhaseIntroPlaying || _isTipOpen;

        /// <summary>팁을 기다리게 했으면 연출이 끝날 만큼 뒤에 띄운다.</summary>
        private void DelayTip(bool queued)
        {
            if (queued) _tipDueAt = Time.unscaledTime + _tipDelay;
        }

        private void OnScoutRevealed(Vector2Int coord, int threats) => DelayTip(_tips.OnScout());

        private void OnTileBroken(TileBreakInfo info) => DelayTip(_tips.OnBreak(info));

        // 판이 끝나면 결과 창이 뜬다. 기다리던 팁은 버린다
        private void OnSessionEnded(SessionState state) => _tips.Clear();

        /// <summary>
        /// 기다리던 팁을 띄울 때가 됐으면 띄운다. 도움말·페이즈 연출·다른 팁이 없고, 판이 진행 중이며, 팝업 층이 켜져 있을 때다.
        /// </summary>
        private void ShowDueTip(MinigameSession session)
        {
            if (!_tips.HasPending || _isTipOpen || _isInfoPanelOpen || _isPhaseIntroPlaying || _helpDue) return;
            if (session.State != SessionState.InProgress || Time.unscaledTime < _tipDueAt) return;
            if (_uiLoader == null || !_uiLoader.isActiveAndEnabled) return;
            if (!EnsureTipPopup())
            {
                // 프리팹이 등록되지 않은 씬이면 팁을 그만 받는다(매 프레임 오류를 남기지 않게)
                _tips = new MinigameTips(null);
                return;
            }
            if (_tips.TryTake(out TutorialTip tip)) _tipPopup.Show(_tips.TextFor(tip, session.RemainingDestructiveToolUses));
        }

        /// <summary>팁 창을 꺼내 둔다. 이 씬에 팁 창 프리팹이 없으면 false.</summary>
        private bool EnsureTipPopup()
        {
            if (_tipPopup != null) return true;
            if (_uiLoader == null) return false;
            _tipPopup = _uiLoader.Get<MinigameTipPopup>();
            if (_tipPopup == null) return false;
            _tipPopup.Opened += OnTipOpened;
            _tipPopup.Closed += OnTipClosed;
            return true;
        }

        /// <summary>
        /// 이 판을 튜토리얼 봐주기로 성공으로 넘겼다(작업대가 보고를 바꾼다). 판이 끝나면 결과 창 대신 이 글을 팁 창으로 띄우고, 닫으면 나간다.
        /// </summary>
        public void Forgive(string message) => _mercyMessage = message;

        private void OnTipOpened()
        {
            _isTipOpen = true;
            RefreshInputBlock();
        }

        private void OnTipClosed()
        {
            _isTipOpen = false;
            if (_mercyShown)
            {
                RequestExit();
                return;
            }
            _tipDueAt = Time.unscaledTime + _tipGap;
            RefreshInputBlock();
        }

        private void PlayPhaseIntro()
        {
            if (_phaseIntroPanel == null) return;
            _isPhaseIntroPlaying = true;
            RefreshInputBlock();
            PhaseData phaseData = _adapter.CurrentPhaseData;
            _phaseIntroPanel.Play(phaseData != null ? phaseData.TitleSprite : null);
        }

        private void OnEnable()
        {
            if (_adapter == null) return;
            _adapter.DamageTaken += OnDamageTaken;
            _adapter.ScoutRevealed += OnScoutRevealed;
            _adapter.TileBroken += OnTileBroken;
            _adapter.SessionEnded += OnSessionEnded;
        }

        private void OnDisable()
        {
            if (_adapter != null)
            {
                _adapter.DamageTaken -= OnDamageTaken;
                _adapter.ScoutRevealed -= OnScoutRevealed;
                _adapter.TileBroken -= OnTileBroken;
                _adapter.SessionEnded -= OnSessionEnded;
            }
            _riderFlinchTime = 0f;
        }

        private void OnDamageTaken(float damage)
        {
            _riderFlinchTime = _riderFlinchDuration;
            DelayTip(_tips.OnDamage());
        }

        private void OnDestroy()
        {
            foreach (Button button in _toolButtons)
            {
                if (button != null) button.onClick.RemoveAllListeners();
            }
            if (_quitButton != null) _quitButton.onClick.RemoveListener(QuitClicked);
            if (_resultPopup != null)
            {
                _resultPopup.RetryRequested -= RestartSession;
                _resultPopup.ExitRequested -= ExitMinigame;
                _resultPopup.NextRequested -= BeginNextPhase;
            }
            if (_infoButton != null) _infoButton.onClick.RemoveListener(OpenInfoPanel);
            if (_infoPanel != null)
            {
                _infoPanel.Opened -= OnInfoPanelOpened;
                _infoPanel.Closed -= OnInfoPanelClosed;
            }
            if (_phaseIntroPanel != null) _phaseIntroPanel.Finished -= OnPhaseIntroFinished;
            if (_tipPopup != null)
            {
                _tipPopup.Opened -= OnTipOpened;
                _tipPopup.Closed -= OnTipClosed;
            }
        }

        private void LateUpdate()
        {
            MinigameSession session = _adapter.Session;
            if (session == null) return;
            ShowDueHelp();

            // 패널이 보드 폭에 맞춰 늘거나 줄면 미리보기 칸 크기도 다시 계산한다
            bool previewWidthChanged = _shapePreviewContainer != null
                && Mathf.Abs(_shapePreviewContainer.rect.width - _builtPreviewWidth) > 0.5f;
            bool isNewSession = session != _shownSession;
            if (isNewSession || previewWidthChanged)
            {
                _shownSession = session;
                RebuildShapePreviews(session);
                RefreshGaugeRiderSprite();
            }
            if (isNewSession)
            {
                PlayPhaseIntro();
                if (_phaseIntroPanel == null) ShowHelpOnFirstVisit();
                _exitRequested = false;
                _mercyMessage = null;
                _mercyShown = false;
                // 새 판은 이전 판의 손상도에서 내려오는 연출 없이 바로 시작 값으로 맞춘다
                _displayedDamage = session.DamageGauge;
                _tips.Clear();
            }
            DelayTip(_tips.OnToolsLeft(session.RemainingDestructiveToolUses));
            ShowDueTip(session);

            RefreshToolCounts(session);
            RefreshDamageGauge(StepDisplayedDamage(session.DamageGauge));
            RefreshShapePreviews(session);
            RefreshToolButtons(session);
            RefreshResult(session);
        }

        private void RestartSession()
        {
            if (!_adapter.CanBeginSession) return;
            _adapter.BeginSession();
        }

        private void BeginNextPhase()
        {
            if (!_adapter.CanBeginSession) return;
            _adapter.BeginNextPhase();
        }
        
        private void QuitClicked()
        {
            if (!_adapter.HasExternalSetup)
            {
                RestartSession();
                return;
            }

            if (_adapter.Session == null || _adapter.Session.State != SessionState.InProgress) return;
            _adapter.GiveUp();
            RequestExit();
        }

        private void ExitMinigame()
        {
            if (!_adapter.HasExternalSetup)
            {
                RestartSession();
                return;
            }

            RequestExit();
        }

        private void RequestExit()
        {
            if (_exitRequested) return;
            _exitRequested = true;
            if (ExitRequested == null) Debug.LogWarning("작업대 모드에서 ExitRequested를 아무도 구독하지 않습니다.");
            ExitRequested?.Invoke();
        }

        private void RefreshToolCounts(MinigameSession session)
        {
            if (_destructiveCountText != null) _destructiveCountText.text = session.RemainingDestructiveToolUses.ToString();
            if (_scoutCountText != null) _scoutCountText.text = session.RemainingScoutToolUses.ToString();
        }

        /// <summary>
        /// 화면에 보이는 손상도를 실제 손상도 쪽으로 한 프레임만큼 움직이고 그 값을 돌려준다.
        /// </summary>
        /// <remarks>
        /// MoveTowards는 매 프레임 같은 양만큼 다가가므로 게이지가 일정한 속도로 차오르고, 목표에 닿으면 정확히 멈춘다.
        /// 결과 화면 등으로 시간이 멈춰도(timeScale 0) 마지막 손상도까지 채워지도록 unscaledDeltaTime을 쓴다.
        /// </remarks>
        private float StepDisplayedDamage(float target)
        {
            if (_damageGaugeFillSpeed <= 0f)
            {
                _displayedDamage = target;
                return target;
            }

            _displayedDamage = Mathf.MoveTowards(_displayedDamage, target, _damageGaugeFillSpeed * Time.unscaledDeltaTime);
            return _displayedDamage;
        }

        private void RefreshDamageGauge(float damage)
        {
            if (_damageGaugeBackground == null || _damageGaugeFill == null) return;

            float width = _damageGaugeBackground.rect.width * damage;
            _damageGaugeFill.gameObject.SetActive(damage > 0f);
            _damageGaugeFill.sizeDelta = new Vector2(width, _damageGaugeFill.sizeDelta.y);

            if (_damageLabelText != null)
            {
                _damageLabelText.color = damage > 0f ? _damageLabelOnFillColor : _damageLabelOnEmptyColor;
            }
            if (_damagePercentText != null)
            {
                _damagePercentText.text = $"{MinigameReport.DamagePercent(damage)}%";
            }
            if (_damageGaugeRider != null)
            {
                // 손상도가 0이나 100%에 가까워도 그림이 게이지 양 끝 밖으로 나가지 않게 한다
                RectTransform rider = _damageGaugeRider.rectTransform;
                float minX = rider.rect.width * rider.pivot.x;
                float maxX = _damageGaugeBackground.rect.width - rider.rect.width * (1f - rider.pivot.x);
                float x = Mathf.Clamp(width, minX, Mathf.Max(minX, maxX));
                rider.anchoredPosition = new Vector2(x + GetRiderFlinchOffset(), rider.anchoredPosition.y);
            }
        }

        /// <summary>
        /// 손상도가 오른 직후 도깨비를 좌우로 빠르게 흔든다. 흔들림은 남은 시간에 비례해 줄어든다.
        /// </summary>
        private float GetRiderFlinchOffset()
        {
            if (_riderFlinchTime <= 0f) return 0f;
            _riderFlinchTime = Mathf.Max(0f, _riderFlinchTime - Time.unscaledDeltaTime);
            float strength = _riderFlinchTime / _riderFlinchDuration;
            return Mathf.Sin(_riderFlinchTime * 60f) * _riderFlinchDistance * strength;
        }

        private void RefreshGaugeRiderSprite()
        {
            if (_damageGaugeRider == null) return;

            // 최초 정화는 깨어날 때 처음 보여 줄 도깨비의 모습이 미리 드러나지 않게 게이지 위에 도깨비를 두지 않는다.
            Sprite portrait = _adapter.CurrentRelic != null && !_adapter.HidesSpirit ? _adapter.CurrentRelic.SpiritPortrait : null;
            _damageGaugeRider.gameObject.SetActive(portrait != null);
            if (portrait == null) return;

            _damageGaugeRider.sprite = portrait;
            _damageGaugeRider.preserveAspect = true;
        }

        private void RebuildShapePreviews(MinigameSession session)
        {
            _shapePreviews.Clear();
            if (_shapePreviewContainer == null) return;
            _builtPreviewWidth = _shapePreviewContainer.rect.width;

            for (int i = _shapePreviewContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(_shapePreviewContainer.GetChild(i).gameObject);
            }

            SealMediumData skin = _adapter.CurrentSkin;
            IReadOnlyList<PolyominoGroup> groups = session.Grid.PolyominoGroups;

            // 1. 형상마다 미리보기 크기(칸 수)를 구한다. 세로로 3칸 이상이면 눕혀서 영역 높이를 넘지 않게 한다
            var layouts = new List<(PolyominoGroup Group, Vector2Int Cells, bool Rotated)>();
            int totalColumns = 0;
            foreach (PolyominoGroup group in groups)
            {
                Vector2Int cells = GetBoundingCells(group.Shape);
                bool rotated = cells.y > 2;
                Vector2Int visualCells = rotated ? new Vector2Int(cells.y, cells.x) : cells;
                layouts.Add((group, visualCells, rotated));
                totalColumns += visualCells.x;
            }

            // 2. 모두 한 줄에 들어가도록 칸 크기를 정한다
            Rect area = _shapePreviewContainer.rect;
            float spacingTotal = _previewSpacing * Mathf.Max(0, layouts.Count - 1);
            float cellSize = _previewCellSize;
            if (totalColumns > 0) cellSize = Mathf.Min(cellSize, (area.width - spacingTotal) / totalColumns);
            cellSize = Mathf.Min(cellSize, area.height / 2f);

            // 3. 감싸는 칸(레이아웃용)과 그 안의 그림(회전용)을 나눠 만든다
            //    레이아웃 그룹은 회전을 모르기 때문에, 눕힌 그림도 감싸는 칸은 눕힌 크기로 잡아야 겹치지 않는다
            foreach (var (group, visualCells, rotated) in layouts)
            {
                var slot = new GameObject($"Shape_{group.Shape}", typeof(RectTransform));
                var slotRect = (RectTransform)slot.transform;
                slotRect.SetParent(_shapePreviewContainer, false);
                slotRect.sizeDelta = new Vector2(visualCells.x * cellSize, visualCells.y * cellSize);

                var picture = new GameObject("Picture", typeof(RectTransform), typeof(Image));
                var pictureRect = (RectTransform)picture.transform;
                pictureRect.SetParent(slotRect, false);
                Vector2 pictureSize = rotated
                    ? new Vector2(visualCells.y * cellSize, visualCells.x * cellSize)
                    : slotRect.sizeDelta;
                pictureRect.sizeDelta = pictureSize;
                pictureRect.localRotation = rotated ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity;

                Image image = picture.GetComponent<Image>();
                image.preserveAspect = true;
                image.raycastTarget = false;
                if (skin != null && skin.TryGetPolyominoPreview(group.Shape, out Sprite sprite)) image.sprite = sprite;

                _shapePreviews.Add((group, image));
            }
        }

        private void RefreshShapePreviews(MinigameSession session)
        {
            foreach (var (group, image) in _shapePreviews)
            {
                if (image != null) image.color = session.Grid.IsExcavated(group) ? _foundShapeTint : Color.white;
            }
        }

        private void RefreshToolButtons(MinigameSession session)
        {
            bool playing = session.State == SessionState.InProgress && _adapter.CanAcceptInput;
            for (int i = 0; i < _toolButtons.Length; i++)
            {
                Button button = _toolButtons[i];
                if (button == null) continue;

                ToolMode mode = (ToolMode)i;
                int remaining = mode == ToolMode.Scout ? session.RemainingScoutToolUses : session.RemainingDestructiveToolUses;
                bool usable = playing && remaining > 0;
                bool selected = _adapter.SelectedTool == mode;

                button.interactable = usable;
                if (button.targetGraphic != null)
                {
                    button.targetGraphic.color = !usable ? _disabledToolTint : selected ? Color.white : _unselectedToolTint;
                }
                float scale = selected && usable ? 1f : _unselectedToolScale;
                button.transform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        private void RefreshResult(MinigameSession session)
        {
            if (_uiLoader == null) return;

            // 판이 끝나도 정답 공개 연출이 끝날 때까지는 결과 창을 띄우지 않는다
            bool ended = session.State != SessionState.InProgress && _adapter.IsResultReady;
            bool shown = (_resultPopup != null && _resultPopup.IsOpen) || _mercyShown;
            if (ended == shown) return;   // 매 프레임 불리므로, 상태가 바뀐 순간에만 열고 닫는다

            if (ended) ShowResult(session);
            else _resultPopup.Close();
        }

        private void ShowResult(MinigameSession session)
        {
            if (_mercyMessage != null)
            {
                ShowMercy();
                return;
            }
            if (_resultPopup == null)
            {
                _resultPopup = _uiLoader.Get<ResultPopup>();
                if (_resultPopup == null) return;
                _resultPopup.RetryRequested += RestartSession;
                _resultPopup.ExitRequested += ExitMinigame;
                _resultPopup.NextRequested += BeginNextPhase;
            }

            if (_adapter.LastReport == null) return;
            PlayReport report = _adapter.LastReport;
            bool external = _adapter.HasExternalSetup;
            ResultPopupData data = new ResultPopupData(report.Result == PlayResult.Success, report.Damage,
                report.BonusJeongseong, !external && _adapter.HasNextPhase, !external, report.Perfect);
            _resultPopup.Bind(data);
            _resultPopup.Open();
        }

        /// <summary>봐주기 글을 팁 창으로 띄운다. 팁 창이 없는 씬이면 바로 나간다(작업대가 성공 화면을 보인다).</summary>
        private void ShowMercy()
        {
            _mercyShown = true;
            if (!EnsureTipPopup())
            {
                RequestExit();
                return;
            }
            _tipPopup.Show(_mercyMessage);
        }

        private static Vector2Int GetBoundingCells(PolyominoShape shape)
        {
            int maxX = 0, maxY = 0;
            foreach (Vector2Int cell in PolyominoShapes.Definitions[shape])
            {
                maxX = Mathf.Max(maxX, cell.x);
                maxY = Mathf.Max(maxY, cell.y);
            }
            return new Vector2Int(maxX + 1, maxY + 1);
        }
    }
}
