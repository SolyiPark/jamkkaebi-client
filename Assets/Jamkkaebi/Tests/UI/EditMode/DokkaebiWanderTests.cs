using System;
using System.Collections.Generic;
using System.Reflection;
using Jamkkaebi.Scripts.UI.Exhibition;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>도깨비 배회의 규칙(방향 고르기·이어 걷기·쉬는 길이·속도 누그러뜨리기)과, 그 규칙으로 걷는 도깨비가 칸 예약을 지키는지 확인한다.</summary>
    public sealed class DokkaebiWanderTests
    {
        private ExhibitionGrid _grid;
        private HousingLayout _layout;
        private readonly List<Object> _spawned = new List<Object>();

        [SetUp]
        public void SetUp()
        { _grid = ScriptableObject.CreateInstance<ExhibitionGrid>(); _layout = new HousingLayout(_grid); }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in _spawned) if (obj) Object.DestroyImmediate(obj);
            _spawned.Clear();
            Object.DestroyImmediate(_grid);
        }

        // ---------- 규칙 ----------

        [Test]
        public void OrderWithoutAHeadingGivesAllFourDirectionsOnce()
        {
            var plan = new DokkaebiWanderPlan(Seeded(1));
            var order = new Vector2Int[4];
            for (int trial = 0; trial < 50; trial++)
            {
                Assert.That(plan.Order(Vector2Int.zero, true, order), Is.EqualTo(4));
                Assert.That(new HashSet<Vector2Int>(order), Has.Count.EqualTo(4));
            }
        }

        [Test]
        public void OrderPrefersTheHeadingAndRarelyTurnsBack()
        {
            var plan = new DokkaebiWanderPlan(Seeded(7));
            var order = new Vector2Int[4];
            int forwardFirst = 0, backFirst = 0;
            const int trials = 4000;
            for (int trial = 0; trial < trials; trial++)
            {
                Assert.That(plan.Order(Vector2Int.up, true, order), Is.EqualTo(4));
                if (order[0] == Vector2Int.up) forwardFirst++;
                if (order[0] == Vector2Int.down) backFirst++;
            }
            // 가중치는 앞 3, 옆 1.5씩, 뒤 0.5다. 앞이 먼저일 확률은 3/6.5, 뒤는 0.5/6.5.
            Assert.That(forwardFirst / (float)trials, Is.EqualTo(3f / 6.5f).Within(.04f));
            Assert.That(backFirst / (float)trials, Is.EqualTo(.5f / 6.5f).Within(.03f));
        }

        [Test]
        public void OrderInTheMiddleOfAStrideNeverTurnsBack()
        {
            var plan = new DokkaebiWanderPlan(Seeded(3));
            var order = new Vector2Int[4];
            for (int trial = 0; trial < 200; trial++)
            {
                int count = plan.Order(Vector2Int.right, false, order);
                Assert.That(count, Is.EqualTo(3));
                for (int i = 0; i < count; i++) Assert.That(order[i], Is.Not.EqualTo(Vector2Int.left));
            }
        }

        [Test]
        public void OrderAcceptsTheEdgesOfTheRandomRange()
        {
            var order = new Vector2Int[4];
            foreach (float edge in new[] { 0f, 1f })
            {
                var plan = new DokkaebiWanderPlan(() => edge);
                Assert.That(plan.Order(Vector2Int.zero, true, order), Is.EqualTo(4));
                Assert.That(new HashSet<Vector2Int>(order), Has.Count.EqualTo(4));
                Assert.That(plan.Order(Vector2Int.up, false, order), Is.EqualTo(3));
            }
        }

        [Test]
        public void StrideAndRestStayWithinTheirBounds()
        {
            var plan = new DokkaebiWanderPlan(Seeded(11));
            var strides = new HashSet<int>();
            for (int trial = 0; trial < 500; trial++)
            {
                int stride = plan.NextStride();
                Assert.That(stride, Is.InRange(1, DokkaebiWanderPlan.MaxStride));
                strides.Add(stride);
                float rest = plan.NextRest(.7f);
                Assert.That(rest, Is.InRange(.7f * .6f - .0001f, .7f * DokkaebiWanderPlan.LongestRestFactor + .0001f));
            }
            Assert.That(strides, Has.Count.EqualTo(DokkaebiWanderPlan.MaxStride), "한 칸부터 세 칸까지 모두 나온다");
            Assert.That(new DokkaebiWanderPlan(() => 1f).NextRest(0f), Is.GreaterThan(0f), "기준이 0이어도 쉰다");
        }

        [Test]
        public void EaseStartsAndEndsOnTheCellsAndNeverGoesBackwards()
        {
            foreach (bool easeIn in new[] { false, true })
            foreach (bool easeOut in new[] { false, true })
            {
                Assert.That(DokkaebiWanderPlan.Ease(0f, easeIn, easeOut), Is.EqualTo(0f).Within(1e-6f));
                Assert.That(DokkaebiWanderPlan.Ease(1f, easeIn, easeOut), Is.EqualTo(1f).Within(1e-6f));
                Assert.That(DokkaebiWanderPlan.Ease(2f, easeIn, easeOut), Is.EqualTo(1f).Within(1e-6f), "넘친 값은 도착한 것으로 본다");
                float previous = 0f;
                for (int i = 1; i <= 20; i++)
                {
                    float eased = DokkaebiWanderPlan.Ease(i / 20f, easeIn, easeOut);
                    Assert.That(eased, Is.GreaterThanOrEqualTo(previous));
                    previous = eased;
                }
            }
            Assert.That(DokkaebiWanderPlan.Ease(.25f, true, false), Is.LessThan(.25f), "출발은 천천히");
            Assert.That(DokkaebiWanderPlan.Ease(.75f, false, true), Is.GreaterThan(.75f), "도착은 천천히");
        }

        [Test]
        public void ACellTakesWholeStepsOfTheWalkClipWithSmallStrides()
        {
            float stepSeconds = DokkaebiWanderPlan.WalkCycleSeconds / 2;
            float steps = DokkaebiWanderPlan.SecondsPerCell / stepSeconds;
            Assert.That(steps, Is.EqualTo(Mathf.Round(steps)).Within(1e-5f), "칸 경계에서 걸음이 끝난다");
            Assert.That(steps, Is.GreaterThanOrEqualTo(4f), "한 걸음에 한 칸의 1/4 넘게 미끄러지지 않는다");
        }

        [Test]
        public void PaceIsFastestWhenLegsPassAndSlowestWhenFeetLandAndAveragesOne()
        {
            const float sway = DokkaebiWanderPlan.StepSway;
            Assert.That(DokkaebiWanderPlan.StepPace(0f, sway), Is.EqualTo(1f + sway).Within(1e-5f), "다리가 지나갈 때 가장 빠르다");
            Assert.That(DokkaebiWanderPlan.StepPace(.5f, sway), Is.EqualTo(1f + sway).Within(1e-5f));
            Assert.That(DokkaebiWanderPlan.StepPace(.25f, sway), Is.EqualTo(1f - sway).Within(1e-5f), "발을 디딜 때 가장 느리다");
            Assert.That(DokkaebiWanderPlan.StepPace(.75f, sway), Is.EqualTo(1f - sway).Within(1e-5f));
            Assert.That(DokkaebiWanderPlan.StepPace(.3f, 0f), Is.EqualTo(1f), "출렁임이 없으면 고르다");
            Assert.That(DokkaebiWanderPlan.StepPace(.25f, 2f), Is.GreaterThanOrEqualTo(0f), "뒤로 가지 않는다");

            // 한 걸음(반 주기) 동안의 평균이 1이라 한 칸에 걸리는 시간은 출렁임과 무관하다.
            const int samples = 1000;
            float sum = 0f;
            for (int i = 0; i < samples; i++) sum += DokkaebiWanderPlan.StepPace((i + .5f) / samples * .5f, sway);
            Assert.That(sum / samples, Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void PacedProgressArrivesOnTimeAndNeverGoesBackwards()
        {
            float cell = DokkaebiWanderPlan.SecondsPerCell;
            const float sway = DokkaebiWanderPlan.StepSway;
            Assert.That(DokkaebiWanderPlan.PacedProgress(0f, cell, sway), Is.EqualTo(0f));
            Assert.That(DokkaebiWanderPlan.PacedProgress(cell / 2, cell, sway), Is.EqualTo(.5f).Within(1e-5f), "걸음 경계에서는 시간 비율과 같다");
            Assert.That(DokkaebiWanderPlan.PacedProgress(cell, cell, sway), Is.EqualTo(1f).Within(1e-5f), "한 칸 시간에 도착한다");
            Assert.That(DokkaebiWanderPlan.PacedProgress(cell * 2, cell, sway), Is.EqualTo(1f), "넘친 시간은 도착한 것으로 본다");
            Assert.That(DokkaebiWanderPlan.PacedProgress(1f, 0f, sway), Is.EqualTo(1f), "시간이 0이면 바로 도착한다");

            float previous = 0f;
            for (int i = 1; i <= 200; i++)
            {
                float progress = DokkaebiWanderPlan.PacedProgress(cell * i / 200f, cell, sway);
                Assert.That(progress, Is.GreaterThanOrEqualTo(previous - 1e-6f));
                previous = progress;
            }
        }

        // ---------- 걷기 ----------

        [Test]
        public void AStrideGoesOnWithoutRestingAndReservesOneCellAtATime()
        {
            // 난수가 늘 1에 가까우면 세 칸을 이어 걷고, 처음에는 아래로, 그 뒤로는 가던 쪽으로 간다.
            var wanderer = SpawnWanderer(new Vector2Int(3, 5), () => .99f);
            Step(wanderer);
            Assert.That(wanderer.TargetCell, Is.EqualTo(new Vector2Int(3, 4)));

            Arrive(wanderer);
            Assert.That(wanderer.CurrentCell, Is.EqualTo(new Vector2Int(3, 4)), "도착한 칸이 기준 자리");
            Assert.That(wanderer.PlacementCell, Is.EqualTo(new Vector2Int(3, 4)));
            Assert.That(wanderer.TargetCell, Is.EqualTo(new Vector2Int(3, 3)), "쉬지 않고 다음 칸을 예약한다");
            Assert.That(_layout.CanPlace(new Vector2Int(3, 5), Vector2Int.one), Is.True, "떠나온 칸은 풀린다");
            Assert.That(_layout.CanPlace(new Vector2Int(3, 4), Vector2Int.one), Is.False);
            Assert.That(_layout.CanPlace(new Vector2Int(3, 3), Vector2Int.one), Is.False);
            Assert.That(_layout.CanPlace(new Vector2Int(3, 2), Vector2Int.one), Is.True, "두 칸 앞은 미리 잡지 않는다");

            Arrive(wanderer);
            Assert.That(wanderer.TargetCell, Is.EqualTo(new Vector2Int(3, 2)));
            Arrive(wanderer);
            Assert.That(wanderer.CurrentCell, Is.EqualTo(new Vector2Int(3, 2)));
            Assert.That(wanderer.TargetCell, Is.EqualTo(new Vector2Int(3, 2)), "세 칸을 걸으면 선다");
            Assert.That(wanderer.CompletedSteps, Is.EqualTo(3));
            Assert.That(GetField<float>(wanderer, "_idle"), Is.GreaterThan(0f), "서면 쉰다");

            // 쉬는 동안에는 다음 칸을 잡지 않는다.
            Update(wanderer);
            Assert.That(wanderer.TargetCell, Is.EqualTo(wanderer.CurrentCell));
        }

        [Test]
        public void AStrideTurnsAsideWhenTheWayAheadIsBlockedAndStopsRatherThanTurningBack()
        {
            var wanderer = SpawnWanderer(new Vector2Int(3, 5), () => .99f);
            Step(wanderer);
            Assert.That(wanderer.TargetCell, Is.EqualTo(new Vector2Int(3, 4)));
            // 가던 쪽이 막히면 옆으로 돈다.
            _layout.TryPlace("ahead", new Vector2Int(3, 3), Vector2Int.one, out _);
            Arrive(wanderer);
            Vector2Int aside = wanderer.TargetCell;
            Assert.That(aside, Is.EqualTo(new Vector2Int(2, 4)).Or.EqualTo(new Vector2Int(4, 4)));

            // 앞과 양옆이 모두 막히면 되돌아가지 않고 그 자리에서 쉰다.
            Vector2Int step = aside - new Vector2Int(3, 4);
            _layout.TryPlace("a", aside + step, Vector2Int.one, out _);
            _layout.TryPlace("b", aside + Vector2Int.up, Vector2Int.one, out _);
            _layout.TryPlace("c", aside + Vector2Int.down, Vector2Int.one, out _);
            Arrive(wanderer);
            Assert.That(wanderer.CurrentCell, Is.EqualTo(aside));
            Assert.That(wanderer.TargetCell, Is.EqualTo(aside), "이어 걷는 중에는 되돌아가지 않는다");
            Assert.That(GetField<float>(wanderer, "_idle"), Is.GreaterThan(0f));

            // 쉬고 나면 되돌아갈 수 있다. 갈 곳이 그쪽뿐이다.
            Step(wanderer);
            Assert.That(wanderer.TargetCell, Is.EqualTo(new Vector2Int(3, 4)));
        }

        [Test]
        public void PausingInTheMiddleOfAStrideKeepsTheRestOfIt()
        {
            var wanderer = SpawnWanderer(new Vector2Int(3, 5), () => .99f);
            Step(wanderer);
            wanderer.SetPaused(true);
            SetField(wanderer, "_progress", 1f);
            Update(wanderer);
            Assert.That(wanderer.CurrentCell, Is.EqualTo(new Vector2Int(3, 5)), "멈춘 동안에는 도착하지 않는다");

            wanderer.SetPaused(false);
            Update(wanderer);
            Assert.That(wanderer.CurrentCell, Is.EqualTo(new Vector2Int(3, 4)));
            Assert.That(wanderer.TargetCell, Is.EqualTo(new Vector2Int(3, 3)), "풀면 남은 칸을 이어 걷는다");
        }

        [Test]
        public void MovingTheAnchorDropsTheStrideAndTheHeading()
        {
            var wanderer = SpawnWanderer(new Vector2Int(3, 5), () => .99f);
            Step(wanderer);
            Assert.That(wanderer.TryMoveAnchor(new Vector2Int(0, 0)), Is.True);
            Assert.That(GetField<int>(wanderer, "_stepsLeft"), Is.Zero);
            Assert.That(GetField<Vector2Int>(wanderer, "_heading"), Is.EqualTo(Vector2Int.zero));
            Assert.That(_layout.CanPlace(new Vector2Int(3, 4), Vector2Int.one), Is.True, "걷던 길 예약을 버린다");

            // 옮긴 자리에서 새로 고른다. 구석이라 갈 수 있는 쪽은 위와 오른쪽뿐이다.
            Step(wanderer);
            Assert.That(wanderer.TargetCell, Is.EqualTo(new Vector2Int(0, 1)).Or.EqualTo(new Vector2Int(1, 0)));
        }

        [Test]
        public void ABoxedInWandererWaitsAndTriesAgain()
        {
            var wanderer = SpawnWanderer(new Vector2Int(0, 0), () => .5f);
            _layout.TryPlace("a", new Vector2Int(1, 0), Vector2Int.one, out _);
            _layout.TryPlace("b", new Vector2Int(0, 1), Vector2Int.one, out var blocker);
            Step(wanderer);
            Assert.That(wanderer.TargetCell, Is.EqualTo(Vector2Int.zero));
            Assert.That(GetField<float>(wanderer, "_idle"), Is.GreaterThan(0f), "갈 곳이 없으면 쉬고 다시 본다");

            _layout.Remove(blocker.Id);
            Step(wanderer);
            Assert.That(wanderer.TargetCell, Is.EqualTo(new Vector2Int(0, 1)));
        }

        [Test]
        public void TwoWanderersNeverReserveTheSameCell()
        {
            var random = new System.Random(5);
            var first = SpawnWanderer(new Vector2Int(3, 3), () => (float)random.NextDouble());
            var second = SpawnWanderer(new Vector2Int(4, 3), () => (float)random.NextDouble());
            for (int i = 0; i < 300; i++)
            {
                foreach (var wanderer in new[] { first, second })
                {
                    if (wanderer.CurrentCell == wanderer.TargetCell) Step(wanderer);
                    else Arrive(wanderer);
                }
                var cells = new[] { first.CurrentCell, first.TargetCell, second.CurrentCell, second.TargetCell };
                Assert.That(first.CurrentCell, Is.Not.EqualTo(second.CurrentCell).And.Not.EqualTo(second.TargetCell));
                Assert.That(first.TargetCell, Is.Not.EqualTo(second.CurrentCell).And.Not.EqualTo(second.TargetCell));
                foreach (Vector2Int cell in cells) Assert.That(_layout.IsWalkable(cell), Is.True);
                foreach (var wanderer in new[] { first, second })
                    Assert.That(Mathf.Abs(wanderer.CurrentCell.x - wanderer.TargetCell.x) + Mathf.Abs(wanderer.CurrentCell.y - wanderer.TargetCell.y),
                        Is.LessThanOrEqualTo(1), "한 번에 한 칸만 예약한다");
            }
            Assert.That(first.CompletedSteps + second.CompletedSteps, Is.GreaterThan(100));
        }

        // ---------- 도우미 ----------

        private static Func<float> Seeded(int seed)
        {
            var random = new System.Random(seed);
            return () => (float)random.NextDouble();
        }

        private DokkaebiWanderer SpawnWanderer(Vector2Int cell, Func<float> random)
        {
            var surfaceObject = new GameObject("Surface");
            _spawned.Add(surfaceObject);
            var surface = surfaceObject.AddComponent<ExhibitionSurface>();
            SetField(surface, "_grid", _grid);
            var wandererObject = new GameObject("Wanderer");
            _spawned.Add(wandererObject);
            var wanderer = wandererObject.AddComponent<DokkaebiWanderer>();
            Assert.That(wanderer.Configure(_layout, surface, cell), Is.True);
            SetField(wanderer, "_plan", new DokkaebiWanderPlan(random));
            return wanderer;
        }

        private static void Update(DokkaebiWanderer wanderer) =>
            typeof(DokkaebiWanderer).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(wanderer, null);

        // 편집 모드는 시간이 흐르지 않는다. 쉼을 끝난 것으로 만들고 한 번 돌린다.
        private static void Step(DokkaebiWanderer wanderer)
        {
            SetField(wanderer, "_idle", -1f);
            Update(wanderer);
        }

        // 걷던 칸을 다 걸은 것으로 만들고 한 번 돌린다.
        private static void Arrive(DokkaebiWanderer wanderer)
        {
            SetField(wanderer, "_progress", 1f);
            Update(wanderer);
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private static T GetField<T>(object target, string name) =>
            (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    }
}
