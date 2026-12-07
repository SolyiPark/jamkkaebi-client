using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 받침대에 올린 유물 그림. 내 홈(<see cref="ExhibitionHousing"/>)과 친구 방문 화면이 같은 모양으로 그린다.
    /// 원점은 칸의 한가운데이고 받침대가 그 위에 가운데 맞춰 앉는다.
    /// </summary>
    public static class ExhibitionRelicVisual
    {
        // 유물 그림 크기(한 칸 마름모 너비에 대한 비). 시안 HomeArrange.psd: 칸 185px에 받침대 너비 131px, 매병 71×121px.
        private const float PedestalWidth = .71f;
        private const float RelicMaxWidth = .6f;
        private const float RelicMaxHeight = .66f;
        // 칸 가운데에서 유물 밑단까지(칸 너비 비, 위로 +). 받침대 그림의 윗면 가운데가 그림 한가운데와 거의 같다.
        // 사용자가 준 배치 화면 시안(2026-12-06)에서 유물 밑단은 칸 가운데보다 칸 너비의 약 0.05 앞(화면 아래)에 놓인다.
        private const float RelicLift = -.05f;

        /// <summary>그림 묶음이 없어 임시 전시대(<see cref="ExhibitionDummyVisuals.ExhibitionStand"/>)로 그렸을 때의 터치 영역.</summary>
        public static readonly Rect StandTouchRect = new Rect(-.18f, 0, .36f, .42f);

        /// <summary>받침대와 유물 그림을 visual 아래에 그린다.</summary>
        /// <param name="art">그림 묶음. 없으면 그리지 않는다.</param>
        /// <param name="cellWidth">격자 한 칸 마름모의 가로 너비(visual의 부모 좌표). <see cref="CellWidth"/>로 잰다.</param>
        /// <param name="material">그림에 씌울 재질. 없으면 기본 재질이다.</param>
        /// <returns>그린 그림의 터치 영역(원점 기준). 그림 묶음이 없거나 받침대·유물 그림이 모두 없으면 null이며, 부르는 쪽이 임시 그림을 그린다.</returns>
        public static Rect? Build(Transform visual, ArrangeModeArt art, int relicId, float cellWidth, Material material)
        {
            Sprite pedestal = art ? art.Pedestal : null;
            Sprite picture = art ? art.Relic(relicId) : null;
            if (!pedestal && !picture) return null;
            float half = cellWidth * RelicMaxWidth / 2, bottom = 0, top = cellWidth * RelicLift;
            if (pedestal)
            {
                var size = AddSprite(visual, "Pedestal", pedestal, new Vector2(cellWidth * PedestalWidth, cellWidth * 4), 0, Vector2.zero, material);
                half = Mathf.Max(half, size.x / 2); bottom = -size.y / 2;
            }
            if (picture)
            {
                // 그림마다 상자를 채우는 정도가 달라 유물별 배율을 곱한다(ArrangeModeArt.RelicScale).
                var box = new Vector2(cellWidth * RelicMaxWidth, cellWidth * RelicMaxHeight) * art.RelicScale(relicId);
                var size = AddSprite(visual, "Relic", picture, box, 1, Vector2.zero, material);
                visual.Find("Relic").localPosition = new Vector3(0, cellWidth * RelicLift + size.y / 2, 0);
                top = cellWidth * RelicLift + size.y;
            }
            return new Rect(-half, bottom, half * 2, top - bottom);
        }

        /// <summary>격자 한 칸 마름모의 가로 너비. 배치물 그림의 좌표(space의 로컬)로 잰다.</summary>
        public static float CellWidth(ExhibitionSurface surface, Transform space)
        {
            var grid = surface.Grid;
            float min = float.MaxValue, max = float.MinValue;
            foreach (var corner in new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one })
            {
                float x = space.InverseTransformPoint(surface.transform.TransformPoint(grid.ToLocal(corner))).x;
                min = Mathf.Min(min, x); max = Mathf.Max(max, x);
            }
            return Mathf.Max(.01f, max - min);
        }

        /// <summary>그림을 상자(maxSize) 안에 비율을 지켜 넣는다. 가운데가 position에 온다.</summary>
        /// <returns>그린 크기.</returns>
        private static Vector2 AddSprite(Transform parent, string name, Sprite sprite, Vector2 maxSize, int order, Vector2 position,
            Material material)
        {
            var part = new GameObject(name, typeof(SpriteRenderer));
            part.transform.SetParent(parent, false);
            var renderer = part.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite; renderer.sortingOrder = order;
            if (material) renderer.sharedMaterial = material;
            Vector2 native = sprite.bounds.size;
            float scale = Mathf.Min(maxSize.x / Mathf.Max(.0001f, native.x), maxSize.y / Mathf.Max(.0001f, native.y));
            part.transform.localScale = new Vector3(scale, scale, 1);
            part.transform.localPosition = (Vector3)(position - (Vector2)sprite.bounds.center * scale);
            return native * scale;
        }
    }
}
