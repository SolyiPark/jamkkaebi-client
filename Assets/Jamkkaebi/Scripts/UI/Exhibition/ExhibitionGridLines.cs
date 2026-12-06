using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Shell;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈 상판의 논리 격자(<see cref="ExhibitionGrid"/>, 7×7)를 흰 선으로 그린다.
    /// 놓을 칸을 고르거나(배치, 건물 이동) 도깨비를 끄는 동안과 배치 모드에서만 보이고, 평소와 입력이 잠긴 동안(상세 창·가챠·촬영 모드)에는 숨긴다.
    /// </summary>
    /// <remarks>
    /// 선은 상판(<see cref="ExhibitionSurface"/>)의 자식이라 상판의 시차·등장 위치를 그대로 따르고, 투명도도 상판 그림을 따른다.
    /// 정렬 순서는 상판 그림(5번, 100)보다 위, 놓인 배치물(<see cref="ExhibitionDepth"/>, 150 이상)과 앞쪽 장식(6번부터, 2000 이상)보다 아래다.
    /// </remarks>
    public sealed class ExhibitionGridLines : MonoBehaviour
    {
        /// <summary>선의 정렬 순서. 상판 그림과 배치물 사이다.</summary>
        public const int SortingOrder = 120;

        /// <summary>선 굵기(상판 로컬 단위). 원본 그림(1000 PPU)으로 10px이다.</summary>
        public const float LineWidth = .01f;

        /// <summary>선 색. 흰색이고 바닥 그림이 조금 비친다.</summary>
        public static readonly Color LineColor = new Color(1, 1, 1, .8f);

        private ExhibitionHousing _housing;
        private SpriteRenderer _floor;
        private Transform _lines;
        private Sprite _sprite;
        private readonly List<SpriteRenderer> _renderers = new List<SpriteRenderer>();
        private float _appliedAlpha = -1;

        /// <summary>지금 선이 보이는지.</summary>
        public bool IsVisible => _lines && _lines.gameObject.activeSelf;

        /// <summary>그린 선의 수. 격자가 a×b면 (a+1)+(b+1)개다.</summary>
        public int LineCount => _renderers.Count;

        /// <summary>
        /// 격자의 모든 선분을 상판 로컬 좌표로 돌려준다. U축을 따라 Size.x+1개, V축을 따라 Size.y+1개이며 바깥 테두리를 포함한다.
        /// 제외 셀이 있어도 선은 빼지 않는다. 격자가 유효하지 않으면 빈 목록이다.
        /// </summary>
        public static List<(Vector2 From, Vector2 To)> Segments(ExhibitionGrid grid)
        {
            var segments = new List<(Vector2 From, Vector2 To)>();
            if (!grid || !grid.IsValid) return segments;
            var size = grid.Size;
            for (int x = 0; x <= size.x; x++) segments.Add((grid.ToLocal(new Vector2(x, 0)), grid.ToLocal(new Vector2(x, size.y))));
            for (int y = 0; y <= size.y; y++) segments.Add((grid.ToLocal(new Vector2(0, y)), grid.ToLocal(new Vector2(size.x, y))));
            return segments;
        }

        /// <summary>
        /// 상판 아래에 선을 만들고 처음에는 숨긴다. 보일지는 매 프레임 하우징의 편집 상태로 정한다.
        /// </summary>
        /// <param name="housing">편집 상태를 읽을 홈 하우징. 상판과 격자도 여기서 얻는다.</param>
        /// <param name="material">선 그림 재질. 다른 배치물 그림과 같은 Sprite 재질을 쓴다.</param>
        /// <param name="layer">홈 카메라가 그리는 레이어.</param>
        public void Configure(ExhibitionHousing housing, Material material, int layer)
        {
            _housing = housing;
            var surface = housing ? housing.Surface : null;
            if (!surface) return;
            _floor = surface.GetComponent<SpriteRenderer>();
            _lines = new GameObject("Grid Lines").transform;
            _lines.SetParent(surface.transform, false);
            _sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f, 1);
            foreach (var (from, to) in Segments(surface.Grid))
            {
                var line = new GameObject("Grid Line", typeof(SpriteRenderer));
                line.transform.SetParent(_lines, false);
                var direction = to - from;
                line.transform.localPosition = (from + to) * .5f;
                line.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                // 양 끝을 굵기의 반씩 늘려 테두리 꼭짓점이 비지 않게 한다.
                line.transform.localScale = new Vector3(direction.magnitude + LineWidth, LineWidth, 1);
                var renderer = line.GetComponent<SpriteRenderer>();
                renderer.sprite = _sprite; renderer.sharedMaterial = material;
                renderer.color = LineColor; renderer.sortingOrder = SortingOrder;
                _renderers.Add(renderer);
            }
            MirrorSceneRoot.SetLayer(_lines, layer);
            _appliedAlpha = -1;
            _lines.gameObject.SetActive(false);
        }

        /// <summary>
        /// 편집할 수 있고(<see cref="ExhibitionHousing.CanEdit"/>) 놓을 칸을 고르는 중이거나 도깨비를 끄는 중일 때, 그리고 배치 모드가 켜져 있는 동안 선을 보인다.
        /// 보일 때는 상판 그림의 투명도를 곱해 등장 연출과 함께 옅어진다.
        /// </summary>
        public void Refresh()
        {
            if (!_lines) return;
            bool arranging = _housing && _housing.Arrange && _housing.Arrange.IsActive;
            bool show = _housing && (arranging || (_housing.CanEdit && (_housing.IsEditingCell || _housing.IsDraggingSpirit)));
            if (_lines.gameObject.activeSelf != show) _lines.gameObject.SetActive(show);
            if (!show) return;
            float alpha = LineColor.a * (_floor ? _floor.color.a : 1);
            if (Mathf.Approximately(alpha, _appliedAlpha)) return;
            _appliedAlpha = alpha;
            var color = LineColor; color.a = alpha;
            foreach (var renderer in _renderers) if (renderer) renderer.color = color;
        }

        // 하우징의 LateUpdate가 같은 프레임에 편집을 끝내도 길어야 한 프레임 늦게 숨는다.
        private void LateUpdate() => Refresh();

        private void OnDestroy()
        {
            // 에디터 테스트에서는 Destroy를 쓸 수 없다.
            if (_lines) Discard(_lines.gameObject);
            if (_sprite) Discard(_sprite);
        }

        private static void Discard(Object obj)
        {
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
