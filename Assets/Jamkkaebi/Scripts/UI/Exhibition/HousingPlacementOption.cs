using System;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>놓을 대상을 고르는 목록의 한 줄. 목록은 Key와 Label, 속한 탭만 알고 무엇을 놓는지는 모른다.</summary>
    public sealed class HousingPlacementOption
    {
        public string Key { get; }
        public string Label { get; }

        /// <summary>이 선택지가 나오는 탭의 번호(0부터). 목록에 탭이 없으면 쓰지 않는다.</summary>
        public int Tab { get; }

        /// <exception cref="ArgumentException">key가 비어 있거나 tab이 음수인 경우.</exception>
        public HousingPlacementOption(string key, string label, int tab = 0)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("선택지 키가 필요합니다.", nameof(key));
            if (tab < 0) throw new ArgumentException("탭 번호는 0 이상이어야 합니다.", nameof(tab));
            Key = key; Label = string.IsNullOrEmpty(label) ? key : label; Tab = tab;
        }
    }
}
