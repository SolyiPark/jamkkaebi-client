using System.Linq;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Friends;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 걷다가 앞·뒤 그림을 바꿔도 날개·구름·꼬리·귀·솔 장식이 제자리에서 움직이는지 확인한다.
    /// </summary>
    /// <remarks>
    /// 이 파츠들은 Additive 레이어가 기본 자세에 변화량만 더한다. 애니메이터는 다시 켜질 때 그 순간의 본 자세를 기본 자세로 다시 잡으므로,
    /// 움직이던 중에 끄면 그만큼 기본 자세가 밀리고 전환할 때마다 쌓인다. 애니메이터는 플레이 모드에서만 돌아서 여기서 확인한다.
    /// </remarks>
    public sealed class DokkaebiRigRestPoseTests
    {
        private const string CatalogPath = "Assets/Jamkkaebi/Configuration/ExhibitionVisualCatalog.asset";

        // 파츠가 기본 자세에서 벗어날 때까지 이만큼씩 애니메이터를 돌린다(귀는 2초 넘어서야 쫑긋한다)
        private const float Step = .05f;
        private const float MaxWait = 4f;

        [TestCase(4, new[] { "Body/Body_1/Tail", "Body/Body_1/Ear_L", "Body/Body_1/Ear_R" }, TestName = "B1 꼬리·귀")]
        [TestCase(5, new[] { "Body/Body_1/Wing_L", "Body/Body_1/Wing_R", "Body/Body_1/Cloud" }, TestName = "B2 날개·구름")]
        [TestCase(8, new[] { "Body/Body_1/Tassel_L", "Body/Body_1/Tassel_L/Tassel_L_Tip", "Body/Body_1/Tassel_R" }, TestName = "C2 솔 장식")]
        public void TurningAroundMidAnimationKeepsTheRestPose(int relicId, string[] bonePaths)
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<ExhibitionVisualCatalog>(CatalogPath);
            Assert.IsTrue(catalog.TryGet(false, relicId, out var definition));
            var root = new GameObject("Visual");
            try
            {
                var view = root.AddComponent<DokkaebiVisualView>();
                view.Build(definition, null);
                var animator = root.transform.GetChild(0).GetComponentInChildren<Animator>();
                var bones = bonePaths.Select(path => animator.transform.Find(path)).ToArray();
                Assert.That(bones, Has.None.Null, "본 경로");
                var restPositions = bones.Select(b => b.localPosition).ToArray();
                var restRotations = bones.Select(b => b.localRotation).ToArray();

                bool Moved() => Enumerable.Range(0, bones.Length).Any(i =>
                    Quaternion.Angle(bones[i].localRotation, restRotations[i]) > 1f ||
                    Vector3.Distance(bones[i].localPosition, restPositions[i]) > .01f);

                for (int turn = 1; turn <= 4; turn++)
                {
                    // 걷는 중처럼 파츠가 기본 자세에서 벗어난 순간에 돌아선다
                    float waited = 0;
                    do { animator.Update(Step); waited += Step; } while (!Moved() && waited < MaxWait);
                    Assert.IsTrue(Moved(), "돌아서는 순간에 파츠가 움직이고 있어야 확인이 된다");

                    // 뒤돌았다가 다시 앞을 본다
                    view.SetFacing(new DokkaebiFacing(true, false));
                    view.SetFacing(DokkaebiFacing.Default);

                    // 다시 켠 애니메이터는 0초부터 시작하고 그때 Additive 레이어의 변화량은 0이므로, 본은 처음 자리여야 한다
                    animator.Update(0f);
                    for (int i = 0; i < bones.Length; i++)
                    {
                        Assert.That(Vector3.Distance(bones[i].localPosition, restPositions[i]), Is.LessThan(1e-3f), $"{turn}번째 전환 뒤 {bonePaths[i]} 위치");
                        Assert.That(Quaternion.Angle(bones[i].localRotation, restRotations[i]), Is.LessThan(.1f), $"{turn}번째 전환 뒤 {bonePaths[i]} 각도");
                    }
                }
            }
            finally { Object.DestroyImmediate(root); }
#else
            Assert.Ignore("에셋 데이터베이스가 있는 에디터에서만 돈다.");
#endif
        }
    }
}
