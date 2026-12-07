using Jamkkaebi.Scripts.UI.Common.Audio;
using TMPro;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 받은 정성 "+N"이 가진 정성 칩 옆에서 떠올랐다 사라지는 글자. 상자 결과(「도깨비 발견!」)와 작업대 정화 성공이 같이 쓴다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>글자는 작업대 안내 문장과 같은 흰 굵은 글꼴(Pretendard Bold)과 외곽선이다. 그림이 없으면 기본 글꼴을 굵게 쓴다.</item>
    /// <item>가진 정성을 세기 시작할 때 함께 떠오른다. 모습은 떠오르기 시작한 뒤 흐른 시간만으로 정한다.</item>
    /// <item>시안 px(1080 너비 틀)로 짓는다.</item>
    /// </list>
    /// </remarks>
    public static class JeongseongGainFloat
    {
        /// <summary>떠올라 사라지기까지의 시간(초).</summary>
        public const float Length = 1.1f;
        /// <summary>떠오르는 높이(시안 px).</summary>
        public const float Rise = 50;
        /// <summary>글자 크기(시안 pt).</summary>
        public const float Size = 40;
        /// <summary>칩 오른쪽 끝에서 글자 왼쪽 끝까지(시안 px).</summary>
        public const float Gap = 18;
        private const float FadeIn = .15f;
        private const float FadeOut = .45f;
        private const float Width = 300;

        /// <summary>
        /// 글자를 만들고 숨겨 둔다. 칩 옆이면 x가 글자 왼쪽 끝(왼쪽 맞춤), 칩이 없으면 x가 글자 가운데다.
        /// </summary>
        /// <param name="outline">굵은 글꼴의 외곽선 재질. 글꼴과 짝일 때만 쓴다.</param>
        public static TMP_Text Create(RectTransform parent, TMP_FontAsset font, Material outline, string text, float x,
            float baseline, bool leftAligned)
        {
            TMP_Text label = DesignUI.Text("Gain", parent, font, text ?? "", Size, Color.white,
                leftAligned ? x + Width / 2 : x, baseline, Width);
            if (leftAligned) label.alignment = TextAlignmentOptions.BaselineLeft;
            if (font && outline) label.fontSharedMaterial = outline;
            else label.fontWeight = FontWeight.Bold;
            label.richText = false;
            label.gameObject.SetActive(false);
            return label;
        }

        /// <summary>
        /// 떠오르기 시작한 뒤 elapsed초 지점의 모습으로 놓는다. 처음 기준선에서 위로 천천히 멈추듯 떠오르며
        /// 처음 0.15초에 나타나고 마지막 0.45초에 사라진다. 그 밖의 시간이거나 글이 비었으면 숨긴다.
        /// 숨어 있다가 나타나는 순간 <see cref="SoundEffect.JeongseongGain"/>을 낸다.
        /// </summary>
        /// <param name="baseline">떠오르기 전 기준선(시안 px).</param>
        public static void Apply(TMP_Text label, float elapsed, float baseline)
        {
            if (!label) return;
            bool shown = !string.IsNullOrEmpty(label.text) && elapsed > 0 && elapsed < Length;
            if (label.gameObject.activeSelf != shown)
            {
                label.gameObject.SetActive(shown);
                // 떠오르기 시작할 때 한 번 소리를 낸다. 끝까지 건너뛰어 나타나지 않으면 내지 않는다
                if (shown) SoundManager.Play(SoundEffect.JeongseongGain);
            }
            if (!shown) return;
            float progress = elapsed / Length;
            float y = baseline - Rise * (1 - (1 - progress) * (1 - progress));
            RectTransform rect = label.rectTransform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -(y - Size * 1.5f));
            Color color = label.color;
            color.a = Mathf.Clamp01(elapsed / FadeIn) * (1 - Mathf.SmoothStep(0, 1, (elapsed - (Length - FadeOut)) / FadeOut));
            label.color = color;
        }
    }
}
