using System.Linq;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 타이틀 화면의 규칙과 설정을 확인한다: 진행 막대가 따르는 값, 홈이 준비된 때, 구멍에 대상을 세우는 계산,
    /// 시안 자리에 그린 그림, 빌드가 타이틀 씬에서 시작하는지, 타이틀 씬이 쓸 그림을 물고 있는지. 실제로 셸 위에서 도는 흐름은 Play 테스트가 본다.
    /// </summary>
    public sealed class LoadingScreenTests
    {
        private const string LoadingScene = "Assets/Jamkkaebi/Scenes/Loading.unity";

        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root) Object.DestroyImmediate(_root);
            _root = null;
        }

        // ---------- 진행 막대와 넘어가는 때 ----------

        [Test]
        public void ProgressFillsInOrderOfSceneShellAndHome()
        {
            Assert.That(LoadingScreen.Progress(0f, false, false), Is.EqualTo(0f));
            Assert.That(LoadingScreen.Progress(0.45f, false, false), Is.EqualTo(0.3f).Within(0.001f), "씬 읽기는 막대의 앞쪽만 채운다");
            Assert.That(LoadingScreen.Progress(0.9f, false, false), Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(LoadingScreen.Progress(0.9f, true, false), Is.EqualTo(0.85f).Within(0.001f), "셸이 준비되면 더 찬다");
            Assert.That(LoadingScreen.Progress(0.9f, true, true), Is.EqualTo(1f), "홈이 준비돼야 다 찬다");
            Assert.That(LoadingScreen.Progress(5f, false, false), Is.EqualTo(0.6f).Within(0.001f), "씬 읽기 값이 넘쳐도 제 몫을 넘지 않는다");
            Assert.That(LoadingScreen.Progress(-1f, false, false), Is.EqualTo(0f));
        }

        [Test]
        public void HomeIsReadyAfterTheIntroAndOnceTheLayoutLoadsFailsOrTimesOut()
        {
            Assert.That(LoadingScreen.HomeReady(false, false, false, false, 99), Is.False, "등장 연출이 끝나기 전에는 도깨비가 보이지 않는다");
            Assert.That(LoadingScreen.HomeReady(true, false, false, false, 0), Is.True, "모의 모드는 읽을 배치가 없다");
            Assert.That(LoadingScreen.HomeReady(true, true, false, false, 0), Is.False, "서버 배치를 기다린다");
            Assert.That(LoadingScreen.HomeReady(true, true, true, false, 0), Is.True);
            Assert.That(LoadingScreen.HomeReady(true, true, false, true, 0), Is.True, "실패하면 있는 그대로 시작한다");
            Assert.That(LoadingScreen.HomeReady(true, true, false, false, LoadingScreen.HomeDataTimeout), Is.True, "너무 오래 걸리면 시작한다");
        }

        // ---------- 구멍에 세우기 ----------

        [Test]
        public void FrameStandsTheTargetInsideTheHole()
        {
            var target = new GameObject("Target").transform;
            _root = target.gameObject;
            const float aspect = 1080f / 2400f;
            // 시안 그대로의 화면: 구멍은 가로 가운데, 아래 끝은 위에서 1739(아래에서 661), 높이 757.
            float bottom = 661f / 2400f, height = 757f / 2400f;

            TitleFocus.Frame(new TitleFocus.Target(target, .45f, 0), aspect, .5f, bottom, height, out float zoom, out Vector2 anchor);

            float size = ExhibitionCameraController.CalculateFocusOrthographicSize(aspect, zoom);
            Assert.That(.45f / (2 * size), Is.EqualTo(height * TitleFocus.BodyShareOfHole).Within(0.001f), "몸이 구멍 높이의 정한 몫을 차지한다");
            Assert.That(anchor.x, Is.EqualTo(.5f));
            Assert.That(anchor.y, Is.EqualTo(bottom + height * TitleFocus.FeetAboveHoleBottom).Within(0.0001f), "발은 구멍 아래 끝 조금 위");
        }

        [Test]
        public void FrameRaisesThePivotWhenThePictureReachesBelowIt()
        {
            var target = new GameObject("Target").transform;
            _root = target.gameObject;
            const float aspect = 1080f / 2400f;

            TitleFocus.Frame(new TitleFocus.Target(target, .5f, 0), aspect, .5f, .2f, .3f, out float zoom, out Vector2 feet);
            TitleFocus.Frame(new TitleFocus.Target(target, .5f, .1f), aspect, .5f, .2f, .3f, out float same, out Vector2 raised);

            float worldScreen = 2 * ExhibitionCameraController.CalculateFocusOrthographicSize(aspect, zoom);
            Assert.That(same, Is.EqualTo(zoom));
            Assert.That(raised.y - feet.y, Is.EqualTo(.1f / worldScreen).Within(0.0001f), "그림 아래 끝이 발 자리에 온다");
        }

        [Test]
        public void FrameKeepsTheZoomWithinTheDetailScreenRange()
        {
            var target = new GameObject("Target").transform;
            _root = target.gameObject;

            TitleFocus.Frame(new TitleFocus.Target(target, 100f, 0), .45f, .5f, .2f, .3f, out float far, out _);
            TitleFocus.Frame(new TitleFocus.Target(target, .001f, 0), .45f, .5f, .2f, .3f, out float near, out _);

            Assert.That(far, Is.EqualTo(TitleFocus.MinimumZoom));
            Assert.That(near, Is.LessThanOrEqualTo(TitleFocus.MaximumZoom));
        }

        [Test]
        public void BoundsCoverEveryVisiblePictureUnderTheTarget()
        {
            _root = new GameObject("Relic");
            Assert.That(TitleFocus.TryBounds(_root.transform, out _), Is.False, "그림이 없으면 비추지 않는다");

            var texture = new Texture2D(4, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 4, 8), new Vector2(.5f, 0), 4);
            var picture = new GameObject("Picture", typeof(SpriteRenderer));
            picture.transform.SetParent(_root.transform, false);
            picture.GetComponent<SpriteRenderer>().sprite = sprite;

            Assert.That(TitleFocus.TryBounds(_root.transform, out Bounds bounds), Is.True);
            Assert.That(bounds.size.y, Is.EqualTo(2f).Within(0.001f));
            Assert.That(bounds.min.y, Is.EqualTo(0f).Within(0.001f));
            Object.DestroyImmediate(sprite);
            Object.DestroyImmediate(texture);
        }

        [Test]
        public void ChooseWithoutAHomePicksNothing() =>
            Assert.That(TitleFocus.Choose(null).IsValid, Is.False);

        // ---------- 시안 자리 ----------

        [Test]
        public void ViewPlacesTheGaugeAndTheHoleWhereTheMockupHasThem()
        {
            _root = new GameObject("Title");
            var art = AssetDatabase.LoadAssetAtPath<WorkbenchHomeArt>("Assets/Jamkkaebi/Configuration/WorkbenchHomeArt.asset");
            var view = new TitleView(_root.transform, null, null, null, art, null);
            try
            {
                Transform design = view.Design;
                AssertDesignRect(new Rect(113, 2200, 855, 44), design.Find("Chrome/Progress/IntimacyFrame"), "진행 막대 테두리(친밀도 게이지)");
                Image fill = design.Find("Chrome/Progress/IntimacyFill").GetComponent<Image>();
                Assert.That(fill.gameObject.activeSelf, Is.False, "0이면 채우지 않는다");

                view.SetProgress(.5f);
                Assert.That(fill.gameObject.activeSelf, Is.True);
                // 테두리 안쪽(855 - 3×2)의 절반.
                AssertDesignRect(new Rect(116, 2203, 424.5f, 39), fill.transform, "채움은 친밀도 게이지처럼 안쪽 3px에서 늘어난다");
                TMP_Text percent = design.Find("Chrome/Progress/Percent").GetComponent<TMP_Text>();
                Assert.That(percent.text, Is.EqualTo("50%"));

                view.SetProgress(1);
                Assert.That(percent.text, Is.EqualTo("100%"));
                AssertDesignRect(TitleView.HoleRect, design.Find("Hole"), "구멍 자리");
                AssertDesignRect(TitleView.LogoRect, design.Find("Chrome/Logo"), "로고 자리");
                Assert.That(view.Root.GetComponent<Canvas>().sortingOrder, Is.GreaterThan(1000), "공용 로딩 화면보다 위에 그린다");
            }
            finally
            {
                view.Dispose();
            }
        }

        [Test]
        public void RevealGrowsTheHoleAndFadesTheCoverAway()
        {
            _root = new GameObject("Title");
            var view = new TitleView(_root.transform, null, null, null, null, null);
            Transform cover = view.Design.Find("Cover");
            CanvasGroup coverGroup = cover.GetComponent<CanvasGroup>();
            CanvasGroup chrome = view.Design.Find("Chrome").GetComponent<CanvasGroup>();
            Assert.That(coverGroup.alpha, Is.EqualTo(TitleView.CoverOpacity), "시안의 덮개는 60%다");

            view.SetReveal(.5f, 10);
            Assert.That(cover.localScale.x, Is.GreaterThan(1f));
            Assert.That(coverGroup.alpha, Is.LessThan(TitleView.CoverOpacity));

            view.SetReveal(1, 10);
            Assert.That(cover.localScale.x, Is.EqualTo(10f).Within(0.001f));
            Assert.That(coverGroup.alpha, Is.EqualTo(0f).Within(0.001f));
            Assert.That(chrome.alpha, Is.EqualTo(0f).Within(0.001f), "로고와 막대도 사라진다");
            view.Dispose();
        }

        [Test]
        public void TouchPromptFadesInThenBlinksLikeTheOtherTapHints()
        {
            Assert.That(TitleView.TouchPromptAlpha(0), Is.EqualTo(0f), "처음에는 보이지 않다가");
            // 나타나는 0.2초 동안에도 깜빡임은 이미 흐려지기 시작한다(코사인 60° → 0.85).
            Assert.That(TitleView.TouchPromptAlpha(.2f), Is.EqualTo(.85f).Within(.001f), "0.2초 만에 다 나타나고");
            Assert.That(TitleView.TouchPromptAlpha(.6f), Is.EqualTo(.4f).Within(.001f), "반 주기(0.6초)에 가장 흐리고");
            Assert.That(TitleView.TouchPromptAlpha(1.2f), Is.EqualTo(1f).Within(.001f), "한 주기(1.2초)에 다시 또렷하다");
            for (float t = .2f; t < 5; t += .05f)
                Assert.That(TitleView.TouchPromptAlpha(t), Is.InRange(.4f - .001f, 1f + .001f));
        }

        [Test]
        public void TouchPromptReplacesTheGaugeAndTheBlockerReportsTaps()
        {
            _root = new GameObject("Title");
            var view = new TitleView(_root.transform, null, null, null, null, null);
            int taps = 0;
            view.Tapped += () => taps++;
            Assert.That(view.TouchPromptVisible, Is.False, "로딩 중에는 막대와 안내 글이 보인다");
            Assert.That(view.BarVisible, Is.True);

            view.ShowTouchPrompt();
            Assert.That(view.BarVisible, Is.False, "진행 막대가 사라진다");
            Assert.That(view.Message.gameObject.activeSelf, Is.False);
            Assert.That(view.TouchPromptVisible, Is.True);
            Assert.That(view.TouchPrompt.text, Is.EqualTo("화면을 터치하세요"));
            var prompt = (RectTransform)view.TouchPrompt.transform;
            Assert.That(prompt.anchoredPosition.x + prompt.rect.width / 2, Is.EqualTo(TitleView.BarRect.center.x).Within(1f),
                "막대 자리의 가운데에 뜬다");

            view.AdvanceTouchPrompt(.6f);
            Assert.That(view.TouchPrompt.color.a, Is.EqualTo(TitleView.TouchPromptAlpha(.6f)).Within(.001f), "떠 있는 동안 깜빡인다");

            view.Root.Find("Input Blocker").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Assert.That(taps, Is.EqualTo(1), "화면 전체의 투명한 판이 누르기를 받는다");
            view.Dispose();
        }

        [Test]
        public void BaseLayersShareTheHomeOpacity()
        {
            for (int number = 0; number <= 8; number++)
                Assert.That(LoadingBackdrop.LayerOpacity(number), Is.EqualTo(1f), $"배경 {number}번");
            // 9번과 10번은 화면 앞을 덮는 옅은 층이다(ExhibitionArtworkSetup과 같은 값).
            Assert.That(LoadingBackdrop.LayerOpacity(9), Is.EqualTo(0.22f));
            Assert.That(LoadingBackdrop.LayerOpacity(10), Is.EqualTo(0.075f));
        }

        // ---------- 빌드와 씬 ----------

        [Test]
        public void BuildStartsAtTheLoadingSceneAndTheShellFollows()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).ToArray();

            Assert.That(scenes.Length, Is.GreaterThanOrEqualTo(3));
            Assert.That(scenes[0].path, Is.EqualTo(LoadingScene), "빌드는 목록의 첫 씬에서 시작한다");
            // 로그인 씬이 그 사이에 있다. 타이틀 화면이 서버 주소는 있는데 토큰이 없을 때 읽는다.
            Assert.That(scenes[1].path, Is.EqualTo(LoadingScreen.LoginScenePath));
            Assert.That(scenes[2].path, Is.EqualTo(LoadingScreen.ShellScenePath));
            Assert.That(scenes.Count(scene => scene.path == LoadingScreen.ShellScenePath), Is.EqualTo(1),
                "타이틀 화면이 읽을 셸 씬이 빌드에 들어 있어야 한다");
        }

        [Test]
        public void LoadingSceneReferencesTheTitleArtAndTheGauge()
        {
            string[] dependencies = AssetDatabase.GetDependencies(LoadingScene, true);

            foreach (int number in new[] { 0, 1, 3 })
                Assert.That(dependencies, Does.Contain($"Assets/Jamkkaebi/Art/Exhibition/Artwork{number:00}.png"),
                    "홈 등장 연출의 첫 모습(흰 바탕·하늘·달)을 바탕으로 깐다");
            Assert.That(dependencies, Does.Contain("Assets/Jamkkaebi/Art/Title/TitleCover.png"));
            Assert.That(dependencies, Does.Contain("Assets/Jamkkaebi/Art/Title/TitleLogo.png"));
            Assert.That(dependencies, Does.Contain("Assets/Jamkkaebi/Configuration/WorkbenchHomeArt.asset"), "친밀도 게이지 그림");
            Assert.That(dependencies, Does.Contain("Assets/Jamkkaebi/Fonts/TMP/KingSejongInstitute-Regular SDF.asset"));
            Assert.That(dependencies, Does.Contain("Assets/Jamkkaebi/Scripts/UI/Shell/LoadingScreen.cs"));
        }

        [Test]
        public void LoginSceneReferencesTheHomeBackgroundAndTheLogo()
        {
            string[] dependencies = AssetDatabase.GetDependencies(LoadingScreen.LoginScenePath, true);

            for (int number = 0; number <= 10; number++)
                Assert.That(dependencies, Does.Contain($"Assets/Jamkkaebi/Art/Exhibition/Artwork{number:00}.png"), "기본 홈 배경");
            Assert.That(dependencies, Does.Contain("Assets/Jamkkaebi/Art/Title/TitleLogo.png"));
        }

        /// <summary>시안 영역 안의 사각형을 시안 좌표(왼쪽 위 원점, 아래로 +)로 바꿔 비교한다.</summary>
        private static void AssertDesignRect(Rect expected, Transform target, string what)
        {
            Assert.That(target, Is.Not.Null, what + "가 없다");
            var corners = new Vector3[4];
            ((RectTransform)target).GetWorldCorners(corners);
            var design = new Vector3[4];
            Transform root = target;
            while (root && root.name != "Design") root = root.parent;
            ((RectTransform)root).GetWorldCorners(design);
            // 캔버스 배율이 얼마든 시안 영역의 너비가 1080이 되게 나눈다.
            float unit = (design[2].x - design[0].x) / 1080f;
            float x = (corners[0].x - design[0].x) / unit;
            float y = (design[1].y - corners[1].y) / unit;
            float width = (corners[2].x - corners[0].x) / unit;
            float height = (corners[1].y - corners[0].y) / unit;
            const float tolerance = .01f;
            Assert.That(x, Is.EqualTo(expected.x).Within(tolerance), what + " x");
            Assert.That(y, Is.EqualTo(expected.y).Within(tolerance), what + " y");
            Assert.That(width, Is.EqualTo(expected.width).Within(tolerance), what + " 너비");
            Assert.That(height, Is.EqualTo(expected.height).Within(tolerance), what + " 높이");
        }
    }
}
