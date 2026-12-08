using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 상자를 여는 연출(<see cref="GachaReveal"/>)이 누르기와 시간에 따라 기다림 → 열림 → 결과로 넘어가고,
    /// 결과 화면에 받은 도깨비와 가진 정성을 쓰는지 검사합니다. 그림 묶음 없이(단색·기본 글꼴) 그리므로 모양은 보지 않습니다.
    /// </summary>
    public sealed class GachaRevealTests
    {
        private const float CanvasWidth = 540;
        private const float CanvasHeight = 1200;

        private GameObject _canvas;
        private RectTransform _parent;
        private GachaReveal _reveal;

        private static readonly GachaRevealData Fresh = new GachaRevealData(9, true, false, "조선", "조선, 참새를 올려다보는 눈");
        private static readonly GachaRevealData Duplicate =
            new GachaRevealData(2, true, true, "삼국", "향산이", 1000, (200, 1200), DokkaebiLook.Color);

        [SetUp]
        public void SetUp()
        {
            _canvas = new GameObject("Reveal Canvas", typeof(RectTransform), typeof(Canvas));
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            _parent = (RectTransform)_canvas.transform;
            _parent.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);
            UIFactory.Rect("Earlier Sibling", _parent, Vector2.zero, Vector2.one);
            _reveal = new GachaReveal(_parent, null, null);
        }

        [TearDown]
        public void TearDown()
        {
            if (_canvas) Object.DestroyImmediate(_canvas);
        }

        // 시간을 흘린다. Tick은 한 번에 0.1초까지만 흘리므로 잘게 나눈다.
        private void Run(float seconds)
        {
            for (float t = 0; t < seconds; t += .05f) _reveal.Tick(.05f);
        }

        private static bool Shown(Component component) => component.gameObject.activeInHierarchy;

        [Test]
        public void StartsHiddenAndBeginShowsTheClosedBoxOnTop()
        {
            Assert.That(_reveal.Visible, Is.False);
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Hidden));
            Assert.That(_reveal.DimLevel, Is.EqualTo(0));

            UIFactory.Rect("Later Sibling", _parent, Vector2.zero, Vector2.one);
            _reveal.Begin();

            Assert.That(_reveal.Visible, Is.True);
            Assert.That(_reveal.Root.GetSiblingIndex(), Is.EqualTo(_parent.childCount - 1), "다른 화면 위에 덮는다");
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Waiting));
            Assert.That(_reveal.DimLevel, Is.GreaterThan(0), "첫 프레임부터 셸에 어둡게 해 달라고 알린다");
            Assert.That(Shown(_reveal.Crystal), Is.True, "닫힌 상자");
            Assert.That(Shown(_reveal.CrystalTop), Is.False);
            Assert.That(Shown(_reveal.Silhouette), Is.False);
            Assert.That(Shown(_reveal.Portrait), Is.False);
            Assert.That(Shown(_reveal.Title), Is.False);
            Assert.That(Shown(_reveal.CloseButton), Is.False, "기다리는 동안에는 닫을 수 없다");
            Assert.That(_reveal.Hint.text, Is.EqualTo(GachaDataBuilder.RevealTapHint), "기다리는 동안은 「터치하세요」");
            Assert.That(_reveal.TapButton.targetGraphic.raycastTarget, Is.True, "투명한 누르는 자리도 누르기를 받는다");
            Assert.That(((RectTransform)_reveal.TapButton.transform).rect.size, Is.EqualTo(_parent.rect.size), "화면 어디든 누른다");

            Run(.5f);
            Assert.That(_reveal.DimLevel, Is.EqualTo(GachaReveal.MaxDim).Within(.0001f), "시안의 검정 70%");
            // 막은 시안(감마 공간에서 섞음)과 같은 어둡기로 보이게 색 공간에 맞춘 투명도로 그린다. 바탕을 (1 - 70%)배로 어둡게 한다.
            float alpha = _reveal.Root.Find("Dim").GetComponent<UnityEngine.UI.Image>().color.a;
            float multiply = 1 - GachaReveal.MaxDim;
            Assert.That(alpha, Is.EqualTo(QualitySettings.activeColorSpace == ColorSpace.Linear
                ? 1 - Mathf.GammaToLinearSpace(multiply) : GachaReveal.MaxDim).Within(.0001f));
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Waiting), "누르기 전에는 열지 않는다");
        }

        /// <summary>닫힌 상자는 바닥 꼭짓점을 축으로 좌우로 흔들린다.</summary>
        [Test]
        public void TheClosedBoxSways()
        {
            _reveal.Begin(Fresh);
            var crystal = (RectTransform)_reveal.Crystal.transform.parent;
            Assert.That(crystal.pivot, Is.EqualTo(new Vector2(.5f, 0)), "바닥 꼭짓점이 축");

            float left = 0, right = 0;
            for (int i = 0; i < 60; i++)
            {
                _reveal.Tick(.05f);
                float angle = Mathf.DeltaAngle(0, crystal.localEulerAngles.z);
                left = Mathf.Min(left, angle);
                right = Mathf.Max(right, angle);
            }
            Assert.That(left, Is.LessThan(-2), "왼쪽으로 기운다");
            Assert.That(right, Is.GreaterThan(2), "오른쪽으로 기운다");
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Waiting));
        }

        /// <summary>결과가 오기 전에 누르면 열기로만 해 두고, 결과가 오면 바로 열린 뒤 시간이 지나면 결과로 넘어가는지 검사합니다.</summary>
        [Test]
        public void TapBeforeTheOutcomeOpensAsSoonAsItArrives()
        {
            _reveal.Begin();
            _reveal.Tap();
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Waiting), "결과 없이는 열 수 없다");
            Assert.That(_reveal.OpenWhenReady, Is.True);
            Assert.That(Shown(_reveal.Hint), Is.False, "이미 눌렀으면 안내를 거둔다");

            _reveal.SetOutcome(Fresh);
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Opening));
            Assert.That(Shown(_reveal.Hint), Is.True);
            Assert.That(_reveal.Hint.text, Is.EqualTo(GachaDataBuilder.RevealHint), "여는 동안은 건너뛸 수 있다고 알린다");

            Run(.3f);
            Assert.That(Shown(_reveal.Crystal), Is.False, "상자가 갈라졌다");
            Assert.That(Shown(_reveal.CrystalTop), Is.True);
            Assert.That(Shown(_reveal.CrystalBottom), Is.True);
            Assert.That(Shown(_reveal.Silhouette), Is.True, "정체 모를 도깨비가 드러난다");
            Assert.That(_reveal.ParticleCount, Is.GreaterThan(0), "빛 조각이 튄다");
            float topY = _reveal.CrystalTop.transform.parent.localPosition.y;
            float bottomY = _reveal.CrystalBottom.transform.parent.localPosition.y;

            Run(.5f);
            Assert.That(_reveal.CrystalTop.transform.parent.localPosition.y, Is.GreaterThan(topY), "위 조각은 올라간다");
            Assert.That(_reveal.CrystalBottom.transform.parent.localPosition.y, Is.LessThan(bottomY), "아래 조각은 내려간다");

            Run(.5f);
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Result), "번쩍이면 결과로 넘어간다");
        }

        /// <summary>결과를 받아 둔 채 기다리면 한 번 눌러 열리고, 여는 중에 누르면 결과로 건너뛰는지 검사합니다.</summary>
        [Test]
        public void TapsOpenThenSkipToTheResult()
        {
            _reveal.Begin(Duplicate);
            Run(.2f);
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Waiting));
            Assert.That(_reveal.Hint.text, Is.EqualTo(GachaDataBuilder.RevealTapHint));

            _reveal.TapButton.onClick.Invoke();
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Opening));
            Assert.That(_reveal.Hint.text, Is.EqualTo(GachaDataBuilder.RevealHint));
            _reveal.TapButton.onClick.Invoke();
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Result), "「터치하면 바로 넘어가요」");
            Assert.That(Shown(_reveal.Hint), Is.False, "결과에서는 안내를 거둔다");
        }

        /// <summary>상자가 벌어지는 순간에만 한 번 강하게 떨고, 설정의 진동을 끄면 떨지 않는지 검사합니다.</summary>
        [Test]
        public void OpeningTheBoxVibratesOnce()
        {
            var settings = new GameSettings(new MemoryPreferenceStore());
            GameSettings.UseForTests(settings);
            var patterns = new List<HapticPattern>();
            Haptics.VibrateOverride = patterns.Add;
            try
            {
                _reveal.Begin(Duplicate);
                Run(.2f);
                Assert.That(patterns, Is.Empty, "기다리는 동안은 떨지 않는다");
                _reveal.TapButton.onClick.Invoke();
                Assert.That(patterns, Is.EqualTo(new[] { HapticPattern.Heavy }), "벌어지는 순간 쿵");
                _reveal.TapButton.onClick.Invoke();
                Assert.That(patterns, Has.Count.EqualTo(1), "결과로 넘어갈 때는 떨지 않는다");

                _reveal.Hide();
                settings.SetVibration(false);
                _reveal.Begin(Duplicate);
                _reveal.TapButton.onClick.Invoke();
                Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Opening));
                Assert.That(patterns, Has.Count.EqualTo(1), "진동을 끄면 떨지 않는다");
            }
            finally
            {
                Haptics.VibrateOverride = null;
                GameSettings.UseForTests(null);
            }
        }

        /// <summary>
        /// 이미 가진 도깨비의 결과 화면이 제목·시대·이름·가진 정성·안내를 쓰고, 등장이 끝나야 닫기가 눌리며,
        /// 누르면 정성 세기까지 남은 등장을 끝내는지 검사합니다.
        /// </summary>
        [Test]
        public void DuplicateResultShowsTheSpiritAndClosesOnlyByItsButton()
        {
            int closed = 0;
            _reveal.CloseClicked += () => closed++;
            _reveal.Begin(Duplicate);
            _reveal.Tap();
            _reveal.Tap();

            Assert.That(_reveal.Title.text, Is.EqualTo(GachaDataBuilder.RevealTitle));
            Assert.That(_reveal.EraLabel.text, Is.EqualTo("삼국"));
            Assert.That(Shown(_reveal.EraChip), Is.True);
            Assert.That(_reveal.NameLabel.text, Is.EqualTo("향산이"));
            Assert.That(Shown(_reveal.JeongseongChip), Is.True);
            Assert.That(_reveal.AmountLabel.text, Is.EqualTo("200"), "받기 전 값에서 센다");
            Assert.That(_reveal.NoteLabel.text, Is.EqualTo(GachaDataBuilder.RevealNote));
            Assert.That(Shown(_reveal.NoteLabel), Is.True);
            Assert.That(Shown(_reveal.Portrait), Is.True);
            Assert.That(Shown(_reveal.NewBadge), Is.False, "이미 가진 도깨비에는 N 딱지가 없다");
            Assert.That(Shown(_reveal.PurifyButton), Is.False);
            Assert.That(_reveal.CloseButton.IsInteractable(), Is.False, "등장 중에는 닫기를 누를 수 없다");

            _reveal.Tap();
            Assert.That(_reveal.ResultEnd, Is.EqualTo(GachaReveal.CountStart + GachaReveal.CountLength + GachaReveal.PunchLength)
                .Within(.0001f));
            Assert.That(_reveal.StageTime, Is.EqualTo(_reveal.ResultEnd), "누르면 정성 세기까지 남은 등장을 끝낸다");
            Assert.That(_reveal.AmountLabel.text, Is.EqualTo("1,200"), "지금 가진 정성");
            Assert.That(_reveal.JeongseongChip.transform.parent.localScale.x, Is.EqualTo(1).Within(.0001f), "튄 뒤 제 크기");
            Assert.That(Shown(_reveal.GainLabel), Is.False, "\"+N\"도 사라졌다");
            Assert.That(_reveal.CloseButton.IsInteractable(), Is.True);
            Assert.That(_reveal.Title.maxVisibleCharacters, Is.GreaterThanOrEqualTo(GachaDataBuilder.RevealTitle.Length));
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Result), "화면을 눌러서는 닫히지 않는다");
            Assert.That(closed, Is.EqualTo(0));

            _reveal.CloseButton.onClick.Invoke();
            Assert.That(closed, Is.EqualTo(1));
        }

        /// <summary>
        /// 가진 정성은 작업대 정화 성공의 알약처럼 칩이 떠오른 뒤 받기 전 값에서 세어 올리고 다 세면 한 번 튀며,
        /// 받은 만큼 "+N"이 떠올랐다 사라지는지 검사합니다.
        /// </summary>
        [Test]
        public void JeongseongCountsUpThenPunchesWhileTheGainFloats()
        {
            _reveal.Begin(Duplicate);
            _reveal.Tap();
            _reveal.Tap();
            var chip = (RectTransform)_reveal.JeongseongChip.transform.parent;
            var gain = (RectTransform)_reveal.GainLabel.transform;

            Run(GachaReveal.CountStart - .1f);
            Assert.That(_reveal.AmountLabel.text, Is.EqualTo("200"), "칩이 떠오르는 동안은 세지 않는다");
            Assert.That(Shown(_reveal.GainLabel), Is.False);

            Run(.3f);
            int counting = int.Parse(_reveal.AmountLabel.text.Replace(",", ""));
            Assert.That(counting, Is.GreaterThan(200).And.LessThan(1200), "세는 중");
            Assert.That(Shown(_reveal.GainLabel), Is.True);
            Assert.That(_reveal.GainLabel.text, Is.EqualTo("+1,000"));
            Assert.That(_reveal.GainLabel.color.a, Is.GreaterThan(.5f));
            float gainY = gain.anchoredPosition.y;

            Run(.4f);
            Assert.That(gain.anchoredPosition.y, Is.GreaterThan(gainY), "\"+N\"은 떠오른다");
            Assert.That(int.Parse(_reveal.AmountLabel.text.Replace(",", "")), Is.GreaterThanOrEqualTo(counting), "줄지 않는다");

            // 다 세면(CountStart + CountLength) 칩이 커졌다 돌아온다.
            Run(GachaReveal.CountStart + GachaReveal.CountLength + GachaReveal.PunchLength / 2 - _reveal.StageTime);
            Assert.That(_reveal.AmountLabel.text, Is.EqualTo("1,200"));
            Assert.That(chip.localScale.x, Is.GreaterThan(1.05f), "다 세면 튄다");

            Run(_reveal.ResultEnd - _reveal.StageTime + .1f);
            Assert.That(chip.localScale.x, Is.EqualTo(1).Within(.0001f));
            Assert.That(Shown(_reveal.GainLabel), Is.False, "\"+N\"은 사라진다");
        }

        /// <summary>
        /// 새 도깨비는 정화하기 전이라 실루엣에 N 딱지가 붙고 별칭과 「유물 정화하러 가기」를 보이며 정성 칩·안내는 없고,
        /// 정화하러 가기를 누르면 그 유물을 알리는지 검사합니다.
        /// </summary>
        [Test]
        public void NewSpiritShowsTheBadgeAndPurifyInsteadOfJeongseong()
        {
            int purified = 0, closed = 0;
            _reveal.PurifyClicked += relicId => purified = relicId;
            _reveal.CloseClicked += () => closed++;
            _reveal.Begin(Fresh);
            _reveal.Tap();
            _reveal.Tap();

            Assert.That(_reveal.EraLabel.text, Is.EqualTo("조선"));
            Assert.That(_reveal.NameLabel.text, Is.EqualTo("조선, 참새를 올려다보는 눈"));
            Assert.That(Shown(_reveal.Portrait), Is.True, "실루엣");
            Assert.That(Shown(_reveal.NewBadge), Is.True, "N 딱지");
            Assert.That(_reveal.NewBadge.transform.parent.localScale.x, Is.EqualTo(0).Within(.0001f), "실루엣이 앉은 뒤 튀어나온다");
            Assert.That(Shown(_reveal.JeongseongChip), Is.False, "새 도깨비는 정성 칩이 없다");
            Assert.That(Shown(_reveal.GainLabel), Is.False);
            Assert.That(Shown(_reveal.NoteLabel), Is.False);
            Assert.That(Shown(_reveal.PurifyButton), Is.True);
            Assert.That(_reveal.PurifyButton.IsInteractable(), Is.False, "등장 중에는 누를 수 없다");
            Assert.That(_reveal.PurifyButton.GetComponentInChildren<TMPro.TMP_Text>().text, Is.EqualTo(GachaDataBuilder.PurifyLabel));

            Run(1f);
            Assert.That(_reveal.NewBadge.transform.parent.localScale.x, Is.EqualTo(1).Within(.0001f));
            Assert.That(_reveal.ResultEnd, Is.EqualTo(GachaReveal.ResultEntrance), "셀 정성이 없다");
            Assert.That(_reveal.PurifyButton.IsInteractable(), Is.True);
            Assert.That(_reveal.CloseButton.IsInteractable(), Is.True);

            _reveal.PurifyButton.onClick.Invoke();
            Assert.That(purified, Is.EqualTo(9), "그 유물로 정화하러 간다");
            Assert.That(closed, Is.EqualTo(0));
        }

        /// <summary>
        /// 새 도깨비는 작업대 그림이 있으면 공통 실루엣 대신 작업대가 만든 틈을 메운 실루엣을 검게 칠하고 그 뒤에 작업대와 같은
        /// 흰 빛(투명도 0.6, 원본보다 사방 GlowMargin만큼 큰 그림을 같은 배율로)을 깔아 뽑은 직후 작업대와 같은 모습이고,
        /// N 딱지는 그림이 들어간 자리의 왼쪽 위에 붙는지, 이미 가진 도깨비는 원래 초상에 빛이 없고,
        /// 작업대 그림이 없는 새 도깨비는 공통 실루엣인지 검사합니다.
        /// </summary>
        [Test]
        public void NewSpiritUsesTheWorkbenchSilhouetteWithItsGlow()
        {
            var created = new List<Object>();
            Sprite NewSprite(int width, int height)
            {
                var texture = new Texture2D(width, height);
                Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f));
                created.Add(texture);
                created.Add(sprite);
                return sprite;
            }

            try
            {
                var workbench = ScriptableObject.CreateInstance<WorkbenchHomeArt>();
                created.Add(workbench);
                Sprite original = NewSprite(200, 400), silhouette = NewSprite(200, 400),
                    glow = NewSprite(200 + WorkbenchHomeArt.GlowMargin * 2, 400 + WorkbenchHomeArt.GlowMargin * 2);
                workbench.portraits.Add(new WorkbenchHomeArt.Portrait
                    { relicId = 9, sprite = original, silhouette = silhouette, glow = glow });
                Sprite owned = NewSprite(300, 300);
                workbench.portraits.Add(new WorkbenchHomeArt.Portrait { relicId = 2, sprite = owned });
                var art = ScriptableObject.CreateInstance<GachaRevealArt>();
                created.Add(art);
                Sprite generic = NewSprite(414, 440);
                art.ConfigureCrystal(null, null, null, generic);
                art.ConfigureResult(null, null, null, workbench);
                var reveal = new GachaReveal(_parent, art, null);

                reveal.Begin(Fresh);
                reveal.Tap();
                reveal.Tap();
                Assert.That(reveal.Portrait.sprite, Is.SameAs(silhouette), "작업대가 만든 실루엣");
                Assert.That((Color32)reveal.Portrait.color, Is.EqualTo((Color32)Color.black), "작업대처럼 검게 칠한다");
                Assert.That(Shown(reveal.PortraitGlow), Is.True);
                Assert.That(reveal.PortraitGlow.sprite, Is.SameAs(glow));
                Assert.That(reveal.PortraitGlow.color.a, Is.EqualTo(.6f).Within(.0001f), "작업대와 같은 투명도");
                Assert.That(reveal.PortraitGlow.transform.GetSiblingIndex(),
                    Is.LessThan(reveal.Portrait.transform.GetSiblingIndex()), "빛은 실루엣 뒤");
                // 200×400을 442×440 틀에 비율을 지켜 넣으면 1.1배(220×440). 빛은 사방 30px도 1.1배로 키운다.
                Assert.That(reveal.PortraitGlow.rectTransform.sizeDelta.x, Is.EqualTo(286).Within(.01f));
                Assert.That(reveal.PortraitGlow.rectTransform.sizeDelta.y, Is.EqualTo(506).Within(.01f));
                // N 딱지 가운데는 그림 왼쪽 위(111, 0)에서 그림 크기의 (98.5/414, 93.5/440)만큼 안쪽.
                var badge = (RectTransform)reveal.NewBadge.transform.parent;
                Assert.That(badge.anchoredPosition.x, Is.EqualTo(111 + 220 * 98.5f / 414).Within(.01f));
                Assert.That(badge.anchoredPosition.y, Is.EqualTo(-93.5f).Within(.01f));

                reveal.SetOutcome(Duplicate);
                Assert.That(reveal.Portrait.sprite, Is.SameAs(owned), "가진 도깨비는 초상");
                Assert.That((Color32)reveal.Portrait.color, Is.EqualTo((Color32)Color.white));
                Assert.That(Shown(reveal.PortraitGlow), Is.False);

                reveal.SetOutcome(new GachaRevealData(10, true, false, "조선", "그림 없는 도깨비"));
                Assert.That(reveal.Portrait.sprite, Is.SameAs(generic), "작업대 그림이 없으면 공통 실루엣");
                Assert.That(Shown(reveal.PortraitGlow), Is.False);
                Assert.That(Shown(reveal.NewBadge), Is.True);
            }
            finally
            {
                foreach (Object item in created) Object.DestroyImmediate(item);
            }
        }

        /// <summary>
        /// 이미 가진 도깨비는 작업대의 지금 모습대로 그리는지 검사합니다. 봉인 중이면 작업대 실루엣을 검게 칠하고 흰 빛을 깔며,
        /// 봉인을 풀었으면 원본을 흑백 재질로(재질이 없으면 작업대처럼 회색), 기억을 되찾았거나 최초 정화를 마쳤으면 원래 색이고
        /// 선명도의 모습(흐려짐·재봉인)이 와도 원래 색입니다. 모습을 모르면 실루엣이라 완성된 초상을 미리 보이지 않습니다.
        /// </summary>
        [Test]
        public void DuplicateFollowsTheWorkbenchLook()
        {
            var created = new List<Object>();
            Sprite NewSprite(int width, int height)
            {
                var texture = new Texture2D(width, height);
                Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f));
                created.Add(texture);
                created.Add(sprite);
                return sprite;
            }

            try
            {
                var workbench = ScriptableObject.CreateInstance<WorkbenchHomeArt>();
                created.Add(workbench);
                Sprite original = NewSprite(200, 400), silhouette = NewSprite(200, 400),
                    glow = NewSprite(200 + WorkbenchHomeArt.GlowMargin * 2, 400 + WorkbenchHomeArt.GlowMargin * 2);
                workbench.portraits.Add(new WorkbenchHomeArt.Portrait
                    { relicId = 4, sprite = original, silhouette = silhouette, glow = glow });
                var grayscale = new Material(Shader.Find("UI/Default"));
                created.Add(grayscale);
                workbench.grayscale = grayscale;
                var art = ScriptableObject.CreateInstance<GachaRevealArt>();
                created.Add(art);
                art.ConfigureResult(null, null, null, workbench);
                var reveal = new GachaReveal(_parent, art, null);
                GachaRevealData Owned(DokkaebiLook look) => new GachaRevealData(4, true, true, "고려", "석류동이", 5, (0, 5), look);

                reveal.Begin(Owned(DokkaebiLook.Silhouette));
                reveal.Tap();
                reveal.Tap();
                Assert.That(reveal.Portrait.sprite, Is.SameAs(silhouette), "봉인 중이면 작업대가 만든 실루엣");
                Assert.That((Color32)reveal.Portrait.color, Is.EqualTo((Color32)Color.black));
                Assert.That(Shown(reveal.PortraitGlow), Is.True, "작업대처럼 흰 빛");
                Assert.That(reveal.PortraitGlow.sprite, Is.SameAs(glow));
                // 200×400을 중복 자리(442×440)에 비율을 지켜 넣으면 1.1배. 빛은 사방 30px도 1.1배로 키운다.
                Assert.That(reveal.PortraitGlow.rectTransform.sizeDelta.x, Is.EqualTo(286).Within(.01f));
                Assert.That(Shown(reveal.NewBadge), Is.False, "N 딱지는 새 도깨비만");
                Assert.That(Shown(reveal.JeongseongChip), Is.True, "정성으로 바뀐 것은 그대로");

                reveal.SetOutcome(Owned(DokkaebiLook.Form));
                Assert.That(reveal.Portrait.sprite, Is.SameAs(original), "봉인을 풀면 원본을");
                Assert.That(reveal.Portrait.material, Is.SameAs(grayscale), "작업대의 흑백 재질로 그린다");
                Assert.That((Color32)reveal.Portrait.color, Is.EqualTo((Color32)Color.white));
                Assert.That(Shown(reveal.PortraitGlow), Is.False);

                reveal.SetOutcome(Owned(DokkaebiLook.Color));
                Assert.That(reveal.Portrait.sprite, Is.SameAs(original));
                Assert.That(reveal.Portrait.material, Is.SameAs(reveal.Portrait.defaultMaterial), "원래 색은 흑백 재질을 걷는다");
                Assert.That((Color32)reveal.Portrait.color, Is.EqualTo((Color32)Color.white));

                foreach (DokkaebiLook clarity in new[] { DokkaebiLook.Faded, DokkaebiLook.Resealed })
                {
                    reveal.SetOutcome(Owned(clarity));
                    Assert.That(reveal.Portrait.sprite, Is.SameAs(original), clarity + "도 기본 초상");
                    Assert.That(reveal.Portrait.material, Is.SameAs(reveal.Portrait.defaultMaterial));
                    Assert.That((Color32)reveal.Portrait.color, Is.EqualTo((Color32)Color.white), "반투명으로 흐리지 않는다");
                }

                reveal.SetOutcome(new GachaRevealData(4, true, true, "고려", "석류동이", 5));
                Assert.That(reveal.Data.Look, Is.EqualTo(DokkaebiLook.Silhouette), "모습을 모르면 실루엣");
                Assert.That(reveal.Portrait.sprite, Is.SameAs(silhouette));
                Assert.That((Color32)reveal.Portrait.color, Is.EqualTo((Color32)Color.black));

                workbench.grayscale = null;
                reveal.SetOutcome(Owned(DokkaebiLook.Form));
                Assert.That(reveal.Portrait.material, Is.SameAs(reveal.Portrait.defaultMaterial));
                Assert.That(reveal.Portrait.color.r, Is.EqualTo(.6f).Within(.001f), "흑백 재질이 없으면 작업대처럼 회색");
            }
            finally
            {
                foreach (Object item in created) Object.DestroyImmediate(item);
            }
        }

        /// <summary>
        /// 모르는 유물이면 시대 칩을, 가진 정성을 모르면 정성 칩을 그리지 않되 받은 만큼은 떠오르고,
        /// 결과 화면이 떠 있는 동안 받은 결과는 바로 고쳐 쓰는지 검사합니다.
        /// </summary>
        [Test]
        public void UnknownSpiritHasNoEraChipAndUnknownBalanceHasNoJeongseongChip()
        {
            _reveal.Begin(new GachaRevealData(9999, false, true, "", GachaDataBuilder.UnknownSpirit, 10));
            _reveal.Tap();
            _reveal.Tap();

            Assert.That(Shown(_reveal.EraChip), Is.False);
            Assert.That(_reveal.NameLabel.text, Is.EqualTo(GachaDataBuilder.UnknownSpirit));
            Assert.That(Shown(_reveal.JeongseongChip), Is.False, "가진 정성을 모르면 칩을 그리지 않는다");
            Run(GachaReveal.CountStart + .2f);
            Assert.That(Shown(_reveal.GainLabel), Is.True, "받은 만큼은 떠오른다");
            Assert.That(_reveal.GainLabel.text, Is.EqualTo("+10"));

            _reveal.SetOutcome(Fresh);
            Assert.That(Shown(_reveal.EraChip), Is.True);
            Assert.That(_reveal.NameLabel.text, Is.EqualTo("조선, 참새를 올려다보는 눈"));
            Assert.That(Shown(_reveal.NewBadge), Is.True);
            Assert.That(Shown(_reveal.GainLabel), Is.False);
        }

        /// <summary>시안 틀은 화면 비율과 상관없이 시안 전체가 들어오게 가로·세로 가운데 작은 배율로 줄이는지 검사합니다.</summary>
        [Test]
        public void TheFrameFitsTheWholeDesignInsideTheScreen()
        {
            _reveal.Begin();
            _reveal.Relayout();
            Assert.That(_reveal.Frame.localScale.x, Is.EqualTo(CanvasHeight / GachaReveal.DesignHeight).Within(.0001f),
                "540×1200은 세로가 맞닿는다");
            Assert.That(_reveal.Frame.sizeDelta, Is.EqualTo(new Vector2(GachaReveal.DesignWidth, GachaReveal.DesignHeight)));

            _parent.sizeDelta = new Vector2(540, 1600);
            _reveal.Relayout();
            Assert.That(_reveal.Frame.localScale.x, Is.EqualTo(540 / GachaReveal.DesignWidth).Within(.0001f), "긴 화면은 가로가 맞닿는다");
            Assert.That(_reveal.Root.rect.size, Is.EqualTo(_parent.rect.size), "어두운 막은 화면 전체");
        }

        /// <summary>시간이 한꺼번에 흘러도(멈췄다 돌아온 프레임) 한 번에 0.1초만 흘리고, 감추면 막과 빛 조각을 거두는지 검사합니다.</summary>
        [Test]
        public void LongFramesAreClampedAndHideClearsEverything()
        {
            _reveal.Begin(Fresh);
            _reveal.Tap();
            _reveal.Tick(5);
            Assert.That(_reveal.StageTime, Is.EqualTo(.1f).Within(.0001f));
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Opening), "긴 프레임 하나로 결과까지 건너뛰지 않는다");
            Run(.3f);
            Assert.That(_reveal.ParticleCount, Is.GreaterThan(0));

            _reveal.Hide();
            Assert.That(_reveal.Visible, Is.False);
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Hidden));
            Assert.That(_reveal.DimLevel, Is.EqualTo(0));
            Assert.That(_reveal.ParticleCount, Is.EqualTo(0));
            Assert.That(_reveal.Data, Is.Null);

            _reveal.Tap();
            _reveal.Tick(.1f);
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Hidden), "감춘 뒤의 누르기와 시간은 무시한다");

            _reveal.Begin();
            Assert.That(_reveal.Current, Is.EqualTo(GachaReveal.Stage.Waiting), "다시 띄우면 처음부터");
            Assert.That(_reveal.OpenWhenReady, Is.False);
        }

        [Test]
        public void ShakeSoundStartsWithEveryRattle()
        {
            Assert.That(GachaReveal.RattleStarts(.4f, .45f), Is.True, "등장이 끝나는 순간 첫 덜컹임");
            Assert.That(GachaReveal.RattleStarts(.3f, .4f), Is.False, "등장 중에는 덜컹이지 않는다");
            Assert.That(GachaReveal.RattleStarts(.45f, .5f), Is.False, "덜컹이는 동안 다시 내지 않는다");
            Assert.That(GachaReveal.RattleStarts(3f, 3.1f), Is.True, "2.6초 뒤 다음 덜컹임");
            Assert.That(GachaReveal.RattleStarts(3.1f, 3.2f), Is.False);
            Assert.That(GachaReveal.RattleStarts(1f, 1f), Is.False, "시간이 흐르지 않으면 내지 않는다");

            int count = 0;
            for (float t = 0; t < 6; t += .05f)
                if (GachaReveal.RattleStarts(t, t + .05f)) count++;
            Assert.That(count, Is.EqualTo(3), "0.45·3.05·5.65초에 한 번씩");
        }

        [Test]
        public void SetOutcomeRejectsNull()
        {
            _reveal.Begin();
            Assert.Throws<System.ArgumentNullException>(() => _reveal.SetOutcome(null));
            Assert.Throws<System.ArgumentNullException>(() => new GachaReveal(null, null, null));
        }
    }
}
