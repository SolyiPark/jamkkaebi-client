using System;
using Jamkkaebi.Scripts.UI.Common;
using UnityEditor;
using UnityEngine;

namespace Jamkkaebi.Editor.Build
{
    /// <summary>
    /// 빌드에 넣을 서버 주소를 이 PC에 저장하는 창. Hub에서 켠 Unity처럼 환경 변수가 없을 때 빌드가 이 값을 쓴다.
    /// 값은 EditorPrefs에 있어 저장소에 올라가지 않는다.
    /// </summary>
    public sealed class ServerAddressWindow : EditorWindow
    {
        private string _input = "";
        private string _error;

        [MenuItem("Jamkkaebi/Build/Server Address…")]
        private static void Open()
        {
            ServerAddressWindow window = GetWindow<ServerAddressWindow>(true, "빌드 서버 주소");
            window.minSize = new Vector2(420, 200);
        }

        private void OnEnable()
        {
            _input = ServerAddressBuildStep.SavedAddress;
            _error = null;
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("이 PC에서 빌드할 때 넣을 서버 주소", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "환경 변수 " + ServerConnection.UrlVariable + "가 있으면 그 값이 먼저입니다. " +
                "둘 다 없으면 모의 모드로 빌드됩니다. 저장한 값은 이 PC에만 있고 git에 올라가지 않습니다.",
                MessageType.Info);

            bool hasEnvironment = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ServerConnection.UrlVariable));
            EditorGUILayout.LabelField("환경 변수", hasEnvironment ? "있음 (빌드는 환경 변수를 씁니다)" : "없음");

            _input = EditorGUILayout.TextField("서버 주소", _input);
            if (_error != null) EditorGUILayout.HelpBox(_error, MessageType.Error);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("저장")) Save();
                if (GUILayout.Button("지우기")) Clear();
            }
        }

        private void Save()
        {
            string address = ServerAddressBuildStep.Normalize(_input, out string error);
            if (error != null)
            {
                _error = "주소가 올바르지 않습니다. http(s)로 시작하고 계정·질의·조각이 없어야 합니다.";
                return;
            }

            if (address == null)
            {
                Clear();
                return;
            }

            ServerAddressBuildStep.SavedAddress = address;
            _input = address;
            _error = null;
            Debug.Log("[Build] 빌드용 서버 주소를 이 PC에 저장했습니다.");
        }

        private void Clear()
        {
            ServerAddressBuildStep.SavedAddress = null;
            _input = "";
            _error = null;
            Debug.Log("[Build] 이 PC에 저장된 빌드용 서버 주소를 지웠습니다.");
        }
    }
}
