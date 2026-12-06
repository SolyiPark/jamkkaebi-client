using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈 도깨비의 선명도 모습. 작업대 정령 카드의 도깨비 그림과 같은 규칙이다:
    /// 선명은 그대로, 흐려짐은 조금 투명하게, 재봉인은 조금 투명한 흑백.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>리깅 도깨비는 여러 파츠 그림이라 파츠마다 반투명하게 그리면 겹친 곳이 비친다. 흐릴 때는 모든 파츠에 선명도 셰이더
    /// (Jamkkaebi/Sprite/Clarity)의 이 도깨비 전용 재질을 씌우고, 파츠의 정렬 순서를 뒤집어 앞 파츠부터 그리게 한다.
    /// 셰이더가 스텐실로 한 픽셀에 한 파츠만 그려 도깨비 전체가 한 장의 그림처럼 흐려진다.</item>
    /// <item>선명으로 돌아오면 원래 재질과 정렬 순서로 되돌린다.</item>
    /// <item>도깨비 그림(앞·뒤 프리팹)을 다 만든 뒤 붙인다. 셰이더가 없으면 아무것도 바꾸지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class DokkaebiClarityLook : MonoBehaviour
    {
        /// <summary>흐려짐·재봉인의 불투명도. 작업대 정령 카드의 도깨비 그림과 같다.</summary>
        public const float DimmedAlpha = .6f;

        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int SaturationId = Shader.PropertyToID("_Saturation");
        private static readonly int StencilRefId = Shader.PropertyToID("_StencilRef");

        private readonly Dictionary<SpriteRenderer, Material> _originals = new Dictionary<SpriteRenderer, Material>();
        private Material _material;

        /// <summary>지금 보이는 선명도.</summary>
        public Clarity Clarity { get; private set; } = Clarity.Clear;

        /// <summary>흐리게 그리는 중이면 파츠에 씌운 재질. 선명이거나 셰이더가 없으면 null.</summary>
        public Material Material => Dimmed ? _material : null;

        /// <summary>선명도 셰이더로 흐리게 그리는 중인지.</summary>
        public bool Dimmed => _originals.Count > 0;

        /// <summary>스텐실 슬롯 수. 스텐실의 위 4비트(0이 아닌 값)만 쓴다.</summary>
        public const int StencilSlots = 15;

        /// <summary>
        /// 슬롯(0~14)의 스텐실 값(16의 배수, 16~240). 겹친 두 도깨비가 같은 값이면 서로 가리므로,
        /// 하우징이 지금 서 있는 도깨비마다 다른 슬롯을 나눠 준다(<see cref="StencilSlots"/>마리까지).
        /// </summary>
        public static int StencilFor(int slot) => 16 * ((Mathf.Abs(slot) % StencilSlots) + 1);

        /// <summary>
        /// 쓰지 않는 가장 작은 슬롯. 모두 쓰고 있으면 겹칠 수밖에 없어 가장 적게 쓰인 슬롯을 준다.
        /// </summary>
        /// <param name="used">지금 다른 도깨비가 쓰고 있는 슬롯들.</param>
        public static int FreeSlot(IEnumerable<int> used)
        {
            var counts = new int[StencilSlots];
            foreach (int slot in used)
                if (slot >= 0 && slot < StencilSlots) counts[slot]++;
            int best = 0;
            for (int slot = 0; slot < StencilSlots; slot++)
            {
                if (counts[slot] == 0) return slot;
                if (counts[slot] < counts[best]) best = slot;
            }
            return best;
        }

        /// <summary>선명도에 맞춰 그린다.</summary>
        /// <param name="shader">선명도 셰이더. 없으면 선명으로 되돌리기만 한다.</param>
        /// <param name="stencilRef"><see cref="StencilFor"/>의 값. 하우징이 도깨비마다 다른 슬롯으로 준다.</param>
        public void Apply(Clarity clarity, Shader shader, int stencilRef)
        {
            Clarity = clarity;
            if (clarity == Clarity.Clear || !shader)
            {
                Restore();
                return;
            }
            if (!_material || _material.shader != shader)
            {
                DestroyMaterial();
                _material = new Material(shader) { name = "Dokkaebi Clarity " + name, hideFlags = HideFlags.DontSave };
            }
            _material.SetFloat(AlphaId, DimmedAlpha);
            _material.SetFloat(SaturationId, clarity == Clarity.Resealed ? 0 : 1);
            _material.SetFloat(StencilRefId, stencilRef);
            foreach (var part in GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (!_originals.ContainsKey(part))
                {
                    _originals.Add(part, part.sharedMaterial);
                    // 앞 파츠부터 그려야 스텐실이 뒤 파츠를 가린다. 도깨비마다 정렬 묶음(ExhibitionDepth)이 있어 다른 물건과의 앞뒤는 그대로다.
                    part.sortingOrder = -part.sortingOrder;
                }
                part.sharedMaterial = _material;
            }
        }

        private void Restore()
        {
            foreach (var pair in _originals)
            {
                if (!pair.Key) continue;
                pair.Key.sharedMaterial = pair.Value;
                pair.Key.sortingOrder = -pair.Key.sortingOrder;
            }
            _originals.Clear();
        }

        private void DestroyMaterial()
        {
            if (!_material) return;
            if (Application.isPlaying) Destroy(_material);
            else DestroyImmediate(_material);
            _material = null;
        }

        private void OnDestroy() => DestroyMaterial();
    }
}
