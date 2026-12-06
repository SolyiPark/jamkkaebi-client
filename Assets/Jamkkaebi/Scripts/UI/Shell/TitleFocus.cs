using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Exhibition;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 타이틀 화면이 도깨비 모양 구멍으로 비출 대상을 고르고, 그 대상이 구멍 안에 서도록 카메라 배율과 기준점을 계산한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>돌아다니는 도깨비가 있으면 그중 하나, 없으면 놓인 유물·건물 가운데 하나를 고른다. 아무것도 없으면 고르지 않는다.</item>
    /// <item>도깨비는 바닥 접점이 위치다. 유물·건물은 그림의 아래 끝이 위치와 다를 수 있어 그 차이를 기준점에 더한다.</item>
    /// </list>
    /// </remarks>
    public static class TitleFocus
    {
        /// <summary>구멍 높이 가운데 대상의 몸이 차지할 비율.</summary>
        public const float BodyShareOfHole = .62f;

        /// <summary>구멍의 아래 끝에서 대상의 발까지 띄울 거리(구멍 높이에 대한 비율). 구멍 아래가 둥글어 발이 가리지 않게 올린다.</summary>
        public const float FeetAboveHoleBottom = .08f;

        /// <summary>포커스 배율의 범위. 도깨비 상세 화면과 같다.</summary>
        public const float MinimumZoom = 1.5f;
        public const float MaximumZoom = 8f;

        /// <summary>비출 대상. 카메라가 따라갈 Transform과, 그 위치에서 그림 아래 끝·위 끝까지의 거리.</summary>
        public readonly struct Target
        {
            public Target(Transform transform, float height, float bottomBelowPivot)
            {
                Transform = transform;
                Height = height;
                BottomBelowPivot = bottomBelowPivot;
            }

            /// <summary>카메라가 따라갈 대상.</summary>
            public Transform Transform { get; }

            /// <summary>그림 아래 끝에서 위 끝까지의 월드 길이.</summary>
            public float Height { get; }

            /// <summary>대상 위치에서 그림 아래 끝까지 내려간 월드 거리. 도깨비는 0이다.</summary>
            public float BottomBelowPivot { get; }

            public bool IsValid => Transform;
        }

        /// <summary>
        /// 비출 대상을 고른다. 도깨비를 먼저 보고, 없으면 유물과 건물을 함께 본다. 고를 것이 없으면 <see cref="Target.IsValid"/>가 false다.
        /// </summary>
        /// <param name="pick">0 이상 count 미만의 수를 하나 고르는 함수. 비우면 UnityEngine.Random을 쓴다. 테스트가 결과를 정할 때 넣는다.</param>
        public static Target Choose(ExhibitionHousing housing, Func<int, int> pick = null)
        {
            if (!housing) return default;
            pick ??= count => UnityEngine.Random.Range(0, count);

            var wanderers = new List<DokkaebiWanderer>();
            foreach (DokkaebiWanderer wanderer in housing.Wanderers)
                if (wanderer && wanderer.gameObject.activeInHierarchy) wanderers.Add(wanderer);
            if (wanderers.Count > 0)
            {
                DokkaebiWanderer chosen = wanderers[Clamp(pick(wanderers.Count), wanderers.Count)];
                return new Target(chosen.transform, DokkaebiDetailScreen.BodyHeight(chosen), 0);
            }

            var placed = new List<Component>();
            foreach (ExhibitionRelic relic in housing.Relics)
                if (relic && relic.gameObject.activeInHierarchy) placed.Add(relic);
            foreach (ExhibitionBuilding building in housing.Buildings)
                if (building && building.gameObject.activeInHierarchy) placed.Add(building);
            while (placed.Count > 0)
            {
                int index = Clamp(pick(placed.Count), placed.Count);
                Component chosen = placed[index];
                if (TryBounds(chosen.transform, out Bounds bounds))
                    return new Target(chosen.transform, bounds.size.y, chosen.transform.position.y - bounds.min.y);
                // 그림이 없는 것은 비추지 않는다.
                placed.RemoveAt(index);
            }
            return default;
        }

        /// <summary>대상 아래 그려진 그림 전부를 감싸는 상자. 그림이 하나도 없으면 false.</summary>
        public static bool TryBounds(Transform target, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (SpriteRenderer renderer in target.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!renderer.enabled || !renderer.sprite) continue;
                if (!found) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                found = true;
            }
            return found && bounds.size.y > .01f;
        }

        /// <summary>
        /// 대상이 구멍 안에 서도록 하는 포커스 배율과 기준점(대상 위치가 놓일 카메라 화면의 비율 위치)을 계산한다.
        /// </summary>
        /// <param name="target">비출 대상.</param>
        /// <param name="aspect">홈 카메라 화면의 비율(너비 ÷ 높이).</param>
        /// <param name="holeCenterX">구멍 가운데의 가로 위치(카메라 화면 비율, 왼쪽 0).</param>
        /// <param name="holeBottom">구멍 아래 끝의 세로 위치(카메라 화면 비율, 아래 0).</param>
        /// <param name="holeHeight">구멍의 높이(카메라 화면 높이에 대한 비율).</param>
        /// <param name="zoom">포커스 배율.</param>
        /// <param name="anchor">대상 위치가 놓일 카메라 화면의 비율 위치.</param>
        public static void Frame(Target target, float aspect, float holeCenterX, float holeBottom, float holeHeight,
            out float zoom, out Vector2 anchor)
        {
            float height = target.Height > .01f ? target.Height : .45f;
            zoom = Mathf.Clamp(ExhibitionCameraController.ZoomToFit(aspect, height, Mathf.Max(.01f, holeHeight * BodyShareOfHole)),
                MinimumZoom, MaximumZoom);
            // 카메라 화면 높이는 카메라 크기의 두 배다. 위치에서 그림 아래 끝까지의 거리를 화면 비율로 바꿔, 아래 끝이 발 자리에 오게 한다.
            float worldScreenHeight = 2 * ExhibitionCameraController.CalculateFocusOrthographicSize(aspect, zoom);
            float feet = holeBottom + holeHeight * FeetAboveHoleBottom;
            anchor = new Vector2(holeCenterX, feet + target.BottomBelowPivot / worldScreenHeight);
        }

        private static int Clamp(int index, int count) => Mathf.Clamp(index, 0, count - 1);
    }
}
