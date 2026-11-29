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
    private const float ClipFrameRate = 60f;

    /// <summary>기준 리그에 없는 본 하나. 좌표는 문서 픽셀(왼쪽 아래가 원점)입니다.</summary>
    private sealed class ExtraBone
    {
        public string Name;
        public string ParentName;
        public Vector2 Start;
        public Vector2 End;
    }

    /// <summary>도깨비 한 종의 리그 설정.</summary>
    private sealed class RigConfig
    {
        public string Code;
        public ExtraBone[] ExtraBones = new ExtraBone[0];
        // 스프라이트 이름 → 따라갈 본 이름. 여기 없는 스프라이트는 기본 규칙을 따른다
        public Dictionary<string, string> SpriteBones = new Dictionary<string, string>();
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

    [MenuItem("Jamkkaebi/Dokkaebi/Build B2 Rig")]
    public static void BuildB2()
    {
        Build(B2);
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

        ApplyRig(config, psbPath, templatePath);
        SpriteLibraryAsset library = BuildSpriteLibrary(config.Code, psbPath);
        EnsureExtraClipsAndLayers();
        BuildPrefab(config.Code, psbPath, library);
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

    private static void ApplyRig(RigConfig config, string psbPath, string templatePath)
    {
        ISpriteEditorDataProvider template = OpenProvider(templatePath);
        ISpriteEditorDataProvider target = OpenProvider(psbPath);

        // 1) 기준 본을 복사하고 추가 본을 붙인다
        SpriteBone[] templateBones = template.GetDataProvider<ICharacterDataProvider>().GetCharacterData().bones;
        var bones = new List<SpriteBone>();
        foreach (SpriteBone source in templateBones)
        {
            SpriteBone bone = source;
            bone.guid = GUID.Generate().ToString();
            bones.Add(bone);
        }

        foreach (ExtraBone extra in config.ExtraBones)
        {
            int parent = bones.FindIndex(b => b.name == extra.ParentName);
            WorldBone parentWorld = ToWorld(bones)[parent];
            Vector2 direction = extra.End - extra.Start;
            float worldAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Vector2 local = Rotate(extra.Start - parentWorld.Position, -parentWorld.Angle);
            bones.Add(new SpriteBone
            {
                name = extra.Name,
                guid = GUID.Generate().ToString(),
                position = local,
                rotation = Quaternion.Euler(0f, 0f, worldAngle - parentWorld.Angle),
                length = direction.magnitude,
                parentId = parent,
                color = bones[parent].color,
            });
        }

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
        for (int i = 0; i < character.parts.Length; i++)
        {
            CharacterPart part = character.parts[i];
            SpriteRect rect = rects.First(r => r.spriteID == new GUID(part.spriteId));
            Vector2 spritePosition = part.spritePosition.position;
            bool isBody = rect.name == BodySpriteName;
            List<string> names = isBody ? bodyBoneNames : new List<string> { BoneNameFor(config, rect.name) };
            int[] indices = names.Select(n => bones.FindIndex(b => b.name == n)).ToArray();
            if (indices.Any(index => index < 0))
            {
                Debug.LogError($"[DokkaebiRigSetup] {rect.name}: 본을 찾지 못했습니다 ({string.Join(", ", names)})");
                continue;
            }

            // 스프라이트가 가진 본 목록은 스프라이트 기준 좌표로 적는다.
            // 부모가 같은 목록에 있으면 부모 기준, 없으면 문서 좌표에서 스프라이트 위치를 뺀 값이다.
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

            boneProvider.SetBones(rect.spriteID, spriteBones);
            part.bones = indices;
            character.parts[i] = part;

            if (isBody)
            {
                // 몸통 윤곽이 기준과 같으므로 메시와 가중치를 그대로 옮긴다. 스프라이트 위치 차이만큼만 민다.
                Vector2 offset = (Vector2)templateBodyPart.spritePosition.position - spritePosition;
                Vertex2DMetaData[] vertices = bodyVertices
                    .Select(v => new Vertex2DMetaData { position = v.position + offset, boneWeight = v.boneWeight })
                    .ToArray();
                meshProvider.SetVertices(rect.spriteID, vertices);
                meshProvider.SetIndices(rect.spriteID, bodyIndices);
                meshProvider.SetEdges(rect.spriteID, bodyEdges);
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
        // 눈은 Open·Closed 라벨로 묶고(깜빡임 클립이 이 이름을 쓴다), 나머지는 스프라이트 이름 그대로 넣는다
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(psbPath);
        Dictionary<string, Sprite> sprites = AssetDatabase.LoadAllAssetsAtPath(psbPath).OfType<Sprite>().ToDictionary(s => s.name);
        var library = ScriptableObject.CreateInstance<SpriteLibraryAsset>();
        foreach (SpriteRenderer renderer in source.GetComponentsInChildren<SpriteRenderer>(true).OrderByDescending(r => r.sortingOrder))
        {
            string name = renderer.sprite.name;
            if (name.EndsWith(ClosedSuffix))
                continue;
            if (sprites.TryGetValue(name + ClosedSuffix, out Sprite closed))
            {
                library.AddCategoryLabel(renderer.sprite, name, OpenLabel);
                library.AddCategoryLabel(closed, name, ClosedLabel);
            }
            else
            {
                library.AddCategoryLabel(renderer.sprite, name, name);
            }
        }

        string savedPath = SpriteLibrarySourceAssetFactory.Create($"{LibraryFolder}/{code}_Lib", library);
        Object.DestroyImmediate(library);
        AssetDatabase.ImportAsset(savedPath, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(savedPath);
    }

    // ---------- 추가 클립과 컨트롤러 레이어 ----------

    /// <summary>
    /// 날개·구름 클립과 그 레이어가 없으면 만듭니다. 이미 있으면 건드리지 않습니다.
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

        EnsureAdditiveLayer(controller, "Wing", wingFlap);
        EnsureAdditiveLayer(controller, "Cloud", cloudFloat);
    }

    private static AnimationClip EnsureClip(string name, float length, System.Action<AnimationClip> fill)
    {
        string path = $"{ClipFolder}/{name}.anim";
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing != null)
            return existing;

        var clip = new AnimationClip { name = name, frameRate = ClipFrameRate };
        fill(clip);
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        settings.stopTime = length;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private static void SetRotationOffset(AnimationClip clip, string path, float[] times, float[] degrees)
    {
        // 오일러 곡선은 세 축을 모두 적어야 한다. x·y는 0으로 둔다.
        var zero = new AnimationCurve(times.Select(t => new Keyframe(t, 0f)).ToArray());
        var z = new AnimationCurve(times.Select((t, i) => new Keyframe(t, degrees[i])).ToArray());
        Smooth(z);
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

        // 감은 눈은 스프라이트 라이브러리의 Closed 라벨로만 쓰므로 오브젝트는 지운다
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.EndsWith(ClosedSuffix)).ToArray())
            Object.DestroyImmediate(child.gameObject);

        Animator animator = root.GetComponent<Animator>();
        if (animator == null)
            animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

        SpriteLibrary spriteLibrary = root.GetComponent<SpriteLibrary>();
        if (spriteLibrary == null)
            spriteLibrary = root.AddComponent<SpriteLibrary>();
        spriteLibrary.spriteLibraryAsset = library;

        foreach (string category in library.GetCategoryNames().ToArray())
        {
            if (!library.GetCategoryLabelNames(category).Contains(ClosedLabel))
                continue;
            Transform eye = root.transform.Find(category);
            if (eye == null)
                continue;
            SpriteResolver resolver = eye.GetComponent<SpriteResolver>();
            if (resolver == null)
                resolver = eye.gameObject.AddComponent<SpriteResolver>();
            resolver.SetCategoryAndLabel(category, OpenLabel);
        }

        PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/Dokkaebi_{code}.prefab");
        Object.DestroyImmediate(root);
    }
}
