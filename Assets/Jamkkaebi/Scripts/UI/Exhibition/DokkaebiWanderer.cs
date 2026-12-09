using System;
using Jamkkaebi.Scripts.UI.Common.Audio;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 전시관의 도깨비를 걸어 다니게 한다. 한 번에 한 칸씩 예약해 걷고(<see cref="HousingLayout.TryReserveTraversal"/>),
    /// 어느 쪽으로 몇 칸을 이어 걷고 얼마나 쉴지는 <see cref="DokkaebiWanderPlan"/>이 고른다.
    /// </summary>
    public sealed class DokkaebiWanderer : MonoBehaviour
    {
        private static readonly int IsMoving = Animator.StringToHash("IsMoving");

        [Tooltip("한 칸을 걷는 시간(초). 걷기 클립은 1초에 두 걸음이므로 4초면 한 칸에 여덟 걸음이다. 0.5초 단위로 두어야 칸에 도착할 때 걸음도 끝난다.")]
        [SerializeField] private float _secondsPerCell = DokkaebiWanderPlan.SecondsPerCell;
        [Tooltip("걸음에 맞춰 빠르기가 출렁이는 정도. 0이면 고르게 미끄러지고, 1이면 발을 디딜 때마다 멈춘다.")]
        [SerializeField] [Range(0f, 1f)] private float _stepSway = DokkaebiWanderPlan.StepSway;
        [Tooltip("쉬는 시간의 기준(초). 실제로는 이 값의 0.6~2.2배, 가끔 3~5배를 쉰다.")]
        [SerializeField] private float _idleSeconds = DokkaebiWanderPlan.RestSeconds;
        private HousingLayout _layout;
        private HousingWalker _walker;
        private ExhibitionSurface _surface;
        private Vector2Int _from;
        private Vector2Int _to;
        private float _progress;
        private float _idle;
        private ExhibitionBehaviorPolicy _policy;
        private bool _dragPaused;
        // 집어 든 동안 되풀이하는 버둥 소리(SoundManager.StartLoop). 없으면 0.
        private int _dragSound;
        private Animator[] _animators = Array.Empty<Animator>();
        private DokkaebiVisualView _view;
        private DokkaebiWanderPlan _plan;
        private readonly Vector2Int[] _order = new Vector2Int[4];
        // 마지막으로 걸은 방향. 쉬었다 다시 걸을 때도 그쪽으로 더 자주 간다.
        private Vector2Int _heading;
        // 이번 이어 걷기에서 지금 걷는 칸 다음에 더 걸을 칸 수.
        private int _stepsLeft;
        // 지금 걷는 칸이 이어 걷기의 첫 칸인지. 첫 칸은 천천히 출발하고, 더 걸을 칸이 없는 칸은 천천히 선다.
        private bool _firstStep;

        /// <summary>하우징 배치 인스턴스 ID. 등록 전이면 0.</summary>
        public int WalkerId => _walker?.Id ?? 0;

        /// <summary>이 도깨비가 깃든 유물의 relicId. 정령과 묶이지 않았으면 0.</summary>
        public int RelicId { get; private set; }

        public Vector2Int CurrentCell => _from;
        /// <summary>저장 기준 자리. 마지막으로 도착한 칸이며 걸어 다니면 따라 바뀝니다.</summary>
        public Vector2Int PlacementCell => _from;
        public Vector2Int TargetCell => _to;
        public int CompletedSteps { get; private set; }

        /// <summary>멈춰 있는지. 끌기나 상세 화면 가운데 하나라도 붙잡고 있으면 멈춘다. 걷던 자리에 그대로 서고 예약한 칸은 유지한다.</summary>
        public bool Paused => _dragPaused || Held;

        /// <summary>상세 화면이 붙잡고 있는지. 끌기의 정지와 따로 센다.</summary>
        public bool Held { get; private set; }

        /// <summary>리깅 그림이면 앞·뒤 그림을 다루는 표현. 더미 그림이면 null.</summary>
        public DokkaebiVisualView View => _view;

        /// <summary>이동에 사용할 하우징·표면을 지정하고 시작 셀을 예약합니다. 시작 셀이 첫 기준 자리입니다.</summary>
        /// <returns>기준 자리를 쓸 수 없으면(배치물·다른 도깨비와 겹침) false이며 아무것도 등록하지 않습니다.</returns>
        public bool Configure(HousingLayout layout, ExhibitionSurface surface, Vector2Int cell,
            ExhibitionBehaviorPolicy policy = null, int relicId = 0)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (!layout.TryAddWalker(cell, out var walker)) return false;
            _policy = policy;
            _layout = layout; _walker = walker; _surface = surface; _from = _to = cell;
            _plan = new DokkaebiWanderPlan(() => UnityEngine.Random.value);
            _heading = Vector2Int.zero; _stepsLeft = 0; _firstStep = false;
            // 함께 놓인 도깨비들이 같은 박자로 움직이지 않게 첫 쉼을 서로 다르게 한다.
            _idle = UnityEngine.Random.value * Mathf.Max(.1f, _idleSeconds);
            RelicId = relicId;
            _view = GetComponentInChildren<DokkaebiVisualView>(true);
            _animators = _view ? Array.Empty<Animator>() : GetComponentsInChildren<Animator>(true);
            transform.position = _surface.CellWorldPosition(cell);
            return true;
        }

        /// <summary>
        /// 끌기가 배회를 멈추거나 다시 시작합니다. 걷는 중에 멈추면 그 자리에 서고, 풀면 가던 칸으로 마저 걷습니다.
        /// 상세 화면이 붙잡고 있으면(<see cref="Held"/>) 여기서 풀어도 계속 멈춰 있습니다.
        /// </summary>
        public void SetPaused(bool paused)
        {
            bool picked = paused && !_dragPaused;
            _dragPaused = paused;
            if (Paused) SetWalking(false);
            // 끌기의 정지는 집어 든 동안이다. 그동안 버둥거리며 버둥 소리를 되풀이한다.
            if (_view) _view.SetDragged(paused);
            if (paused) StartDragSound();
            else StopDragSound();
            // 막 집어 들었으면 누를 때와 같은 도깨비 목소리를 한 번 낸다(도깨비마다 피치가 다르다).
            if (picked && isActiveAndEnabled)
                SoundManager.Play(SoundEffect.DokkaebiTap, pitchScale: DokkaebiDetailScreen.VoicePitch(RelicId));
        }

        /// <summary>
        /// 상세 화면이 도깨비를 붙잡거나 놓습니다. 걷는 중에 붙잡으면 그 자리에 바로 서고, 놓으면 가던 칸으로 마저 걷습니다.
        /// 끌기의 정지(<see cref="SetPaused"/>)와 사유가 달라, 한쪽을 풀어도 다른 쪽이 남아 있으면 걷지 않습니다.
        /// </summary>
        public void SetHeld(bool held)
        {
            Held = held;
            if (Paused) SetWalking(false);
            if (!_view) return;
            // 상세 화면은 도깨비를 확대해 말을 건네므로 얼굴이 보이게 돌려 세운다.
            if (held) _view.SetFacing(_view.Facing.TowardViewer());
            // 걷던 길이 남아 있으면 놓자마자 그 칸 쪽으로 다시 돌아선다. 다음 칸을 예약할 때까지 기다리면 남은 길을 엉뚱한 방향으로 걷는다.
            else if (_from != _to) FaceToward(_to);
        }

        /// <summary>반응 동작을 재생합니다. 애니메이터에 같은 이름의 트리거가 있을 때만 재생합니다.</summary>
        /// <param name="trigger">애니메이터 트리거 이름. 예: Positive, Struggle.</param>
        /// <returns>재생을 요청한 애니메이터가 하나라도 있으면 true. 그 동작이 없으면 false이며 아무것도 바꾸지 않습니다.</returns>
        public bool TryPlayReaction(string trigger)
        {
            if (string.IsNullOrEmpty(trigger)) return false;
            if (_view) return _view.TryTrigger(trigger);
            bool played = false;
            foreach (var animator in _animators)
            {
                if (!animator || !animator.isActiveAndEnabled || !animator.runtimeAnimatorController) continue;
                foreach (var parameter in animator.parameters)
                {
                    if (parameter.type != AnimatorControllerParameterType.Trigger || parameter.name != trigger) continue;
                    animator.SetTrigger(trigger);
                    played = true;
                    break;
                }
            }
            return played;
        }

        /// <summary>끌려가는 동안 손가락 위치에 그립니다. 논리 칸과 예약은 놓을 때까지 바꾸지 않습니다.</summary>
        public void SetDragPosition(Vector3 worldPosition) => transform.position = worldPosition;

        /// <summary>끌기를 취소했을 때 걷던 길 위의 원래 위치로 되돌립니다.</summary>
        public void RestorePathPosition()
        {
            if (_surface == null) return;
            transform.position = PathPosition();
        }

        // 걷는 길 위의 지금 자리. 이어 걷기의 첫 칸과 마지막 칸은 속도를 누그러뜨린다.
        private Vector3 PathPosition() => Vector3.Lerp(_surface.CellWorldPosition(_from), _surface.CellWorldPosition(_to),
            DokkaebiWanderPlan.Ease(_progress, _firstStep, _stepsLeft == 0));

        /// <summary>다른 칸으로 옮겨 세웁니다. 그 칸이 새 기준 자리가 되고 걷던 길 예약은 버립니다.</summary>
        /// <returns>옮길 수 없는 칸이면 false이며 자리와 예약을 바꾸지 않습니다.</returns>
        public bool TryMoveAnchor(Vector2Int cell)
        {
            if (_layout == null || !_layout.TryMoveWalker(_walker.Id, cell)) return false;
            _from = _to = cell; _progress = 0;
            // 옮겨 세웠으니 하던 이어 걷기와 가던 방향은 버린다.
            _stepsLeft = 0; _firstStep = false; _heading = Vector2Int.zero;
            // 놓자마자 걸어 나가지 않게 한 박자 쉰다.
            _idle = Mathf.Max(.1f, _idleSeconds);
            transform.position = _surface.CellWorldPosition(cell);
            SetWalking(false);
            return true;
        }

        /// <summary>
        /// 인접한 빈 셀을 예약해 걷기 애니메이션을 진행합니다. 다음 칸에 도착하면 그 칸이 기준 자리가 됩니다.
        /// 몇 칸을 이어 걷는 동안에는 칸마다 서지 않고, 길이 막히면 그 자리에서 쉽니다.
        /// </summary>
        private void Update()
        {
            if (_layout == null) return;
            // 멈췄거나 화면 정책이 배회를 끄면 걷던 자리에 서고 걷기 동작도 멈춘다.
            if (Paused || (_policy && !_policy.EnableAmbientMovement)) { SetWalking(false); return; }
            if (_from == _to)
            {
                _idle -= Time.deltaTime;
                if (_idle > 0) return;
                // 갈 곳이 없으면(사방이 막힘) 기준만큼 쉬고 다시 본다.
                _idle = Mathf.Max(.1f, _idleSeconds);
                if (TryReserveNext(true))
                {
                    _stepsLeft = _plan.NextStride() - 1;
                    _firstStep = true;
                    _progress = 0;
                }
            }
            if (_from != _to)
            {
                SetWalking(true);
                // 걷기 클립의 걸음에 맞춰 다리가 지나갈 때 빠르게, 디딜 때 느리게 간다. 걷기 동작을 모르면(더미 그림, 걷기로 넘어가기 전) 고르게 간다.
                float pace = _view && _view.TryGetWalkPhase(out float phase) ? DokkaebiWanderPlan.StepPace(phase, _stepSway) : 1f;
                float advanced = _progress + Time.deltaTime * pace / Mathf.Max(.1f, _secondsPerCell);
                _progress = Mathf.Min(1, advanced);
                transform.position = PathPosition();
                if (_progress >= 1)
                {
                    _from = _to;
                    _layout.TryReserveTraversal(_walker.Id, _from, _from);
                    CompletedSteps++;
                    // 더 걸을 칸이 남았으면 서지 않고 다음 칸으로 이어 간다. 되돌아가지는 않으며, 갈 곳이 없으면 여기서 쉰다.
                    if (_stepsLeft > 0 && TryReserveNext(false))
                    {
                        _stepsLeft--;
                        _firstStep = false;
                        // 이번 프레임에 남은 시간은 다음 칸에 쓴다. 칸을 넘어갈 때 멈칫하지 않는다.
                        _progress = Mathf.Clamp01(advanced - 1);
                        transform.position = PathPosition();
                        return;
                    }
                    _stepsLeft = 0; _firstStep = false;
                    _idle = _plan.NextRest(_idleSeconds);
                    SetWalking(false);
                }
            }
        }

        /// <summary>지금 칸의 이웃 가운데 하나를 골라 예약하고 그쪽으로 돌아선다. 가던 쪽을 더 자주 고른다.</summary>
        /// <param name="allowBack">되돌아가는 쪽도 볼지. 이어 걷는 중에는 보지 않는다.</param>
        /// <returns>예약한 칸이 없으면 false이며 아무것도 바꾸지 않는다.</returns>
        private bool TryReserveNext(bool allowBack)
        {
            int count = _plan.Order(_heading, allowBack, _order);
            for (int i = 0; i < count; i++)
            {
                Vector2Int next = _from + _order[i];
                if (!_layout.TryReserveTraversal(_walker.Id, _from, next)) continue;
                _to = next;
                _heading = _order[i];
                FaceToward(_to);
                return true;
            }
            return false;
        }

        /// <summary>지금 칸에서 그 칸으로 걸어갈 방향으로 돌아선다. 플랫폼 로컬 공간에서 재므로 확대·시차와 무관하다.</summary>
        private void FaceToward(Vector2Int cell)
        {
            if (!_view || _surface == null) return;
            var delta = _surface.transform.InverseTransformVector(_surface.CellWorldPosition(cell) - _surface.CellWorldPosition(_from));
            _view.SetFacing(DokkaebiFacing.FromStep(delta, _view.Facing));
        }

        private void SetWalking(bool walking)
        {
            if (_view) { _view.SetMoving(walking); return; }
            foreach (var animator in _animators)
                if (animator && animator.isActiveAndEnabled) animator.SetBool(IsMoving, walking);
        }

        private void StartDragSound()
        {
            if (_dragSound == 0 && isActiveAndEnabled) _dragSound = SoundManager.StartLoop(SoundEffect.DokkaebiDrag);
        }

        private void StopDragSound()
        {
            SoundManager.StopLoop(_dragSound);
            _dragSound = 0;
        }

        // 집어 든 채 꺼지면(탭 숨김 등) 소리를 멈추고, 다시 켜졌을 때 아직 들려 있으면 다시 낸다.
        private void OnEnable()
        {
            if (_dragPaused) StartDragSound();
        }

        private void OnDisable() => StopDragSound();

        /// <summary>NPC 종료 시 하우징에 남은 기준 자리와 이동 경로 예약을 해제합니다.</summary>
        private void OnDestroy()
        {
            StopDragSound();
            if (_layout != null && _walker != null) _layout.RemoveWalker(_walker.Id);
        }
    }
}
