using System;
using Jamkkaebi.Scripts.UI.Friends;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 리깅 도깨비의 앞·뒤 그림과 애니메이터를 다룬다. 홈과 친구 방문이 함께 쓴다.
    /// </summary>
    /// <remarks>
    /// 이 오브젝트는 바닥 접점(부모 위치)을 원점으로 두고, 좌우 뒤집기는 이 오브젝트의 배율로 한다.
    /// 카탈로그의 바닥 접점이 몸통 중심을 원점에 맞추므로 뒤집어도 몸통이 칸 가운데에 남는다.
    /// 위치·정렬·터치 영역은 부모가 맡는다.
    /// </remarks>
    public sealed class DokkaebiVisualView : MonoBehaviour
    {
        private static readonly int IsMovingId = Animator.StringToHash("IsMoving");
        private static readonly int IsDraggedId = Animator.StringToHash("IsDragged");
        private static readonly int WalkStateId = Animator.StringToHash("Walk");

        private GameObject _front;
        private GameObject _back;
        private Animator _frontAnimator;
        private Animator _backAnimator;
        private bool _moving;
        private bool _dragged;

        /// <summary>지금 바라보는 방향. 뒷모습 그림이 없으면 Back이어도 앞모습을 그린다.</summary>
        public DokkaebiFacing Facing { get; private set; } = DokkaebiFacing.Default;

        /// <summary>지금 그리는 그림이 뒷모습인지.</summary>
        public bool ShowingBack => _back && _back.activeSelf;

        /// <summary>카탈로그 정의의 앞·뒤 프리팹을 이 오브젝트 아래에 만든다. 뒷모습은 꺼 둔다.</summary>
        /// <param name="material">모든 SpriteRenderer에 씌울 재질. null이면 프리팹의 재질을 그대로 쓴다.</param>
        /// <exception cref="ArgumentNullException">definition이 null인 경우.</exception>
        /// <exception cref="ArgumentException">앞모습 프리팹이 없는 경우.</exception>
        /// <exception cref="InvalidOperationException">이미 만든 경우.</exception>
        public void Build(ExhibitionVisualDefinition definition, Material material)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (!definition.Prefab) throw new ArgumentException($"전시 표현 {definition.Id}에 앞모습 프리팹이 없습니다.", nameof(definition));
            if (_front) throw new InvalidOperationException("도깨비 그림은 한 번만 만듭니다.");

            _front = Spawn(definition.Prefab, definition, material);
            _frontAnimator = _front.GetComponentInChildren<Animator>(true);
            if (definition.BackPrefab)
            {
                _back = Spawn(definition.BackPrefab, definition, material);
                _backAnimator = _back.GetComponentInChildren<Animator>(true);
                _back.SetActive(false);
            }
            Apply();
        }

        /// <summary>바라보는 방향을 바꾼다. 앞·뒤가 바뀌면 새로 켠 애니메이터에 걷기·끌림 상태를 다시 넣는다.</summary>
        public void SetFacing(DokkaebiFacing facing)
        {
            if (Facing.Equals(facing)) return;
            Facing = facing;
            Apply();
        }

        /// <summary>걷는 중인지. 애니메이터의 IsMoving.</summary>
        public void SetMoving(bool moving)
        {
            _moving = moving;
            var animator = ActiveAnimator;
            if (Usable(animator)) animator.SetBool(IsMovingId, moving);
        }

        /// <summary>집어 들린 중인지. 애니메이터의 IsDragged이며 켜져 있는 동안 버둥거린다.</summary>
        public void SetDragged(bool dragged)
        {
            _dragged = dragged;
            var animator = ActiveAnimator;
            if (Usable(animator)) animator.SetBool(IsDraggedId, dragged);
        }

        /// <summary>지금 그리는 그림의 애니메이터에 그 트리거가 있으면 당긴다.</summary>
        /// <returns>당겼으면 true. 애니메이터가 없거나 꺼졌거나 그 이름의 트리거가 없으면 false.</returns>
        public bool TryTrigger(string trigger)
        {
            if (string.IsNullOrEmpty(trigger)) return false;
            var animator = ActiveAnimator;
            if (!Usable(animator)) return false;
            foreach (var parameter in animator.parameters)
            {
                if (parameter.type != AnimatorControllerParameterType.Trigger || parameter.name != trigger) continue;
                animator.SetTrigger(trigger);
                return true;
            }
            return false;
        }

        /// <summary>
        /// 지금 그리는 그림의 걷기 동작(Base Layer의 Walk)이 한 주기 중 어디쯤인지(0~1). 걷기로 넘어가는 중이면 넘어갈 쪽의 위상이다.
        /// 앞·뒤를 바꾸면 새로 켠 애니메이터가 걷기를 처음부터 재생하므로, 이동 빠르기를 걸음에 맞출 때 이 값을 따른다.
        /// </summary>
        /// <returns>걷기 중이 아니면(서 있음, 버둥, 반응 동작, 걷기에서 빠져나가는 중) false.</returns>
        public bool TryGetWalkPhase(out float phase)
        {
            phase = 0;
            var animator = ActiveAnimator;
            if (!Usable(animator) || !animator.isInitialized || animator.layerCount == 0) return false;
            AnimatorStateInfo state = animator.IsInTransition(0)
                ? animator.GetNextAnimatorStateInfo(0)
                : animator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash != WalkStateId) return false;
            phase = state.normalizedTime - Mathf.Floor(state.normalizedTime);
            return true;
        }

        private Animator ActiveAnimator => ShowingBack ? _backAnimator : _frontAnimator;

        private static bool Usable(Animator animator) =>
            animator && animator.isActiveAndEnabled && animator.runtimeAnimatorController;

        private GameObject Spawn(GameObject prefab, ExhibitionVisualDefinition definition, Material material)
        {
            var instance = Instantiate(prefab, transform, false);
            instance.transform.localPosition = definition.FootOffset;
            instance.transform.localScale = definition.Scale;
            if (material)
                foreach (var renderer in instance.GetComponentsInChildren<SpriteRenderer>(true)) renderer.sharedMaterial = material;
            // 날개·구름·꼬리·귀·솔 장식은 Additive 레이어가 기본 자세에 변화량만 더한다. 애니메이터는 다시 켜질 때 그 순간의 자세를
            // 기본 자세로 잡으므로, 움직이던 중에 꺼지면(앞·뒤 전환, 화면 가림) 그만큼 밀린 자세가 기본이 되어 전환할 때마다 쌓인다.
            // 꺼질 때 처음 기본 자세를 되돌려 두면 다시 켜도 제자리에서 시작한다.
            foreach (var animator in instance.GetComponentsInChildren<Animator>(true)) animator.writeDefaultValuesOnDisable = true;
            return instance;
        }

        private void Apply()
        {
            if (!_front) return;
            bool showBack = Facing.Back && _back;
            // 켜기 전에 끄는 쪽을 먼저 꺼, 한 프레임이라도 두 그림이 겹치지 않게 한다.
            if (showBack) { _front.SetActive(false); _back.SetActive(true); }
            else { if (_back) _back.SetActive(false); _front.SetActive(true); }

            var scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * (Facing.Flip ? -1 : 1);
            transform.localScale = scale;

            // 다시 켠 애니메이터는 처음 상태(Idle)에서 시작하므로 지금 상태를 다시 넣는다.
            SetMoving(_moving);
            SetDragged(_dragged);
        }
    }
}
