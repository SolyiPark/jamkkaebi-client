using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Shell
{
    [Serializable]
    public class TabDefinition
    {
        public string id;
        public string title;
        [Tooltip("Scene asset path. Add this scene to the Build Settings scene list.")]
        [ScenePath] public string scenePath;
        public bool showProfile;
        [Tooltip("탭 화면을 상단 바·하단 탭 아래까지 그립니다. 바가 화면 위에 겹치고, 바 아래는 눌리지 않습니다. " +
                 "끄면 바가 차지한 자리를 빼고 그립니다.")]
        public bool overlayBars;
        [Tooltip("하단 탭 아래에 그라데이션을 깝니다.")]
        public bool toolbarGradient;
        [Tooltip("하단 탭 뒤에 탭 화면을 흐리게 다시 그리고 밝은 그라데이션을 덮습니다(TabCatalog.toolbarBlur 재질). " +
                 "바가 겹치는 탭(overlayBars)에서만 뜻이 있습니다.")]
        public bool toolbarBlur;
        public Sprite icon;
        public Sprite background;
        public Sprite selectedBackground;
        public Sprite selectionMarker;
        public Color normalColor = new Color(0.55f, 0.58f, 0.56f);
        public Color selectedColor = new Color(0.10f, 0.17f, 0.17f);
        public Color markerColor = new Color(0.25f, 0.48f, 0.42f);
        public BackgroundPolicy backgroundPolicy = BackgroundPolicy.ContinueRunning;
    }
}
