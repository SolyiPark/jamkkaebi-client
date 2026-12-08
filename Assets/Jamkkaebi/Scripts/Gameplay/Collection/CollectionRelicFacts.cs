using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.Gameplay.Collection
{
    /// <summary>
    /// 유물 상세 카드 뒷면과 출처 표기에 쓰는 자료(명칭·국적/시대·출토지·재질·크기·출처). 도감 텍스트 CSV에서 채웁니다.
    /// 빈 값은 화면에서 그 줄을 숨깁니다.
    /// </summary>
    [Serializable]
    public sealed class CollectionRelicFacts
    {
        [SerializeField] private string _formalName;
        [SerializeField] private string _origin;
        [SerializeField] private string _findSpot;
        [SerializeField] private string _material;
        [SerializeField] private string _size;
        [SerializeField] private string _sourceUrl;
        [SerializeField] private string _references;

        /// <summary>박물관 기준 명칭입니다(예: 백제금동대향로).</summary>
        public string FormalName => _formalName ?? string.Empty;
        /// <summary>국적/시대입니다(예: 한국-백제).</summary>
        public string Origin => _origin ?? string.Empty;
        /// <summary>출토지입니다.</summary>
        public string FindSpot => _findSpot ?? string.Empty;
        /// <summary>재질입니다.</summary>
        public string Material => _material ?? string.Empty;
        /// <summary>크기입니다.</summary>
        public string Size => _size ?? string.Empty;
        /// <summary>카드 뒷면의 출처 버튼이 여는 주소입니다. 비어 있으면 버튼을 숨깁니다.</summary>
        public string SourceUrl => _sourceUrl ?? string.Empty;
        /// <summary>상세 맨 아래의 출처 목록입니다. 줄마다 한 항목이며 굵게 할 부분은 &lt;b&gt;로 감쌉니다.</summary>
        public string References => _references ?? string.Empty;

        /// <summary>뒷면에 보일 값이 하나라도 있으면 true입니다.</summary>
        public bool HasCardFacts =>
            FormalName.Length > 0 || Origin.Length > 0 || FindSpot.Length > 0 || Material.Length > 0 || Size.Length > 0;

        /// <summary>모든 값이 빈 자료입니다.</summary>
        public CollectionRelicFacts()
        {
        }

        /// <summary>CSV에서 읽은 값으로 자료를 만듭니다. null은 빈 문자열로 둡니다.</summary>
        public CollectionRelicFacts(string formalName, string origin, string findSpot, string material, string size,
            string sourceUrl, string references)
        {
            _formalName = formalName ?? string.Empty;
            _origin = origin ?? string.Empty;
            _findSpot = findSpot ?? string.Empty;
            _material = material ?? string.Empty;
            _size = size ?? string.Empty;
            _sourceUrl = sourceUrl ?? string.Empty;
            _references = references ?? string.Empty;
        }

        /// <summary>모든 값이 같은지 비교합니다. 임포트가 바뀐 행을 셀 때 씁니다.</summary>
        public bool SameAs(CollectionRelicFacts other) =>
            other != null && FormalName == other.FormalName && Origin == other.Origin && FindSpot == other.FindSpot &&
            Material == other.Material && Size == other.Size && SourceUrl == other.SourceUrl && References == other.References;
    }
}
