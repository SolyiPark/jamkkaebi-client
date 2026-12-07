using System.Collections.Generic;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Shell
{
    [CreateAssetMenu(menuName = "Mobile Prototype/Tab Catalog")]
    public class TabCatalog : ScriptableObject
    {
        [Tooltip("Rendering uses one reserved layer per tab (layers 8–31): up to 24 tabs.")]
        public List<TabDefinition> tabs = new List<TabDefinition>();
        public int initialTab;
        public Font font;
        public Color surface = new Color(0.985f, 0.985f, 0.972f);
        [Tooltip("탭 렌더 텍스처의 최대 너비(px). 화면이 더 넓으면 이 너비로 그려 늘인다. 탭마다 텍스처가 하나씩 있어 메모리와 맞바꾼다.")]
        [Range(256, 1440)] public int maximumTextureWidth = 1440;
        [Tooltip("TabDefinition.toolbarBlur를 켠 탭의 하단 탭 뒤 흐림 재질(Jamkkaebi/UI/ToolbarBlur). 비우면 흐림을 그리지 않습니다.")]
        public Material toolbarBlur;
    }
}
