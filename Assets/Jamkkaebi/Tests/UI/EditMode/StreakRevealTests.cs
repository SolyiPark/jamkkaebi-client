using System;
using System.Linq;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 그날 처음 정화에 성공해 연속 일수가 늘었을 때의 연출을 확인한다: 언제 보이는지(정산 전후 기록), 연출의 흐름(도깨비불이 튀어나와 타오르고
    /// 숫자가 늘기 전 일수에서 늘어난 일수로 올라감), 누르기(연출 중에는 건너뛰기, 끝에서는 닫기), 도깨비불 그림의 연결.
    /// 성공 화면 뒤·건물 획득 알림 앞에 뜨는 흐름은 PlayMode(<c>SessionExpiryShellFlowTests</c>)가 본다.
    /// </summary>
    public sealed class StreakRevealTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc);
        private const string ArtPath = "Assets/Jamkkaebi/Configuration/WorkbenchHomeArt.asset";

        private GameObject _canvas;
        private Font _font;

        [SetUp]
        public void SetUp()
        {
            _canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            _font = Font.CreateDynamicFontFromOSFont("Arial", 16);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_canvas);
            UnityEngine.Object.DestroyImmediate(_font);
        }

        // ---------- 언제 보이는지 ----------

        [Test]
        public void TheDaysFirstSuccessRaisesTheStreakByOne()
        {
            StreakShowData show = WorkbenchViewDataBuilder.StreakShow(new SuccessStreak(5, 9, false), new SuccessStreak(6, 9, true));

            Assert.That(show, Is.Not.Null);
            Assert.That(show.From, Is.EqualTo(5));
            Assert.That(show.To, Is.EqualTo(6));
        }

        [Test]
        public void ABrokenStreakStartsAgainFromZero()
        {
            StreakShowData show = WorkbenchViewDataBuilder.StreakShow(new SuccessStreak(0, 9, false), new SuccessStreak(1, 9, true));

            Assert.That(show.From, Is.EqualTo(0));
            Assert.That(show.To, Is.EqualTo(1));
        }

        [Test]
        public void AStaleRecordFromYesterdayStillCountsAsTheFirstSuccess()
        {
            // 날이 바뀐 뒤 프로필을 다시 받기 전이면 어제 성공한 기록이 남아 있다. 일수가 늘었으면 오늘의 첫 성공이다.
            StreakShowData show = WorkbenchViewDataBuilder.StreakShow(new SuccessStreak(5, 9, true), new SuccessStreak(6, 9, true));

            Assert.That(show.From, Is.EqualTo(5));
            Assert.That(show.To, Is.EqualTo(6));
        }

        [Test]
        public void NothingIsShownUnlessTheDaysFirstSuccessIsKnown()
        {
            var succeeded = new SuccessStreak(6, 9, true);
            Assert.That(WorkbenchViewDataBuilder.StreakShow(succeeded, new SuccessStreak(6, 9, true)), Is.Null,
                "오늘 이미 성공한 뒤의 성공은 늘지 않는다");
            Assert.That(WorkbenchViewDataBuilder.StreakShow(new SuccessStreak(5, 9, false), new SuccessStreak(5, 9, false)), Is.Null,
                "실패한 판은 그대로다");
            Assert.That(WorkbenchViewDataBuilder.StreakShow(null, succeeded), Is.Null, "정산 전 기록을 모르면 그날 처음인지 모른다");
            Assert.That(WorkbenchViewDataBuilder.StreakShow(new SuccessStreak(5, 9, false), null), Is.Null, "기록을 주지 않는 서버·모의 모드");
            Assert.That(WorkbenchViewDataBuilder.StreakShow(new SuccessStreak(5, 9, false), new SuccessStreak(0, 9, true)), Is.Null);
        }

        [Test]
        public void StreakShowDataOnlyGoesUp()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new StreakShowData(-1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StreakShowData(3, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StreakShowData(3, 2));
        }

        // ---------- 연출 ----------

        [Test]
        public void TheFlamePopsAndBurnsWhileTheNumberRollsUp()
        {
            var view = new WorkbenchDetailView((RectTransform)_canvas.transform, _font);
            view.RenderStreak(new StreakShowData(2, 3));

            Image dim = Child<Image>("StreakDim");
            Image edge = Child<Image>("StreakEdge");
            RectTransform flame = Child<RectTransform>("Streak Flame");
            Image fire = Child<Image>("Flame");
            TMP_Text from = Text("Streak From");
            TMP_Text to = Text("Streak To");
            CanvasGroup caption = Child<CanvasGroup>("Streak Caption Group");
            Assert.That(from.text, Is.EqualTo("2"));
            Assert.That(to.text, Is.EqualTo("3"));
            Assert.That(Text("Streak Caption").text, Is.EqualTo(WorkbenchText.StreakCaption));
            Assert.That(Text("StreakTapHint").text, Is.EqualTo("화면을 터치하세요"));
            Assert.That(edge.type, Is.EqualTo(Image.Type.Sliced), "미니게임 경고처럼 늘인 가장자리 띠");
            Assert.That(edge.fillCenter, Is.False);
            Assert.That(edge.sprite, Is.Not.Null);
            Assert.That(edge.raycastTarget, Is.False);
            Assert.That(_canvas.GetComponentsInChildren<Image>(true).Count(i => i.name.StartsWith("Ember_")), Is.EqualTo(12));

            // 처음에는 어둠도 불도 숫자도 없다.
            Assert.That(dim.color.a, Is.EqualTo(0));
            Assert.That(fire.color.a, Is.EqualTo(0));
            Assert.That(from.color.a, Is.EqualTo(0));
            Assert.That(to.color.a, Is.EqualTo(0));

            // 0.6초: 불이 튀어나오는 중이고 가장자리가 파랗게 빛난다. 숫자는 아직 굴러가지 않았다.
            view.Tick(Now, .6f);
            Assert.That(fire.color.a, Is.GreaterThan(0));
            Assert.That(edge.color.a, Is.GreaterThan(0));
            Assert.That(edge.color.b, Is.GreaterThan(edge.color.r), "파란 가장자리");
            Assert.That(to.color.a, Is.EqualTo(0));

            // 1.3초: 늘기 전 숫자가 위로 빠지고 늘어난 숫자가 아래에서 올라오는 중이다.
            view.Tick(Now, .7f);
            Assert.That(to.color.a, Is.InRange(.01f, .99f));
            Assert.That(from.color.a, Is.LessThan(1));
            Assert.That(to.rectTransform.anchoredPosition.y, Is.LessThan(from.rectTransform.anchoredPosition.y),
                "늘어난 숫자는 아래에서 올라온다");
            Assert.That(view.StreakDone, Is.False);

            // 끝 모습: 불과 숫자가 제자리·제 크기이고, 늘어난 숫자는 흰색이다.
            view.Tick(Now, 1.5f);
            Assert.That(view.StreakDone, Is.True);
            Assert.That(dim.color.a, Is.EqualTo(.72f).Within(1e-4f), "정화 성공 연출과 같은 어둠");
            Assert.That(flame.localScale.x, Is.EqualTo(1).Within(1e-4f));
            Assert.That(from.color.a, Is.EqualTo(0));
            Assert.That(to.color, Is.EqualTo(Color.white));
            Assert.That(to.rectTransform.localScale.x, Is.EqualTo(1).Within(1e-4f));
            Assert.That(caption.alpha, Is.EqualTo(1));
            Assert.That(edge.color.a, Is.InRange(.2f, .45f), "번쩍인 뒤 은은하게 남는다");

            // 끝 모습에서 불꽃 아이콘과 뒤에 깐 옅은 기운(그림이 있을 때)은 모양이 가만히 있고(한 번만 튀어나온다), 불티만 오른다.
            Image aura = _canvas.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "Flame Aura");
            Vector3 auraScale = aura ? aura.rectTransform.localScale : Vector3.zero;
            view.Tick(Now, .2f);
            Assert.That(flame.localScale.x, Is.EqualTo(1).Within(1e-4f));
            Assert.That(fire.rectTransform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(fire.rectTransform.localEulerAngles.z, Is.EqualTo(0).Within(1e-4f));
            if (aura)
            {
                Assert.That(aura.rectTransform.localScale, Is.EqualTo(auraScale));
                Assert.That(aura.rectTransform.localEulerAngles.z, Is.EqualTo(0).Within(1e-4f));
            }
            Assert.That(_canvas.GetComponentsInChildren<Image>(true).Where(i => i.name.StartsWith("Ember_")).Any(i => i.color.a > 0),
                Is.True);
        }

        [Test]
        public void TheFirstTapOnlySkipsAndATapAtTheEndCloses()
        {
            var view = new WorkbenchDetailView((RectTransform)_canvas.transform, _font);
            int confirmed = 0;
            view.StreakConfirmed += () => confirmed++;
            view.RenderStreak(new StreakShowData(0, 1));

            view.Buttons["StreakTap"].onClick.Invoke();
            Assert.That(confirmed, Is.EqualTo(0), "연출 중에 누르면 끝 모습으로 건너뛸 뿐이다");
            Assert.That(view.StreakDone, Is.True);
            Assert.That(Text("Streak To").color.a, Is.EqualTo(1));
            Assert.That(Text("StreakTapHint").color.a, Is.GreaterThan(.5f), "건너뛰면 누르기 안내가 바로 보인다(깜빡이는 중)");

            view.Buttons["StreakTap"].onClick.Invoke();
            Assert.That(confirmed, Is.EqualTo(1));
            Assert.That(view.Buttons.ContainsKey("NoticeTap"), Is.False, "건물 획득 알림의 누르기와 다른 버튼이다");
            Assert.Throws<ArgumentNullException>(() => view.RenderStreak(null));
        }

        [Test]
        public void TheWorkbenchArtHasTheOriginalStreakFlame()
        {
            var art = UnityEditor.AssetDatabase.LoadAssetAtPath<WorkbenchHomeArt>(ArtPath);
            Assert.That(art, Is.Not.Null);
            Assert.That(art.streakFlame, Is.Not.Null);
            Assert.That(UnityEditor.AssetDatabase.GetAssetPath(art.streakFlame),
                Is.EqualTo("Assets/Jamkkaebi/Art/Shell/ShellStreakFlameLarge.png"));
            Assert.That(art.streakFlame.rect.size, Is.EqualTo(new Vector2(219, 321)));
        }

        [Test]
        public void TheNumberPopsAroundTheCenterOfItsDigits()
        {
            var view = new WorkbenchDetailView((RectTransform)_canvas.transform, _font);
            view.RenderStreak(new StreakShowData(9, 10));
            TMP_Text to = Text("Streak To");

            // 다 굴러 올라와 크기가 1인 때와, 튀어 가장 커진 때의 글자 가운데가 같은 자리여야 한다.
            view.Tick(Now, 1.55f);
            Assert.That(to.rectTransform.localScale.x, Is.EqualTo(1).Within(.02f));
            Vector3 rest = DigitsCenter(to);
            view.Tick(Now, .15f);
            Assert.That(to.rectTransform.localScale.x, Is.GreaterThan(1.2f), "숫자가 튀어 커진 때");
            Vector3 popped = DigitsCenter(to);
            Assert.That(Vector3.Distance(rest, popped), Is.LessThan(1f), "커져도 글자 가운데는 그대로다");
        }

        /// <summary>보이는 글자들의 가운데(월드 좌표).</summary>
        private static Vector3 DigitsCenter(TMP_Text text)
        {
            text.ForceMeshUpdate();
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            TMP_TextInfo info = text.textInfo;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo c = info.characterInfo[i];
                if (!c.isVisible) continue;
                min = Vector3.Min(min, text.transform.TransformPoint(c.bottomLeft));
                max = Vector3.Max(max, text.transform.TransformPoint(c.topRight));
            }
            return (min + max) / 2;
        }

        private TMP_Text Text(string name) => _canvas.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == name);

        private T Child<T>(string name) where T : Component =>
            _canvas.GetComponentsInChildren<T>(true).Single(c => c.name == name);
    }
}
