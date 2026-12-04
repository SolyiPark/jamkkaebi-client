using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 도깨비가 어떻게 돌아다닐지 고르는 규칙. 어느 쪽으로 몇 칸을 이어 걷고 얼마나 쉴지만 정한다.
    /// 칸을 쓸 수 있는지는 모른다. 예약과 점유는 <see cref="HousingLayout"/>이 가리고, 걷는 것은 <see cref="DokkaebiWanderer"/>가 한다.
    /// </summary>
    /// <remarks>
    /// 매번 네 방향 가운데 아무 쪽으로 한 칸 가고 똑같이 쉬면 제자리에서 떠는 것처럼 보인다.
    /// 가던 쪽으로 더 자주 가고, 몇 칸을 이어 걷고, 쉬는 길이를 달리해 걸어 다니는 것처럼 보이게 한다.
    /// </remarks>
    public sealed class DokkaebiWanderPlan
    {
        /// <summary>한 번에 이어 걷는 칸 수의 상한.</summary>
        public const int MaxStride = 3;

        private const float ForwardWeight = 3f;
        private const float SideWeight = 1.5f;
        private const float BackWeight = .5f;
        // 쉬는 길이는 기준의 0.6~2.2배. 가끔은 오래 머문다.
        private const float ShortestRest = .6f;
        private const float LongestRest = 2.2f;
        private const float LingerChance = .15f;
        private const float ShortestLinger = 3f;
        private const float LongestLinger = 5f;

        private static readonly Vector2Int[] Directions =
            { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

        private readonly Func<float> _random;
        private readonly float[] _weights = new float[4];

        /// <param name="random">0 이상 1 이하의 난수. 1이 나와도 받는다.</param>
        public DokkaebiWanderPlan(Func<float> random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        /// <summary>쉬는 길이의 상한(기준의 배수). 테스트와 문서가 기대는 값이다.</summary>
        public static float LongestRestFactor => LongestLinger;

        /// <summary>이번에 이어 걸을 칸 수. 1칸이 가장 흔하고 길수록 드물다.</summary>
        public int NextStride()
        {
            float roll = Roll();
            if (roll < .45f) return 1;
            return roll < .8f ? 2 : MaxStride;
        }

        /// <summary>다음에 쉴 시간(초).</summary>
        /// <param name="baseSeconds">기준 쉬는 시간.</param>
        public float NextRest(float baseSeconds)
        {
            bool linger = Roll() < LingerChance;
            float factor = linger
                ? Mathf.Lerp(ShortestLinger, LongestLinger, Roll())
                : Mathf.Lerp(ShortestRest, LongestRest, Roll());
            return Mathf.Max(.1f, baseSeconds) * factor;
        }

        /// <summary>
        /// 가 볼 방향을 시도할 차례대로 채운다. 가던 쪽이 가장 자주 앞에 오고 되돌아가는 쪽이 가장 드물다.
        /// </summary>
        /// <param name="heading">마지막으로 걸은 방향. 없으면 (0,0)이고 네 방향이 같은 확률이다.</param>
        /// <param name="allowBack">되돌아가는 쪽도 넣을지. 이어 걷는 중에는 넣지 않는다(왔다 갔다 하지 않게).</param>
        /// <param name="order">채울 배열. 길이는 4 이상.</param>
        /// <returns>채운 방향 수.</returns>
        public int Order(Vector2Int heading, bool allowBack, Vector2Int[] order)
        {
            if (order == null || order.Length < Directions.Length) throw new ArgumentException("길이가 4 이상이어야 합니다.", nameof(order));
            bool hasHeading = heading != Vector2Int.zero;
            float total = 0;
            for (int i = 0; i < Directions.Length; i++)
            {
                float weight = 1f;
                if (hasHeading)
                {
                    if (Directions[i] == heading) weight = ForwardWeight;
                    else if (Directions[i] == -heading) weight = allowBack ? BackWeight : 0f;
                    else weight = SideWeight;
                }
                _weights[i] = weight;
                total += weight;
            }

            int count = 0;
            while (total > 0f)
            {
                // 가중치대로 하나를 뽑고 빼기를 되풀이한다.
                float pick = Roll() * total;
                int chosen = -1;
                for (int i = 0; i < Directions.Length; i++)
                {
                    if (_weights[i] <= 0f) continue;
                    chosen = i;
                    if (pick < _weights[i]) break;
                    pick -= _weights[i];
                }
                if (chosen < 0) break;
                order[count++] = Directions[chosen];
                total -= _weights[chosen];
                _weights[chosen] = 0f;
                // 부동소수 오차로 남은 값이 0 근처에서 맴돌지 않게, 남은 가중치를 다시 센다.
                total = 0f;
                for (int i = 0; i < Directions.Length; i++) total += _weights[i];
            }
            return count;
        }

        /// <summary>
        /// 한 칸을 걷는 동안의 진행(0~1)을 자리의 진행으로 바꾼다. 이어 걷기의 첫 칸은 천천히 출발하고 마지막 칸은 천천히 선다.
        /// </summary>
        public static float Ease(float progress, bool easeIn, bool easeOut)
        {
            float t = Mathf.Clamp01(progress);
            if (easeIn && easeOut) return t * t * (3f - 2f * t);
            if (easeIn) return t * t * (2f - t) ;
            if (easeOut) return 1f - (1f - t) * (1f - t) * (1f + t);
            return t;
        }

        // 1이 나오면 배열 끝을 넘지 않게 1 바로 아래로 누른다.
        private float Roll() => Mathf.Clamp(_random(), 0f, .999999f);
    }
}
