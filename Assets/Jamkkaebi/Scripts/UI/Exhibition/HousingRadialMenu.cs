using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    public sealed class HousingRadialMenu : MonoBehaviour
    {
        private Camera _camera;
        private RectTransform _canvas;
        private RectTransform _menu;
        private readonly Image[] _buttons = new Image[3];
        private Text _feedback;
        private Vector2 _press;
        public bool IsVisible => _menu && _menu.gameObject.activeSelf;
        /// <summary>회전 버튼을 보이는 메뉴인지. 걷는 객체(도깨비)는 회전이 없어 이동·회수만 보인다.</summary>
        public bool AllowsRotate { get; private set; } = true;
        public int VisibleActionCount => IsVisible ? (AllowsRotate ? 3 : 2) : 0;
        // 이동·회수·회전 순서(HousingAction). 빈 바닥의 배치·취소 메뉴는 2026-12-06에 없앴다.
        private static readonly Vector2[] Offsets = { new Vector2(0, 105), new Vector2(-95, -55), new Vector2(95, -55) };

        public void Configure(RectTransform canvas, Camera camera, Font font)
        {
            _canvas = canvas; _camera = camera;
            _menu = UIFactory.Rect("Hold Menu", canvas, Vector2.one * .5f, Vector2.one * .5f);
            _menu.sizeDelta = Vector2.zero;
            var labels = new[] { "이동", "회수", "회전" };
            for (int i = 0; i < labels.Length; i++)
            {
                var image = UIFactory.Image(labels[i], _menu, new Color(.25f, .35f, .26f),
                    Vector2.one * .5f, Vector2.one * .5f);
                var rect = image.rectTransform;
                rect.sizeDelta = new Vector2(86, 58); rect.anchoredPosition = Offsets[i];
                // These are swipe targets, not independent pointer receivers.
                var button = image.gameObject.AddComponent<Button>();
                button.targetGraphic = image; button.navigation = new Navigation { mode = Navigation.Mode.None };
                UIFactory.Label("Label", rect, font, labels[i], 26, Color.white, Vector2.zero, Vector2.one);
                _buttons[i] = image;
            }
            _feedback = UIFactory.Label("Feedback", _menu, font, "", 20, new Color(.2f, .24f, .2f),
                Vector2.one * .5f, Vector2.one * .5f);
            _feedback.rectTransform.sizeDelta = new Vector2(340, 52);
            _feedback.rectTransform.anchoredPosition = new Vector2(0, -118);
            Hide();
        }

        private Vector2 LocalPoint(Vector2 texturePoint)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, texturePoint, _camera, out var point);
            return point;
        }

        /// <summary>놓인 물건·도깨비를 길게 누른 자리에 이동·회수·회전 메뉴를 띄운다.</summary>
        /// <param name="allowRotate">false면 회전 버튼을 숨긴다(도깨비).</param>
        public void Show(Vector2 texturePoint, bool allowRotate = true)
        {
            AllowsRotate = allowRotate;
            _press = LocalPoint(texturePoint);
            var bounds = _canvas.rect;
            // Keep all three targets visible near platform edges.
            _menu.anchoredPosition = new Vector2(Mathf.Clamp(_press.x, bounds.xMin + 175, bounds.xMax - 175),
                Mathf.Clamp(_press.y, bounds.yMin + 150, bounds.yMax - 145));
            for (int i = 0; i < _buttons.Length; i++)
            {
                _buttons[i].gameObject.SetActive(allowRotate || i != (int)HousingAction.Rotate);
                _buttons[i].color = new Color(.25f, .35f, .26f);
            }
            _menu.SetAsLastSibling();
            _menu.gameObject.SetActive(true);
        }

        public bool TryChoose(Vector2 texturePoint, out HousingAction action)
        {
            action = default;
            var delta = LocalPoint(texturePoint) - _press;
            if (!IsVisible || delta.magnitude < 65) return false;
            float bestDot = .92f;
            int best = -1;
            for (int i = 0; i < Offsets.Length; i++)
            {
                if (!_buttons[i].gameObject.activeSelf) continue;
                var direction = _menu.anchoredPosition + Offsets[i] - _press;
                float dot = Vector2.Dot(delta.normalized, direction.normalized);
                if (dot <= bestDot) continue;
                bestDot = dot; best = i;
            }
            if (best < 0) return false;
            action = (HousingAction)best;
            _buttons[best].color = new Color(.75f, .49f, .19f);
            return true;
        }

        public Vector3 ActionWorldPosition(HousingAction action) => _buttons[(int)action].transform.position;
        public void SetMessage(string message) => _feedback.text = message;
        public void Hide() { if (_menu) _menu.gameObject.SetActive(false); }
    }
}
