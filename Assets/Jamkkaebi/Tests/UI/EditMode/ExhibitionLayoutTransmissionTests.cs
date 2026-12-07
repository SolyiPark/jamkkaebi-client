using System;
using Jamkkaebi.Scripts.UI.Exhibition;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI
{
    public sealed class ExhibitionLayoutTransmissionTests
    {
        /// <summary>숨긴 NPC와 표시 중인 건물을 포함한 서버 보유 목록 검증 fixture를 만듭니다.</summary>
        private static JObject Baseline() => JObject.Parse(@"{
            'grid':{'width':7,'height':7},
            'spirits':[{'relicId':2,'displayed':false,'hidden':false},
                {'relicId':8,'displayed':true,'hidden':true,'position':{'x':4,'y':4}}],
            'buildings':[{'buildingId':1,'displayed':true,'position':{'x':2,'y':2}}]}");

        /// <summary>일괄 요청의 허용 필드와 관리하지 않는 숨김 NPC의 배치 보존을 검증합니다.</summary>
        [Test]
        public void AggregateUsesOnlyServerFieldsAndPreservesUnmanagedHiddenSpirit()
        {
            var package = ExhibitionLayoutPackage.Build(new ExhibitionLayoutDraft(new Vector2Int(7,7),
                new ExhibitionObjectData[] { new ExhibitionNpcData("npc",2,true,new Vector2Int(1,1)),
                    new ExhibitionBuildingData("local/91",1,true,new Vector2Int(5,0),Vector2Int.one * 2) }), Baseline());
            Assert.AreEqual(1, package.Count); Assert.AreEqual(3, ((JArray)package["items"]).Count);
            // 도깨비는 type·id·x·y, 건물은 여기에 좌우 방향(flipped)이 더해진다.
            Assert.AreEqual(4, ((JObject)package["items"][0]).Count);
            Assert.AreEqual(5, ((JObject)package["items"][1]).Count);
            Assert.AreEqual(4, ((JObject)package["items"][2]).Count);
            Assert.AreEqual(1, (int)package["items"][1]["id"]);
            Assert.AreEqual(JTokenType.Boolean, package["items"][1]["flipped"].Type);
            Assert.IsFalse((bool)package["items"][1]["flipped"]);
            Assert.AreEqual(8, (int)package["items"][2]["id"]);
        }

        /// <summary>좌우로 뒤집은 건물은 flipped=true로 나가고 도깨비 항목에는 방향이 실리지 않는지 검증합니다.</summary>
        [Test]
        public void FlippedBuildingIsSentAsFlipped()
        {
            var package = ExhibitionLayoutPackage.Build(new ExhibitionLayoutDraft(new Vector2Int(7,7),
                new ExhibitionObjectData[] { new ExhibitionNpcData("npc",2,true,new Vector2Int(1,1)),
                    new ExhibitionBuildingData("local/91",1,true,new Vector2Int(5,0),Vector2Int.one * 2,0,true) }), Baseline());
            Assert.IsNull(package["items"][0]["flipped"]);
            Assert.IsTrue((bool)package["items"][1]["flipped"]);
        }

        /// <summary>홈이 다루지 않는 건물은 서버가 가진 방향 그대로 다시 나가고, 방향이 없는 응답이면 기본 방향으로 나가는지 검증합니다.</summary>
        [TestCase(true)]
        [TestCase(false)]
        [TestCase(null)]
        public void UnmanagedBuildingKeepsTheServerFacing(bool? serverFlipped)
        {
            JObject server = Baseline();
            if (serverFlipped.HasValue) server["buildings"][0]["flipped"] = serverFlipped.Value;
            var package = ExhibitionLayoutPackage.Build(new ExhibitionLayoutDraft(new Vector2Int(7,7),
                new ExhibitionObjectData[] { new ExhibitionNpcData("npc",2,true,new Vector2Int(1,1)) }), server);
            JObject building = null;
            foreach (JObject item in package["items"]) if ((string)item["type"] == "BUILDING") building = item;
            Assert.IsNotNull(building);
            Assert.AreEqual(serverFlipped == true, (bool)building["flipped"]);
        }

        /// <summary>회수한 관리 대상만 PUT 목록에서 제외되고 다른 서버 객체는 남는지 검증합니다.</summary>
        [Test]
        public void RecalledManagedObjectIsOmittedWhileUnmanagedObjectRemains()
        {
            var result = ExhibitionLayoutPackage.Build(new ExhibitionLayoutDraft(new Vector2Int(7,7),
                new[] { new ExhibitionBuildingData("building",1,false,Vector2Int.zero,Vector2Int.one) }), Baseline());
            Assert.AreEqual(1, ((JArray)result["items"]).Count);
            Assert.AreEqual("SPIRIT", (string)result["items"][0]["type"]);
        }

        /// <summary>미보유·미바인딩·회전·서버와 다른 칸 수·범위·충돌 배치가 저장 전에 거부되는지 검증합니다.</summary>
        [TestCase(0, 0, 2, 2, 2)] // 미바인딩
        [TestCase(99, 0, 2, 2, 2)] // 미보유
        [TestCase(1, 1, 2, 2, 2)] // 서버 미지원 회전
        [TestCase(1, 0, 1, 2, 2)] // 건물은 2×2여야 한다
        [TestCase(1, 0, 3, 2, 2)] // 건물은 2×2여야 한다
        [TestCase(1, 0, 2, 6, 0)] // 2×2가 격자 밖으로 나감
        [TestCase(1, 0, 2, int.MaxValue, 0)] // 칸 수를 더하면 넘치는 좌표
        [TestCase(1, 0, 2, 0, int.MaxValue)]
        [TestCase(1, 0, 2, int.MaxValue - 1, int.MaxValue - 1)]
        [TestCase(1, 0, 2, 4, 4)] // 보존 대상과 기준 칸이 충돌
        [TestCase(1, 0, 2, 3, 3)] // 보존 대상과 2×2의 다른 칸이 충돌
        public void UnsupportedOrDestructiveDraftIsRejected(int id, int turns, int size, int x, int y)
        {
            var draft = new ExhibitionLayoutDraft(new Vector2Int(7,7), new[] {
                new ExhibitionBuildingData("building",id,true,new Vector2Int(x,y),new Vector2Int(size,size),turns) });
            Assert.Throws<InvalidOperationException>(() => ExhibitionLayoutPackage.Build(draft, Baseline()));
        }

        /// <summary>도깨비 좌표에 1을 더하면 넘치는 값이어도 격자 밖으로 거부되는지 검증합니다.</summary>
        [TestCase(int.MaxValue, 0)]
        [TestCase(0, int.MaxValue)]
        public void SpiritAtACoordinateThatOverflowsWhenItsSizeIsAddedIsRejected(int x, int y)
        {
            var draft = new ExhibitionLayoutDraft(new Vector2Int(7,7),
                new ExhibitionObjectData[] { new ExhibitionNpcData("npc",2,true,new Vector2Int(x,y)) });
            Assert.Throws<InvalidOperationException>(() => ExhibitionLayoutPackage.Build(draft, Baseline()));
        }

        /// <summary>도깨비가 보존할 건물의 2×2 가운데 기준 칸이 아닌 칸에 서 있어도 거부되는지 검증합니다.</summary>
        [Test]
        public void SpiritInsideAPreservedBuildingFootprintIsRejected()
        {
            // 건물 1은 관리 대상이 아니라 서버 자리(2,2)가 보존된다. 3,3은 그 2×2 안이다.
            var draft = new ExhibitionLayoutDraft(new Vector2Int(7,7),
                new ExhibitionObjectData[] { new ExhibitionNpcData("npc",2,true,new Vector2Int(3,3)) });
            Assert.Throws<InvalidOperationException>(() => ExhibitionLayoutPackage.Build(draft, Baseline()));
            var beside = new ExhibitionLayoutDraft(new Vector2Int(7,7),
                new ExhibitionObjectData[] { new ExhibitionNpcData("npc",2,true,new Vector2Int(4,3)) });
            Assert.AreEqual(3, ((JArray)ExhibitionLayoutPackage.Build(beside, Baseline())["items"]).Count);
        }

        /// <summary>동일 서버 ID 중복과 서로 다른 격자 규격의 저장 거부를 검증합니다.</summary>
        [Test]
        public void DuplicateServerIdentityAndGridMismatchAreRejected()
        {
            var item = new ExhibitionBuildingData("building",1,true,Vector2Int.zero,Vector2Int.one);
            Assert.Throws<InvalidOperationException>(() => ExhibitionLayoutPackage.Build(
                new ExhibitionLayoutDraft(new Vector2Int(7,7), new[] { item, item }), Baseline()));
            Assert.Throws<InvalidOperationException>(() => ExhibitionLayoutPackage.Build(
                new ExhibitionLayoutDraft(new Vector2Int(20,20), new[] { item }), Baseline()));
        }

        /// <summary>받침대 목록(relics)을 주는 서버 응답. 5번 받침대는 홈이 다루지 않으면 서버 자리·방향대로 보존된다.</summary>
        private static JObject WithPedestals()
        {
            var server = Baseline();
            server["relics"] = JArray.Parse(@"[{'relicId':2,'displayed':false},
                {'relicId':5,'displayed':true,'position':{'x':0,'y':0},'flipped':true}]");
            return server;
        }

        private static JObject Find(JObject package, string type, int id)
        {
            foreach (JObject item in package["items"])
                if ((string)item["type"] == type && (int)item["id"] == id) return item;
            return null;
        }

        /// <summary>받침대는 1×1 RELIC 항목으로 좌우 방향과 함께 나가고, 홈이 다루지 않는 받침대는 서버 방향 그대로 남는지 검증합니다.</summary>
        [Test]
        public void PedestalIsSentAsOneCellRelicWithFacing()
        {
            var package = ExhibitionLayoutPackage.Build(new ExhibitionLayoutDraft(new Vector2Int(7,7),
                new ExhibitionObjectData[] { new ExhibitionPedestalData("pedestal",2,true,new Vector2Int(6,6),0,true) }),
                WithPedestals());
            var sent = Find(package, "RELIC", 2);
            Assert.IsNotNull(sent);
            Assert.AreEqual(5, sent.Count);
            Assert.AreEqual(6, (int)sent["x"]); Assert.AreEqual(6, (int)sent["y"]);
            Assert.IsTrue((bool)sent["flipped"]);
            var kept = Find(package, "RELIC", 5);
            Assert.IsNotNull(kept, "홈이 다루지 않는 받침대는 보존한다");
            Assert.IsTrue((bool)kept["flipped"]);
            Assert.AreEqual(4, ((JArray)package["items"]).Count, "도깨비 8, 건물 1, 받침대 2·5");
        }

        /// <summary>회수한 받침대는 빠지고, 같은 relicId의 도깨비 배치에는 영향이 없는지 검증합니다.</summary>
        [Test]
        public void RecalledPedestalIsOmittedWithoutTouchingTheSpirit()
        {
            var package = ExhibitionLayoutPackage.Build(new ExhibitionLayoutDraft(new Vector2Int(7,7),
                new ExhibitionObjectData[] { new ExhibitionPedestalData("pedestal",5,false,Vector2Int.zero),
                    new ExhibitionNpcData("npc",2,true,new Vector2Int(0,0)) }), WithPedestals());
            Assert.IsNull(Find(package, "RELIC", 5));
            Assert.IsNotNull(Find(package, "SPIRIT", 2));
        }

        /// <summary>받침대를 모르는 옛 서버(relics 없음)와 받침대 자리 충돌, 잘못된 relics 응답을 송신 전에 거부하는지 검증합니다.</summary>
        [Test]
        public void PedestalUnknownToTheServerOrOverlappingIsRejected()
        {
            var pedestal = new ExhibitionLayoutDraft(new Vector2Int(7,7),
                new ExhibitionObjectData[] { new ExhibitionPedestalData("pedestal",2,true,new Vector2Int(6,6)) });
            Assert.Throws<InvalidOperationException>(() => ExhibitionLayoutPackage.Build(pedestal, Baseline()));
            var nullRelics = Baseline(); nullRelics["relics"] = JValue.CreateNull();
            Assert.Throws<InvalidOperationException>(() => ExhibitionLayoutPackage.Build(pedestal, nullRelics));

            // 보존할 건물 1(2,2)의 2×2 안
            var onBuilding = new ExhibitionLayoutDraft(new Vector2Int(7,7),
                new ExhibitionObjectData[] { new ExhibitionPedestalData("pedestal",2,true,new Vector2Int(3,3)) });
            Assert.Throws<InvalidOperationException>(() => ExhibitionLayoutPackage.Build(onBuilding, WithPedestals()));
            // 보존할 받침대 5(0,0)와 같은 칸에 선 도깨비
            var onPedestal = new ExhibitionLayoutDraft(new Vector2Int(7,7),
                new ExhibitionObjectData[] { new ExhibitionNpcData("npc",2,true,Vector2Int.zero) });
            Assert.Throws<InvalidOperationException>(() => ExhibitionLayoutPackage.Build(onPedestal, WithPedestals()));

            var malformed = Baseline(); malformed["relics"] = 3;
            Assert.Throws<FormatException>(() => ExhibitionLayoutPackage.Build(
                new ExhibitionLayoutDraft(new Vector2Int(7,7), Array.Empty<ExhibitionObjectData>()), malformed));
        }

        /// <summary>잘못된 보유 목록이 전체 배치를 지우는 빈 요청으로 변환되지 않는지 검증합니다.</summary>
        [Test]
        public void MalformedBaselineCannotBecomeEmptyFullReplacement()
        {
            var baseline = Baseline(); baseline.Remove("spirits");
            Assert.Throws<FormatException>(() => ExhibitionLayoutPackage.Build(
                new ExhibitionLayoutDraft(new Vector2Int(7,7), Array.Empty<ExhibitionObjectData>()), baseline));
        }
    }
}
