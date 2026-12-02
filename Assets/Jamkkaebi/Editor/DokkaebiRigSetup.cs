using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Animation;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.U2D.Animation;

/// <summary>
/// 도깨비 psb에 리그를 입히고 스프라이트 라이브러리와 프리팹까지 만드는 에디터 도구입니다.
/// </summary>
/// <remarks>
/// 본 6개(Body, Body_1, Leg_L, Leg_R, Hand_L, Hand_R)와 몸통 메시·가중치는 기준 psb(C2)에서 복사합니다.
/// 도깨비마다 다른 부분(추가 본, 스프라이트가 따라갈 본)은 <see cref="RigConfig"/>에 적습니다.
/// 메뉴를 다시 실행하면 psb의 리그, 스프라이트 라이브러리, 프리팹을 처음부터 다시 만듭니다.
/// 프리팹을 다시 만들면 프리팹에서 직접 고친 내용은 사라집니다.
/// </remarks>
public static class DokkaebiRigSetup
{
    private const string SourceFolder = "Assets/Jamkkaebi/Art/Characters/Source";
    private const string ClipFolder = "Assets/Jamkkaebi/Art/Characters/Animations/Clips";
    private const string LibraryFolder = "Assets/Jamkkaebi/Art/Characters/Animations/SpriteLibraries";
    private const string PrefabFolder = "Assets/Jamkkaebi/Prefabs/Characters";
    private const string ControllerPath = "Assets/Jamkkaebi/Art/Characters/Animations/Controllers/DokkaebiCommon.controller";
    private const string TemplateCode = "C2";
    private const string BodySpriteName = "body";
    private const string DefaultBoneName = "Body_1";
    private const string OpenLabel = "Open";
    private const string ClosedLabel = "Closed";
    private const string ClosedSuffix = "_closed";
    private const string SmileLabel = "Smile";
    private const string SmileSuffix = "_smile";
    private const string SadLabel = "Sad";
    private const string SadSuffix = "_sad";
    private const string MouthCategory = "mouth";
    // 눈 말고도 *_sad 짝이 있으면 시무룩할 때 바뀌는 파츠(입, A3 개구리 모자)
    private static readonly string[] SadSwapParts = { MouthCategory, "hat" };
    // 시무룩할 때 머리에서 떨어지다 사라지는 잎(C3). 이 본이 있는 도깨비만 전용 오버라이드 컨트롤러를 쓴다
    private const string LeafSpriteName = "leaf";
    private const string LeafBonePath = "Body/Body_1/Leaf";
    private const string ThankfulTrigger = "Thankful";
    private const string NegativeTrigger = "Negative";
    private const float ClipFrameRate = 60f;

    // 모든 도깨비가 기준(C2)에서 그대로 가져오는 공통 본
    private static readonly HashSet<string> BaseBoneNames = new HashSet<string> { "Body", "Leg_L", "Leg_R", "Hand_R", "Hand_L", "Body_1" };

    /// <summary>기준 리그에 없는 본 하나. 좌표는 문서 픽셀(왼쪽 아래가 원점)입니다.</summary>
    private sealed class ExtraBone
    {
        public string Name;
        public string ParentName;
        public Vector2 Start;
        public Vector2 End;
    }

    /// <summary>
    /// 붙은 쪽은 고정하고 바깥쪽만 움직이는 파츠. 고정 본(RootBone)과 움직이는 본(TipBone) 두 개를 따라가는 격자 메시를 씁니다.
    /// </summary>
    /// <remarks>
    /// 움직이는 본의 시작점에서 본 방향으로 잰 거리가 <see cref="BlendFrom"/>보다 짧으면 고정 본만,
    /// <see cref="BlendTo"/>보다 길면 움직이는 본만 따라가고, 그 사이는 부드럽게 섞습니다(문서 픽셀).
    /// </remarks>
    private sealed class BendPart
    {
        public string SpriteName;
        public string RootBone;
        public string TipBone;
        public float BlendFrom;
        public float BlendTo;
        // 끝부분이 움직이는 본을 따라가는 최대 비율(1이면 본만큼, 0.5면 절반만 움직임).
        // 같은 클립을 쓰는 도깨비 가운데 하나만 움직임을 줄이고 싶을 때 쓴다
        public float Strength = 1f;
    }

    /// <summary>도깨비 한 종의 리그 설정.</summary>
    private sealed class RigConfig
    {
        public string Code;
        public ExtraBone[] ExtraBones = new ExtraBone[0];
        public BendPart[] BendParts = new BendPart[0];
        // 스프라이트 이름 → 따라갈 본 이름. 여기 없는 스프라이트는 기본 규칙을 따른다
        public Dictionary<string, string> SpriteBones = new Dictionary<string, string>();
        // 몸통 윤곽이 기준(C2)과 다르면 true. 몸통 모양에 맞춘 격자 메시를 새로 만들고 가중치는 기준 메시에서 옮겨 온다
        public bool FitBodyMesh;
    }

    private static readonly RigConfig B2 = new RigConfig
    {
        Code = "B2",
        ExtraBones = new[]
        {
            // 날개는 몸에 붙는 쪽이 관절, 깃 끝 쪽이 본의 끝
            new ExtraBone { Name = "Wing_L", ParentName = "Body_1", Start = new Vector2(737.7f, 568.9f), End = new Vector2(683.4f, 858.4f) },
            new ExtraBone { Name = "Wing_R", ParentName = "Body_1", Start = new Vector2(1231.8f, 499.1f), End = new Vector2(1437.1f, 676.7f) },
            // 구름은 가운데에서 위로 향하는 본 하나로 통째로 움직인다
            new ExtraBone { Name = "Cloud", ParentName = "Body_1", Start = new Vector2(965.7f, 830f), End = new Vector2(965.7f, 930f) },
        },
        SpriteBones = new Dictionary<string, string>
        {
            { "deco_L", "Wing_L" },
            { "deco_R", "Wing_R" },
            { "hat", "Cloud" },
        },
    };

    private static readonly RigConfig B1 = new RigConfig
    {
        Code = "B1",
        ExtraBones = new[]
        {
            // 꼬리는 사용자가 그린 뒷모습 꼬리 줄기를 좌우 반전해 몸통 뒤 오른쪽에 둔 것이다(끝은 오른쪽 귀 뒤로 지나간다).
            // 꼬리가 몸통 윤곽 밖으로 나오는 아래쪽 지점이 관절, 줄기 끝이 본의 끝
            new ExtraBone { Name = "Tail", ParentName = "Body_1", Start = new Vector2(1265.0f, 251.0f), End = new Vector2(1331.0f, 560.0f) },
            // 귀 본은 머리에 붙은 면(이음선)의 가운데에서 시작해 이음선에 수직으로 귀 끝까지 간다.
            // 이음선은 왼쪽 귀는 귀를 가로지르는 머리 윤곽, 오른쪽 귀(머리 위에 그려짐)는 귀의 안쪽 가장자리다.
            new ExtraBone { Name = "Ear_L", ParentName = "Body_1", Start = new Vector2(711.7f, 702.8f), End = new Vector2(620.6f, 765.5f) },
            new ExtraBone { Name = "Ear_R", ParentName = "Body_1", Start = new Vector2(1163.2f, 525.1f), End = new Vector2(1340.6f, 567.0f) },
        },
        SpriteBones = new Dictionary<string, string>
        {
            { "tail", "Tail" },
        },
        BendParts = new[]
        {
            // 이음선 안쪽(머리에 붙은 면 전체)은 Body_1에 고정하고, 거기서 귀 끝 근처까지 가중치를 천천히 옮겨
            // 귀가 한 곳에서 꺾이지 않고 뿌리부터 끝까지 고르게 휘게 한다(귀 끝까지 거리: 왼쪽 110px, 오른쪽 182px).
            // 오른쪽 귀의 안쪽 가장자리는 위아래 끝이 휘어 본 방향으로 30px까지 나오므로 그만큼 고정 구간을 늘린다
            new BendPart { SpriteName = "ear_L", RootBone = "Body_1", TipBone = "Ear_L", BlendFrom = 0f, BlendTo = 95f },
            new BendPart { SpriteName = "ear_R", RootBone = "Body_1", TipBone = "Ear_R", BlendFrom = 30f, BlendTo = 160f },
        },
        // 정수리의 석류 꼭지 때문에 몸통이 C2보다 위로 50px 길다
        FitBodyMesh = true,
    };

    private static readonly RigConfig A1 = new RigConfig
    {
        Code = "A1",
        ExtraBones = new[]
        {
            // 꼬리는 몸통 뒤에 있다. 몸통 윤곽이 꼬리를 가로지르는 이음선 가운데에서 이음선에 수직으로 꼬리 끝까지 간다
            new ExtraBone { Name = "Tail", ParentName = "Body_1", Start = new Vector2(1235.4f, 197.0f), End = new Vector2(1281.3f, 166.5f) },
        },
        BendParts = new[]
        {
            // 몸통에 가려진 부분은 고정하고, 밖으로 나온 부분(끝까지 55px)이 끝으로 갈수록 꼬리 본을 더 따라간다
            new BendPart { SpriteName = "tail", RootBone = "Body_1", TipBone = "Tail", BlendFrom = 0f, BlendTo = 50f },
        },
        // 안경·모자(등껍질)는 기본 규칙대로 Body_1에 붙어 몸과 함께 움직인다. 몸통 윤곽은 C2와 같아 기준 메시를 그대로 쓴다
    };

    private static readonly RigConfig C1 = new RigConfig
    {
        Code = "C1",
        ExtraBones = new[]
        {
            // 날개는 몸통 뒤에 있다. 몸통 윤곽이 날개를 가로지르는 이음선 가운데가 관절, 가장 먼 깃 끝이 본의 끝.
            // 이름을 B2와 같게 두어 WingFlap 클립(Body/Body_1/Wing_L·Wing_R)을 그대로 쓴다
            new ExtraBone { Name = "Wing_L", ParentName = "Body_1", Start = new Vector2(670.9f, 634.0f), End = new Vector2(543.0f, 571.0f) },
            new ExtraBone { Name = "Wing_R", ParentName = "Body_1", Start = new Vector2(1285.8f, 534.5f), End = new Vector2(1468.0f, 447.0f) },
        },
        BendParts = new[]
        {
            // 날개를 통째로 돌리지 않고, 몸통 뒤의 뿌리(이음선 안쪽)는 Body_1에 고정한 채
            // 깃 끝으로 갈수록 날개 본을 더 따라가게 해 뿌리부터 부드럽게 휘며 펄럭이게 한다(깃 끝까지 왼쪽 143px, 오른쪽 202px)
            new BendPart { SpriteName = "deco_L", RootBone = "Body_1", TipBone = "Wing_L", BlendFrom = 0f, BlendTo = 135f },
            new BendPart { SpriteName = "deco_R", RootBone = "Body_1", TipBone = "Wing_R", BlendFrom = 0f, BlendTo = 190f },
        },
        // 왕관(hat)과 리본(bow)은 기본 규칙대로 Body_1에 붙는다. 몸통 윤곽은 C2와 같다
    };

    private static readonly RigConfig B3 = new RigConfig
    {
        Code = "B3",
        ExtraBones = new[]
        {
            // 귀 본은 B1과 같은 방법으로 잡는다. 왼쪽 귀는 몸통 뒤(머리 윤곽이 이음선), 오른쪽 귀는 머리 위에 그려져 귀의 안쪽 가장자리가 이음선이다
            new ExtraBone { Name = "Ear_L", ParentName = "Body_1", Start = new Vector2(706.4f, 699.0f), End = new Vector2(620.5f, 755.8f) },
            new ExtraBone { Name = "Ear_R", ParentName = "Body_1", Start = new Vector2(1134.3f, 617.3f), End = new Vector2(1309.9f, 663.2f) },
        },
        BendParts = new[]
        {
            // 귀 끝까지 거리: 왼쪽 103px, 오른쪽 181px. 머리에 붙은 면은 고정하고 끝으로 갈수록 귀 본을 더 따라간다.
            // B3 귀는 B1보다 커서 같은 EarTwitch(14도)로는 너무 튕기므로 귀 본 움직임의 60%만 따라간다
            new BendPart { SpriteName = "ear_L", RootBone = "Body_1", TipBone = "Ear_L", BlendFrom = 0f, BlendTo = 90f, Strength = 0.6f },
            new BendPart { SpriteName = "ear_R", RootBone = "Body_1", TipBone = "Ear_R", BlendFrom = 15f, BlendTo = 160f, Strength = 0.6f },
        },
        // 자개 뿔(antler)·잎(leaf)은 단단한 장식이라 기본 규칙대로 Body_1에 붙는다. 몸통 윤곽은 C2와 같다
    };

    private static readonly RigConfig A3 = new RigConfig
    {
        Code = "A3",
        // 개구리 모자(hat)는 기본 규칙대로 Body_1에 붙는다. 추가 본이 없고 몸통 윤곽은 C2와 같다. 원본에 빛(glow) 레이어가 없다
    };

    private static readonly RigConfig C3 = new RigConfig
    {
        Code = "C3",
        ExtraBones = new[]
        {
            // 귀 본은 B1·B3와 같은 방법. 왼쪽 귀는 몸통 뒤(머리 윤곽이 이음선), 오른쪽 귀는 머리 위에 그려져 귀의 안쪽 가장자리가 이음선
            new ExtraBone { Name = "Ear_L", ParentName = "Body_1", Start = new Vector2(780.2f, 785.4f), End = new Vector2(711.8f, 857.7f) },
            new ExtraBone { Name = "Ear_R", ParentName = "Body_1", Start = new Vector2(1095.8f, 702.3f), End = new Vector2(1209.3f, 811.4f) },
            // 꼬리는 몸통 뒤에서 나와 위로 휘어 올라간다. 이음선 가운데에서 꼬리 끝으로 향한다
            new ExtraBone { Name = "Tail", ParentName = "Body_1", Start = new Vector2(1262.5f, 245.0f), End = new Vector2(1387.0f, 448.0f) },
            // 머리 위 잎은 시무룩할 때 떨어지므로 잎 가운데에 본을 둔다(잎이 본을 중심으로 흔들리며 떨어진다)
            new ExtraBone { Name = "Leaf", ParentName = "Body_1", Start = new Vector2(866f, 715f), End = new Vector2(930f, 715f) },
        },
        SpriteBones = new Dictionary<string, string>
        {
            { LeafSpriteName, "Leaf" },
        },
        BendParts = new[]
        {
            // 귀 끝까지 거리: 왼쪽 100px, 오른쪽 157px. B3처럼 귀가 커서 귀 본 움직임의 60%만 따라간다
            new BendPart { SpriteName = "ear_L", RootBone = "Body_1", TipBone = "Ear_L", BlendFrom = 0f, BlendTo = 90f, Strength = 0.6f },
            new BendPart { SpriteName = "ear_R", RootBone = "Body_1", TipBone = "Ear_R", BlendFrom = 15f, BlendTo = 140f, Strength = 0.6f },
            // 이음선이 꼬리 본 방향과 비스듬해서 이음선 양 끝이 본 방향으로 ±33px까지 퍼진다. 그 안은 고정하고 끝(238px)으로 갈수록 꼬리 본을 따라간다
            new BendPart { SpriteName = "tail", RootBone = "Body_1", TipBone = "Tail", BlendFrom = 35f, BlendTo = 220f },
        },
        // 수염(whisker)·배의 발바닥(paw)은 기본 규칙대로 Body_1에 붙는다. 몸통 윤곽은 C2와 같다
    };

    // ---------- 뒷모습 ----------
    // 뒷모습 psb(Dokkaebi_코드_Back)는 앞모습 psb에서 얼굴을 빼고 일부 레이어를 평행 이동해 만든다(몸통은 뒤집지 않음).
    // 사용자가 그린 B2 뒷모습 기준: 뿔은 오른쪽으로 205px·아래로 36px, 빛은 오른쪽으로 228px·위로 6px 옮겨 몸통 뒤에 두고,
    // 날개는 왼쪽 것을 아래로 59px, 오른쪽 것을 왼쪽으로 340px·아래로 31px 옮겨 등 위(몸통 앞)에 둔다. 손·귀 등 옆 파츠는 앞모습 그대로.
    // 옮긴 파츠의 본도 같은 만큼 옮긴다(문서 좌표는 위가 +y라 아래로 옮기면 y가 줄어든다)

    private static readonly RigConfig A1Back = new RigConfig
    {
        Code = "A1_Back",
        ExtraBones = new[]
        {
            // 사용자가 그린 뒷모습 꼬리는 몸통 왼쪽 아래에 얹혀 있다. 윤곽선이 없는 오른쪽 위 가장자리가 몸에 붙은 뿌리,
            // 왼쪽 아래 모서리가 끝이다. 이름을 앞모습과 같게 두어 TailWag 클립(Body/Body_1/Tail)을 그대로 쓴다
            new ExtraBone { Name = "Tail", ParentName = "Body_1", Start = new Vector2(803.5f, 236.0f), End = new Vector2(750.0f, 222.0f) },
        },
        BendParts = new[]
        {
            // 앞모습처럼 뿌리는 몸에 고정하고 끝(55px)으로 갈수록 꼬리 본을 더 따라간다
            new BendPart { SpriteName = "tail", RootBone = "Body_1", TipBone = "Tail", BlendFrom = 0f, BlendTo = 50f },
        },
        // 등껍질(hat)은 사용자가 뒷모습용으로 새로 그려 맨 위에 둔다. 뿔·빛은 몸통 뒤. 몸통 윤곽은 C2와 같아 기준 메시를 그대로 쓴다
    };

    private static readonly RigConfig A3Back = new RigConfig
    {
        Code = "A3_Back",
        // 사용자가 그린 뒷모습. 몸통(등 무늬 포함)·손은 앞모습과 같은 자리, 뿔은 좌우 반전해 몸통 뒤 오른쪽에 있고,
        // 개구리 모자(hat)는 뒷모습용으로 새로 그려 맨 위에 둔다. 앞모습처럼 추가 본이 없고 몸통 윤곽은 C2와 같다
    };

    private static readonly RigConfig C3Back = new RigConfig
    {
        Code = "C3_Back",
        ExtraBones = new[]
        {
            // 사용자가 그린 뒷모습. 귀는 앞모습과 같은 자리라 앞모습 귀 본을 그대로 쓴다(왼쪽 귀는 몸통 뒤, 오른쪽 귀는 머리 위)
            new ExtraBone { Name = "Ear_L", ParentName = "Body_1", Start = new Vector2(780.2f, 785.4f), End = new Vector2(711.8f, 857.7f) },
            new ExtraBone { Name = "Ear_R", ParentName = "Body_1", Start = new Vector2(1095.8f, 702.3f), End = new Vector2(1209.3f, 811.4f) },
            // 꼬리는 몸통 왼쪽 아래에 얹혀 있다. 윤곽선이 끊긴 오른쪽 끝이 몸에 붙은 뿌리, 왼쪽 위로 휘어 올라간 끝이 꼬리 끝이다.
            // 이름을 앞모습과 같게 두어 TailWag 클립(Body/Body_1/Tail)을 그대로 쓴다
            new ExtraBone { Name = "Tail", ParentName = "Body_1", Start = new Vector2(772.0f, 265.0f), End = new Vector2(594.0f, 434.0f) },
        },
        BendParts = new[]
        {
            new BendPart { SpriteName = "ear_L", RootBone = "Body_1", TipBone = "Ear_L", BlendFrom = 0f, BlendTo = 90f, Strength = 0.6f },
            new BendPart { SpriteName = "ear_R", RootBone = "Body_1", TipBone = "Ear_R", BlendFrom = 15f, BlendTo = 140f, Strength = 0.6f },
            // 뿌리 이음선이 본 방향으로 ±20px쯤 퍼진다. 그 안은 고정하고 끝(245px)으로 갈수록 꼬리 본을 따라간다
            new BendPart { SpriteName = "tail", RootBone = "Body_1", TipBone = "Tail", BlendFrom = 30f, BlendTo = 220f },
        },
        // 뿔·빛은 몸통 뒤 오른쪽, 손은 앞모습과 같은 자리. 몸통 윤곽은 C2와 같다
    };

    private static readonly RigConfig B1Back = new RigConfig
    {
        Code = "B1_Back",
        ExtraBones = new[]
        {
            // 사용자가 그린 뒷모습 꼬리는 몸통 위에 얹혀 있다. 아래쪽 덩어리가 몸에 붙은 뿌리, 위로 말려 올라간 줄기 끝이 본의 끝.
            // 이름을 앞모습과 같게 두어 TailWag 클립(Body/Body_1/Tail)을 그대로 쓴다
            new ExtraBone { Name = "Tail", ParentName = "Body_1", Start = new Vector2(760.0f, 290.0f), End = new Vector2(712.0f, 575.0f) },
            // 귀는 앞모습 귀를 옮기기만 했으므로(왼쪽 아래로 55px, 오른쪽 위로 42px) 앞모습 귀 본도 같은 만큼 옮긴다
            new ExtraBone { Name = "Ear_L", ParentName = "Body_1", Start = new Vector2(713.1f, 647.4f), End = new Vector2(622.0f, 710.1f) },
            new ExtraBone { Name = "Ear_R", ParentName = "Body_1", Start = new Vector2(1164.6f, 567.6f), End = new Vector2(1342.0f, 609.5f) },
        },
        BendParts = new[]
        {
            // 덩어리와 줄기 아래쪽은 몸에 고정하고 줄기 끝(뿌리에서 290px)으로 갈수록 꼬리 본을 더 따라간다
            new BendPart { SpriteName = "tail", RootBone = "Body_1", TipBone = "Tail", BlendFrom = 20f, BlendTo = 260f },
            new BendPart { SpriteName = "ear_L", RootBone = "Body_1", TipBone = "Ear_L", BlendFrom = 0f, BlendTo = 95f },
            new BendPart { SpriteName = "ear_R", RootBone = "Body_1", TipBone = "Ear_R", BlendFrom = 30f, BlendTo = 160f },
        },
        // 몸통은 앞모습과 같다(정수리 석류 꼭지 때문에 C2보다 길어 메시를 새로 맞춘다)
        FitBodyMesh = true,
    };

    private static readonly RigConfig B2Back = new RigConfig
    {
        Code = "B2_Back",
        ExtraBones = new[]
        {
            new ExtraBone { Name = "Wing_L", ParentName = "Body_1", Start = new Vector2(737.7f, 509.9f), End = new Vector2(683.4f, 799.4f) },
            new ExtraBone { Name = "Wing_R", ParentName = "Body_1", Start = new Vector2(891.8f, 468.1f), End = new Vector2(1097.1f, 645.7f) },
            // 구름(hat)은 사용자가 뒷모습용으로 새로 그렸다. 앞모습처럼 구름 무게중심에서 위로 향하는 본 하나로 통째로 움직인다(CloudFloat)
            new ExtraBone { Name = "Cloud", ParentName = "Body_1", Start = new Vector2(1019.1f, 811.4f), End = new Vector2(1019.1f, 911.4f) },
        },
        SpriteBones = new Dictionary<string, string>
        {
            { "deco_L", "Wing_L" },
            { "deco_R", "Wing_R" },
            { "hat", "Cloud" },
        },
    };

    private static readonly RigConfig C1Back = new RigConfig
    {
        Code = "C1_Back",
        ExtraBones = new[]
        {
            // 사용자가 psb에서 직접 옮긴 날개 위치에 맞춘 본: 왼쪽 날개는 시계 방향 1.6도 회전 + 아래로 12px, 오른쪽 날개는 (+49, 위로 39px) 이동
            new ExtraBone { Name = "Wing_L", ParentName = "Body_1", Start = new Vector2(668.7f, 562.6f), End = new Vector2(539.1f, 503.2f) },
            new ExtraBone { Name = "Wing_R", ParentName = "Body_1", Start = new Vector2(994.8f, 542.5f), End = new Vector2(1177.0f, 455.0f) },
        },
        BendParts = new[]
        {
            new BendPart { SpriteName = "deco_L", RootBone = "Body_1", TipBone = "Wing_L", BlendFrom = 0f, BlendTo = 135f },
            new BendPart { SpriteName = "deco_R", RootBone = "Body_1", TipBone = "Wing_R", BlendFrom = 0f, BlendTo = 190f },
        },
        // 왕관(hat)은 뒤에서 보면 머리 앞에 오도록 몸통 위에 둔다(위치·기울기는 사용자가 psb에서 직접 조정). 리본(bow)은 앞면 장식이라 뺐다
        // 날개는 오른손 위에 그린다(사용자 psb의 레이어 순서)
    };

    private static readonly RigConfig A2Back = new RigConfig
    {
        Code = "A2_Back",
        // 연꽃잎이 몸통 윤곽 밖으로 나와 있어 몸통 메시를 새로 맞춘다.
        // 리본(hat)은 사용자가 뒷모습용 매듭 리본으로 새로 그려 맨 위에 두었다. 기본 규칙대로 Body_1에 붙는다
        FitBodyMesh = true,
    };

    private static readonly RigConfig B3Back = new RigConfig
    {
        Code = "B3_Back",
        ExtraBones = B3.ExtraBones,
        BendParts = B3.BendParts,
        // 귀는 사용자가 그린 뒷면 그림(앞모습과 같은 위치·크기)이라 앞모습 귀 본·굽힘을 그대로 쓴다.
        // 자개 뿔은 앞모습 그대로, 머리 앞쪽 잎 장식(leaf_L·leaf_R)은 몸통 아래에 두어 머리 뒤로 삐져나온 부분만 보인다
        // 잎은 기본 규칙대로 Body_1에 붙는다
    };

    [MenuItem("Jamkkaebi/Dokkaebi/Build Back Rigs (A1, A2, A3, B1, B2, B3, C1, C2, C3)")]
    public static void BuildBackRigs()
    {
        Build(A1Back);
        Build(A2Back);
        Build(A3Back);
        Build(B1Back);
        Build(B2Back);
        Build(B3Back);
        Build(C1Back);
        Build(C2Back);
        Build(C3Back);
    }

    // C2 솔 장식: 매듭(위 끝)이 뿌리, 술이 퍼지기 시작하는 30% 지점부터 끝 본이 맡는다
    private static readonly ExtraBone[] C2TasselBones =
    {
        new ExtraBone { Name = "Tassel_L", ParentName = "Body_1", Start = new Vector2(643.1f, 420f), End = new Vector2(646.1f, 244f) },
        new ExtraBone { Name = "Tassel_L_Tip", ParentName = "Tassel_L", Start = new Vector2(644.0f, 367.2f), End = new Vector2(646.1f, 244f) },
        new ExtraBone { Name = "Tassel_R", ParentName = "Body_1", Start = new Vector2(1205.0f, 331f), End = new Vector2(1202.2f, 156f) },
        new ExtraBone { Name = "Tassel_R_Tip", ParentName = "Tassel_R", Start = new Vector2(1204.1f, 278.5f), End = new Vector2(1202.2f, 156f) },
    };

    private static readonly BendPart[] C2TasselParts =
    {
        // 끝 본 시작점(매듭 아래) 조금 위부터 섞기 시작해 술의 가운데쯤부터 끝 본만 따라간다
        new BendPart { SpriteName = "deco_L", RootBone = "Tassel_L", TipBone = "Tassel_L_Tip", BlendFrom = -21f, BlendTo = 62f },
        new BendPart { SpriteName = "deco_R", RootBone = "Tassel_R", TipBone = "Tassel_R_Tip", BlendFrom = -21f, BlendTo = 62f },
    };

    // 뒷모습 술 본 이름 앞에 붙인다. 뒤에서 보면 술이 앞모습과 반대로 흔들려야 하므로,
    // 공용 술 클립(TasselIdle·TasselWalk)이 이 이름의 본에는 반대 각도를 준다(SetTasselWave)
    private const string BackTasselPrefix = "Back";

    private static ExtraBone[] WithBackTasselNames(ExtraBone[] bones) => bones
        .Select(b => new ExtraBone
        {
            Name = BackTasselPrefix + b.Name,
            ParentName = b.ParentName.StartsWith("Tassel_") ? BackTasselPrefix + b.ParentName : b.ParentName,
            Start = b.Start,
            End = b.End,
        })
        .ToArray();

    private static BendPart[] WithBackTasselNames(BendPart[] parts) => parts
        .Select(p => new BendPart
        {
            SpriteName = p.SpriteName,
            RootBone = BackTasselPrefix + p.RootBone,
            TipBone = BackTasselPrefix + p.TipBone,
            BlendFrom = p.BlendFrom,
            BlendTo = p.BlendTo,
            Strength = p.Strength,
        })
        .ToArray();

    private static readonly RigConfig C2Back = new RigConfig
    {
        // C2TasselBones·C2TasselParts를 쓰므로 그 뒤에 선언한다(정적 필드는 선언 순서대로 초기화된다)
        Code = "C2_Back",
        // 사용자가 그린 뒷모습. 술(deco_L·deco_R)·손은 앞모습과 같은 자리라 앞모습 술 본 위치와 휘기를 그대로 쓰되,
        // 본 이름만 BackTassel_*로 바꿔 술이 앞모습과 반대 방향으로 흔들리게 한다.
        // 뿔과 빛은 한 레이어(horn)로 합쳐져 몸통 뒤에 있고, 갓(hat)은 새로 그려 맨 위에 둔다. 몸통 윤곽은 기준(C2)과 같다
        ExtraBones = WithBackTasselNames(C2TasselBones),
        BendParts = WithBackTasselNames(C2TasselParts),
    };

    [MenuItem("Jamkkaebi/Dokkaebi/Build A1 Rig")]
    public static void BuildA1()
    {
        Build(A1);
    }

    [MenuItem("Jamkkaebi/Dokkaebi/Build A3 Rig")]
    public static void BuildA3()
    {
        Build(A3);
    }

    [MenuItem("Jamkkaebi/Dokkaebi/Build C3 Rig")]
    public static void BuildC3()
    {
        Build(C3);
    }

    [MenuItem("Jamkkaebi/Dokkaebi/Build B1 Rig")]
    public static void BuildB1()
    {
        Build(B1);
    }

    [MenuItem("Jamkkaebi/Dokkaebi/Build B2 Rig")]
    public static void BuildB2()
    {
        Build(B2);
    }

    [MenuItem("Jamkkaebi/Dokkaebi/Build B3 Rig")]
    public static void BuildB3()
    {
        Build(B3);
    }

    [MenuItem("Jamkkaebi/Dokkaebi/Build C1 Rig")]
    public static void BuildC1()
    {
        Build(C1);
    }

    private static void Build(RigConfig config)
    {
        string psbPath = PsbPath(config.Code);
        string templatePath = PsbPath(TemplateCode);
        if (AssetImporter.GetAtPath(psbPath) == null || AssetImporter.GetAtPath(templatePath) == null)
        {
            Debug.LogError($"[DokkaebiRigSetup] psb를 찾지 못했습니다: {psbPath} 또는 {templatePath}");
            return;
        }

        SyncSpriteRectSizes(psbPath);
        ApplyRig(config, psbPath, templatePath);
        SpriteLibraryAsset library = BuildSpriteLibrary(config.Code, psbPath);
        EnsureExtraClipsAndLayers();
        BuildPrefab(config.Code, psbPath, library);
        EnsureLeafFall(config.Code);
        AssetDatabase.SaveAssets();
        Debug.Log($"[DokkaebiRigSetup] Dokkaebi_{config.Code} 리그·스프라이트 라이브러리·프리팹을 만들었습니다.");
    }

    private static string PsbPath(string code)
    {
        return $"{SourceFolder}/Dokkaebi_{code}.psb";
    }

    // ---------- 리그 ----------

    /// <summary>본의 문서 좌표계 위치와 각도(도).</summary>
    private struct WorldBone
    {
        public Vector2 Position;
        public float Angle;
    }

    /// <summary>
    /// psb에서 레이어를 회전하는 등으로 크기가 바뀌어도 스프라이트 rect가 레이어 크기를 따르게 합니다.
    /// </summary>
    /// <remarks>
    /// PSD Importer는 이미 있는 스프라이트의 rect 크기를 사용자가 고친 값으로 보고 그대로 두므로,
    /// 레이어가 커지면 그림이 잘립니다(C1 뒷모습 왕관). 임포터의 크기 변경 표시가 켜져 있으면
    /// 임포트할 때마다 rect 크기를 레이어 크기로 맞추므로, 표시를 켜고 한 번 다시 임포트합니다.
    /// 이 도구로 만드는 psb는 rect를 손으로 고치지 않으므로 잃는 값이 없습니다.
    /// </remarks>
    private static void SyncSpriteRectSizes(string psbPath)
    {
        AssetImporter importer = AssetImporter.GetAtPath(psbPath);
        var serialized = new SerializedObject(importer);
        SerializedProperty sizeChanged = serialized.FindProperty("m_SpriteSizeExpandChanged");
        if (sizeChanged == null)
        {
            Debug.LogWarning($"[DokkaebiRigSetup] {psbPath}: 임포터에 m_SpriteSizeExpandChanged가 없습니다. 레이어 크기가 바뀌었다면 rect를 확인하세요.");
            return;
        }

        // 이미 켜져 있으면 마지막 임포트에서 크기가 맞춰졌다
        if (sizeChanged.boolValue)
            return;

        sizeChanged.boolValue = true;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        importer.SaveAndReimport();
    }

    private static void ApplyRig(RigConfig config, string psbPath, string templatePath)
    {
        ISpriteEditorDataProvider template = OpenProvider(templatePath);
        ISpriteEditorDataProvider target = OpenProvider(psbPath);

        // 1) 기준 본 중 공통 본만 복사하고 추가 본을 붙인다.
        // 기준(C2)에만 있는 본(솔 장식 등)은 다른 도깨비에 옮기지 않는다. 공통 본은 기준 목록의 앞쪽에 있다.
        SpriteBone[] templateBones = template.GetDataProvider<ICharacterDataProvider>().GetCharacterData().bones;
        var bones = new List<SpriteBone>();
        foreach (SpriteBone source in templateBones.Where(b => BaseBoneNames.Contains(b.name)))
        {
            SpriteBone bone = source;
            bone.guid = GUID.Generate().ToString();
            bones.Add(bone);
        }

        foreach (ExtraBone extra in config.ExtraBones)
            AddOrUpdateBone(bones, extra);

        WorldBone[] world = ToWorld(bones);

        // 2) 기준 몸통의 메시와 본 순서를 읽어 둔다
        SpriteRect templateBody = template.GetSpriteRects().First(r => r.name == BodySpriteName);
        CharacterPart templateBodyPart = template.GetDataProvider<ICharacterDataProvider>().GetCharacterData()
            .parts.First(p => new GUID(p.spriteId) == templateBody.spriteID);
        List<string> bodyBoneNames = template.GetDataProvider<ISpriteBoneDataProvider>()
            .GetBones(templateBody.spriteID).Select(b => b.name).ToList();
        var templateMesh = template.GetDataProvider<ISpriteMeshDataProvider>();
        Vertex2DMetaData[] bodyVertices = templateMesh.GetVertices(templateBody.spriteID);
        int[] bodyIndices = templateMesh.GetIndices(templateBody.spriteID);
        Vector2Int[] bodyEdges = templateMesh.GetEdges(templateBody.spriteID);

        // 3) 스프라이트마다 따라갈 본을 정한다
        var characterProvider = target.GetDataProvider<ICharacterDataProvider>();
        var boneProvider = target.GetDataProvider<ISpriteBoneDataProvider>();
        var meshProvider = target.GetDataProvider<ISpriteMeshDataProvider>();
        CharacterData character = characterProvider.GetCharacterData();
        SpriteRect[] rects = target.GetSpriteRects();
        Texture2D texture = null;
        for (int i = 0; i < character.parts.Length; i++)
        {
            CharacterPart part = character.parts[i];
            SpriteRect rect = rects.First(r => r.spriteID == new GUID(part.spriteId));
            Vector2 spritePosition = part.spritePosition.position;
            bool isBody = rect.name == BodySpriteName;
            BendPart bend = config.BendParts.FirstOrDefault(b => b.SpriteName == rect.name);
            List<string> names = isBody ? bodyBoneNames
                : bend != null ? new List<string> { bend.RootBone, bend.TipBone }
                : new List<string> { BoneNameFor(config, rect.name) };
            int[] indices = names.Select(n => bones.FindIndex(b => b.name == n)).ToArray();
            if (indices.Any(index => index < 0))
            {
                Debug.LogError($"[DokkaebiRigSetup] {rect.name}: 본을 찾지 못했습니다 ({string.Join(", ", names)})");
                continue;
            }

            boneProvider.SetBones(rect.spriteID, SpriteBonesFor(bones, world, indices, spritePosition));
            part.bones = indices;
            character.parts[i] = part;

            if (isBody)
            {
                // 기준 몸통 좌표에 이 값을 더하면 이 도깨비의 몸통 좌표가 된다
                Vector2 offset = (Vector2)templateBodyPart.spritePosition.position - spritePosition;
                Vertex2DMetaData[] templateVertices = bodyVertices
                    .Select(v => new Vertex2DMetaData { position = v.position + offset, boneWeight = v.boneWeight })
                    .ToArray();
                if (config.FitBodyMesh)
                {
                    texture ??= target.GetDataProvider<ITextureDataProvider>().GetReadableTexture2D();
                    BuildGridMesh(texture, rect.rect, p => SampleWeight(p, templateVertices, bodyIndices),
                        out Vertex2DMetaData[] vertices, out int[] gridIndices, out Vector2Int[] gridEdges);
                    meshProvider.SetVertices(rect.spriteID, vertices);
                    meshProvider.SetIndices(rect.spriteID, gridIndices);
                    meshProvider.SetEdges(rect.spriteID, gridEdges);
                }
                else
                {
                    // 몸통 윤곽이 기준과 같으므로 메시와 가중치를 그대로 옮긴다
                    meshProvider.SetVertices(rect.spriteID, templateVertices);
                    meshProvider.SetIndices(rect.spriteID, bodyIndices);
                    meshProvider.SetEdges(rect.spriteID, bodyEdges);
                }
            }
            else if (bend != null)
            {
                texture ??= target.GetDataProvider<ITextureDataProvider>().GetReadableTexture2D();
                SetBendMesh(meshProvider, texture, rect, spritePosition, world[indices[1]], bend);
            }
            else
            {
                // 본 하나만 따라가는 스프라이트는 메시를 비워 둔다. 임포터가 기본 메시에 가중치 1을 넣는다.
                meshProvider.SetVertices(rect.spriteID, new Vertex2DMetaData[0]);
                meshProvider.SetIndices(rect.spriteID, new int[0]);
                meshProvider.SetEdges(rect.spriteID, new Vector2Int[0]);
            }
        }

        character.bones = bones.ToArray();
        characterProvider.SetCharacterData(character);
        target.Apply();
        var importer = (AssetImporter)target.targetObject;
        EditorUtility.SetDirty(importer);
        importer.SaveAndReimport();
    }

    /// <summary>
    /// 기준 psb(C2)의 솔 장식 두 개에 뿌리·끝 본을 붙여 끝이 휘게 만듭니다.
    /// </summary>
    /// <remarks>
    /// C2 프리팹은 전시관 카탈로그와 샌드박스 씬이 참조하므로 새로 만들지 않고,
    /// 기존 프리팹 안에 본 오브젝트를 추가하고 솔 장식의 SpriteSkin 본 목록만 바꿉니다.
    /// 다시 실행해도 같은 결과가 됩니다.
    /// </remarks>
    [MenuItem("Jamkkaebi/Dokkaebi/Add C2 Tassel Bend")]
    public static void AddC2TasselBend()
    {
        string psbPath = PsbPath(TemplateCode);
        ISpriteEditorDataProvider target = OpenProvider(psbPath);
        var characterProvider = target.GetDataProvider<ICharacterDataProvider>();
        var boneProvider = target.GetDataProvider<ISpriteBoneDataProvider>();
        var meshProvider = target.GetDataProvider<ISpriteMeshDataProvider>();
        CharacterData character = characterProvider.GetCharacterData();

        // 기존 본의 순서는 그대로 두고 뒤에 붙인다. 다른 스프라이트가 가진 본 번호가 바뀌지 않는다
        List<SpriteBone> bones = character.bones.ToList();
        foreach (ExtraBone extra in C2TasselBones)
            AddOrUpdateBone(bones, extra);
        WorldBone[] world = ToWorld(bones);

        SpriteRect[] rects = target.GetSpriteRects();
        Texture2D texture = target.GetDataProvider<ITextureDataProvider>().GetReadableTexture2D();
        for (int i = 0; i < character.parts.Length; i++)
        {
            CharacterPart part = character.parts[i];
            SpriteRect rect = rects.First(r => r.spriteID == new GUID(part.spriteId));
            BendPart bend = C2TasselParts.FirstOrDefault(b => b.SpriteName == rect.name);
            if (bend == null)
                continue;

            int[] indices = { bones.FindIndex(b => b.name == bend.RootBone), bones.FindIndex(b => b.name == bend.TipBone) };
            Vector2 spritePosition = part.spritePosition.position;
            boneProvider.SetBones(rect.spriteID, SpriteBonesFor(bones, world, indices, spritePosition));
            SetBendMesh(meshProvider, texture, rect, spritePosition, world[indices[1]], bend);
            part.bones = indices;
            character.parts[i] = part;
        }

        character.bones = bones.ToArray();
        characterProvider.SetCharacterData(character);
        target.Apply();
        var importer = (AssetImporter)target.targetObject;
        EditorUtility.SetDirty(importer);
        importer.SaveAndReimport();

        AddBonesToPrefab($"{PrefabFolder}/Dokkaebi_{TemplateCode}.prefab", C2TasselParts, bones);
        EnsureExtraClipsAndLayers();
        AssetDatabase.SaveAssets();
        Debug.Log("[DokkaebiRigSetup] Dokkaebi_C2 솔 장식에 휘는 본을 붙였습니다.");
    }

    /// <summary>
    /// 이 도구로 만들지 않은 A2·C2에 웃는 눈을 붙입니다. psb의 웃는 눈 스프라이트를 Body_1에 묶고,
    /// 스프라이트 라이브러리의 눈 카테고리에 Smile 라벨을 더합니다. 리그·프리팹의 다른 부분은 건드리지 않습니다.
    /// </summary>
    /// <remarks>psb에 eye_L_smile·eye_R_smile 레이어가 먼저 들어 있어야 합니다. 다시 실행해도 같은 결과가 됩니다.</remarks>
    [MenuItem("Jamkkaebi/Dokkaebi/Add Smile Eyes (A2, C2)")]
    public static void AddSmileEyesToHandmadeRigs()
    {
        foreach (string code in new[] { "A2", TemplateCode })
            AddSmileEyes(code);
        EnsureExtraClipsAndLayers();
        AssetDatabase.SaveAssets();
        Debug.Log("[DokkaebiRigSetup] A2·C2에 웃는 눈을 붙였습니다.");
    }

    /// <summary>
    /// 슬픈 표정(눈·입, A3 모자)을 9종 모두에 붙입니다. psb의 *_sad 레이어를 Body_1에 묶고, 스프라이트 라이브러리의
    /// 해당 카테고리에 Sad 라벨을 더하고, 입·모자에 SpriteResolver를 붙입니다. Negative 클립이 이 라벨을 씁니다.
    /// 잎 본이 있는 도깨비(C3)에는 잎이 떨어지는 전용 Negative 얼굴 클립도 만듭니다.
    /// </summary>
    /// <remarks>psb에 eye_L_sad·eye_R_sad·mouth_sad 레이어가 먼저 들어 있어야 합니다. 다시 실행해도 같은 결과가 됩니다.</remarks>
    [MenuItem("Jamkkaebi/Dokkaebi/Add Sad Face (A1, A2, A3, B1, B2, B3, C1, C2, C3)")]
    public static void AddSadFaceToAll()
    {
        foreach (string code in new[] { "A1", "A2", "A3", "B1", "B2", "B3", "C1", "C2", "C3" })
        {
            if (AddExpressionSprites(code, SadSuffix, SadLabel))
                EnsureSadResolvers(code);
        }

        EnsureExtraClipsAndLayers();
        foreach (string code in new[] { "A1", "A2", "A3", "B1", "B2", "B3", "C1", "C2", "C3" })
            EnsureLeafFall(code);
        AssetDatabase.SaveAssets();
        Debug.Log("[DokkaebiRigSetup] 9종에 슬픈 표정을 붙였습니다.");
    }

    private static void AddSmileEyes(string code)
    {
        AddExpressionSprites(code, SmileSuffix, SmileLabel);
    }

    /// <summary>
    /// psb의 표정 레이어(이름이 suffix로 끝남)를 Body_1에 묶고, 원래 파츠 카테고리에 label을 더하고, 프리팹에 따라 들어온 표정 오브젝트를 지웁니다.
    /// 리그·프리팹의 다른 부분은 건드리지 않습니다.
    /// </summary>
    /// <returns>표정 레이어를 찾아 처리했으면 true.</returns>
    private static bool AddExpressionSprites(string code, string suffix, string label)
    {
        string psbPath = PsbPath(code);
        ISpriteEditorDataProvider target = OpenProvider(psbPath);
        var characterProvider = target.GetDataProvider<ICharacterDataProvider>();
        var boneProvider = target.GetDataProvider<ISpriteBoneDataProvider>();
        var meshProvider = target.GetDataProvider<ISpriteMeshDataProvider>();
        CharacterData character = characterProvider.GetCharacterData();
        List<SpriteBone> bones = character.bones.ToList();
        WorldBone[] world = ToWorld(bones);
        int body1 = bones.FindIndex(b => b.name == DefaultBoneName);
        SpriteRect[] rects = target.GetSpriteRects();

        // 1) 표정 스프라이트는 다른 눈·입처럼 Body_1 하나에 묶는다. 메시를 비우면 임포터가 가중치 1을 넣는다
        int found = 0;
        for (int i = 0; i < character.parts.Length; i++)
        {
            CharacterPart part = character.parts[i];
            SpriteRect rect = rects.First(r => r.spriteID == new GUID(part.spriteId));
            if (!rect.name.EndsWith(suffix))
                continue;
            int[] indices = { body1 };
            boneProvider.SetBones(rect.spriteID, SpriteBonesFor(bones, world, indices, part.spritePosition.position));
            meshProvider.SetVertices(rect.spriteID, new Vertex2DMetaData[0]);
            meshProvider.SetIndices(rect.spriteID, new int[0]);
            meshProvider.SetEdges(rect.spriteID, new Vector2Int[0]);
            part.bones = indices;
            character.parts[i] = part;
            found++;
        }

        if (found == 0)
        {
            Debug.LogError($"[DokkaebiRigSetup] {psbPath}: 표정 레이어(*{suffix})가 없습니다.");
            return false;
        }

        characterProvider.SetCharacterData(character);
        target.Apply();
        var importer = (AssetImporter)target.targetObject;
        EditorUtility.SetDirty(importer);
        importer.SaveAndReimport();

        // 2) 기존 라이브러리 내용을 그대로 옮기고 해당 카테고리에 label을 더해 같은 경로(같은 GUID)에 다시 쓴다
        string libraryPath = $"{LibraryFolder}/{code}_Lib.spriteLib";
        var existing = AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(libraryPath);
        Dictionary<string, Sprite> sprites = AssetDatabase.LoadAllAssetsAtPath(psbPath).OfType<Sprite>().ToDictionary(s => s.name);
        var library = ScriptableObject.CreateInstance<SpriteLibraryAsset>();
        foreach (string category in existing.GetCategoryNames())
        {
            foreach (string existingLabel in existing.GetCategoryLabelNames(category))
            {
                if (existingLabel != label)
                    library.AddCategoryLabel(existing.GetSprite(category, existingLabel), category, existingLabel);
            }

            if (sprites.TryGetValue(category + suffix, out Sprite expression))
                library.AddCategoryLabel(expression, category, label);
        }

        SpriteLibrarySourceAssetFactory.Create(libraryPath.Replace(".spriteLib", ""), library);
        Object.DestroyImmediate(library);
        AssetDatabase.ImportAsset(libraryPath, ImportAssetOptions.ForceUpdate);

        // 3) psb의 프리팹 인스턴스로 만든 프리팹(A2 등)에는 psb에 새로 생긴 표정 레이어가 자식 오브젝트로 따라 들어온다.
        //    감은 눈처럼 프리팹에서 지운다(인스턴스의 '지운 오브젝트' 오버라이드로 남는다). C2처럼 따로 만든 프리팹은 해당 없음
        RemoveObjectsWithSuffix($"{PrefabFolder}/Dokkaebi_{code}.prefab", suffix);
        return true;
    }

    private static void RemoveObjectsWithSuffix(string prefabPath, string suffix)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            Transform[] targets = root.GetComponentsInChildren<Transform>(true).Where(t => t.name.EndsWith(suffix)).ToArray();
            if (targets.Length == 0)
                return;
            foreach (Transform target in targets)
                Object.DestroyImmediate(target.gameObject);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>눈이 아닌 파츠(입·모자) 가운데 Sad 라벨이 있는 것에 SpriteResolver를 붙이고 기본 라벨(파츠 이름)을 고릅니다.</summary>
    private static void EnsureSadResolvers(string code)
    {
        var library = AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>($"{LibraryFolder}/{code}_Lib.spriteLib");
        string prefabPath = $"{PrefabFolder}/Dokkaebi_{code}.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            // 이미 SpriteResolver가 있으면 그대로 두고, 새로 붙였을 때만 저장한다(다시 실행해도 프리팹이 바뀌지 않게)
            bool changed = false;
            foreach (string category in SadSwapParts)
            {
                if (!library.GetCategoryNames().Contains(category) || !library.GetCategoryLabelNames(category).Contains(SadLabel))
                    continue;
                Transform part = root.transform.Find(category);
                if (part == null)
                {
                    Debug.LogError($"[DokkaebiRigSetup] {prefabPath}: {category} 오브젝트가 없습니다.");
                    continue;
                }

                if (part.GetComponent<SpriteResolver>() != null)
                    continue;
                part.gameObject.AddComponent<SpriteResolver>().SetCategoryAndLabel(category, category);
                changed = true;
            }

            if (changed)
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>
    /// 기존 프리팹에 휘는 파츠의 본 오브젝트를 만들고(이미 있으면 위치만 맞춤) SpriteSkin이 그 본을 따라가게 합니다.
    /// </summary>
    private static void AddBonesToPrefab(string prefabPath, BendPart[] parts, List<SpriteBone> bones)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            foreach (BendPart part in parts)
            {
                Transform spriteObject = root.transform.Find(part.SpriteName);
                SpriteSkin skin = spriteObject != null ? spriteObject.GetComponent<SpriteSkin>() : null;
                if (skin == null)
                {
                    Debug.LogError($"[DokkaebiRigSetup] {prefabPath}: {part.SpriteName}의 SpriteSkin을 찾지 못했습니다.");
                    continue;
                }

                float pixelsPerUnit = spriteObject.GetComponent<SpriteRenderer>().sprite.pixelsPerUnit;
                Transform rootBone = EnsureBoneObject(root.transform, bones, part.RootBone, pixelsPerUnit);
                Transform tipBone = EnsureBoneObject(root.transform, bones, part.TipBone, pixelsPerUnit);

                // 본 목록 순서는 스프라이트가 가진 본 순서(뿌리, 끝)와 같아야 한다
                var serialized = new SerializedObject(skin);
                SerializedProperty boneTransforms = serialized.FindProperty("m_BoneTransforms");
                boneTransforms.arraySize = 2;
                boneTransforms.GetArrayElementAtIndex(0).objectReferenceValue = rootBone;
                boneTransforms.GetArrayElementAtIndex(1).objectReferenceValue = tipBone;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>본 이름의 오브젝트를 부모 본 아래에 만들거나 찾아서, 본 데이터의 위치·각도로 맞춥니다.</summary>
    private static Transform EnsureBoneObject(Transform root, List<SpriteBone> bones, string boneName, float pixelsPerUnit)
    {
        SpriteBone bone = bones.First(b => b.name == boneName);
        Transform parent = FindDeep(root, bones[bone.parentId].name);
        Transform child = parent.Find(boneName);
        if (child == null)
        {
            child = new GameObject(boneName).transform;
            child.SetParent(parent, false);
        }

        child.localPosition = (Vector3)(bone.position / pixelsPerUnit);
        child.localRotation = bone.rotation;
        child.localScale = Vector3.one;
        return child;
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name)
                return child;
            Transform found = FindDeep(child, name);
            if (found != null)
                return found;
        }

        return null;
    }

    /// <summary>추가 본을 문서 좌표로 받아 부모 기준 값으로 바꿔 넣습니다. 같은 이름이 있으면 그 자리(와 guid)를 유지한 채 덮어씁니다.</summary>
    private static void AddOrUpdateBone(List<SpriteBone> bones, ExtraBone extra)
    {
        int parent = bones.FindIndex(b => b.name == extra.ParentName);
        WorldBone parentWorld = ToWorld(bones)[parent];
        Vector2 direction = extra.End - extra.Start;
        float worldAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        var bone = new SpriteBone
        {
            name = extra.Name,
            guid = GUID.Generate().ToString(),
            position = Rotate(extra.Start - parentWorld.Position, -parentWorld.Angle),
            rotation = Quaternion.Euler(0f, 0f, worldAngle - parentWorld.Angle),
            length = direction.magnitude,
            parentId = parent,
            color = bones[parent].color,
        };

        int existing = bones.FindIndex(b => b.name == extra.Name);
        if (existing < 0)
        {
            bones.Add(bone);
            return;
        }

        bone.guid = bones[existing].guid;
        bones[existing] = bone;
    }

    /// <summary>
    /// 스프라이트가 가진 본 목록을 만듭니다. 부모가 같은 목록에 있으면 부모 기준,
    /// 없으면 문서 좌표에서 스프라이트 위치를 뺀 값으로 적습니다.
    /// </summary>
    private static List<SpriteBone> SpriteBonesFor(List<SpriteBone> bones, WorldBone[] world, int[] indices, Vector2 spritePosition)
    {
        var spriteBones = new List<SpriteBone>();
        for (int k = 0; k < indices.Length; k++)
        {
            SpriteBone bone = bones[indices[k]];
            int parentInList = System.Array.IndexOf(indices, bone.parentId);
            if (bone.parentId >= 0 && parentInList >= 0)
            {
                bone.parentId = parentInList;
            }
            else
            {
                bone.parentId = -1;
                bone.position = world[indices[k]].Position - spritePosition;
                bone.rotation = Quaternion.Euler(0f, 0f, world[indices[k]].Angle);
            }

            spriteBones.Add(bone);
        }

        return spriteBones;
    }

    /// <summary>휘는 파츠에 격자 메시를 씌우고, 움직이는 본 쪽으로 멀수록 그 본을 따라가게 가중치를 줍니다.</summary>
    private static void SetBendMesh(ISpriteMeshDataProvider meshProvider, Texture2D texture, SpriteRect rect, Vector2 spritePosition,
        WorldBone tip, BendPart bend)
    {
        Vector2 axis = Rotate(Vector2.right, tip.Angle);
        BuildGridMesh(texture, rect.rect, p => BendWeight(spritePosition + p, tip.Position, axis, bend.BlendFrom, bend.BlendTo, bend.Strength),
            out Vertex2DMetaData[] vertices, out int[] indices, out Vector2Int[] edges, 12);
        meshProvider.SetVertices(rect.spriteID, vertices);
        meshProvider.SetIndices(rect.spriteID, indices);
        meshProvider.SetEdges(rect.spriteID, edges);
    }

    /// <summary>
    /// 스프라이트의 불투명한 부분을 덮는 격자 메시를 만들고, 각 정점의 가중치를 <paramref name="weightAt"/>으로 정합니다.
    /// </summary>
    /// <param name="weightAt">스프라이트 기준 좌표를 받아 그 정점의 가중치를 돌려줍니다.</param>
    private static void BuildGridMesh(Texture2D texture, Rect rect, System.Func<Vector2, BoneWeight> weightAt,
        out Vertex2DMetaData[] vertices, out int[] indices, out Vector2Int[] edges, int step = 32)
    {
        int width = Mathf.RoundToInt(rect.width);
        int height = Mathf.RoundToInt(rect.height);
        Color32[] pixels = texture.GetPixels32();
        int texWidth = texture.width;
        int columns = Mathf.CeilToInt(width / (float)step);
        int rows = Mathf.CeilToInt(height / (float)step);

        var vertexIndex = new Dictionary<Vector2Int, int>();
        var positions = new List<Vector2>();
        var triangles = new List<int>();
        var edgeCount = new Dictionary<Vector2Int, int>();

        int GetVertex(int gx, int gy)
        {
            var key = new Vector2Int(gx, gy);
            if (vertexIndex.TryGetValue(key, out int index))
                return index;
            index = positions.Count;
            positions.Add(new Vector2(Mathf.Min(gx * step, width), Mathf.Min(gy * step, height)));
            vertexIndex.Add(key, index);
            return index;
        }

        void AddEdge(int a, int b)
        {
            var key = a < b ? new Vector2Int(a, b) : new Vector2Int(b, a);
            edgeCount[key] = edgeCount.TryGetValue(key, out int count) ? count + 1 : 1;
        }

        for (int cy = 0; cy < rows; cy++)
        {
            for (int cx = 0; cx < columns; cx++)
            {
                if (!CellHasPixels(pixels, texWidth, rect, cx * step, cy * step, step, width, height))
                    continue;
                int v00 = GetVertex(cx, cy);
                int v10 = GetVertex(cx + 1, cy);
                int v01 = GetVertex(cx, cy + 1);
                int v11 = GetVertex(cx + 1, cy + 1);
                triangles.AddRange(new[] { v00, v01, v11, v00, v11, v10 });
                AddEdge(v00, v10);
                AddEdge(v10, v11);
                AddEdge(v11, v01);
                AddEdge(v01, v00);
            }
        }

        // 한 칸에만 속한 변이 바깥 윤곽이다
        edges = edgeCount.Where(e => e.Value == 1).Select(e => e.Key).ToArray();
        indices = triangles.ToArray();
        vertices = positions
            .Select(p => new Vertex2DMetaData { position = p, boneWeight = weightAt(p) })
            .ToArray();
    }

    /// <summary>
    /// 휘는 파츠의 가중치. 움직이는 본 방향으로 잰 거리가 from에서 to로 가는 동안 고정 본(0번)에서 움직이는 본(1번)으로 넘어갑니다.
    /// </summary>
    /// <param name="point">문서 좌표의 정점 위치.</param>
    /// <param name="tipPosition">움직이는 본 시작점의 문서 좌표.</param>
    /// <param name="axis">움직이는 본 방향의 단위 벡터.</param>
    /// <param name="from">이보다 가까우면 고정 본만 따라간다(본 시작점 기준 거리, 음수면 시작점 뒤쪽).</param>
    /// <param name="to">이보다 멀면 움직이는 본을 <paramref name="strength"/>만큼 따라간다.</param>
    /// <param name="strength">움직이는 본을 따라가는 최대 비율.</param>
    private static BoneWeight BendWeight(Vector2 point, Vector2 tipPosition, Vector2 axis, float from, float to, float strength)
    {
        float distance = Vector2.Dot(point - tipPosition, axis);
        float tip = strength * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, distance));
        return new BoneWeight { boneIndex0 = 0, weight0 = 1f - tip, boneIndex1 = 1, weight1 = tip };
    }

    private static bool CellHasPixels(Color32[] pixels, int texWidth, Rect rect, int x0, int y0, int step, int width, int height)
    {
        int left = Mathf.RoundToInt(rect.x);
        int bottom = Mathf.RoundToInt(rect.y);
        for (int y = y0; y < Mathf.Min(y0 + step, height); y++)
        {
            for (int x = x0; x < Mathf.Min(x0 + step, width); x++)
            {
                if (pixels[(bottom + y) * texWidth + left + x].a > 0)
                    return true;
            }
        }

        return false;
    }

    private static BoneWeight SampleWeight(Vector2 p, Vertex2DMetaData[] template, int[] templateIndices)
    {
        var sum = new Dictionary<int, float>();

        void Add(BoneWeight w, float factor)
        {
            Accumulate(sum, w.boneIndex0, w.weight0 * factor);
            Accumulate(sum, w.boneIndex1, w.weight1 * factor);
            Accumulate(sum, w.boneIndex2, w.weight2 * factor);
            Accumulate(sum, w.boneIndex3, w.weight3 * factor);
        }

        bool inside = false;
        for (int t = 0; t + 2 < templateIndices.Length && !inside; t += 3)
        {
            Vector2 a = template[templateIndices[t]].position;
            Vector2 b = template[templateIndices[t + 1]].position;
            Vector2 c = template[templateIndices[t + 2]].position;
            float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
            if (Mathf.Abs(area) < 1e-6f)
                continue;
            float u = ((b.x - p.x) * (c.y - p.y) - (c.x - p.x) * (b.y - p.y)) / area;
            float v = ((c.x - p.x) * (a.y - p.y) - (a.x - p.x) * (c.y - p.y)) / area;
            float w = 1f - u - v;
            if (u < -1e-4f || v < -1e-4f || w < -1e-4f)
                continue;
            Add(template[templateIndices[t]].boneWeight, u);
            Add(template[templateIndices[t + 1]].boneWeight, v);
            Add(template[templateIndices[t + 2]].boneWeight, w);
            inside = true;
        }

        if (!inside)
        {
            foreach (Vertex2DMetaData near in template.OrderBy(v => (v.position - p).sqrMagnitude).Take(3))
                Add(near.boneWeight, 1f / Mathf.Max((near.position - p).sqrMagnitude, 1f));
        }

        // 가장 큰 네 개만 남기고 합이 1이 되게 맞춘다
        KeyValuePair<int, float>[] top = sum.Where(s => s.Value > 1e-4f).OrderByDescending(s => s.Value).Take(4).ToArray();
        float total = top.Sum(s => s.Value);
        var result = new BoneWeight();
        for (int i = 0; i < top.Length; i++)
        {
            float weight = top[i].Value / total;
            switch (i)
            {
                case 0: result.boneIndex0 = top[i].Key; result.weight0 = weight; break;
                case 1: result.boneIndex1 = top[i].Key; result.weight1 = weight; break;
                case 2: result.boneIndex2 = top[i].Key; result.weight2 = weight; break;
                case 3: result.boneIndex3 = top[i].Key; result.weight3 = weight; break;
            }
        }

        return result;
    }

    private static void Accumulate(Dictionary<int, float> sum, int bone, float value)
    {
        if (value <= 0f)
            return;
        sum[bone] = sum.TryGetValue(bone, out float current) ? current + value : value;
    }

    private static ISpriteEditorDataProvider OpenProvider(string assetPath)
    {
        var factories = new SpriteDataProviderFactories();
        factories.Init();
        ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(AssetImporter.GetAtPath(assetPath));
        provider.InitSpriteEditorDataProvider();
        return provider;
    }

    private static string BoneNameFor(RigConfig config, string spriteName)
    {
        if (config.SpriteBones.TryGetValue(spriteName, out string boneName))
            return boneName;
        if (spriteName == "hand_L")
            return "Hand_L";
        if (spriteName == "hand_R")
            return "Hand_R";
        return DefaultBoneName;
    }

    /// <summary>부모 기준으로 적힌 본 목록을 문서 좌표계로 풉니다. 부모가 자식보다 앞에 있어야 합니다.</summary>
    private static WorldBone[] ToWorld(List<SpriteBone> bones)
    {
        var world = new WorldBone[bones.Count];
        for (int i = 0; i < bones.Count; i++)
        {
            SpriteBone bone = bones[i];
            float angle = bone.rotation.eulerAngles.z;
            Vector2 position = bone.position;
            if (bone.parentId >= 0)
            {
                WorldBone parent = world[bone.parentId];
                position = parent.Position + Rotate(position, parent.Angle);
                angle += parent.Angle;
            }

            world[i] = new WorldBone { Position = position, Angle = angle };
        }

        return world;
    }

    private static Vector2 Rotate(Vector2 v, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians);
        float sin = Mathf.Sin(radians);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }

    // ---------- 스프라이트 라이브러리 ----------

    private static SpriteLibraryAsset BuildSpriteLibrary(string code, string psbPath)
    {
        // 눈은 Open·Closed(깜빡임 클립)·Smile(Thankful 클립)·Sad(Negative 클립) 라벨로 묶고, 나머지는 스프라이트 이름 그대로 넣는다.
        // 입처럼 *_sad가 있는 파츠는 이름 라벨에 Sad 라벨을 더한다
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(psbPath);
        Dictionary<string, Sprite> sprites = AssetDatabase.LoadAllAssetsAtPath(psbPath).OfType<Sprite>().ToDictionary(s => s.name);
        var library = ScriptableObject.CreateInstance<SpriteLibraryAsset>();
        foreach (SpriteRenderer renderer in source.GetComponentsInChildren<SpriteRenderer>(true).OrderByDescending(r => r.sortingOrder))
        {
            string name = renderer.sprite.name;
            if (name.EndsWith(ClosedSuffix) || name.EndsWith(SmileSuffix) || name.EndsWith(SadSuffix))
                continue;
            if (sprites.TryGetValue(name + ClosedSuffix, out Sprite closed))
            {
                library.AddCategoryLabel(renderer.sprite, name, OpenLabel);
                library.AddCategoryLabel(closed, name, ClosedLabel);
                if (sprites.TryGetValue(name + SmileSuffix, out Sprite smile))
                    library.AddCategoryLabel(smile, name, SmileLabel);
            }
            else
            {
                library.AddCategoryLabel(renderer.sprite, name, name);
            }

            if (sprites.TryGetValue(name + SadSuffix, out Sprite sad))
                library.AddCategoryLabel(sad, name, SadLabel);
        }

        string savedPath = SpriteLibrarySourceAssetFactory.Create($"{LibraryFolder}/{code}_Lib", library);
        Object.DestroyImmediate(library);
        AssetDatabase.ImportAsset(savedPath, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(savedPath);
    }

    // ---------- 추가 클립과 컨트롤러 레이어 ----------

    /// <summary>
    /// 날개·구름·꼬리·귀·솔 장식 클립과 그 레이어를 만듭니다. 클립이 이미 있으면 같은 에셋에 곡선만 이 코드대로 다시 적습니다.
    /// </summary>
    /// <remarks>
    /// 레이어는 Additive라서 클립에는 기본 자세에서 얼마나 움직이는지만 적습니다.
    /// 그 본이 없는 도깨비에서는 아무 일도 일어나지 않습니다.
    /// </remarks>
    private static void EnsureExtraClipsAndLayers()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            Debug.LogError($"[DokkaebiRigSetup] 컨트롤러를 찾지 못했습니다: {ControllerPath}");
            return;
        }

        AnimationClip wingFlap = EnsureClip("WingFlap", 1.5f, clip =>
        {
            // 왼쪽과 오른쪽이 서로 반대 방향으로 펄럭인다
            SetRotationOffset(clip, "Body/Body_1/Wing_L", new[] { 0f, 0.4f, 0.75f, 1.5f }, new[] { 0f, 9f, -3f, 0f });
            SetRotationOffset(clip, "Body/Body_1/Wing_R", new[] { 0f, 0.4f, 0.75f, 1.5f }, new[] { 0f, -9f, 3f, 0f });
        });
        AnimationClip cloudFloat = EnsureClip("CloudFloat", 5f, clip =>
        {
            // Body_1이 거의 위를 보고 있어서, 본 기준 x는 위아래, y는 좌우 움직임이다
            SetPositionOffset(clip, "Body/Body_1/Cloud",
                new[] { 0f, 1.25f, 2.5f, 3.75f, 5f },
                new[] { new Vector2(0f, 0f), new Vector2(0.05f, 0.04f), new Vector2(0f, 0f), new Vector2(-0.03f, -0.04f), new Vector2(0f, 0f) });
        });

        AnimationClip tailWag = EnsureClip("TailWag", 1.6f, clip =>
        {
            SetRotationOffset(clip, "Body/Body_1/Tail", new[] { 0f, 0.4f, 1.2f, 1.6f }, new[] { 0f, 7f, -7f, 0f });
        });
        AnimationClip earTwitch = EnsureClip("EarTwitch", 4f, clip =>
        {
            // 대부분 가만히 있다가 한 번 쫑긋. 귀 본은 이음선에서 돌고, 머리에 붙은 면은 메시 가중치로 고정되어 둥근 부분만 움직인다.
            // 왼쪽 귀가 살짝 늦게 따라온다
            SetRotationOffset(clip, "Body/Body_1/Ear_R", new[] { 0f, 2f, 2.08f, 2.2f, 2.32f, 4f }, new[] { 0f, 0f, 14f, -4f, 0f, 0f }, true);
            SetRotationOffset(clip, "Body/Body_1/Ear_L", new[] { 0f, 2.05f, 2.13f, 2.25f, 2.37f, 4f }, new[] { 0f, 0f, -14f, 4f, 0f, 0f }, true);
        });

        EnsureAdditiveLayer(controller, "Wing", wingFlap);
        EnsureAdditiveLayer(controller, "Cloud", cloudFloat);
        EnsureAdditiveLayer(controller, "Tail", tailWag);
        EnsureAdditiveLayer(controller, "Ear", earTwitch);

        // 솔 장식은 걸음·들썩임에 맞춰 흔들려야 하므로 Base Layer에 동기화한 레이어에서 상태마다 다른 클립을 쓴다.
        // 뿌리는 조금만, 끝은 조금 늦게 크게 흔들고, 두 배 빠른 성분을 더해 한 걸음마다 통통 튀게 한다.
        AnimationClip tasselIdle = EnsureClip("TasselIdle", IdleLength, clip =>
        {
            SetTasselWave(clip, IdleLength, rootDegrees: 2f, tipDegrees: 6f, bounceDegrees: 3f);
        });
        AnimationClip tasselWalk = EnsureClip("TasselWalk", WalkLength, clip =>
        {
            SetTasselWave(clip, WalkLength, rootDegrees: 4f, tipDegrees: 12f, bounceDegrees: 7f);
        });
        // 솔 장식 동기화 레이어는 Base Layer의 상태가 모두 생긴 뒤(이 메서드 끝)에 연결한다

        // 예전 Walk는 deco_L·deco_R 오브젝트를 통째로 돌려서 매듭까지 몸에서 떨어져 움직였다. 이제 본으로 움직이므로 지운다
        var walk = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{ClipFolder}/Walk.anim");
        if (walk != null)
        {
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(walk).Where(b => b.path == "deco_L" || b.path == "deco_R"))
                AnimationUtility.SetEditorCurve(walk, binding, null);
            EditorUtility.SetDirty(walk);
        }

        EnsureThankful(controller);
        EnsureNegative(controller);
        EnsureStruggle(controller);

        // 바둥거리는 동안에도 솔 장식이 걸을 때처럼 흔들리게 한다
        EnsureSyncedLayer(controller, "Tassel", new Dictionary<string, AnimationClip>
        {
            { "Idle", tasselIdle },
            { "Walk", tasselWalk },
            { "Struggle", tasselWalk },
        });
    }

    // ---------- Thankful(감사) ----------

    // 공통 본의 기본 자세. Idle·Walk 클립과 같은 값(기준 C2 리그)이며, Base Layer 클립은 절댓값을 적어야 한다
    private static readonly Vector2 BodyRestPosition = new Vector2(-0.49551105f, -3.716337f);
    private static readonly Vector2 Body1RestPosition = new Vector2(1.6072918f, 0f);
    private static readonly Vector2 LegLRestPosition = new Vector2(-1.926443f, -3.824585f);
    private static readonly Vector2 LegRRestPosition = new Vector2(0.79348564f, -4.136119f);
    private static readonly Vector2 HandLRestPosition = new Vector2(-2.8262258f, -0.83053493f);
    private static readonly Vector2 HandRRestPosition = new Vector2(2.1475973f, -1.2993789f);
    private const float BodyRestAngle = 84.74f;
    private const float LegLRestAngle = -102.804f;
    private const float LegRRestAngle = -88.452f;
    private const float HandLRestAngle = -141.843f;
    private const float HandRRestAngle = -66.615f;
    private const float ThankfulLength = 1.6f;

    /// <summary>
    /// Thankful 트리거와 상태를 만듭니다. Base Layer는 양손을 들어 흔들며 통통 두 번 뛰고, Face 레이어는 그동안 웃는 눈으로 바꿉니다.
    /// </summary>
    /// <remarks>
    /// 한 번 재생하면 Base Layer는 Idle, Face 레이어는 Blink로 돌아갑니다. 같은 트리거를 두 레이어가 함께 씁니다.
    /// 웃는 눈 라벨(Smile)이 없는 도깨비는 눈이 바뀌지 않고 몸 동작만 합니다.
    /// </remarks>
    private static void EnsureThankful(AnimatorController controller)
    {
        if (!controller.parameters.Any(p => p.name == ThankfulTrigger))
            controller.AddParameter(ThankfulTrigger, AnimatorControllerParameterType.Trigger);

        AnimationClip body = EnsureClip("ThankfulBody", ThankfulLength, FillThankfulBody, loop: false);
        AnimationClip face = EnsureClip("ThankfulFace", ThankfulLength, FillThankfulFace, loop: false);

        AnimatorControllerLayer[] layers = controller.layers;
        AddTriggeredState(layers.First(l => l.name == "Base Layer").stateMachine, "Thankful", ThankfulTrigger, body, "Idle");
        AddTriggeredState(layers.First(l => l.name == "Face").stateMachine, "Thankful", ThankfulTrigger, face, "Blink");
        EditorUtility.SetDirty(controller);
    }

    /// <summary>Any State에서 트리거로 들어가 클립을 한 번 재생하고 돌아갈 상태로 나가는 상태를 만듭니다(이미 있으면 클립만 맞춤).</summary>
    private static void AddTriggeredState(AnimatorStateMachine stateMachine, string stateName, string trigger, Motion motion, string returnStateName,
        float enterDuration = 0.08f, float exitDuration = 0.1f)
    {
        AnimatorState returnState = stateMachine.states.Select(s => s.state).First(s => s.name == returnStateName);
        AnimatorState state = stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == stateName);
        if (state != null)
        {
            state.motion = motion;
            return;
        }

        state = stateMachine.AddState(stateName);
        state.motion = motion;
        AnimatorStateTransition enter = stateMachine.AddAnyStateTransition(state);
        enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        enter.canTransitionToSelf = false;
        enter.hasExitTime = false;
        enter.duration = enterDuration;
        AnimatorStateTransition exit = state.AddTransition(returnState);
        exit.hasExitTime = true;
        exit.exitTime = 1f;
        exit.duration = exitDuration;
    }

    private static void FillThankfulBody(AnimationClip clip)
    {
        // 통통 두 번 뛴다: 살짝 웅크렸다가 뛰고, 내려앉을 때 몸이 눌린다. 다리·손도 같이 떠서 몸에서 떨어지지 않는다
        float[] hopTimes = { 0f, 0.12f, 0.32f, 0.5f, 0.6f, 0.78f, 0.96f, 1.08f, 1.2f, ThankfulLength };
        float[] hop = { 0f, -0.05f, 0.35f, 0f, -0.03f, 0.28f, 0f, -0.02f, 0f, 0f };
        // Body_1 기준 x가 위아래(몸 늘었다 눌렸다)
        float[] squash = { 0f, -0.06f, 0.04f, -0.08f, 0f, 0.04f, -0.07f, 0f, 0f, 0f };
        SetPosition(clip, "Body", hopTimes, hop.Select(dy => BodyRestPosition + new Vector2(0f, dy)).ToArray());
        SetPosition(clip, "Leg_L", hopTimes, hop.Select(dy => LegLRestPosition + new Vector2(0f, dy)).ToArray());
        SetPosition(clip, "Leg_R", hopTimes, hop.Select(dy => LegRRestPosition + new Vector2(0f, dy)).ToArray());
        SetPosition(clip, "Hand_L", hopTimes, hop.Select(dy => HandLRestPosition + new Vector2(0f, dy)).ToArray());
        SetPosition(clip, "Hand_R", hopTimes, hop.Select(dy => HandRRestPosition + new Vector2(0f, dy)).ToArray());
        SetPosition(clip, "Body/Body_1", hopTimes, squash.Select(d => Body1RestPosition + new Vector2(d, 0f)).ToArray());

        // 양손을 들어 올려 흔들다가 내린다. 오른손 기준 각도 변화를 왼손은 거울처럼 반대로 준다
        float[] handTimes = { 0f, 0.2f, 0.4f, 0.6f, 0.8f, 1.0f, 1.2f, 1.45f, ThankfulLength };
        // 손이 짧아서 크게 들어야 흔드는 것이 보인다(60° 안팎에서 ±12° 흔듦)
        float[] raise = { 0f, 68f, 48f, 72f, 50f, 70f, 52f, 0f, 0f };
        SetRotation(clip, "Hand_R", handTimes, raise.Select(d => HandRRestAngle + d).ToArray());
        SetRotation(clip, "Hand_L", handTimes, raise.Select(d => HandLRestAngle - d).ToArray());

        // Base Layer의 다른 상태가 움직이는 본은 기본 자세로 고정해 둔다(이전 상태 값이 남지 않게)
        float[] still = { 0f, ThankfulLength };
        SetRotation(clip, "Body", still, new[] { BodyRestAngle, BodyRestAngle });
        SetRotation(clip, "Leg_L", still, new[] { LegLRestAngle, LegLRestAngle });
        SetRotation(clip, "Leg_R", still, new[] { LegRRestAngle, LegRRestAngle });
    }

    private static void FillThankfulFace(AnimationClip clip)
    {
        // 처음부터 웃는 눈, 끝나기 직전에 뜬 눈으로 돌아와 Blink로 넘어간다
        float[] times = { 0f, 1.45f };
        foreach (string eye in new[] { "eye_L", "eye_R" })
        {
            SetSpriteKey(clip, eye, times, new[] { SmileLabel, OpenLabel }, eye);
        }
    }

    /// <summary>SpriteResolver의 카테고리·라벨을 시간마다 바꾸는 곡선을 적습니다(키 사이는 값이 그대로 유지).</summary>
    private static void SetSpriteKey(AnimationClip clip, string path, float[] times, string[] labels, string category)
    {
        var sprite = new AnimationCurve(times.Select((t, i) => new Keyframe(t, HashAsFloat($"{category}_{labels[i]}"))).ToArray());
        var label = new AnimationCurve(times.Select((t, i) => new Keyframe(t, HashAsFloat(labels[i]))).ToArray());
        foreach (AnimationCurve curve in new[] { sprite, label })
        {
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
            }
        }

        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(SpriteResolver), "m_SpriteHash"), sprite);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(SpriteResolver), "m_labelHash"), label);
    }

    /// <summary>SpriteResolver가 쓰는 30비트 문자열 해시를 float 비트로 옮긴 값(Blink 클립과 같은 방식).</summary>
    private static float HashAsFloat(string value)
    {
        return System.BitConverter.Int32BitsToSingle(Animator.StringToHash(value) & 0x3FFFFFFF);
    }

    private static void SetPosition(AnimationClip clip, string path, float[] times, Vector2[] values)
    {
        var x = new AnimationCurve(times.Select((t, i) => new Keyframe(t, values[i].x)).ToArray());
        var y = new AnimationCurve(times.Select((t, i) => new Keyframe(t, values[i].y)).ToArray());
        var z = new AnimationCurve(times.Select(t => new Keyframe(t, 0f)).ToArray());
        Smooth(x);
        Smooth(y);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.x"), x);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.y"), y);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.z"), z);
    }

    /// <summary>Base Layer 클립용 회전(절대 각도). 곡선을 적는 방식은 Additive용과 같다.</summary>
    private static void SetRotation(AnimationClip clip, string path, float[] times, float[] degrees)
    {
        SetRotationOffset(clip, path, times, degrees);
    }

    private static void SetScale(AnimationClip clip, string path, float[] times, Vector2[] values)
    {
        var x = new AnimationCurve(times.Select((t, i) => new Keyframe(t, values[i].x)).ToArray());
        var y = new AnimationCurve(times.Select((t, i) => new Keyframe(t, values[i].y)).ToArray());
        var z = new AnimationCurve(times.Select(t => new Keyframe(t, 1f)).ToArray());
        Smooth(x);
        Smooth(y);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalScale.x"), x);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalScale.y"), y);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalScale.z"), z);
    }

    // ---------- Negative(시무룩) ----------

    private const float NegativeLength = 2.4f;
    private const float NegativeFaceReturnTime = 2.2f;

    /// <summary>
    /// Negative 트리거와 상태를 만듭니다. Base Layer는 몸이 살짝 내려앉고 머리가 조금 눌리며 양손이 처지고(중간에 작은 한숨),
    /// Face 레이어는 그동안 슬픈 눈과 입으로 바꿉니다.
    /// </summary>
    /// <remarks>
    /// 한 번 재생하면 Base Layer는 Idle, Face 레이어는 Blink로 돌아갑니다. 같은 트리거를 두 레이어가 함께 씁니다.
    /// Sad 라벨이 없는 도깨비는 표정이 바뀌지 않고 몸 동작만 합니다.
    /// </remarks>
    private static void EnsureNegative(AnimatorController controller)
    {
        if (!controller.parameters.Any(p => p.name == NegativeTrigger))
            controller.AddParameter(NegativeTrigger, AnimatorControllerParameterType.Trigger);

        AnimationClip body = EnsureClip("NegativeBody", NegativeLength, FillNegativeBody, loop: false);
        AnimationClip face = EnsureClip("NegativeFace", NegativeLength, FillNegativeFace, loop: false);

        AnimatorControllerLayer[] layers = controller.layers;
        AddTriggeredState(layers.First(l => l.name == "Base Layer").stateMachine, "Negative", NegativeTrigger, body, "Idle", 0.1f, 0.15f);
        AddTriggeredState(layers.First(l => l.name == "Face").stateMachine, "Negative", NegativeTrigger, face, "Blink", 0.1f, 0.15f);
        EditorUtility.SetDirty(controller);
    }

    private static void FillNegativeBody(AnimationClip clip)
    {
        // 몸이 내려앉으며 머리(Body_1)가 조금 눌리고, 중간(1.2초)에 살짝 들썩였다가 다시 내려앉는다.
        // 손도 몸과 함께 내려가며 아래로 처진다. 오른손 기준 각도 변화를 왼손은 거울처럼 반대로 준다
        float[] t = { 0f, 0.35f, 0.7f, 1.2f, 1.6f, 2.0f, NegativeLength };
        float[] sink = { 0f, -0.06f, -0.07f, -0.045f, -0.07f, -0.07f, 0f };
        float[] squash = { 1f, 0.985f, 0.98f, 0.988f, 0.98f, 0.98f, 1f };
        float[] droop = { 0f, -12f, -14f, -9f, -14f, -14f, 0f };
        SetPosition(clip, "Body", t, sink.Select(dy => BodyRestPosition + new Vector2(0f, dy)).ToArray());
        SetPosition(clip, "Hand_L", t, sink.Select(dy => HandLRestPosition + new Vector2(0f, dy)).ToArray());
        SetPosition(clip, "Hand_R", t, sink.Select(dy => HandRRestPosition + new Vector2(0f, dy)).ToArray());
        SetRotation(clip, "Hand_R", t, droop.Select(d => HandRRestAngle + d).ToArray());
        SetRotation(clip, "Hand_L", t, droop.Select(d => HandLRestAngle - d).ToArray());

        // Body_1 기준 x가 위아래라서 x를 줄이고 y를 늘이면 위아래로 눌린다. 기울이지는 않는다
        SetPosition(clip, "Body/Body_1", t, Enumerable.Repeat(Body1RestPosition, t.Length).ToArray());
        SetScale(clip, "Body/Body_1", t, squash.Select(s => new Vector2(s, 2f - s)).ToArray());
        SetRotation(clip, "Body/Body_1", t, new float[t.Length]);

        // Base Layer의 다른 상태가 움직이는 본은 기본 자세로 고정해 둔다(이전 상태 값이 남지 않게)
        float[] still = { 0f, NegativeLength };
        SetRotation(clip, "Body", still, new[] { BodyRestAngle, BodyRestAngle });
        SetRotation(clip, "Leg_L", still, new[] { LegLRestAngle, LegLRestAngle });
        SetRotation(clip, "Leg_R", still, new[] { LegRRestAngle, LegRRestAngle });
        SetPosition(clip, "Leg_L", still, new[] { LegLRestPosition, LegLRestPosition });
        SetPosition(clip, "Leg_R", still, new[] { LegRRestPosition, LegRRestPosition });
    }

    private static void FillNegativeFace(AnimationClip clip)
    {
        // 처음부터 슬픈 눈·입, 끝나기 직전에 원래 눈·입으로 돌아와 Blink로 넘어간다
        float[] times = { 0f, NegativeFaceReturnTime };
        foreach (string eye in new[] { "eye_L", "eye_R" })
            SetSpriteKey(clip, eye, times, new[] { SadLabel, OpenLabel }, eye);
        // 입·모자는 Sad 라벨이 있는 도깨비에서만 SpriteResolver가 있어 바뀐다
        foreach (string part in SadSwapParts)
            SetSpriteKey(clip, part, times, new[] { SadLabel, part }, part);
    }

    // ---------- Negative: 떨어지는 잎(C3) ----------

    /// <summary>
    /// 잎 본(Body/Body_1/Leaf)이 있는 도깨비에 잎이 떨어지다 사라지는 Negative 얼굴 클립과 오버라이드 컨트롤러를 만들고 프리팹에 붙입니다.
    /// </summary>
    /// <remarks>
    /// B1에도 같은 이름(leaf)의 스프라이트가 있어서 공용 클립에 잎 투명도를 적으면 B1 잎까지 사라진다.
    /// 그래서 공용 컨트롤러의 NegativeFace만 이 도깨비 전용 클립으로 바꾼 오버라이드 컨트롤러를 쓴다.
    /// 잎 본이 없는 도깨비에서는 아무 일도 하지 않습니다.
    /// </remarks>
    private static void EnsureLeafFall(string code)
    {
        string prefabPath = $"{PrefabFolder}/Dokkaebi_{code}.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Transform leafBone = prefab != null ? prefab.transform.Find(LeafBonePath) : null;
        if (leafBone == null)
            return;

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        var baseFace = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{ClipFolder}/NegativeFace.anim");
        if (controller == null || baseFace == null)
        {
            Debug.LogError("[DokkaebiRigSetup] 공용 컨트롤러나 NegativeFace 클립이 없습니다. Negative를 먼저 만드세요.");
            return;
        }

        // 화면 기준 아래·옆 이동을 부모(Body_1) 공간으로 옮긴다. Face 레이어는 덮어쓰기라 절댓값을 적는다
        Vector3 restPosition = leafBone.localPosition;
        float restAngle = leafBone.localEulerAngles.z;
        Quaternion toLocal = Quaternion.Inverse(leafBone.parent.rotation);
        Vector3 parentScale = leafBone.parent.lossyScale;
        AnimationClip face = EnsureClip($"NegativeFace{code}", NegativeLength, clip =>
        {
            FillNegativeFace(clip);

            // 잠깐 붙어 있다가 좌우로 흔들리며 떨어지고, 떨어지는 동안 흐려져 사라진다.
            // 사라진 뒤 제자리로 돌아와 끝날 무렵 다시 나타난다(얼굴이 돌아오는 때와 맞춤)
            float[] t = { 0f, 0.25f, 0.55f, 0.85f, 1.15f, 1.5f, 1.6f, NegativeFaceReturnTime - 0.2f, NegativeLength };
            float[] fall = { 0f, 0f, 0.4f, 0.8f, 1.2f, 1.6f, 0f, 0f, 0f };
            float[] sway = { 0f, 0f, 0.18f, -0.14f, 0.16f, -0.06f, 0f, 0f, 0f };
            float[] tilt = { 0f, 0f, 18f, -14f, 16f, -6f, 0f, 0f, 0f };
            Vector2[] positions = t.Select((_, i) =>
            {
                Vector3 local = toLocal * new Vector3(sway[i], -fall[i], 0f);
                return (Vector2)(restPosition + new Vector3(local.x / parentScale.x, local.y / parentScale.y, 0f));
            }).ToArray();
            SetPosition(clip, LeafBonePath, t, positions);
            SetRotation(clip, LeafBonePath, t, tilt.Select(d => restAngle + d).ToArray());

            float[] alphaTimes = { 0f, 0.85f, 1.5f, NegativeFaceReturnTime - 0.2f, NegativeLength };
            float[] alpha = { 1f, 1f, 0f, 0f, 1f };
            var alphaCurve = new AnimationCurve(alphaTimes.Select((time, i) => new Keyframe(time, alpha[i])).ToArray());
            for (int i = 0; i < alphaCurve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(alphaCurve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(alphaCurve, i, AnimationUtility.TangentMode.Linear);
            }
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(LeafSpriteName, typeof(SpriteRenderer), "m_Color.a"), alphaCurve);
        }, loop: false);

        string overridePath = $"{System.IO.Path.GetDirectoryName(ControllerPath)}/Dokkaebi_{code}.overrideController";
        var overrideController = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(overridePath);
        if (overrideController == null)
        {
            overrideController = new AnimatorOverrideController(controller) { name = $"Dokkaebi_{code}" };
            AssetDatabase.CreateAsset(overrideController, overridePath);
        }

        overrideController.runtimeAnimatorController = controller;
        overrideController[baseFace] = face;
        EditorUtility.SetDirty(overrideController);

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            root.GetComponent<Animator>().runtimeAnimatorController = overrideController;
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ---------- Struggle(집혀서 바둥거림) ----------

    private const string DraggedParameter = "IsDragged";
    private const float StruggleLength = 0.6f;

    /// <summary>
    /// 집어 드는 동안 반복하는 바둥거림을 만듭니다. IsDragged가 true인 동안 Base Layer가 Struggle 상태에 머물고, false가 되면 Idle로 돌아갑니다.
    /// </summary>
    /// <remarks>
    /// 정수리를 꼬집힌 것처럼 Body_1을 본 방향(위)으로 늘이고 옆으로 조금 줄여 머리가 늘어나 보이게 하고,
    /// 다리는 걷기처럼 작게 서로 엇갈려 빠르게 차고 양손은 들어서 허우적거립니다. 몸통 아래쪽은 움직이지 않습니다.
    /// </remarks>
    private static void EnsureStruggle(AnimatorController controller)
    {
        if (!controller.parameters.Any(p => p.name == DraggedParameter))
            controller.AddParameter(DraggedParameter, AnimatorControllerParameterType.Bool);

        AnimationClip clip = EnsureClip("StruggleBody", StruggleLength, FillStruggleBody);
        AnimatorStateMachine stateMachine = controller.layers.First(l => l.name == "Base Layer").stateMachine;
        AnimatorState idle = stateMachine.states.Select(s => s.state).First(s => s.name == "Idle");
        AnimatorState state = stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Struggle");
        if (state == null)
        {
            state = stateMachine.AddState("Struggle");
            AnimatorStateTransition enter = stateMachine.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, DraggedParameter);
            enter.canTransitionToSelf = false;
            enter.hasExitTime = false;
            enter.duration = 0.08f;
            AnimatorStateTransition exit = state.AddTransition(idle);
            exit.AddCondition(AnimatorConditionMode.IfNot, 0f, DraggedParameter);
            exit.hasExitTime = false;
            exit.duration = 0.15f;
        }

        state.motion = clip;
        EditorUtility.SetDirty(controller);
    }

    private static void FillStruggleBody(AnimationClip clip)
    {
        float[] times = { 0f, 0.15f, 0.3f, 0.45f, StruggleLength };

        // 머리가 아주 조금 늘어남: 위로 4% 늘이고 옆으로 2% 줄인다. 버둥거릴 때마다 살짝 출렁인다
        SetScale(clip, "Body/Body_1", times, new[]
        {
            new Vector2(1.04f, 0.98f), new Vector2(1.03f, 0.985f), new Vector2(1.04f, 0.98f), new Vector2(1.03f, 0.985f), new Vector2(1.04f, 0.98f),
        });
        SetPosition(clip, "Body/Body_1", times, Enumerable.Repeat(Body1RestPosition, times.Length).ToArray());

        // 몸통 아래쪽은 그대로 둔다(Body는 기본 자세)
        SetPosition(clip, "Body", times, Enumerable.Repeat(BodyRestPosition, times.Length).ToArray());
        SetRotation(clip, "Body", times, Enumerable.Repeat(BodyRestAngle, times.Length).ToArray());

        // 다리는 걷기(Walk)와 같은 방식: 다리가 몸통 메시 안에 있어 본을 크게 움직이면 아랫배까지 휜다.
        // 걷기(±5°, 좌우 0.1)보다 조금 크게, 네 배 빠르게 서로 엇갈려 찬다
        var kick = new Vector2(0.1f, 0f);
        SetPosition(clip, "Leg_L", times, new[] { -1f, 1f, -1f, 1f, -1f }.Select(s => LegLRestPosition + kick * s).ToArray());
        SetPosition(clip, "Leg_R", times, new[] { 1f, -1f, 1f, -1f, 1f }.Select(s => LegRRestPosition + kick * s).ToArray());
        SetRotation(clip, "Leg_L", times, new[] { -7f, 7f, -7f, 7f, -7f }.Select(d => LegLRestAngle + d).ToArray());
        SetRotation(clip, "Leg_R", times, new[] { 7f, -7f, 7f, -7f, 7f }.Select(d => LegRRestAngle + d).ToArray());

        // 양손은 들어 올린 채 위아래로 허우적거린다(왼손은 거울처럼 반대 방향, 박자는 엇갈림)
        SetPosition(clip, "Hand_L", times, Enumerable.Repeat(HandLRestPosition, times.Length).ToArray());
        SetPosition(clip, "Hand_R", times, Enumerable.Repeat(HandRRestPosition, times.Length).ToArray());
        SetRotation(clip, "Hand_R", times, new[] { 35f, 70f, 35f, 70f, 35f }.Select(d => HandRRestAngle + d).ToArray());
        SetRotation(clip, "Hand_L", times, new[] { 70f, 35f, 70f, 35f, 70f }.Select(d => HandLRestAngle - d).ToArray());
    }

    // Base Layer의 Idle·Walk 클립 길이. 솔 장식 클립이 같은 길이여야 동기화 레이어에서 박자가 맞는다
    private const float IdleLength = 2.1666667f;
    private const float WalkLength = 1f;

    /// <summary>솔 장식 두 개의 뿌리·끝 본에 한 주기 흔들림을 적습니다. 두 솔은 같은 방향으로 흔들린다(관성).</summary>
    private static void SetTasselWave(AnimationClip clip, float length, float rootDegrees, float tipDegrees, float bounceDegrees)
    {
        const int Samples = 24;
        float[] times = Enumerable.Range(0, Samples + 1).Select(i => length * i / Samples).ToArray();
        // 한 주기를 0~1로 둔 값. 끝은 뿌리보다 늦게 따라온다
        float[] root = times.Select(t => rootDegrees * Mathf.Sin(2f * Mathf.PI * (t / length))).ToArray();
        float[] tip = times.Select(t =>
            tipDegrees * Mathf.Sin(2f * Mathf.PI * (t / length - 0.12f))
            + bounceDegrees * Mathf.Sin(4f * Mathf.PI * (t / length - 0.18f))).ToArray();
        // 뒷모습 술은 같은 움직임을 반대 방향으로 한다(Additive 레이어라 각도의 부호만 바꾸면 된다)
        float[] backRoot = root.Select(d => -d).ToArray();
        float[] backTip = tip.Select(d => -d).ToArray();
        foreach (string side in new[] { "L", "R" })
        {
            SetRotationOffset(clip, $"Body/Body_1/Tassel_{side}", times, root);
            SetRotationOffset(clip, $"Body/Body_1/Tassel_{side}/Tassel_{side}_Tip", times, tip);
            string back = BackTasselPrefix + "Tassel_" + side;
            SetRotationOffset(clip, $"Body/Body_1/{back}", times, backRoot);
            SetRotationOffset(clip, $"Body/Body_1/{back}/{back}_Tip", times, backTip);
        }
    }

    /// <summary>
    /// Base Layer에 동기화한 Additive 레이어를 만들고, Base Layer 상태마다 쓸 클립을 지정합니다.
    /// </summary>
    private static void EnsureSyncedLayer(AnimatorController controller, string layerName, Dictionary<string, AnimationClip> motions)
    {
        AnimatorControllerLayer[] layers = controller.layers;
        int index = System.Array.FindIndex(layers, l => l.name == layerName);
        AnimatorControllerLayer layer = index >= 0 ? layers[index] : null;
        if (layer == null)
        {
            var stateMachine = new AnimatorStateMachine { name = layerName, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(stateMachine, controller);
            layer = new AnimatorControllerLayer
            {
                name = layerName,
                defaultWeight = 1f,
                blendingMode = AnimatorLayerBlendingMode.Additive,
                stateMachine = stateMachine,
                syncedLayerIndex = 0,
                syncedLayerAffectsTiming = false,
            };
        }

        foreach (ChildAnimatorState child in layers[0].stateMachine.states)
        {
            if (motions.TryGetValue(child.state.name, out AnimationClip clip))
                layer.SetOverrideMotion(child.state, clip);
        }

        if (index >= 0)
        {
            layers[index] = layer;
            controller.layers = layers;
        }
        else
        {
            controller.AddLayer(layer);
        }

        EditorUtility.SetDirty(controller);
    }

    private static AnimationClip EnsureClip(string name, float length, System.Action<AnimationClip> fill, bool loop = true)
    {
        string path = $"{ClipFolder}/{name}.anim";
        // 이미 있으면 같은 에셋(GUID)을 유지한 채 곡선만 코드 내용으로 다시 채운다
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        bool isNew = clip == null;
        if (isNew)
            clip = new AnimationClip { name = name, frameRate = ClipFrameRate };
        else
            clip.ClearCurves();

        fill(clip);
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        settings.stopTime = length;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        if (isNew)
            AssetDatabase.CreateAsset(clip, path);
        else
            EditorUtility.SetDirty(clip);
        return clip;
    }

    private static void SetRotationOffset(AnimationClip clip, string path, float[] times, float[] degrees, bool holdAtZero = false)
    {
        // 오일러 곡선은 세 축을 모두 적어야 한다. x·y는 0으로 둔다.
        var zero = new AnimationCurve(times.Select(t => new Keyframe(t, 0f)).ToArray());
        var z = new AnimationCurve(times.Select((t, i) => new Keyframe(t, degrees[i])).ToArray());
        Smooth(z);
        if (holdAtZero)
        {
            // 가만히 있는 구간이 출렁이지 않도록 0인 키는 기울기를 0으로 둔다
            for (int i = 0; i < z.length; i++)
            {
                Keyframe key = z[i];
                if (Mathf.Approximately(key.value, 0f))
                {
                    key.inTangent = 0f;
                    key.outTangent = 0f;
                    z.MoveKey(i, key);
                }
            }
        }
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "localEulerAnglesRaw.x"), zero);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "localEulerAnglesRaw.y"), zero);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "localEulerAnglesRaw.z"), z);
    }

    private static void SetPositionOffset(AnimationClip clip, string path, float[] times, Vector2[] offsets)
    {
        var x = new AnimationCurve(times.Select((t, i) => new Keyframe(t, offsets[i].x)).ToArray());
        var y = new AnimationCurve(times.Select((t, i) => new Keyframe(t, offsets[i].y)).ToArray());
        var z = new AnimationCurve(times.Select(t => new Keyframe(t, 0f)).ToArray());
        Smooth(x);
        Smooth(y);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.x"), x);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.y"), y);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.z"), z);
    }

    private static void Smooth(AnimationCurve curve)
    {
        for (int i = 0; i < curve.length; i++)
            curve.SmoothTangents(i, 0f);
    }

    private static void EnsureAdditiveLayer(AnimatorController controller, string layerName, AnimationClip clip)
    {
        if (controller.layers.Any(l => l.name == layerName))
            return;

        var stateMachine = new AnimatorStateMachine { name = layerName, hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(stateMachine, controller);
        AnimatorState state = stateMachine.AddState(clip.name);
        state.motion = clip;
        controller.AddLayer(new AnimatorControllerLayer
        {
            name = layerName,
            defaultWeight = 1f,
            blendingMode = AnimatorLayerBlendingMode.Additive,
            stateMachine = stateMachine,
        });
        EditorUtility.SetDirty(controller);
    }

    // ---------- 프리팹 ----------

    private static void BuildPrefab(string code, string psbPath, SpriteLibraryAsset library)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(psbPath);
        GameObject root = Object.Instantiate(source);
        root.name = $"Dokkaebi_{code}";

        // 감은 눈·웃는 눈·슬픈 눈과 입은 스프라이트 라이브러리의 Closed·Smile·Sad 라벨로만 쓰므로 오브젝트는 지운다
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true)
                     .Where(t => t.name.EndsWith(ClosedSuffix) || t.name.EndsWith(SmileSuffix) || t.name.EndsWith(SadSuffix)).ToArray())
            Object.DestroyImmediate(child.gameObject);

        Animator animator = root.GetComponent<Animator>();
        if (animator == null)
            animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

        SpriteLibrary spriteLibrary = root.GetComponent<SpriteLibrary>();
        if (spriteLibrary == null)
            spriteLibrary = root.AddComponent<SpriteLibrary>();
        spriteLibrary.spriteLibraryAsset = library;

        // 라벨이 둘 이상인 카테고리(눈, 슬픈 입이 있는 입)는 클립이 라벨을 바꿀 수 있게 SpriteResolver를 붙인다
        foreach (string category in library.GetCategoryNames().ToArray())
        {
            string[] labels = library.GetCategoryLabelNames(category).ToArray();
            if (labels.Length < 2)
                continue;
            Transform part = root.transform.Find(category);
            if (part == null)
                continue;
            SpriteResolver resolver = part.GetComponent<SpriteResolver>();
            if (resolver == null)
                resolver = part.gameObject.AddComponent<SpriteResolver>();
            resolver.SetCategoryAndLabel(category, labels.Contains(OpenLabel) ? OpenLabel : category);
        }

        PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/Dokkaebi_{code}.prefab");
        Object.DestroyImmediate(root);
    }
}
