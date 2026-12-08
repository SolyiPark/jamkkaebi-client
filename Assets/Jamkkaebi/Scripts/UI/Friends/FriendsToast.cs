using System;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Friends
{
    /// <summary>
    /// 친구 탭의 결과 알림. 계정 창·촬영 모드와 같은 공용 토스트 모양(검은 80% 알약, 높이 96, 흰 글자 40 SemiBold)이다.
    /// 화면 아래쪽 가운데에 떴다가 <see cref="Seconds"/> 뒤 <see cref="FadeLength"/> 동안 흐려지며 사라진다.
    /// </summary>
    /// <remarks>목록을 다시 그려도 지우지 않도록 캔버스에 한 번만 만들고, 다시 그릴 때마다 맨 위로 올린다.</remarks>
    public sealed class FriendsToast
    {
        /// <summary>떠 있는 시간(초). 흐려지는 시간을 포함한다.</summary>
        public const float Seconds = 1.25f;
        public const float FadeLength = .2f;
        private const float Height = 96;
        private const float TextSize = 40;
        private const float Padding = 56;
        private const float ScreenMargin = 60;
        private static readonly Color Back = new Color(0, 0, 0, .8f);

        private readonly RectTransform _toast;
        private readonly CanvasGroup _group;
        private float _left;

        /// <summary>층(캔버스 전체를 덮는 빈 사각형). 다시 그린 뒤 이것을 맨 위로 올린다.</summary>
        public RectTransform Layer { get; }

        /// <summary>지금 보이는 글자.</summary>
        public TMP_Text Text { get; }

        /// <summary>떠 있는지.</summary>
        public bool Visible => _toast.gameObject.activeSelf;

        /// <param name="canvas">토스트를 띄울 캔버스.</param>
        /// <param name="font">글꼴(Pretendard). 없으면 TMP 기본 글꼴이다.</param>
        public FriendsToast(RectTransform canvas, TMP_FontAsset font)
        {
            if (!canvas) throw new ArgumentNullException(nameof(canvas));
            Layer = DesignUI.Column("Toast Layer", canvas);
            Image toast = UIFactory.Image("Toast", Layer, Back, new Vector2(.5f, 0), new Vector2(.5f, 0));
            toast.sprite = WorkbenchUI.PillSprite;
            toast.type = Image.Type.Sliced;
            toast.pixelsPerUnitMultiplier = WorkbenchUI.PillRadius / (Height / 2);
            toast.color = Back;
            toast.raycastTarget = false;
            _toast = toast.rectTransform;
            _toast.pivot = new Vector2(.5f, 0);
            _toast.sizeDelta = new Vector2(Padding * 2, Height);
            _group = toast.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            Text = DesignUI.Text("Text", _toast, font, "", TextSize, Color.white, 0, 0, 800);
            Text.fontWeight = FontWeight.SemiBold;
            Text.alignment = TextAlignmentOptions.Center;
            Text.richText = false;
            var rect = (RectTransform)Text.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            _toast.gameObject.SetActive(false);
        }

        /// <summary>토스트를 띄운다. 떠 있던 것은 글자를 바꾸고 시간을 다시 센다.</summary>
        /// <param name="message">알릴 글자. 여러 줄이면 줄 수만큼 높아진다.</param>
        /// <param name="bottom">캔버스 아래 끝에서 토스트 아래 끝까지(시안 px). 아래쪽 버튼을 가리지 않게 부르는 쪽이 정한다.</param>
        public void Show(string message, float bottom)
        {
            Text.text = message ?? "";
            float maxWidth = DesignUI.Width - ScreenMargin * 2;
            // 한 줄로 쓸 때의 너비를 먼저 재서 줄을 바꿀지 정하고, 그 줄바꿈 방식과 최종 너비로 높이를 다시 잰다.
            // 줄바꿈 방식을 바꾸기 전에 높이를 재면 앞 알림의 방식이 남아 긴 알림이 한 줄 높이로 재진다.
            Text.textWrappingMode = TextWrappingModes.NoWrap;
            float lineWidth = Text.GetPreferredValues(Text.text, float.PositiveInfinity, 0).x;
            bool wrap = lineWidth + Padding * 2 > maxWidth;
            float width = wrap ? maxWidth : lineWidth + Padding * 2;
            Text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            float height = Mathf.Max(Height, Text.GetPreferredValues(Text.text, width - Padding * 2, 0).y + TextSize);
            _toast.sizeDelta = new Vector2(width, height);
            _toast.anchoredPosition = new Vector2(0, bottom);
            _left = Seconds;
            _group.alpha = 1;
            _toast.gameObject.SetActive(true);
            Layer.SetAsLastSibling();
        }

        /// <summary>흐르는 시간만큼 남은 시간을 줄이고, 끝무렵에 흐리게 하다 숨긴다.</summary>
        public void Tick(float deltaTime)
        {
            if (!Visible) return;
            _left -= deltaTime;
            if (_left <= 0)
            {
                Hide();
                return;
            }
            _group.alpha = Mathf.Clamp01(_left / FadeLength);
        }

        /// <summary>바로 숨긴다.</summary>
        public void Hide()
        {
            _left = 0;
            _toast.gameObject.SetActive(false);
        }
    }
}
