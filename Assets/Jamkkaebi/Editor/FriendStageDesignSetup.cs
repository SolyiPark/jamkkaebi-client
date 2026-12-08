using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Friends;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 친구 방문 스테이지의 배경을 홈과 같은 합성으로 맞추는 에디터 도구.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>방문 스테이지는 처음 만들 때(<see cref="FriendsSetup"/>) 옛 합성(<see cref="ExhibitionArtworkSetup.Configure"/>)을 썼다.
/// 하늘은 화면을 덮게, 산은 화면 너비에 맞게 늘어나고 달만 원본 크기라 달이 하늘에서 떨어져 산에 붙어 보였다.</item>
/// <item>홈처럼 1~10번을 원본 크기로 두고 달을 하늘과 한 몸으로 맞춘다(<see cref="ExhibitionArtworkSetup.ConfigureHome"/>).
/// 흰 바탕(Artwork 00)을 깔고, 방문 카메라가 그림으로 화면을 덮게 한다.</item>
/// <item>프리팹(FriendExhibitionStage)과 Friends 씬의 카메라·재구성기 배경 목록을 고친다. 여러 번 실행해도 결과가 같다.</item>
/// </list>
/// </remarks>
public static class FriendStageDesignSetup
{
    private const string ScenePath = "Assets/Jamkkaebi/Scenes/Friends.unity";
    private const string StagePrefabPath = "Assets/Jamkkaebi/Prefabs/Friends/FriendExhibitionStage.prefab";
    private const string MaterialPath = "Assets/Jamkkaebi/Materials/SpriteUnlit.mat";

    [MenuItem("Jamkkaebi/Friends/Apply Home Background")]
    public static void ApplyMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Friend Stage", "Play를 끝낸 뒤 실행하세요.", "확인");
            return;
        }
        ApplyPrefab();
        bool needsSave = EditorSceneAccess.Edit(ScenePath, ApplyScene);
        Debug.Log(needsSave
            ? "[FriendStageDesignSetup] 방문 배경을 홈 합성에 맞췄습니다. 열려 있는 Friends 씬을 저장해주세요."
            : "[FriendStageDesignSetup] 방문 배경을 홈 합성에 맞추고 Friends 씬을 저장했습니다.");
    }

    private static void ApplyPrefab()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (!material) throw new System.InvalidOperationException("공용 전시관 재질이 없습니다: " + MaterialPath);
        GameObject stage = PrefabUtility.LoadPrefabContents(StagePrefabPath);
        try
        {
            Dictionary<int, ExhibitionLayer> layers = FindLayers(stage.transform);
            for (int number = 1; number <= 10; number++)
                if (!layers.ContainsKey(number))
                    throw new System.InvalidOperationException($"방문 스테이지에 Artwork {number:00}이 없습니다.");
            if (!layers.ContainsKey(ExhibitionArtworkSetup.BaseNumber))
            {
                ExhibitionLayer sky = layers[ExhibitionArtworkSetup.SkyNumber];
                var go = new GameObject("Artwork 00", typeof(SpriteRenderer), typeof(ExhibitionLayer));
                go.layer = sky.gameObject.layer;
                go.transform.SetParent(sky.transform.parent, false);
                go.transform.SetSiblingIndex(0);
                layers[ExhibitionArtworkSetup.BaseNumber] = go.GetComponent<ExhibitionLayer>();
            }
            foreach (KeyValuePair<int, ExhibitionLayer> pair in layers)
            {
                // 옛 합성이 늘여 두었을 수 있는 배율을 원본 크기로 되돌린다. 흰 바탕은 실행 중에 늘어난다.
                pair.Value.transform.localScale = Vector3.one;
                ExhibitionArtworkSetup.ConfigureHome(pair.Value.gameObject, pair.Key, material);
            }
            PrefabUtility.SaveAsPrefabAsset(stage, StagePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(stage);
        }
    }

    private static bool ApplyScene(Scene scene)
    {
        FriendExhibitionRebuilder rebuilder = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            if (!rebuilder) rebuilder = root.GetComponentInChildren<FriendExhibitionRebuilder>(true);
        if (!rebuilder)
        {
            Debug.LogError("[FriendStageDesignSetup] Friends 씬에서 FriendExhibitionRebuilder를 찾지 못했습니다.");
            return false;
        }
        var data = new SerializedObject(rebuilder);
        var stage = data.FindProperty("_stage").objectReferenceValue as GameObject;
        var camera = data.FindProperty("_cameraController").objectReferenceValue as ExhibitionCameraController;
        if (!stage || !camera)
        {
            Debug.LogError("[FriendStageDesignSetup] 방문 스테이지 또는 카메라 컨트롤러 참조가 없습니다.");
            return false;
        }

        ExhibitionLayer[] layers = stage.GetComponentsInChildren<ExhibitionLayer>(true);
        SerializedProperty list = data.FindProperty("_layers");
        list.arraySize = layers.Length;
        for (int i = 0; i < layers.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = layers[i];
        data.ApplyModifiedProperties();

        var cameraData = new SerializedObject(camera);
        cameraData.FindProperty("_coverArtwork").boolValue = true;
        cameraData.ApplyModifiedProperties();
        return true;
    }

    private static Dictionary<int, ExhibitionLayer> FindLayers(Transform stage)
    {
        var layers = new Dictionary<int, ExhibitionLayer>();
        foreach (ExhibitionLayer layer in stage.GetComponentsInChildren<ExhibitionLayer>(true))
        {
            string name = layer.gameObject.name;
            if (name.StartsWith("Artwork ") && int.TryParse(name.Substring("Artwork ".Length), out int number)
                && number >= 0 && number <= 10)
                layers[number] = layer;
        }
        return layers;
    }
}
