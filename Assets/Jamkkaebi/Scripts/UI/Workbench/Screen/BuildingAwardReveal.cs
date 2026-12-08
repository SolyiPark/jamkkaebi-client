using System;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Exhibition;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 새 건물을 얻었을 때 작업대 화면을 어둡게 가리고 보이는 연출(2026-12-08 시안 「새 건물 획득 연출」).
    /// </summary>
    /// <remarks>
    /// <list type="number">
    /// <item>0초: 정화 성공 연출과 같은 어둠(검정 72%)으로 가린다.</item>
    /// <item>0.25초: 상자 연출의 흰 방사형 빛줄기와 푸른 빛무리가 퍼지고, 빛줄기는 천천히 돈다.</item>
    /// <item>0.45초: 흰 번쩍임과 함께 건물 그림이 작게 시작해 1.14배까지 튀어나왔다 자리 잡는다.</item>
    /// <item>0.95초: 건물 강화 팝업과 같은 큰 별 자리(최대 레벨만큼)가 어둡게 나타난다.</item>
    /// <item>1.1초: 첫 별이 강화 연출처럼 도장으로 내려찍히고, 찍히는 순간 건물이 살짝 부푼다.</item>
    /// <item>1.55초: 제목과 이름 띠, 1.7초: 안내 문장이 떠오른다. 2초: 건너뛰기 안내가 깜빡인다.</item>
    /// </list>
    /// 시간은 <see cref="Advance"/>가 진행하고, <see cref="Skip"/>은 끝 모습으로 건너뛴다. 누르기는 그리는 쪽이 받는다.
    /// 시안 좌표(1080×2400, 왼쪽 위 원점)의 층 하나에 그린다.
    /// </remarks>
    internal sealed class BuildingAwardReveal
    {
        private const float DesignWidth = 1080;

        // ---------- 자리(시안 좌표) ----------
        // 빛과 건물 그림은 같은 가운데에 둔다. 빛 크기는 상자 연출과 같다(빛줄기 1500, 빛무리 1000).
        private const float CenterX = DesignWidth / 2;
        private const float LightCenterY = 900;
        private const float RaysSize = 1500;
        private const float GlowSize = 1000;
        private const float FlashSize = 830;
        // 건물 그림은 강화 팝업과 같은 너비이고, 경복궁 그림(1939×1108) 비율로 높이를 잡는다.
        private const float PictureWidth = 900;
        private const float PictureHeight = 514;
        // 큰 별은 강화 팝업의 별(80×77, 사이 81.5)과 같다. 그림 아래 끝에 겹친다.
        private const float StarTop = 1128;
        private const float StarWidth = 80;
        private const float StarHeight = 77;
        private const float StarPitch = 81.5f;
        // 제목은 정화 성공 제목과 같은 글꼴·외곽선이다. 그 아래 흰 이름 띠(글자에 맞춘 너비), 안내 두 줄.
        private const float TitleBaseline = 1368;
        private const float TitleSize = 62.5f;
        private const float NamePillTop = 1418;
        private const float NamePillHeight = 86;
        private const float NamePillPadding = 72;
        private const float NamePillMinWidth = 300;
        private const float NamePillMaxWidth = 900;
        private const float NameSize = 48;
        private const float NameBaseline = 60; // 이름 띠 위에서
        private const float LineBaseline = 1602;
        private const float LineGap = 60;
        private const float LineSize = 37;
        private const float LineAlpha = .92f;
        // 누르기 안내는 정화 성공 연출과 같은 자리·모양이다. 문구는 처음부터 「화면을 터치하세요」다.
        private const float HintBaseline = 1909;
        private const float HintSize = 41;

        // ---------- 시간(초) ----------
        private const float DimIn = .3f;
        private const float DimAlpha = .72f;
        private const float LightStart = .25f;
        private const float LightIn = .45f;
        private const float LightFromScale = .55f;
        private const float RaysTurnSpeed = 15;  // 도/초. 24초에 한 바퀴
        private const float FlashStart = .45f;
        private const float FlashTime = .35f;
        private const float FlashPeakAt = .35f;  // 번쩍임이 가장 밝은 때(번쩍임 시간에 대한 비율)
        private const float FlashPeak = .85f;
        private const float FlashFromScale = .4f;
        private const float FlashToScale = 1.3f;
        private const float PopStart = .45f;
        private const float PopTime = .5f;
        private const float PopRise = 66;        // 튀어나오기 전 아래로 내려 있는 거리
        private const float PopOvershoot = 11;   // 가장 클 때 위로 솟는 거리
        private const float PopFromScale = .3f;
        private const float PopPeakScale = 1.14f;
        private const float PopSettleScale = .96f;
        private const float SlotsStart = .95f;
        private const float SlotsFade = .2f;
        private const float StampStart = 1.1f;
        private const float StampDrop = .25f;    // 별이 내려찍히는 시간(강화 연출과 같다)
        private const float StampScale = 2.6f;
        private const float StarPunch = .25f;
        private const float StarPunchTime = .18f;
        private const float Thump = .06f;        // 별이 찍힐 때 건물 그림이 부푸는 비율
        private const float ThumpTime = .3f;
        private const float TitleStart = 1.55f;
        private const float LinesStart = 1.7f;
        private const float RiseTime = .4f;
        private const float RiseDistance = 28;
        private const float HintStart = 2f;
        private const float HintAppear = .2f;
        private const float HintPeriod = 1.2f;
        private const float HintMinAlpha = .4f;
        private const float Length = HintStart + HintAppear;

        private static readonly Color RaysColor = new Color(1f, .96f, .84f);  // 상자 연출과 같은 색
        private static readonly Color GlowColor = new Color(.82f, .9f, 1f);
        private static readonly Color DimStar = new Color(117f / 255f, 117f / 255f, 117f / 255f, 1);
        private static readonly Color StarFallback = new Color32(255, 182, 0, 255);
        private static readonly Color NameInk = new Color32(56, 56, 56, 255);

        private readonly Image _dim;
        private readonly Image _rays;
        private readonly Image _glow;
        private readonly Image _flash;
        private readonly Image _picture; // 그림이 없으면 null
        private readonly Vector2 _pictureAt;
        private readonly CanvasGroup _slots;
        private readonly Image _stamp;
        private readonly CanvasGroup _title;
        private readonly CanvasGroup _lines;
        private readonly TMP_Text _hint;
        private float _elapsed;
        private float _hintTime; // 끝 모습에서도 깜빡이도록 연출 시간과 따로 센다

        /// <summary>연출이 끝 모습까지 갔는지.</summary>
        public bool Done => _elapsed >= Length;

        /// <param name="dim">캔버스 전체를 덮는 검은 판. 투명도를 이 연출이 정한다.</param>
        /// <param name="stage">시안 크기(1080×2400)의 빈 층. 검은 판보다 위에 놓인다.</param>
        /// <param name="art">글꼴·별 그림. 없으면 TMP 기본 글꼴과 단색으로 그린다(EditMode 테스트).</param>
        /// <param name="illustration">건물 그림. 없으면 그림 없이 빛과 별만 보인다.</param>
        /// <param name="stars">큰 별 자리 수(건물 최대 레벨). 첫 별만 찍힌다.</param>
        public BuildingAwardReveal(Image dim, RectTransform stage, WorkbenchHomeArt art, BuildingNoticeData data,
            Sprite illustration, int stars)
        {
            _dim = dim ? dim : throw new ArgumentNullException(nameof(dim));
            if (!stage) throw new ArgumentNullException(nameof(stage));
            if (data == null) throw new ArgumentNullException(nameof(data));

            // 빛은 가운데를 축으로 커지고, 빛줄기는 그 축으로 돈다.
            _rays = Centered("Rays", stage, GachaRevealTextures.Rays, RaysColor, RaysSize);
            _glow = Centered("Glow", stage, GachaRevealTextures.Glow, GlowColor, GlowSize);
            _flash = Centered("Flash", stage, GachaRevealTextures.Glow, Color.white, FlashSize);

            if (illustration)
            {
                _picture = DesignUI.Fill("Building Picture", stage, illustration, Color.white, CenterX - PictureWidth / 2,
                    LightCenterY - PictureHeight / 2, PictureWidth, PictureHeight);
                _picture.preserveAspect = true;
                WorkbenchUI.MovePivot(_picture.rectTransform, new Vector2(.5f, .5f));
                _pictureAt = _picture.rectTransform.anchoredPosition;
            }

            // 별 자리: 모두 어둡게 그리고, 첫 자리 위에 찍힐 밝은 별을 따로 둔다.
            Sprite star = art ? art.levelUpStarLarge : null;
            RectTransform slots = DesignUI.Rect("Star Slots", stage, 0, 0, DesignWidth, 0);
            _slots = slots.gameObject.AddComponent<CanvasGroup>();
            float starsLeft = CenterX - (StarWidth + StarPitch * (Mathf.Max(1, stars) - 1)) / 2;
            for (int i = 0; i < Mathf.Max(1, stars); i++)
                DesignUI.Fill("Star_" + (i + 1), slots, star, StarFallback, starsLeft + i * StarPitch, StarTop, StarWidth, StarHeight)
                    .color = star ? DimStar : DimStar * StarFallback;
            _stamp = DesignUI.Fill("Stamp Star", stage, star, StarFallback, starsLeft, StarTop, StarWidth, StarHeight);
            WorkbenchUI.MovePivot(_stamp.rectTransform, new Vector2(.5f, .5f));

            // 제목과 이름 띠
            RectTransform title = DesignUI.Rect("Title Group", stage, 0, 0, DesignWidth, 0);
            _title = title.gameObject.AddComponent<CanvasGroup>();
            TMP_FontAsset titleFont = art ? (art.successTitleFont ? art.successTitleFont : art.titleFont) : null;
            TMP_Text heading = DesignUI.Text("NoticeTitle", title, titleFont, data.Title, TitleSize, Color.white, CenterX,
                TitleBaseline, DesignWidth);
            if (art && art.successTitleOutline) heading.fontSharedMaterial = art.successTitleOutline;

            TMP_Text name = DesignUI.Text("Building Name", title, art ? art.titleFont : null, data.Name, NameSize, NameInk,
                CenterX, NamePillTop + NameBaseline, NamePillMaxWidth - 2 * NamePillPadding);
            // 서버가 준 이름이다. 꺾쇠가 들어 있어도 서식으로 해석하지 않는다.
            name.richText = false;
            name.enableAutoSizing = true;
            name.fontSizeMin = 30;
            name.fontSizeMax = NameSize;
            float pillWidth = Mathf.Clamp(name.GetPreferredValues(data.Name ?? "").x + 2 * NamePillPadding, NamePillMinWidth,
                NamePillMaxWidth);
            Image pill = DesignUI.Fill("Name Pill", title, WorkbenchUI.PillSprite, Color.white, CenterX - pillWidth / 2,
                NamePillTop, pillWidth, NamePillHeight);
            pill.type = Image.Type.Sliced;
            // 모서리 반지름을 높이의 절반으로 맞춰 양 끝이 반원인 캡슐로 만든다.
            pill.pixelsPerUnitMultiplier = WorkbenchUI.PillSprite.border.x / (NamePillHeight / 2);
            pill.transform.SetSiblingIndex(name.transform.GetSiblingIndex());

            // 안내 문장
            RectTransform lines = DesignUI.Rect("Lines", stage, 0, 0, DesignWidth, 0);
            _lines = lines.gameObject.AddComponent<CanvasGroup>();
            for (int i = 0; i < data.Lines.Count; i++)
                DesignUI.Text("Line_" + i, lines, art ? art.bodyFont : null, data.Lines[i], LineSize,
                    new Color(1, 1, 1, LineAlpha), CenterX, LineBaseline + i * LineGap, DesignWidth - 120);

            _hint = DesignUI.Text("NoticeTapHint", stage, art ? art.bodyFont : null, WorkbenchText.TapHint, HintSize, Color.white,
                CenterX, HintBaseline, 900);

            foreach (CanvasGroup group in new[] { _slots, _title, _lines }) group.blocksRaycasts = false;
            SetTime(0);
        }

        /// <summary>연출을 deltaTime초 진행한다. 건물이 튀어나올 때와 별이 찍히기 시작할 때 소리를 낸다.</summary>
        public void Advance(float deltaTime)
        {
            float before = _elapsed;
            _hintTime += deltaTime;
            SetTime(_elapsed + deltaTime);
            if (before < PopStart && _elapsed >= PopStart) SoundManager.Play(SoundEffect.BuildingUpgrade);
            // 쿵 소리가 내려찍는 시간 뒤에 가장 크므로 별이 닿는 순간과 겹친다(강화 연출과 같다).
            if (before < StampStart && _elapsed >= StampStart) SoundManager.Play(SoundEffect.PurifyStamp);
        }

        /// <summary>끝 모습으로 건너뛴다. 건너뛴 소리는 내지 않는다.</summary>
        public void Skip()
        {
            // 건너뛰기 안내는 끝 모습에서 바로 또렷하게 보인다.
            _hintTime = Mathf.Max(_hintTime, HintStart + HintAppear);
            SetTime(Length);
        }

        private void SetTime(float time)
        {
            _elapsed = Mathf.Clamp(time, 0, Length);
            float t = _elapsed;

            _dim.color = new Color(0, 0, 0, DimAlpha * Ease(t / DimIn));

            float light = Ease((t - LightStart) / LightIn);
            float lightScale = Mathf.Lerp(LightFromScale, 1, light);
            _rays.rectTransform.localScale = new Vector3(lightScale, lightScale, 1);
            _rays.rectTransform.localEulerAngles = new Vector3(0, 0, -RaysTurnSpeed * _hintTime);
            _rays.color = WithAlpha(RaysColor, light);
            _glow.rectTransform.localScale = new Vector3(lightScale, lightScale, 1);
            _glow.color = WithAlpha(GlowColor, light);

            float flash = Mathf.Clamp01((t - FlashStart) / FlashTime);
            float flashAlpha = flash <= 0 || flash >= 1 ? 0
                : flash < FlashPeakAt ? FlashPeak * flash / FlashPeakAt
                : FlashPeak * (1 - (flash - FlashPeakAt) / (1 - FlashPeakAt));
            float flashScale = Mathf.Lerp(FlashFromScale, FlashToScale, 1 - (1 - flash) * (1 - flash));
            _flash.rectTransform.localScale = new Vector3(flashScale, flashScale, 1);
            _flash.color = WithAlpha(Color.white, flashAlpha);

            // 별이 찍힌 뒤로 흐른 시간. 별이 튀고 건물이 부푸는 것은 이때부터다.
            float hit = t - StampStart - StampDrop;

            if (_picture)
            {
                // 튀어나오기: 0~45%에 작고 아래에서 크게 솟고, 70%까지 조금 작아졌다가 제 크기로 자리 잡는다.
                float pop = Mathf.Clamp01((t - PopStart) / PopTime);
                float scale, rise, alpha;
                if (pop < .45f)
                {
                    float u = Ease(pop / .45f);
                    scale = Mathf.Lerp(PopFromScale, PopPeakScale, u);
                    rise = Mathf.Lerp(-PopRise, PopOvershoot, u);
                    alpha = u;
                }
                else if (pop < .7f)
                {
                    float u = Ease((pop - .45f) / .25f);
                    scale = Mathf.Lerp(PopPeakScale, PopSettleScale, u);
                    rise = Mathf.Lerp(PopOvershoot, 0, u);
                    alpha = 1;
                }
                else
                {
                    scale = Mathf.Lerp(PopSettleScale, 1, Ease((pop - .7f) / .3f));
                    rise = 0;
                    alpha = 1;
                }
                if (hit > 0) scale *= 1 + Thump * Mathf.Sin(Mathf.PI * Mathf.Clamp01(hit / ThumpTime));
                _picture.rectTransform.localScale = new Vector3(scale, scale, 1);
                _picture.rectTransform.anchoredPosition = _pictureAt + new Vector2(0, rise);
                _picture.color = WithAlpha(Color.white, alpha);
            }

            _slots.alpha = Mathf.Clamp01((t - SlotsStart) / SlotsFade);

            // 내려찍기: 크게·투명하게 떠 있다가 가속하며 제자리로 내려온 뒤 살짝 튄다.
            float drop = Mathf.Clamp01((t - StampStart) / StampDrop);
            float starScale = Mathf.Lerp(StampScale, 1, drop * drop);
            if (hit > 0) starScale = 1 + StarPunch * Mathf.Sin(Mathf.PI * Mathf.Clamp01(hit / StarPunchTime));
            _stamp.rectTransform.localScale = new Vector3(starScale, starScale, 1);
            Color stampColor = _stamp.color;
            stampColor.a = drop;
            _stamp.color = stampColor;

            Rise(_title, t - TitleStart);
            Rise(_lines, t - LinesStart);

            // 코사인은 1에서 시작하므로 또렷한 상태에서 흐려지기 시작한다. 끝 모습에서도 계속 깜빡인다.
            float shown = _hintTime - HintStart;
            float pulse = Mathf.Lerp(HintMinAlpha, 1, .5f + .5f * Mathf.Cos(Mathf.Max(0, shown) * Mathf.PI * 2 / HintPeriod));
            _hint.color = WithAlpha(Color.white, Mathf.Clamp01(shown / HintAppear) * pulse);
        }

        /// <summary>묶음이 아래에서 떠오르며 나타난다. elapsed는 떠오르기 시작한 뒤 흐른 시간이다.</summary>
        private static void Rise(CanvasGroup group, float elapsed)
        {
            float u = Ease(elapsed / RiseTime);
            group.alpha = u;
            var rect = (RectTransform)group.transform;
            rect.anchoredPosition = new Vector2(0, -(1 - u) * RiseDistance);
        }

        /// <summary>빛 가운데에 놓고 가운데를 축으로 둔 그림.</summary>
        private static Image Centered(string name, RectTransform parent, Sprite sprite, Color color, float size)
        {
            Image image = DesignUI.Fill(name, parent, sprite, color, CenterX - size / 2, LightCenterY - size / 2, size, size);
            image.color = color;
            WorkbenchUI.MovePivot(image.rectTransform, new Vector2(.5f, .5f));
            return image;
        }

        private static float Ease(float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(t));

        private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
    }
}
