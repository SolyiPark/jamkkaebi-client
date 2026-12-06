using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 로그인 화면의 바탕: 오버레이 캔버스, 홈 배경 그림, 로고. 어둡게 덮는 층 없이 그 위에 버튼을 올린다.
    /// 물음 창·버튼처럼 그림이 아직 없는 임시 모양을 짓는 도우미(<see cref="Fill"/>, <see cref="Box"/>, <see cref="Label"/>)는 타이틀 화면도 쓴다.
    /// </summary>
    /// <remarks>
    /// 캔버스 배율은 셸과 같다(<see cref="DesignUI.FitDesign"/>). 로고는 타이틀 시안의 자리에 노치를 뺀 안전 영역 기준으로 둔다.
    /// </remarks>
    public static class LoadingBackdrop
    {
        /// <summary>
        /// 홈이 배경 그림에 주는 불투명도. 9번과 10번은 화면 앞을 덮는 옅은 층이라 홈에서도 거의 투명하다.
        /// 값은 <c>ExhibitionArtworkSetup</c>과 같게 둔다.
        /// </summary>
        /// <param name="number">배경 그림 번호. 0(흰 바탕)부터.</param>
        public static float LayerOpacity(int number)
        {
            switch (number)
            {
                case 10: return 0.075f;
                case 9: return 0.22f;
                default: return 1f;
            }
        }

        /// <summary>캔버스와 배경, 로고를 짓는다.</summary>
        /// <param name="parent">캔버스를 붙일 곳.</param>
        /// <param name="canvasName">캔버스 오브젝트의 이름.</param>
        /// <param name="layers">홈 배경 그림. 칸 번호가 그림 번호(0 흰 바탕, 1~10)다. 빈 칸은 건너뛴다.</param>
        /// <param name="logo">타이틀 로고. 없으면 그리지 않는다.</param>
        /// <param name="layerCount">화면에 올린 배경 그림 수.</param>
        /// <returns>캔버스의 Transform. 화면마다의 내용을 이 아래에 붙인다.</returns>
        public static Transform Build(Transform parent, string canvasName, Sprite[] layers, Sprite logo, out int layerCount)
        {
            var canvasObject = new GameObject(canvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            DesignUI.FitDesign(canvasObject.GetComponent<CanvasScaler>());
            Transform root = canvasObject.transform;

            // 배경: 홈의 그림을 뒤에서 앞 순서로 겹친다. 화면 비율이 그림과 달라도 빈 곳이 없게 화면을 덮는다.
            layerCount = 0;
            if (layers != null)
            {
                for (int i = 0; i < layers.Length; i++)
                {
                    Sprite sprite = layers[i];
                    if (!sprite) continue;
                    Image layer = Fill("Background " + i.ToString("00"), root, new Color(1f, 1f, 1f, LayerOpacity(i)));
                    layer.sprite = sprite;
                    layer.preserveAspect = false;
                    var fitter = layer.gameObject.AddComponent<AspectRatioFitter>();
                    fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
                    layerCount++;
                }
            }

            if (logo)
            {
                RectTransform safe = UIFactory.Rect("Safe Area", root, Vector2.zero, Vector2.one);
                safe.gameObject.AddComponent<SafeArea>();
                RectTransform design = UIFactory.Rect("Design", safe, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
                design.pivot = new Vector2(.5f, .5f);
                design.sizeDelta = new Vector2(DesignUI.Width, DesignUI.Height);
                Rect rect = TitleView.LogoRect;
                DesignUI.Fill("Logo", design, logo, Color.clear, rect.x, rect.y, rect.width, rect.height).preserveAspect = true;
            }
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
