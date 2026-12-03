using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 로딩 화면과 로그인 화면이 함께 쓰는 바탕: 오버레이 캔버스, 전시관 배경 그림, 어둡게 덮는 층, 제목.
    /// 두 화면의 그림과 배치가 한 벌로 움직이게 한곳에서 짓는다.
    /// </summary>
    /// <remarks>임시 화면이다. 그림·문구는 화면 기획이 정해지면 여기서 함께 바꾼다.</remarks>
    public static class LoadingBackdrop
    {
        /// <summary>게임 제목.</summary>
        public const string Title = "잠깨비";

        private static readonly Color Dim = new Color(0.05f, 0.07f, 0.12f, 0.45f);

        /// <summary>
        /// 홈이 배경 그림에 주는 불투명도. 9번과 10번은 화면 앞을 덮는 옅은 층이라 홈에서도 거의 투명하다.
        /// 값은 <c>ExhibitionArtworkSetup</c>과 같게 둔다.
        /// </summary>
        /// <param name="number">배경 그림 번호. 1부터.</param>
        public static float LayerOpacity(int number)
        {
            switch (number)
            {
                case 10: return 0.075f;
                case 9: return 0.22f;
                default: return 1f;
            }
        }

        /// <summary>캔버스와 배경, 어둡게 덮는 층, 제목을 짓는다.</summary>
        /// <param name="parent">캔버스를 붙일 곳.</param>
        /// <param name="canvasName">캔버스 오브젝트의 이름.</param>
        /// <param name="layers">전시관 배경 그림. 뒤에서 앞 순서다. 빈 칸은 건너뛴다.</param>
        /// <param name="font">제목의 글꼴.</param>
        /// <param name="layerCount">화면에 올린 배경 그림 수.</param>
        /// <returns>캔버스의 Transform. 화면마다의 내용을 이 아래에 붙인다.</returns>
        public static Transform Build(Transform parent, string canvasName, Sprite[] layers, Font font, out int layerCount)
        {
            var canvasObject = new GameObject(canvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            Transform root = canvasObject.transform;

            // 배경: 전시관의 그림을 뒤에서 앞 순서로 겹친다. 화면 비율이 그림과 달라도 빈 곳이 없게 화면을 덮는다.
            layerCount = 0;
            if (layers != null)
            {
                for (int i = 0; i < layers.Length; i++)
                {
                    Sprite sprite = layers[i];
                    if (!sprite) continue;
                    Image layer = Fill("Background " + (i + 1).ToString("00"), root, new Color(1f, 1f, 1f, LayerOpacity(i + 1)));
                    layer.sprite = sprite;
                    layer.preserveAspect = false;
                    var fitter = layer.gameObject.AddComponent<AspectRatioFitter>();
                    fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
                    layerCount++;
                }
            }

            // 글자가 배경에 묻히지 않게 전체를 살짝 어둡게 한다.
            Fill("Dim", root, Dim);
            Label("Title", root, font, Title, 120, new Vector2(0.5f, 0.62f), new Vector2(900, 180));
            return root;
        }

        /// <summary>부모를 가득 채우는 색 판.</summary>
        public static Image Fill(string name, Transform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>정한 자리에 정한 크기로 놓는 색 판.</summary>
        public static Image Box(string name, Transform parent, Color color, Vector2 anchor, Vector2 size)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            var rect = image.rectTransform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>가운데 맞춘 흰 글. 밝은 배경 위에서도 읽히게 옅은 그림자를 둔다.</summary>
        public static Text Label(string name, Transform parent, Font font, string text, int size, Vector2 anchor, Vector2 box)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            var rect = label.rectTransform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = box;
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return label;
        }
    }
}
