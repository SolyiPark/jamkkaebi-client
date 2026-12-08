using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Collection
{
    /// <summary>
    /// 새 도감 화면(<see cref="CollectionCatalogView"/>)이 그리는 그림·외곽선 재질 묶음입니다.
    /// 카드 틀·시대 칩·건물 카드는 Figma 시안(도감 탭)의 레이어를 합쳐 내보낸 그림이고, 글자는 화면에서 TMP로 씁니다.
    /// 반투명 부분(그림자·막)은 Linear 색 공간에서 시안과 같은 밝기가 나오게 색·알파를 보정해 두었습니다.
    /// 씬에는 <c>Jamkkaebi/Collection/Setup Collection Art</c> 메뉴가 만들고 넣습니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Jamkkaebi/Collection/Collection Art", fileName = "CollectionArt")]
    public sealed class CollectionArt : ScriptableObject
    {
        /// <summary>시대 하나의 카드·칩 그림과 글자 외곽선입니다.</summary>
        [Serializable]
        public sealed class EraArt
        {
            [Tooltip("시대 ID(collection_eras.csv의 id).")]
            public string eraId;
            [Tooltip("시대 칩 바탕(437×104, 글자 없음). 글자 '○○ 시대'는 화면이 쓴다.")]
            public Sprite chip;
            [Tooltip("홈의 유물 카드 틀(347×422, 둘레 그림자 16px 포함, 유물 그림·이름 없음).")]
            public Sprite relicCard;
            [Tooltip("유물 상세 앞면을 합친 그림이 없는 유물에 쓰는 큰 카드 틀(794×967, 둘레 37px 포함).")]
            public Sprite relicCardLarge;
            [Tooltip("해금한 건물 카드(바탕·건물·흰 덮개를 합친 1056×454, 둘레 32px 포함, 이름 없음).")]
            public Sprite buildingCard;
            [Tooltip("잠긴 건물 카드(바탕에 검은 실루엣 건물만 합친 그림, 아래쪽 흰 덮개 없음). 크기·자리는 buildingCard와 같다.")]
            public Sprite buildingCardLocked;
            [Tooltip("유물 상세 배경 그라데이션의 위쪽 색(시대 카드 색). 시안처럼 #4a4646 위에 50%로 섞는다.")]
            public Color detailTint = Color.gray;
            [Tooltip("시대 칩 글자의 외곽선(세종학당체 Bold, 시대 색 3px).")]
            public Material chipOutline;
            [Tooltip("유물·건물 이름의 외곽선(국립박물관문화재단클래식 Bold, 시대 색).")]
            public Material nameOutline;
        }

        /// <summary>유물 하나의 그림과 카드 안 자리입니다.</summary>
        [Serializable]
        public sealed class RelicArt
        {
            [Tooltip("유물 ID(collection_relics.csv의 id).")]
            public string relicId;
            [Tooltip("유물 그림(전시관 배치용 그림과 같은 것). 잠기면 검은 실루엣으로 그린다.")]
            public Sprite image;
            [Tooltip("홈 유물 카드(314.5×390) 안의 그림 자리. 왼쪽 위 원점, 아래로 +.")]
            public Rect cardRect;
            [Tooltip("유물 상세 앞면을 통째로 합친 그림(721×890 자리). 있으면 틀·그림·이름 대신 이 그림을 쓴다.")]
            public Sprite detailFront;
            [Tooltip("유물 상세 뒷면을 글자만 빼고 합친 그림(앞면 + 어두운 막 + 출처 알약). 있으면 막·출처 칩 대신 쓴다.")]
            public Sprite detailBack;
        }

        [Tooltip("공용 팝업 그림과 글꼴. 제목·이름·본문 글꼴과 설명 상자의 틀을 여기서 가져온다.")]
        [SerializeField] private CommonPopupArt _popup;
        [Tooltip("유물 상세의 뒤로 화살표(전시관 배치 모드의 외곽선 화살표).")]
        [SerializeField] private Sprite _back;
        [Tooltip("합친 뒷면 그림이 없는 유물의 뒷면에서 앞면을 어둡게 덮는 그라데이션(721×890).")]
        [SerializeField] private Sprite _detailBackOverlay;
        [Tooltip("합친 뒷면 그림이 없는 유물의 '출처' 버튼 바탕(반투명 흰 알약 + 링크 아이콘, 160×67). 글자는 화면이 쓴다.")]
        [SerializeField] private Sprite _sourceChip;
        [Tooltip("설명 상자 제목('유물 설명' 등)의 #303030 외곽선(세종학당체 Bold 3px).")]
        [SerializeField] private Material _panelTitleOutline;
        [SerializeField] private List<EraArt> _eras = new List<EraArt>();
        [SerializeField] private List<RelicArt> _relics = new List<RelicArt>();

        public CommonPopupArt Popup => _popup;
        public Sprite Back => _back;
        public Sprite DetailBackOverlay => _detailBackOverlay;
        public Sprite SourceChip => _sourceChip;
        public Material PanelTitleOutline => _panelTitleOutline;
        public IReadOnlyList<EraArt> Eras => _eras;
        public IReadOnlyList<RelicArt> Relics => _relics;

        /// <summary>시대 ID의 그림입니다. 없으면 null입니다.</summary>
        public EraArt FindEra(string eraId) => eraId == null ? null : _eras.Find(era => era != null && era.eraId == eraId);

        /// <summary>유물 ID의 그림입니다. 없으면 null입니다.</summary>
        public RelicArt FindRelic(string relicId) =>
            relicId == null ? null : _relics.Find(relic => relic != null && relic.relicId == relicId);

        /// <summary>에디터 설정 도구가 그림을 한 번에 넣습니다.</summary>
        public void Configure(CommonPopupArt popup, Sprite back, Sprite detailBackOverlay, Sprite sourceChip,
            Material panelTitleOutline, IEnumerable<EraArt> eras, IEnumerable<RelicArt> relics)
        {
            _popup = popup;
            _back = back;
            _detailBackOverlay = detailBackOverlay;
            _sourceChip = sourceChip;
            _panelTitleOutline = panelTitleOutline;
            _eras = new List<EraArt>(eras ?? Array.Empty<EraArt>());
            _relics = new List<RelicArt>(relics ?? Array.Empty<RelicArt>());
        }
    }
}
