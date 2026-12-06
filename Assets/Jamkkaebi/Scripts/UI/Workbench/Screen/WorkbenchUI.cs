using System;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>작업대 화면의 색과 UI 생성 도우미. 시안(흑백 와이어프레임)의 색을 따른다.</summary>
    public static class WorkbenchUI
    {
        public static readonly Color Backdrop = new Color32(230, 227, 224, 255); // 상단 배경
        public static readonly Color Panel = Color.white;                      // 하단·상세 패널
        public static readonly Color Ink = new Color32(20, 20, 20, 255);
        public static readonly Color Muted = new Color32(110, 110, 110, 255);
        public static readonly Color Card = new Color32(217, 217, 217, 255);
        public static readonly Color Silhouette = Color.black;
        public static readonly Color FormTone = new Color32(70, 70, 70, 255);   // 봉인 해제 후 흑백 형태
        public static readonly Color NamedTone = new Color32(120, 96, 70, 255); // 기억 회복 후 풀컬러 자리
        public static readonly Color Faded = new Color32(255, 214, 120, 255);
        public static readonly Color Resealed = new Color32(255, 160, 160, 255);
        public static readonly Color Clear = new Color32(170, 220, 190, 255);

        private static Sprite _pill;

        /// <summary>
        /// 양 끝이 둥근 알약 모양(9-slice, 반지름 31). 칩·안내 상자의 바탕으로 쓴다. 처음 쓸 때 한 번 만들어 계속 쓴다.
        /// 높이가 62보다 낮으면 Image가 모서리를 줄여 완전한 알약이 된다.
        /// </summary>
        public static Sprite PillSprite
        {
            get
            {
                if (_pill) return _pill;
                const int size = 64;
                const float radius = size / 2f;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Workbench Pill", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + .5f - radius, dy = y + .5f - radius;
                    // 가장자리 한 픽셀을 부드럽게 깎는다.
                    float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + .5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _pill = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0,
                    SpriteMeshType.FullRect, new Vector4(31, 31, 31, 31));
                _pill.name = "Workbench Pill";
                _pill.hideFlags = HideFlags.HideAndDontSave;
                return _pill;
            }
        }

        /// <summary>부모의 한 점(anchor)에 pivot을 맞춰 크기와 위치를 정한 사각형.</summary>
        public static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>
        /// 사각형의 자리와 크기는 그대로 두고 pivot만 바꾼다. 비율을 지키는 그림(preserveAspect)은 남는 여백 없이 pivot 쪽에 붙으므로,
        /// 그림을 가운데나 아래 가운데에 놓을 때 쓴다.
        /// </summary>
        public static void MovePivot(RectTransform rect, Vector2 pivot)
        {
            Vector2 shift = Vector2.Scale(pivot - rect.pivot, rect.rect.size);
            rect.pivot = pivot;
            rect.anchoredPosition += shift;
        }

        public static Image Box(string name, Transform parent, Color color, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            Image image = UIFactory.Image(name, parent, color, Vector2.zero, Vector2.zero);
            Place(image.rectTransform, anchor, pivot, position, size);
            return image;
        }

        /// <summary>부모를 꽉 채우는 글자(여백 padding).</summary>
        public static Text Fill(string name, Transform parent, Font font, string text, int size, Color color,
            TextAnchor alignment = TextAnchor.MiddleCenter, float padding = 8)
        {
            return UIFactory.Label(name, parent, font, text, size, color, Vector2.zero, Vector2.one,
                new Vector2(padding, padding), new Vector2(-padding, -padding), alignment);
        }

        public static Text Label(string name, Transform parent, Font font, string text, int size, Color color,
            Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 boxSize, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            Text label = UIFactory.Label(name, parent, font, text, size, color, Vector2.zero, Vector2.zero,
                default, default, alignment);
            Place(label.rectTransform, anchor, pivot, position, boxSize);
            return label;
        }

        /// <summary>배경 상자에 Button을 붙인다. 글자는 호출 측이 자식으로 넣는다.</summary>
        public static Button Button(Image background, Action click)
        {
            background.raycastTarget = true;
            Button button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(() => click());
            ColorBlock colors = button.colors;
            colors.pressedColor = new Color(.8f, .8f, .8f);
            colors.disabledColor = new Color(.85f, .85f, .85f, .6f);
            button.colors = colors;
            return button;
        }

        /// <summary>
        /// 오브젝트를 비활성화하고 부모에서 떼어 낸 뒤 파괴한다. 같은 프레임에 다시 그려도 겹쳐 보이지 않고,
        /// 프레임이 끝날 때까지 남아 있는 옛 오브젝트가 부모 아래에서 찾히지도 않는다.
        /// </summary>
        public static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                // EditMode 테스트에서는 Destroy를 쓸 수 없다.
                if (Application.isPlaying)
                {
                    // Destroy는 프레임 끝에 지운다. 그 사이 GetComponentsInChildren 등에 옛 화면이 걸리지 않게 먼저 떼어 낸다.
                    child.transform.SetParent(null, false);
                    UnityEngine.Object.Destroy(child);
                }
                else UnityEngine.Object.DestroyImmediate(child);
            }
        }
    }
}
