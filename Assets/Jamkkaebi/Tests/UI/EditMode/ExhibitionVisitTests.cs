using System.Linq;
using Jamkkaebi.Scripts.UI.Friends;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI
{
    public sealed class ExhibitionVisitTests
    {
        /// <summary>모의 GET의 무보상과 별도 보상 명령의 하루 한 번 수령을 검증합니다.</summary>
        [Test]
        public void SnapshotQueryDoesNotClaimRewardAndRepeatedClaimReturnsZero()
        {
            var state = new FriendsPreviewState(System.DateTime.Today);
            var backend = new MockExhibitionBackend(ExhibitionPreviewScenario.Normal, state);
            bool received = false;
            var query = backend.GetExhibition(state.Friends[0].Code, snapshot => received = true, error => Assert.Fail(error));
            while (query.MoveNext()) { }
            Assert.IsTrue(received); Assert.IsFalse(state.VisitClaimed);
            int gained = -1;
            var claim = backend.ClaimVisitReward(state.Friends[0].Code, amount => gained = amount, error => Assert.Fail(error));
            while (claim.MoveNext()) { }
            Assert.AreEqual(3, gained);
            claim = backend.ClaimVisitReward(state.Friends[1].Code, amount => gained = amount, error => Assert.Fail(error));
            while (claim.MoveNext()) { }
            Assert.AreEqual(0, gained);
        }
        /// <summary>방문 복귀와 새 요청 이후 이전 응답이 장면을 변경하지 않는지 검증합니다.</summary>
        [Test]
        public void LeavingAndNewerRequestsRejectLateResponses()
        {
            var session = new ExhibitionVisitSession();
            int old = session.Begin("OLD");
            int latest = session.Begin("NEW");
            Assert.IsTrue(session.Complete(latest, MockExhibitionBackend.CreateSnapshot("NEW", ExhibitionPreviewScenario.Normal)));
            Assert.IsFalse(session.Complete(old, MockExhibitionBackend.CreateSnapshot("OLD", ExhibitionPreviewScenario.Normal)));
            Assert.AreEqual("NEW", session.Scene.Snapshot.OwnerCode);
            session.Leave();
            Assert.IsFalse(session.Complete(latest, MockExhibitionBackend.CreateSnapshot("NEW", ExhibitionPreviewScenario.Normal)));
            Assert.IsNull(session.Scene);
            Assert.IsFalse(session.CanEdit);
        }

        /// <summary>같은 친구 재시도의 실패·소유자 오류가 기존 장면을 보존하는지 검증합니다.</summary>
        [Test]
        public void FailedOrWrongOwnerResponsesPreserveCurrentScene()
        {
            var session = new ExhibitionVisitSession();
            int ticket = session.Begin("A");
            Assert.IsTrue(session.Complete(ticket, MockExhibitionBackend.CreateSnapshot("A", ExhibitionPreviewScenario.Normal)));
            var scene = session.Scene;
            ticket = session.Begin("A");
            Assert.IsFalse(session.Complete(ticket, MockExhibitionBackend.CreateSnapshot("C", ExhibitionPreviewScenario.Normal)));
            Assert.AreSame(scene, session.Scene);
            ticket = session.Begin("A");
            Assert.IsFalse(session.Complete(ticket, MockExhibitionBackend.CreateSnapshot("A", ExhibitionPreviewScenario.Mismatch)));
            Assert.AreSame(scene, session.Scene);
            Assert.IsNotEmpty(session.Error);
        }

        /// <summary>다른 친구 방문 실패 후 이전 친구의 장면과 조작이 남지 않는지 검증합니다.</summary>
        [Test]
        public void FailedVisitToDifferentFriendCannotExposePreviousFriendsActions()
        {
            var session = new ExhibitionVisitSession();
            int ticket = session.Begin("A");
            Assert.IsTrue(session.Complete(ticket, MockExhibitionBackend.CreateSnapshot("A", ExhibitionPreviewScenario.Normal)));
            ticket = session.Begin("B");
            Assert.IsNull(session.Scene);
            session.Fail(ticket, "연결 실패");
            Assert.IsNull(session.Scene); Assert.IsFalse(session.Loading);
        }

        /// <summary>빈 전시·미지원 객체·잘못된 배치·중복 배치의 재현과 경고를 검증합니다.</summary>
        [TestCase(ExhibitionPreviewScenario.Empty, 0, 0)]
        [TestCase(ExhibitionPreviewScenario.Unknown, 6, 1)]
        [TestCase(ExhibitionPreviewScenario.Invalid, 5, 1)]
        [TestCase(ExhibitionPreviewScenario.Duplicate, 5, 1)]
        public void SpecialSnapshotsAreReconstructedWithoutInvalidObjects(ExhibitionPreviewScenario scenario, int count, int warnings)
        {
            var scene = new ExhibitionVisitScene(MockExhibitionBackend.CreateSnapshot("A", scenario));
            Assert.AreEqual(count, scene.Objects.Count);
            Assert.AreEqual(warnings, scene.Warnings.Count);
            if (scenario == ExhibitionPreviewScenario.Unknown) Assert.IsTrue(scene.Objects.Single(o => o.Placement.Id == 999).Unknown);
        }

        /// <summary>방문 NPC 이동의 범위·충돌 회피와 원본 배치 불변성을 검증합니다.</summary>
        [Test]
        public void RuntimeWalkingAvoidsBuildingsAndNeverMutatesSnapshotAnchors()
        {
            var snapshot = MockExhibitionBackend.CreateSnapshot("A", ExhibitionPreviewScenario.Normal);
            var saved = snapshot.Placements.Select(p => p.Anchor).ToArray();
            var scene = new ExhibitionVisitScene(snapshot);
            for (int i = 0; i < 100; i++)
            {
                scene.Walk(i);
                foreach (var obj in scene.Objects)
                {
                    Assert.That(obj.Cell.x, Is.InRange(0, 6)); Assert.That(obj.Cell.y, Is.InRange(0, 6));
                    if (!obj.Placement.IsBuilding)
                        Assert.IsFalse(scene.Objects.Any(b => b.Placement.IsBuilding && b.Placement.Covers(obj.Cell)),
                            "도깨비가 건물이 차지한 칸에 들어갔습니다.");
                }
                Assert.AreEqual(scene.Objects.Count, scene.Objects.Select(o => o.Cell).Distinct().Count());
            }
            CollectionAssert.AreEqual(saved, snapshot.Placements.Select(p => p.Anchor));
            Assert.IsTrue(scene.Objects.Any(o => !o.Placement.IsBuilding && o.Cell != o.Placement.Anchor));
            var again = new ExhibitionVisitScene(snapshot);
            CollectionAssert.AreEqual(saved, again.Objects.Select(o => o.Cell));
        }

        /// <summary>지원 여부는 객체 ID의 크기나 서버 모드가 아니라 주입된 카탈로그 조회 결과를 따릅니다.</summary>
        [Test]
        public void KnownObjectsFollowInjectedCatalogIncludingHighAndUnregisteredIds()
        {
            var snapshot = new ExhibitionSnapshot("A", new[]
            {
                new SnapshotPlacement(false, 8, "말발굽", new Vector2Int(1, 1)),
                new SnapshotPlacement(false, 1, "미등록", new Vector2Int(2, 2)),
                new SnapshotPlacement(true, 99, "등록 건물", new Vector2Int(3, 3))
            });
            var scene = new ExhibitionVisitScene(snapshot, (building, id) => building ? id == 99 : id == 8);
            Assert.IsFalse(scene.Objects[0].Unknown);
            Assert.IsTrue(scene.Objects[1].Unknown);
            Assert.IsFalse(scene.Objects[2].Unknown);
            Assert.AreEqual(1, scene.Warnings.Count);
        }

        /// <summary>원본 겹침을 유지해 경고하되 한 객체가 이동해도 다른 객체의 시작 셀 점유를 잃지 않습니다.</summary>
        [Test]
        public void OverlappingObjectsKeepOtherOccupantsAndReserveEveryStartCell()
        {
            var rows = new[]
            {
                new SnapshotPlacement(true, 1, "건물", new Vector2Int(3, 3)),
                new SnapshotPlacement(false, 1, "겹친 도깨비", new Vector2Int(3, 3)),
                new SnapshotPlacement(false, 2, "인접 도깨비", new Vector2Int(3, 2)),
                new SnapshotPlacement(false, 3, "다른 도깨비", new Vector2Int(2, 3))
            };
            var snapshot = new ExhibitionSnapshot("A", rows);
            var scene = new ExhibitionVisitScene(snapshot, seed: 71);
            Assert.AreEqual(4, scene.Objects.Count);
            Assert.AreEqual(1, scene.Warnings.Count);
            for (int step = 0; step < 100; step++)
            {
                var start = scene.Objects.Select(obj => obj.Cell).ToArray();
                scene.Walk(step);
                for (int i = 0; i < scene.Objects.Count; i++)
                {
                    var obj = scene.Objects[i];
                    if (obj.Cell == start[i]) continue;
                    Assert.IsFalse(start.Where((cell, index) => index != i).Contains(obj.Cell), "보간 중 다른 객체의 시작 셀로 진입했습니다.");
                    Assert.AreEqual(1, scene.Objects.Count(other => other.Cell == obj.Cell));
                }
            }
            CollectionAssert.AreEqual(rows.Select(row => row.Anchor), snapshot.Placements.Select(row => row.Anchor));
        }

        /// <summary>같은 시드·걸음은 동일한 이동을 만들고 시드가 바뀌면 경로도 달라집니다.</summary>
        [Test]
        public void WalkingIsReproducibleForTheSameSeed()
        {
            var snapshot = MockExhibitionBackend.CreateSnapshot("A", ExhibitionPreviewScenario.Normal);
            var first = new ExhibitionVisitScene(snapshot, seed: 12);
            var same = new ExhibitionVisitScene(snapshot, seed: 12);
            var different = new ExhibitionVisitScene(snapshot, seed: 99);
            bool diverged = false;
            for (int step = 0; step < 20; step++)
            {
                first.Walk(step); same.Walk(step); different.Walk(step);
                CollectionAssert.AreEqual(first.Objects.Select(obj => obj.Cell), same.Objects.Select(obj => obj.Cell));
                diverged |= !first.Objects.Select(obj => obj.Cell).SequenceEqual(different.Objects.Select(obj => obj.Cell));
            }
            Assert.IsTrue(diverged);
        }

        /// <summary>
        /// 받침대는 카탈로그에 없어도 그리고(모르는 객체 경고 없음), 같은 relicId의 도깨비와 따로 놓이며, 걷지 않습니다.
        /// 도깨비는 받침대 칸에 들어가지 않습니다.
        /// </summary>
        [Test]
        public void PedestalsStayPutAndSpiritsWalkAroundThem()
        {
            var pedestal = SnapshotPlacement.Relic(8, "받침대", new Vector2Int(3, 3), flipped: true);
            var snapshot = new ExhibitionSnapshot("A", new[]
            {
                pedestal,
                new SnapshotPlacement(false, 8, "도깨비", new Vector2Int(3, 2))
            });
            var scene = new ExhibitionVisitScene(snapshot, (building, id) => !building && id == 8, seed: 3);
            Assert.AreEqual(2, scene.Objects.Count);
            Assert.AreEqual(0, scene.Warnings.Count);
            Assert.IsTrue(pedestal.IsRelic);
            Assert.IsFalse(pedestal.IsSpirit);
            Assert.IsTrue(pedestal.Flipped);
            Assert.AreEqual(Vector2Int.one, pedestal.Size);
            Assert.IsFalse(new ExhibitionVisitScene(new ExhibitionSnapshot("A", new[] { pedestal }), (building, id) => false).Objects[0].Unknown,
                "받침대는 그림 묶음이 없으면 임시 전시대로 그리므로 모르는 객체가 아니다");
            bool moved = false;
            for (int step = 0; step < 50; step++)
            {
                scene.Walk(step);
                Assert.AreEqual(new Vector2Int(3, 3), scene.Objects[0].Cell, "받침대는 걷지 않는다");
                Assert.AreNotEqual(new Vector2Int(3, 3), scene.Objects[1].Cell);
                moved |= scene.Objects[1].Cell != new Vector2Int(3, 2);
            }
            Assert.IsTrue(moved, "도깨비는 걷는다");
        }

        /// <summary>건물은 기준 칸부터 2×2를 차지하고 도깨비는 한 칸을 차지합니다. 좌우 방향은 건물만 가집니다.</summary>
        [Test]
        public void BuildingsCoverTwoByTwoAndOnlyBuildingsKeepFlip()
        {
            var building = new SnapshotPlacement(true, 1, "건물", new Vector2Int(2, 3), flipped: true);
            var spirit = new SnapshotPlacement(false, 1, "도깨비", new Vector2Int(2, 3), flipped: true);
            Assert.AreEqual(new Vector2Int(2, 2), building.Size);
            Assert.AreEqual(Vector2Int.one, spirit.Size);
            Assert.IsTrue(building.Flipped);
            Assert.IsFalse(spirit.Flipped);
            foreach (var cell in new[] { new Vector2Int(2, 3), new Vector2Int(3, 3), new Vector2Int(2, 4), new Vector2Int(3, 4) })
                Assert.IsTrue(building.Covers(cell), cell.ToString());
            foreach (var cell in new[] { new Vector2Int(1, 3), new Vector2Int(4, 3), new Vector2Int(2, 2), new Vector2Int(2, 5) })
                Assert.IsFalse(building.Covers(cell), cell.ToString());
            Assert.IsTrue(spirit.Covers(new Vector2Int(2, 3)));
            Assert.IsFalse(spirit.Covers(new Vector2Int(3, 3)));
            CollectionAssert.AreEquivalent(
                new[] { new Vector2Int(2, 3), new Vector2Int(3, 3), new Vector2Int(2, 4), new Vector2Int(3, 4) },
                ExhibitionVisitScene.Cells(new VisitObject(building, true)).ToArray());
        }

        /// <summary>2×2가 격자 밖으로 나가는 건물은 안쪽으로 당기지 않고 경고와 함께 뺍니다. 가장자리에 꼭 맞는 건물은 그립니다.</summary>
        [TestCase(5, 5, true)]
        [TestCase(0, 0, true)]
        [TestCase(6, 5, false)]
        [TestCase(5, 6, false)]
        [TestCase(6, 6, false)]
        public void BuildingsLeavingTheGridAreNotShown(int x, int y, bool shown)
        {
            var snapshot = new ExhibitionSnapshot("A", new[] { new SnapshotPlacement(true, 1, "건물", new Vector2Int(x, y)) });
            var scene = new ExhibitionVisitScene(snapshot);
            Assert.AreEqual(shown ? 1 : 0, scene.Objects.Count);
            Assert.AreEqual(shown ? 0 : 1, scene.Warnings.Count);
            if (shown) Assert.AreEqual(new Vector2Int(x, y), scene.Objects[0].Cell);
        }

        /// <summary>기준 칸이 달라도 건물의 2×2 안에 놓인 배치는 겹침으로 알리고, 배치마다 한 번만 알립니다.</summary>
        [Test]
        public void OverlapWithAnyBuildingCellIsWarnedOncePerPlacement()
        {
            var snapshot = new ExhibitionSnapshot("A", new[]
            {
                new SnapshotPlacement(true, 1, "건물", new Vector2Int(2, 2)),
                new SnapshotPlacement(false, 1, "안쪽 도깨비", new Vector2Int(3, 3)),
                new SnapshotPlacement(true, 2, "걸친 건물", new Vector2Int(3, 3)),
                new SnapshotPlacement(false, 2, "바깥 도깨비", new Vector2Int(5, 5))
            });
            var scene = new ExhibitionVisitScene(snapshot);
            Assert.AreEqual(4, scene.Objects.Count);
            Assert.AreEqual(2, scene.Warnings.Count);
            CollectionAssert.AreEqual(snapshot.Placements.Select(row => row.Anchor), scene.Objects.Select(obj => obj.Cell));
        }

        /// <summary>걷는 도깨비는 건물의 기준 칸뿐 아니라 나머지 세 칸에도 들어가지 않고, 건물은 움직이지 않습니다.</summary>
        [Test]
        public void WalkingNeverEntersAnyCellOfABuilding()
        {
            var rows = new[]
            {
                new SnapshotPlacement(true, 1, "건물", new Vector2Int(2, 2), flipped: true),
                new SnapshotPlacement(false, 1, "왼쪽", new Vector2Int(1, 3)),
                new SnapshotPlacement(false, 2, "위쪽", new Vector2Int(3, 4)),
                new SnapshotPlacement(false, 3, "오른쪽", new Vector2Int(4, 2)),
                new SnapshotPlacement(false, 4, "아래쪽", new Vector2Int(2, 1))
            };
            for (int seed = 0; seed < 8; seed++)
            {
                var scene = new ExhibitionVisitScene(new ExhibitionSnapshot("A", rows), seed: seed);
                Assert.AreEqual(0, scene.Warnings.Count);
                for (int step = 0; step < 200; step++)
                {
                    scene.Walk(step);
                    Assert.AreEqual(new Vector2Int(2, 2), scene.Objects[0].Cell);
                    foreach (var obj in scene.Objects.Skip(1))
                        Assert.IsFalse(rows[0].Covers(obj.Cell), $"seed {seed} step {step}: {obj.Placement.Name} {obj.Cell}");
                }
            }
        }

        /// <summary>건물의 터치 영역은 내 홈과 같고, 뒤집어 놓은 건물은 원점을 축으로 좌우가 뒤집힙니다.</summary>
        [Test]
        public void BuildingTouchRectMatchesHomeAndMirrorsWhenFlipped()
        {
            var home = Jamkkaebi.Scripts.UI.Exhibition.ExhibitionDummyVisuals.BuildingTouchRect;
            var plain = FriendExhibitionRebuilder.TouchRect(new SnapshotPlacement(true, 1, "건물", Vector2Int.zero), null);
            var flipped = FriendExhibitionRebuilder.TouchRect(new SnapshotPlacement(true, 1, "건물", Vector2Int.zero, flipped: true), null);
            Assert.AreEqual(home, plain);
            Assert.AreEqual(-home.xMax, flipped.xMin, 1e-5f);
            Assert.AreEqual(-home.xMin, flipped.xMax, 1e-5f);
            Assert.AreEqual(home.yMin, flipped.yMin, 1e-5f);
            Assert.AreEqual(home.size, flipped.size);
            var spirit = FriendExhibitionRebuilder.TouchRect(new SnapshotPlacement(false, 1, "도깨비", Vector2Int.zero), null);
            Assert.AreEqual(new Rect(-.18f, 0, .36f, .48f), spirit);
        }

        /// <summary>
        /// 프리팹이 있는 건물은 카탈로그의 터치 영역을 쓰고, 좌우가 다른 영역은 뒤집으면 원점 반대쪽으로 넘어갑니다.
        /// 프리팹이 없는 항목은 카탈로그에 있어도 내 홈과 같은 기본 영역입니다.
        /// </summary>
        [Test]
        public void CatalogBuildingTouchRectIsMirroredAroundTheOrigin()
        {
            var prefab = new GameObject("Building Art");
            var catalog = ScriptableObject.CreateInstance<ExhibitionVisualCatalog>();
            try
            {
                var lopsided = new Rect(.1f, -.05f, .5f, .7f);
                catalog.Configure(new ExhibitionVisualDefinition[0], new[]
                {
                    new ExhibitionVisualDefinition(1, prefab, Vector3.one, Vector2.zero, lopsided),
                    new ExhibitionVisualDefinition(2, null, Vector3.one, Vector2.zero, lopsided)
                });
                var plain = FriendExhibitionRebuilder.TouchRect(new SnapshotPlacement(true, 1, "건물", Vector2Int.zero), catalog);
                var flipped = FriendExhibitionRebuilder.TouchRect(new SnapshotPlacement(true, 1, "건물", Vector2Int.zero, flipped: true), catalog);
                Assert.AreEqual(lopsided, plain);
                Assert.AreEqual(-.6f, flipped.xMin, 1e-5f);
                Assert.AreEqual(-.1f, flipped.xMax, 1e-5f);
                Assert.AreEqual(lopsided.yMin, flipped.yMin, 1e-5f);
                Assert.AreEqual(lopsided.height, flipped.height, 1e-5f);
                Assert.IsTrue(plain.Contains(new Vector2(.5f, .2f)));
                Assert.IsFalse(flipped.Contains(new Vector2(.5f, .2f)));
                Assert.IsTrue(flipped.Contains(new Vector2(-.5f, .2f)));

                var noArt = FriendExhibitionRebuilder.TouchRect(new SnapshotPlacement(true, 2, "건물", Vector2Int.zero, flipped: true), catalog);
                Assert.AreEqual(Jamkkaebi.Scripts.UI.Exhibition.ExhibitionDummyVisuals.BuildingTouchRect.size, noArt.size);
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(prefab);
            }
        }
    }
}
