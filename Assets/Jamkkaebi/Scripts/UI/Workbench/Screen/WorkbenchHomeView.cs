using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Collection;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 작업대 홈 화면. 위쪽은 진행 중 유물 슬롯과 등록 버튼, 아래쪽은 정령·건물 탭과 카드 그리드.
    /// 그리기만 하고, 사용자의 선택은 이벤트로 알린다(백엔드 호출은 컨트롤러가 한다).
    /// </summary>
    public sealed class WorkbenchHomeView
    {
        public enum ListTab
        {
            Spirits = 0,
            Buildings = 1
        }

        private const float SlotWidth = 290;
        private const float SlotHeight = 340;
        private const float SlotGap = 26;
        private const float SidePadding = 54;
        private const int Columns = 3;
        private const float CardHeight = 330;
        private const float CardGap = 26;
        // 슬롯 줄과 그 아래 안내를 한 덩어리로 둔다. 슬롯 중심에서 안내 아래 끝까지와 덩어리 전체의 높이.
        private const float GuideGap = 50;
        private const float GuideHeight = 90;
        private const float BlockBelow = SlotHeight / 2 + GuideGap + GuideHeight;
        private const float BlockHeight = BlockBelow + SlotHeight / 2;
        private const float BlockAnchor = .58f;
        // 못 보낸 결과의 안내가 상단 패널 아래쪽에서 차지하는 높이(아래 여백·상자·위 여백).
        private const float UnsentMargin = 40;
        private const float UnsentHeight = 150;
        private const float UnsentReserve = UnsentMargin + UnsentHeight + 10;

        private readonly RectTransform _root;
        private readonly Font _font;
        private WorkbenchHomeData _data;
        private Text _status;
        private RectTransform _top;
        private RectTransform _body;  // 상단 패널에서 슬롯과 안내가 쓰는 영역. 못 보낸 결과의 안내가 뜨면 그만큼 아래를 비운다.
        private RectTransform _block; // 슬롯 줄과 안내 덩어리
        private string _unsent; // 보이고 있는 못 보낸 결과의 안내. 목록 탭을 바꿔 다시 그릴 때 되살린다.

        public ListTab Tab { get; private set; } = ListTab.Spirits;
        public CollectionScrollRect Scroll { get; private set; }

        /// <summary>진행 중 유물 슬롯을 눌렀다(relicId).</summary>
        public event Action<int> SlotSelected;

        /// <summary>정령 카드를 눌렀다(relicId).</summary>
        public event Action<int> SpiritSelected;

        /// <summary>"신규 미확인 유물 등록"을 눌렀다.</summary>
        public event Action RegisterClicked;

        /// <summary>보내지 못한 결과의 "다시 보내기"를 눌렀다.</summary>
        public event Action ResendClicked;

        /// <summary>보내지 못한 결과의 "버리기"를 눌렀다.</summary>
        public event Action DiscardClicked;

        /// <summary>보내지 못한 결과의 버튼. 안내를 보이지 않으면 null이다.</summary>
        public Button ResendButton { get; private set; }
        public Button DiscardButton { get; private set; }

        /// <summary>화면을 새로 만들었다. 새 오브젝트에 콘텐츠 레이어를 입히는 데 쓴다.</summary>
        public event Action Rebuilt;

        public WorkbenchHomeView(RectTransform root, Font font)
        {
            _root = root ? root : throw new ArgumentNullException(nameof(root));
            _font = font ? font : throw new ArgumentNullException(nameof(font));
        }

        /// <summary>불러오는 중이거나 실패했을 때 안내 문구만 보인다.</summary>
        public void RenderMessage(string message)
        {
            WorkbenchUI.ClearChildren(_root);
            _data = null;
            _top = null;
            _body = null;
            _block = null;
            _unsent = null;
            ResendButton = null;
            DiscardButton = null;
            Scroll = null;
            UIFactory.Image("Backdrop", _root, WorkbenchUI.Backdrop, Vector2.zero, Vector2.one);
            _status = WorkbenchUI.Fill("Message", _root, _font, message, 34, WorkbenchUI.Ink);
            Rebuilt?.Invoke();
        }

        public void Render(WorkbenchHomeData data)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            WorkbenchUI.ClearChildren(_root);

            RectTransform top = UIFactory.Image("Backdrop", _root, WorkbenchUI.Backdrop,
                new Vector2(0, .42f), Vector2.one).rectTransform;
            _top = top;
            _unsent = null;
            ResendButton = null;
            DiscardButton = null;
            BuildSlots(top, data);

            RectTransform bottom = UIFactory.Image("Panel", _root, WorkbenchUI.Panel,
                Vector2.zero, new Vector2(1, .42f)).rectTransform;
            BuildList(bottom, data);
            Rebuilt?.Invoke();
        }

        /// <summary>요청 결과처럼 잠깐 알릴 문장을 안내 문구 자리에 보인다. 다시 그리면 원래 안내로 돌아간다.</summary>
        public void ShowStatus(string message)
        {
            if (_status) _status.text = message;
        }

        /// <summary>
        /// 보내지 못한 정화 결과가 있음을 슬롯 아래에 알리고 다시 보내기·버리기 버튼을 둔다. 홈을 다시 그리면 사라지므로
        /// 그릴 때마다 부른다. 홈을 그리지 않은 상태(불러오는 중·실패)에서는 아무것도 하지 않는다.
        /// </summary>
        public void ShowUnsent(string caption)
        {
            if (!_top || ResendButton) return;
            _unsent = caption;
            // 슬롯과 기존 안내가 쓰는 영역을 줄여 안내 상자의 자리를 비운다. 둘이 같은 자리를 다투지 않는다.
            // 영역이 줄면 아래의 크기 알림이 덩어리의 자리를 다시 잡는다. 알림이 오지 않는 경우에 대비해 여기서도 잡는다.
            _body.offsetMin = new Vector2(0, UnsentReserve);
            FitBlock();
            Image banner = WorkbenchUI.Box("Unsent", _top, WorkbenchUI.Panel, new Vector2(.5f, 0), new Vector2(.5f, 0),
                new Vector2(0, UnsentMargin), new Vector2(980, UnsentHeight));
            WorkbenchUI.Label("Caption", banner.transform, _font, caption, 26, WorkbenchUI.Ink, new Vector2(0, .5f),
                new Vector2(0, .5f), new Vector2(24, 0), new Vector2(500, 130), TextAnchor.MiddleLeft);
            ResendButton = UnsentButton(banner.transform, "Resend", WorkbenchText.UnsentResend, -222, () => ResendClicked?.Invoke());
            DiscardButton = UnsentButton(banner.transform, "Discard", WorkbenchText.UnsentDiscard, -24, () => DiscardClicked?.Invoke());
            Rebuilt?.Invoke();
        }

        /// <summary>
        /// 슬롯·안내 덩어리를 지금 영역의 실제 높이에 맞춘다. 넉넉하면 영역의 비율 위치(BlockAnchor)에 제 크기로 두고,
        /// 그 자리에서 위나 아래로 넘치면 넘치지 않는 데까지만 옮기며, 영역이 덩어리보다 낮으면 덩어리를 줄여 다 들어가게 한다.
        /// 영역의 크기가 바뀔 때마다(화면 크기·방향, 못 보낸 결과의 안내가 뜸) 다시 부른다. 높이를 아직 모르면(배치 전) 비율 위치에 둔다.
        /// </summary>
        private void FitBlock()
        {
            if (!_body || !_block) return;
            float height = _body.rect.height;
            if (height <= 0)
            {
                _block.localScale = Vector3.one;
                _block.anchoredPosition = Vector2.zero;
                return;
            }

            float scale = Mathf.Min(1, height / BlockHeight);
            float below = BlockBelow * scale;
            float above = (BlockHeight - BlockBelow) * scale;
            // 덩어리의 기준점(슬롯 중심)이 영역 아래에서 떨어진 높이. below 이상 height - above 이하여야 넘치지 않는다.
            float center = Mathf.Clamp(BlockAnchor * height, below, height - above);
            _block.localScale = new Vector3(scale, scale, 1);
            _block.anchoredPosition = new Vector2(0, center - BlockAnchor * height);
        }

        private Button UnsentButton(Transform banner, string id, string caption, float right, Action click)
        {
            Image background = WorkbenchUI.Box(id, banner, WorkbenchUI.Card, new Vector2(1, .5f), new Vector2(1, .5f),
                new Vector2(right, 0), new Vector2(id == "Resend" ? 220 : 180, 96));
            Button button = WorkbenchUI.Button(background, click);
            WorkbenchUI.Fill("Caption", background.transform, _font, caption, 28, WorkbenchUI.Ink);
            return button;
        }

        public void SelectTab(ListTab tab)
        {
            Tab = tab;
            if (_data == null) return;
            // 목록만 바꾸는 것이라 못 보낸 결과의 안내는 그대로 둔다. 안내를 거두는 것은 홈을 새로 조회해 그릴 때뿐이다.
            string unsent = _unsent;
            Render(_data);
            if (unsent != null) ShowUnsent(unsent);
        }

        private void BuildSlots(RectTransform top, WorkbenchHomeData data)
        {
            int count = data.Slots.Count + (data.CanRegister ? 1 : 0);
            float total = count * SlotWidth + Math.Max(0, count - 1) * SlotGap;
            float x = -total / 2 + SlotWidth / 2;
            _body = Area("Body", top);
            // 화면 크기가 바뀌거나 처음 배치되어 영역의 높이가 정해지면 덩어리의 자리를 다시 잡는다.
            _body.gameObject.AddComponent<RectChangeNotifier>().Changed += FitBlock;
            _body.anchorMin = Vector2.zero;
            _body.anchorMax = Vector2.one;
            _body.offsetMin = Vector2.zero;
            _body.offsetMax = Vector2.zero;
            _block = Area("Slots", _body);
            WorkbenchUI.Place(_block, new Vector2(.5f, BlockAnchor), new Vector2(.5f, BlockBelow / BlockHeight), Vector2.zero,
                new Vector2(1080, BlockHeight));
            // 덩어리 안에서 슬롯 중심이 놓이는 높이. 덩어리의 pivot과 같아 영역의 BlockAnchor 지점에 슬롯 중심이 온다.
            Vector2 anchor = new Vector2(.5f, BlockBelow / BlockHeight);
            top = _block;

            foreach (SlotCardData slot in data.Slots)
            {
                Image card = WorkbenchUI.Box("Slot_" + slot.RelicId, top, ToneOf(slot.RevealLevel), anchor,
                    new Vector2(.5f, .5f), new Vector2(x, 0), new Vector2(SlotWidth, SlotHeight));
                int relicId = slot.RelicId;
                WorkbenchUI.Button(card, () => SlotSelected?.Invoke(relicId));
                WorkbenchUI.Fill("Title", card.transform, _font, slot.Title, 28, Color.white, TextAnchor.MiddleCenter, 18);
                WorkbenchUI.Label("Era", card.transform, _font, slot.EraName, 22, new Color(1, 1, 1, .75f),
                    new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -12), new Vector2(SlotWidth, 36));
                WorkbenchUI.Label("Next", card.transform, _font, "다음 · " + WorkbenchText.PhaseName(slot.NextPhase), 22,
                    new Color(1, 1, 1, .75f), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 12),
                    new Vector2(SlotWidth, 36));
                x += SlotWidth + SlotGap;
            }

            if (data.CanRegister)
            {
                Image register = WorkbenchUI.Box("Register", top, WorkbenchUI.Panel, anchor, new Vector2(.5f, .5f),
                    new Vector2(x, 0), new Vector2(SlotWidth * .82f, 150));
                WorkbenchUI.Button(register, () => RegisterClicked?.Invoke());
                WorkbenchUI.Fill("Caption", register.transform, _font, WorkbenchText.RegisterButton, 30, WorkbenchUI.Ink);
            }

            FitBlock();
            _status = WorkbenchUI.Label("Guide", top, _font, data.Guide, 32, WorkbenchUI.Ink,
                anchor, new Vector2(.5f, 1), new Vector2(0, -SlotHeight / 2 - GuideGap), new Vector2(980, GuideHeight));
        }

        private static RectTransform Area(string name, Transform parent)
        {
            RectTransform rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private void BuildList(RectTransform bottom, WorkbenchHomeData data)
        {
            float tabWidth = (1080 - SidePadding * 2 - 20) / 2;
            BuildTab(bottom, "Tab_Spirits", "정령", ListTab.Spirits, SidePadding, tabWidth);
            BuildTab(bottom, "Tab_Buildings", "건물", ListTab.Buildings, SidePadding + tabWidth + 20, tabWidth);

            if (Tab == ListTab.Buildings)
            {
                Scroll = null;
                WorkbenchUI.Label("ComingSoon", bottom, _font, WorkbenchText.BuildingsComingSoon, 30, WorkbenchUI.Muted,
                    new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -40), new Vector2(900, 80));
                return;
            }

            RectTransform content = MakeScroll(bottom, top: 130);
            if (data.Spirits.Count == 0)
            {
                WorkbenchUI.Label("Empty", content, _font, "정화를 모두 마친 정령이 여기에 모여요.", 28, WorkbenchUI.Muted,
                    new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -60), new Vector2(900, 80));
                return;
            }

            float width = 1080 - SidePadding * 2;
            float cardWidth = (width - CardGap * (Columns - 1)) / Columns;
            for (int i = 0; i < data.Spirits.Count; i++)
            {
                SpiritCardData spirit = data.Spirits[i];
                int row = i / Columns;
                int column = i % Columns;
                Image card = WorkbenchUI.Box("Spirit_" + spirit.RelicId, content, WorkbenchUI.Card, new Vector2(0, 1),
                    new Vector2(0, 1), new Vector2(column * (cardWidth + CardGap), -row * (CardHeight + CardGap)),
                    new Vector2(cardWidth, CardHeight));
                int relicId = spirit.RelicId;
                WorkbenchUI.Button(card, () => SpiritSelected?.Invoke(relicId));

                Image chip = WorkbenchUI.Box("Clarity", card.transform, ClarityTone(spirit.Clarity), new Vector2(0, 1),
                    new Vector2(0, 1), new Vector2(14, -14), new Vector2(104, 42));
                WorkbenchUI.Fill("Label", chip.transform, _font, spirit.ClarityName, 22, WorkbenchUI.Ink, TextAnchor.MiddleCenter, 2);

                WorkbenchUI.Label("Names", card.transform, _font, spirit.SpiritName + "\n" + spirit.RelicName, 28,
                    WorkbenchUI.Ink, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 24),
                    new Vector2(cardWidth - 16, 110));
            }

            int rows = (data.Spirits.Count + Columns - 1) / Columns;
            content.sizeDelta = new Vector2(0, rows * CardHeight + (rows - 1) * CardGap + 40);
        }

        private void BuildTab(RectTransform bottom, string name, string caption, ListTab tab, float x, float width)
        {
            bool selected = Tab == tab;
            Image background = WorkbenchUI.Box(name, bottom, selected ? WorkbenchUI.Ink : WorkbenchUI.Card,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -26), new Vector2(width, 82));
            WorkbenchUI.Button(background, () => SelectTab(tab));
            WorkbenchUI.Fill("Caption", background.transform, _font, caption, 30, selected ? Color.white : WorkbenchUI.Ink);
        }

        /// <summary>세로 스크롤. 가로 드래그는 CollectionScrollRect가 공통 탭 전환에 넘긴다.</summary>
        private RectTransform MakeScroll(RectTransform parent, float top)
        {
            RectTransform viewport = UIFactory.Rect("Spirit Scroll", parent, Vector2.zero, Vector2.one,
                new Vector2(SidePadding, 0), new Vector2(-SidePadding, -top));
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            Scroll = viewport.gameObject.AddComponent<CollectionScrollRect>();
            Scroll.horizontal = false;
            Scroll.vertical = true;
            Scroll.movementType = ScrollRect.MovementType.Clamped;
            Scroll.scrollSensitivity = 35;
            Scroll.decelerationRate = .08f;

            RectTransform content = UIFactory.Rect("Content", viewport, new Vector2(0, 1), Vector2.one);
            content.pivot = new Vector2(.5f, 1);
            content.sizeDelta = new Vector2(0, 400);
            Scroll.viewport = viewport;
            Scroll.content = content;
            return content;
        }

        private static Color ToneOf(RevealLevel level) => level switch
        {
            RevealLevel.Form => WorkbenchUI.FormTone,
            RevealLevel.Named => WorkbenchUI.NamedTone,
            _ => WorkbenchUI.Silhouette
        };

        private static Color ClarityTone(Clarity clarity) => clarity switch
        {
            Clarity.Faded => WorkbenchUI.Faded,
            Clarity.Resealed => WorkbenchUI.Resealed,
            _ => WorkbenchUI.Clear
        };
    }
}
