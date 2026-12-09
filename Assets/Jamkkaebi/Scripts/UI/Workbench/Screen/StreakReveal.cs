using System;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Minigame;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 그날 처음 정화에 성공해 연속 일수가 늘었을 때, 정화 성공 화면을 닫은 뒤 작업대 화면을 어둡게 가리고 보이는 연출.
    /// </summary>
    /// <remarks>
    /// <list type="number">
    /// <item>0초: 정화 성공 연출과 같은 어둠(검정 72%)으로 가린다. 0.2초: 화면 가장자리가 미니게임 경고처럼 파랗게 번쩍인 뒤 은은하게 숨 쉰다.</item>
    /// <item>0.25초: 도깨비불 뒤로 푸른 빛무리가 퍼진다. 0.4초: 흰 번쩍임과 함께 도깨비불(상단 바 연속 아이콘의 원본)이 작게 시작해 튀어나왔다 자리 잡는다.</item>
    /// <item>튀어나온 뒤로는 계속 타오른다: 불꽃이 아래를 축으로 위아래로 일렁이고 좌우로 흔들리며, 불꽃 뒤의 푸른 기운과 빛무리가 맥박 치고, 불티가 피어오른다.</item>
    /// <item>0.7초: 불 아래에 늘기 전 일수가 떠오른다. 1.15초: 그 숫자가 위로 빠지며 늘어난 일수가 아래에서 올라오고, 다 올라오면 숫자와 불이 한 번 튄다.</item>
    /// <item>1.65초: 안내 문장, 2.05초: 누르기 안내가 떠오른다.</item>
    /// </list>
    /// 색은 연속 아이콘 원본에서 뽑았다(파랑 #2174AA, 하늘 #79B1D7, 옅은 하늘 #91D9FB, 흰 속불 #ECFBFE).
    /// 시간은 <see cref="Advance"/>가 진행하고, <see cref="Skip"/>은 끝 모습으로 건너뛴다. 끝 모습에서도 불은 계속 탄다. 누르기는 그리는 쪽이 받는다.
    /// 시안 좌표(1080×2400, 왼쪽 위 원점)의 층 하나에 그리고, 어둠과 가장자리는 캔버스 전체를 덮는 그림을 받아 칠한다.
    /// </remarks>
    internal sealed class StreakReveal
    {
        private const float DesignWidth = 1080;

        // ---------- 색(연속 아이콘 원본에서 뽑음) ----------
        internal static readonly Color Blue = new Color32(0x21, 0x74, 0xAA, 255);
        internal static readonly Color Sky = new Color32(0x79, 0xB1, 0xD7, 255);
        internal static readonly Color LightSky = new Color32(0x91, 0xD9, 0xFB, 255);
        internal static readonly Color Core = new Color32(0xEC, 0xFB, 0xFE, 255);

        // ---------- 자리(시안 좌표) ----------
        private const float CenterX = DesignWidth / 2;
        private const float FlameCenterY = 930;
        // 원본 그림(219×321) 비율 그대로 높이 460에 맞춘다.
        private const float FlameHeight = 460;
        private const float FlameWidth = FlameHeight * 219 / 321;
        private const float GlowCenterY = FlameCenterY + 40; // 불꽃의 둥근 몸통 쪽이 더 밝다
        private const float GlowSize = 900;
        private const float FlashSize = 620;
        private const float NumberBaseline = 1395;
        private const float NumberSize = 150;
        private const float NumberWidth = 600;
        // 숫자 외곽선. 성공 제목 재질(외곽선 0.45·굵기 0.4)은 62.5pt에 맞춘 것이라 150pt에서는 "6"의 구멍까지 메워 얼룩이 진다.
        // 크기 비율(약 2.4배)만큼 줄여 제목과 비슷한 두께로 보이게 한다.
        private const float NumberOutlineWidth = .2f;
        private const float NumberFaceDilate = .15f;
        private const float CaptionBaseline = 1530;
        private const float CaptionSize = 56; // 2026-12-09 사용자 요청으로 40에서 키움(누르기 안내는 그대로)
        // 누르기 안내는 정화 성공·건물 획득 연출과 같은 자리·모양이다.
        private const float HintBaseline = 1909;
        private const float HintSize = 41;
        // 가장자리 빛이 안쪽으로 번지는 두께(캔버스 단위). 미니게임 경고보다 조금 얇다.
        private const float EdgeThickness = 220;

        // ---------- 시간(초) ----------
        private const float DimIn = .3f;
        private const float DimAlpha = .72f;
        private const float EdgeStart = .2f;
        private const float EdgeRise = .15f;
        private const float EdgeSettle = .6f;
        private const float EdgePeak = .7f;
        private const float EdgeRest = .32f;
        private const float EdgeBreath = .08f;
        private const float EdgePeriod = 2.2f;
        private const float EdgePunch = .25f;
        private const float LightStart = .25f;
        private const float LightIn = .45f;
        private const float LightFromScale = .5f;
        private const float GlowAlpha = .55f;
        private const float FlashStart = .4f;
        private const float FlashTime = .35f;
        private const float FlashPeakAt = .35f;  // 번쩍임이 가장 밝은 때(번쩍임 시간에 대한 비율)
        private const float FlashPeak = .8f;
        private const float FlashFromScale = .4f;
        private const float FlashToScale = 1.25f;
        private const float PopStart = .4f;
        private const float PopTime = .55f;
        private const float PopRise = 60;        // 튀어나오기 전 아래로 내려 있는 거리
        private const float PopOvershoot = 14;   // 가장 클 때 위로 솟는 거리
        private const float PopFromScale = .2f;
        private const float PopPeakScale = 1.18f;
        private const float PopSettleScale = .95f;
        private const float AuraAlpha = .35f;
        private const float AuraScale = 1.1f;
        private const float EmbersStart = .7f;
        private const float EmbersIn = .5f;
        private const float NumberStart = .7f;
        private const float RiseTime = .35f;
        private const float RiseDistance = 28;
        private const float RollStart = 1.15f;
        private const float RollTime = .4f;
        private const float RollDistance = 120;
        private const float PunchTime = .3f;
        private const float NumberPunch = .3f;
        private const float CaptionStart = 1.65f;
        private const float HintStart = 2.05f;
        private const float HintAppear = .2f;
        private const float HintPeriod = 1.2f;
        private const float HintMinAlpha = .4f;
        private const float Length = HintStart + HintAppear;

        // ---------- 불티 ----------
        private const int EmberCount = 12;
        private const float EmberBaseY = FlameCenterY + 90;
        private const float EmberRise = 520;
        private const float EmberSway = 26;
        private const float EmberAlpha = .85f;

        private static Sprite _edgeSprite;
        private static Material _numberOutline;       // 숫자용 외곽선 재질. 원본 재질이 바뀌면 새로 만든다.
        private static Material _numberOutlineSource;

        private readonly Image _dim;
        private readonly Image _edge;
        private readonly Image _glow;
        private readonly Image _flash;
        private readonly RectTransform _flameHolder;
        private readonly Vector2 _flameAt;
        private readonly Image _flame;
        private readonly Image _aura;  // 그림이 없으면 null
        private readonly Image[] _embers = new Image[EmberCount];
        private readonly float[] _emberX = new float[EmberCount];
        private readonly float[] _emberPeriod = new float[EmberCount];
        private readonly float[] _emberPhase = new float[EmberCount];
        private readonly float[] _emberSize = new float[EmberCount];
        private readonly TMP_Text _from;
        private readonly TMP_Text _to;
        private readonly Vector2 _fromAt;
        private readonly Vector2 _toAt;
        private readonly CanvasGroup _caption;
        private readonly TMP_Text _hint;
        private float _elapsed;
        private float _clock; // 불이 타는 시간. 끝 모습에서도 흐르도록 연출 시간과 따로 센다

        /// <summary>연출이 끝 모습까지 갔는지.</summary>
        public bool Done => _elapsed >= Length;

        /// <param name="dim">캔버스 전체를 덮는 검은 판. 투명도를 이 연출이 정한다.</param>
        /// <param name="edge">캔버스 전체를 덮는 빈 그림. 이 연출이 가장자리 빛으로 만든다.</param>
        /// <param name="stage">시안 크기(1080×2400)의 빈 층. 검은 판과 가장자리보다 위에 놓인다.</param>
        /// <param name="art">글꼴·도깨비불 그림. 없으면 TMP 기본 글꼴과 단색으로 그린다(EditMode 테스트).</param>
        /// <exception cref="ArgumentNullException">dim·edge·stage·data가 null인 경우.</exception>
        public StreakReveal(Image dim, Image edge, RectTransform stage, WorkbenchHomeArt art, StreakShowData data)
        {
            _dim = dim ? dim : throw new ArgumentNullException(nameof(dim));
            _edge = edge ? edge : throw new ArgumentNullException(nameof(edge));
            if (!stage) throw new ArgumentNullException(nameof(stage));
            if (data == null) throw new ArgumentNullException(nameof(data));

            _edge.sprite = EdgeSprite;
            _edge.type = Image.Type.Sliced;
            _edge.fillCenter = false; // 가운데는 투명하므로 그리지 않는다
            _edge.raycastTarget = false;
            _edge.pixelsPerUnitMultiplier = ScreenEdgeFlash.BorderTexels / EdgeThickness;

            _glow = Centered("Streak Glow", stage, GachaRevealTextures.Glow, LightSky, CenterX, GlowCenterY, GlowSize);

            // 불은 두 겹이다. 튀어나오기는 가운데를 축으로 한 받침이, 일렁임은 아래를 축으로 한 불꽃이 맡는다.
            Sprite flame = art ? art.streakFlame : null;
            _flameHolder = DesignUI.Rect("Streak Flame", stage, CenterX - FlameWidth / 2, FlameCenterY - FlameHeight / 2,
                FlameWidth, FlameHeight);
            WorkbenchUI.MovePivot(_flameHolder, new Vector2(.5f, .5f));
            _flameAt = _flameHolder.anchoredPosition;
            if (flame)
            {
                // 같은 그림을 조금 크게 옅은 하늘색으로 뒤에 깔아 불꽃 둘레의 기운으로 쓴다.
                _aura = DesignUI.Fill("Flame Aura", _flameHolder, flame, LightSky, 0, 0, FlameWidth, FlameHeight);
                WorkbenchUI.MovePivot(_aura.rectTransform, new Vector2(.5f, .3f));
            }
            _flame = DesignUI.Fill("Flame", _flameHolder, flame, LightSky, 0, 0, FlameWidth, FlameHeight);
            WorkbenchUI.MovePivot(_flame.rectTransform, new Vector2(.5f, 0));

            // 불티는 정해 둔 값으로 흩뿌려 늘 같은 모양으로 피어오른다.
            for (int i = 0; i < EmberCount; i++)
            {
                _emberX[i] = ((i * 37) % 13 - 6) / 6f * 140;
                _emberPeriod[i] = 1.5f + (i % 4) * .22f;
                _emberPhase[i] = (float)i / EmberCount + (i % 3) * .07f;
                _emberSize[i] = 22 + (i * 7 % 4) * 7;
                Color color = i % 3 == 0 ? Core : i % 3 == 1 ? LightSky : Sky;
                _embers[i] = Centered("Ember_" + i, stage, GachaRevealTextures.Glow, color, CenterX, EmberBaseY, _emberSize[i]);
            }

            _flash = Centered("Streak Flash", stage, GachaRevealTextures.Glow, Core, CenterX, FlameCenterY, FlashSize);

            // 숫자는 정화 성공 제목과 같은 글꼴·외곽선이다. 늘기 전과 늘어난 숫자를 같은 자리에 겹쳐 두고 굴린다.
            TMP_FontAsset numberFont = art ? (art.successTitleFont ? art.successTitleFont : art.titleFont) : null;
            _from = NumberText("Streak From", stage, numberFont, art, data.From);
            _to = NumberText("Streak To", stage, numberFont, art, data.To);
            _fromAt = _from.rectTransform.anchoredPosition;
            _toAt = _to.rectTransform.anchoredPosition;

            RectTransform caption = DesignUI.Rect("Streak Caption Group", stage, 0, 0, DesignWidth, 0);
            _caption = caption.gameObject.AddComponent<CanvasGroup>();
            _caption.blocksRaycasts = false;
            TMP_Text line = DesignUI.Text("Streak Caption", caption, art ? art.boldFont : null, WorkbenchText.StreakCaption,
                CaptionSize, Color.white, CenterX, CaptionBaseline, DesignWidth - 120);
            if (art && art.noticeOutline) line.fontSharedMaterial = art.noticeOutline;

            _hint = DesignUI.Text("StreakTapHint", stage, art ? art.bodyFont : null, WorkbenchText.TapHint, HintSize,
                Color.white, CenterX, HintBaseline, 900);

            SetTime(0);
        }

        /// <summary>가장자리 빛 그림. 미니게임 경고와 같은 띠를 한 번 만들어 계속 쓴다.</summary>
        private static Sprite EdgeSprite
        {
            get
            {
                if (_edgeSprite) return _edgeSprite;
                Texture2D texture = ScreenEdgeFlash.CreateEdgeTexture();
                texture.hideFlags = HideFlags.DontSave;
                const float border = ScreenEdgeFlash.BorderTexels;
                _edgeSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 100,
                    0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
                _edgeSprite.name = "Streak Edge";
                _edgeSprite.hideFlags = HideFlags.DontSave;
                return _edgeSprite;
            }
        }

        /// <summary>숫자용 외곽선 재질. 성공 제목 재질을 한 번 복사해 외곽선만 줄이고 계속 쓴다.</summary>
        private static Material NumberOutline(Material source)
        {
            if (!source) return null;
            if (_numberOutline && _numberOutlineSource == source) return _numberOutline;
            if (_numberOutline) UnityEngine.Object.DestroyImmediate(_numberOutline);
            _numberOutline = new Material(source) { name = source.name + " (Streak Number)", hideFlags = HideFlags.DontSave };
            _numberOutline.SetFloat(ShaderUtilities.ID_OutlineWidth, NumberOutlineWidth);
            _numberOutline.SetFloat(ShaderUtilities.ID_FaceDilate, NumberFaceDilate);
            ShaderUtilities.UpdateShaderRatios(_numberOutline);
            _numberOutlineSource = source;
            return _numberOutline;
        }

        /// <summary>연출을 deltaTime초 진행한다. 도깨비불이 튀어나올 때 소리를 낸다.</summary>
        public void Advance(float deltaTime)
        {
            float before = _elapsed;
            _clock += deltaTime;
            SetTime(_elapsed + deltaTime);
            // 건물 획득 연출에서 건물이 튀어나올 때와 같은 소리다.
            if (before < PopStart && _elapsed >= PopStart) SoundManager.Play(SoundEffect.BuildingUpgrade);
        }

        /// <summary>끝 모습으로 건너뛴다. 건너뛴 소리는 내지 않는다.</summary>
        public void Skip()
        {
            // 누르기 안내는 끝 모습에서 바로 또렷하게 보인다.
            _clock = Mathf.Max(_clock, HintStart + HintAppear);
            SetTime(Length);
        }

        private void SetTime(float time)
        {
            _elapsed = Mathf.Clamp(time, 0, Length);
            float t = _elapsed;
            float b = _clock;
            // 숫자가 다 올라온 뒤로 흐른 시간. 숫자와 불이 튀는 것은 이때부터다.
            float hit = t - RollStart - RollTime;
            float punch = hit > 0 ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(hit / PunchTime)) : 0;

            _dim.color = new Color(0, 0, 0, DimAlpha * Ease(t / DimIn));

            // 가장자리: 파랗게 번쩍였다가 옅어져 숨 쉬고, 숫자가 튈 때 한 번 더 밝아진다.
            float edgeIn = Ease((t - EdgeStart) / EdgeRise);
            float settle = Ease((t - EdgeStart - EdgeRise) / EdgeSettle);
            float edge = Mathf.Lerp(EdgePeak, EdgeRest, settle) * edgeIn
                + settle * EdgeBreath * Mathf.Sin(Mathf.PI * 2 * b / EdgePeriod) + EdgePunch * punch;
            _edge.color = WithAlpha(Blue, Mathf.Clamp01(edge));

            float light = Ease((t - LightStart) / LightIn);
            float glowScale = Mathf.Lerp(LightFromScale, 1, light) * (1 + .03f * Mathf.Sin(Mathf.PI * 2 * 1.1f * b));
            _glow.rectTransform.localScale = new Vector3(glowScale, glowScale, 1);
            _glow.color = WithAlpha(LightSky, Mathf.Clamp01(GlowAlpha * light * (.85f + .15f * Mathf.Sin(Mathf.PI * 2 * 1.4f * b))
                + .2f * punch));

            float flash = Mathf.Clamp01((t - FlashStart) / FlashTime);
            float flashAlpha = flash <= 0 || flash >= 1 ? 0
                : flash < FlashPeakAt ? FlashPeak * flash / FlashPeakAt
                : FlashPeak * (1 - (flash - FlashPeakAt) / (1 - FlashPeakAt));
            float flashScale = Mathf.Lerp(FlashFromScale, FlashToScale, 1 - (1 - flash) * (1 - flash));
            _flash.rectTransform.localScale = new Vector3(flashScale, flashScale, 1);
            _flash.color = WithAlpha(Core, flashAlpha);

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
            // 불꽃 아이콘은 한 번만 튀어나오고 그 뒤로는 가만히 있다. 일렁임은 뒤에 깐 옅은 기운이 맡는다.
            _flameHolder.localScale = new Vector3(scale, scale, 1);
            _flameHolder.anchoredPosition = _flameAt + new Vector2(0, rise);

            _flame.color = WithAlpha(_flame.sprite ? Color.white : LightSky, alpha);

            // 뒤에 깐 옅은 기운도 모양은 움직이지 않는다. 밝기만 은은하게 숨 쉰다.
            if (_aura)
            {
                _aura.rectTransform.localScale = new Vector3(AuraScale, AuraScale, 1);
                _aura.color = WithAlpha(LightSky, AuraAlpha * alpha * (.8f + .2f * Mathf.Sin(Mathf.PI * 2 * 1.9f * b + .5f)));
            }

            // 불티: 불 몸통에서 흔들리며 피어올라 작아지며 사라진다. 저마다 주기와 시작이 달라 끊이지 않고 오른다.
            float embers = Ease((t - EmbersStart) / EmbersIn);
            for (int i = 0; i < EmberCount; i++)
            {
                float u = Frac(b / _emberPeriod[i] + _emberPhase[i]);
                float x = CenterX + _emberX[i] + EmberSway * Mathf.Sin(Mathf.PI * 2 * (u * 1.2f + _emberPhase[i]));
                float y = EmberBaseY - u * EmberRise;
                RectTransform ember = _embers[i].rectTransform;
                ember.anchoredPosition = new Vector2(x, -y);
                float size = Mathf.Lerp(1, .45f, u);
                ember.localScale = new Vector3(size, size, 1);
                _embers[i].color = WithAlpha(_embers[i].color, embers * EmberAlpha * Mathf.Sin(Mathf.PI * u));
            }

            // 숫자: 늘기 전 일수가 떠오른 뒤 위로 빠지고, 늘어난 일수가 옅은 하늘색으로 아래에서 올라와 튀며 흰색이 된다.
            float shown = Ease((t - NumberStart) / RiseTime);
            float roll = Ease((t - RollStart) / RollTime);
            _from.color = WithAlpha(Color.white, shown * (1 - roll));
            _from.rectTransform.anchoredPosition = _fromAt + new Vector2(0, -(1 - shown) * RiseDistance + roll * RollDistance);
            Color toColor = hit > 0 ? Color.Lerp(LightSky, Color.white, Mathf.Clamp01(hit / PunchTime)) : LightSky;
            _to.color = WithAlpha(toColor, roll);
            _to.rectTransform.anchoredPosition = _toAt + new Vector2(0, -(1 - roll) * RollDistance);
            float numberScale = 1 + NumberPunch * punch;
            _to.rectTransform.localScale = new Vector3(numberScale, numberScale, 1);

            float caption = Ease((t - CaptionStart) / RiseTime);
            _caption.alpha = caption;
            ((RectTransform)_caption.transform).anchoredPosition = new Vector2(0, -(1 - caption) * RiseDistance);

            // 코사인은 1에서 시작하므로 또렷한 상태에서 흐려지기 시작한다. 끝 모습에서도 계속 깜빡인다.
            float hint = b - HintStart;
            float pulse = Mathf.Lerp(HintMinAlpha, 1, .5f + .5f * Mathf.Cos(Mathf.Max(0, hint) * Mathf.PI * 2 / HintPeriod));
            _hint.color = WithAlpha(Color.white, Mathf.Clamp01(hint / HintAppear) * pulse);
        }

        private static TMP_Text NumberText(string name, RectTransform stage, TMP_FontAsset font, WorkbenchHomeArt art, int days)
        {
            TMP_Text text = DesignUI.Text(name, stage, font, days.ToString(), NumberSize, Color.white, CenterX, NumberBaseline,
                NumberWidth);
            Material outline = NumberOutline(art ? art.successTitleOutline : null);
            if (outline) text.fontSharedMaterial = outline;
            PivotOnGlyphs(text);
            return text;
        }

        /// <summary>
        /// 글자가 커졌다 돌아올 때 글자 가운데를 축으로 삼도록 사각형의 축을 보이는 글자의 가운데로 옮긴다. 자리는 그대로다.
        /// 사각형 축은 왼쪽 위라 그대로 키우면 글자가 오른쪽 아래로 밀리고, 사각형 가운데도 글자 가운데가 아니다(기준선이 가운데에 놓인다).
        /// </summary>
        internal static void PivotOnGlyphs(TMP_Text text)
        {
            text.ForceMeshUpdate();
            TMP_TextInfo info = text.textInfo;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo c = info.characterInfo[i];
                if (!c.isVisible) continue;
                // 꼭짓점은 SDF 여백만큼 글자보다 크지만 위아래·좌우로 같은 만큼이라 가운데는 같다.
                minX = Mathf.Min(minX, c.bottomLeft.x);
                minY = Mathf.Min(minY, c.bottomLeft.y);
                maxX = Mathf.Max(maxX, c.topRight.x);
                maxY = Mathf.Max(maxY, c.topRight.y);
            }
            if (minX > maxX) return;
            RectTransform rect = text.rectTransform;
            Rect area = rect.rect;
            var center = new Vector2((minX + maxX) / 2, (minY + maxY) / 2);
            WorkbenchUI.MovePivot(rect, new Vector2((center.x - area.xMin) / area.width, (center.y - area.yMin) / area.height));
        }

        /// <summary>(x, y) 가운데에 놓고 가운데를 축으로 둔 정사각형 그림.</summary>
        private static Image Centered(string name, RectTransform parent, Sprite sprite, Color color, float x, float y, float size)
        {
            Image image = DesignUI.Fill(name, parent, sprite, color, x - size / 2, y - size / 2, size, size);
            image.color = color;
            WorkbenchUI.MovePivot(image.rectTransform, new Vector2(.5f, .5f));
            return image;
        }

        private static float Frac(float value) => value - Mathf.Floor(value);

        private static float Ease(float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(t));

        private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
    }
}
