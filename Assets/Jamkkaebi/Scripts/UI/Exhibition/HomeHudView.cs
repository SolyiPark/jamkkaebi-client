using System;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈 화면 위에 떠 있는 버튼을 시안(Home.psd, 1080×2400) 자리에 그린다. 언제 보일지는 <see cref="HomeHud"/>가 정한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>왼쪽 아래 세 아이콘(위에서부터 도깨비 배치·유물/건물 배치·스크린샷 모드)은 화면 아래에서 잰 거리를 지킨다.
    /// 화면 아래에 셸의 하단 탭(시안 높이 264)이 겹치므로, 화면 높이가 달라도 아이콘과 탭 사이가 시안과 같다.</item>
    /// <item>오른쪽 위 보물상자 아이콘 자리(<see cref="GachaSlot"/>)는 화면 위에서 잰 거리를 지킨다. 상단 프로필 바(시안 높이 250) 바로 아래다.
    /// 아이콘 자체는 가챠 화면이 이 자리에 그리고 보이기를 정한다.</item>
    /// <item>크기는 셸의 바와 같은 배율(<see cref="DesignUI.FitScale"/>, 시안 전체가 화면 안에 들어오는 배율)을 따른다.
    /// 20:9보다 길쭉한 화면은 너비에, 짧거나 넓은 화면은 높이에 맞아 바와 아이콘 사이가 시안과 같다.</item>
    /// </list>
    /// </remarks>
    public sealed class HomeHudView
    {
        public const float DesignWidth = 1080;
        public const float DesignHeight = 2400;

        // 시안의 사각형(왼쪽 위 기준 x, y, 너비, 높이). 아이콘 바깥 획(2px)까지 포함한다.
        public static readonly Rect DokkaebiRect = new Rect(49, 1713, 87, 93);
        public static readonly Rect PlacementRect = new Rect(49, 1839, 87, 87);
        public static readonly Rect ScreenshotRect = new Rect(49, 1958, 87, 72);
        // 시안의 보물상자 아이콘(레이어 23과 남은 시간 글자). 바깥 흰 획(8px)까지 포함한다(마름모는 873, 232, 154×178).
        public static readonly Rect GachaRect = new Rect(865, 224, 170, 194);

        // 그림이 없을 때 대신 그리는 판.
        private static readonly Color FallbackColor = new Color(1, 1, 1, .85f);

        private readonly RectTransform _canvas;
        private readonly RectTransform _root;

        public Button DokkaebiButton { get; }
        public Button BuildingButton { get; }
        public Button ScreenshotButton { get; }

        /// <summary>보물상자 아이콘을 넣을 자리. 이 뷰는 보이기를 바꾸지 않는다.</summary>
        public RectTransform GachaSlot { get; }

        public bool Visible => _root && _root.gameObject.activeSelf;

        /// <summary>도깨비 배치 아이콘을 눌렀다.</summary>
        public event Action DokkaebiClicked;

        /// <summary>유물·건물 배치 아이콘을 눌렀다.</summary>
        public event Action BuildingClicked;

        /// <summary>스크린샷 모드 아이콘을 눌렀다.</summary>
        public event Action ScreenshotClicked;

        /// <param name="canvas">홈의 카메라 캔버스. 바가 덮는 곳까지 포함한 화면 전체다.</param>
        /// <param name="art">아이콘 그림. 없거나 빈 칸은 반투명 흰 판으로 그린다.</param>
        /// <exception cref="ArgumentNullException">canvas가 null인 경우.</exception>
        public HomeHudView(RectTransform canvas, HomeHudArt art)
        {
            _canvas = canvas ? canvas : throw new ArgumentNullException(nameof(canvas));
            _root = UIFactory.Rect("Home Hud", canvas, Vector2.zero, Vector2.one);
            DokkaebiButton = AddIcon("Dokkaebi Placement", art ? art.DokkaebiPlacement : null, () => DokkaebiClicked?.Invoke());
            BuildingButton = AddIcon("Building Placement", art ? art.BuildingPlacement : null, () => BuildingClicked?.Invoke());
            ScreenshotButton = AddIcon("Screenshot Mode", art ? art.Screenshot : null, () => ScreenshotClicked?.Invoke());
            GachaSlot = UIFactory.Rect("Gacha Slot", canvas, Vector2.zero, Vector2.zero);
            Relayout();
        }

        /// <summary>왼쪽 아래 세 아이콘을 보이거나 숨긴다.</summary>
        public void SetVisible(bool visible)
        {
            if (_root.gameObject.activeSelf != visible) _root.gameObject.SetActive(visible);
        }

        /// <summary>시안의 셸 상단 바 높이(px).</summary>
        public const float DesignHeaderHeight = 250;
        /// <summary>시안의 셸 하단 탭 줄 높이(px).</summary>
        public const float DesignToolbarHeight = 264;

        /// <summary>캔버스 크기에 맞춰 자리와 크기를 다시 잡는다. 캔버스 크기가 바뀔 때 부른다.</summary>
        public void Relayout() => Relayout(0, 0);

        /// <summary>
        /// 캔버스 크기에 맞춰 자리와 크기를 다시 잡고, 셸의 바가 노치·홈 표시줄만큼 안쪽으로 옮겨 간 거리(캔버스 단위)만큼
        /// 위 아이콘은 내리고 아래 아이콘은 올린다.
        /// </summary>
        public void Relayout(float shiftTop, float shiftBottom)
        {
            float unit = Unit;
            PlaceFromBottomLeft((RectTransform)DokkaebiButton.transform, DokkaebiRect, unit, shiftBottom);
            PlaceFromBottomLeft((RectTransform)BuildingButton.transform, PlacementRect, unit, shiftBottom);
            PlaceFromBottomLeft((RectTransform)ScreenshotButton.transform, ScreenshotRect, unit, shiftBottom);
            PlaceFromTopRight(GachaSlot, GachaRect, unit, shiftTop);
        }

        /// <summary>
        /// 셸이 알린 바 높이(화면 높이에 대한 비율 <paramref name="inset"/>)가 시안의 바 높이보다 큰 만큼(캔버스 단위). 노치·홈 표시줄 때문에
        /// 바가 안쪽으로 옮겨 간 거리다. 바가 없으면(0) 옮기지 않는다.
        /// </summary>
        public float ShiftFor(float inset, float designBarHeight) =>
            inset <= 0 ? 0 : Mathf.Max(0, inset * _canvas.rect.height - designBarHeight * Unit);

        /// <summary>시안 1px이 캔버스에서 차지하는 길이. 시안 전체가 캔버스 안에 들어오는 배율이다.</summary>
        public float Unit => DesignUI.FitScale(_canvas.rect.width, _canvas.rect.height);

        private Button AddIcon(string name, Sprite sprite, Action clicked)
        {
            var image = UIFactory.Image(name, _root, sprite ? Color.white : FallbackColor, Vector2.zero, Vector2.zero);
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => clicked());
            ButtonSound.Attach(button);
            return button;
        }

        /// <summary>시안의 사각형을 캔버스 왼쪽 아래에서 잰 자리에 놓는다.</summary>
        private static void PlaceFromBottomLeft(RectTransform rect, Rect design, float unit, float shift)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(design.x, DesignHeight - design.yMax) * unit + new Vector2(0, shift);
            rect.sizeDelta = design.size * unit;
        }

        /// <summary>시안의 사각형을 캔버스 오른쪽 위에서 잰 자리에 놓는다.</summary>
        private static void PlaceFromTopRight(RectTransform rect, Rect design, float unit, float shift)
        {
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(design.xMax - DesignWidth, -design.y) * unit - new Vector2(0, shift);
            rect.sizeDelta = design.size * unit;
        }
    }
}
