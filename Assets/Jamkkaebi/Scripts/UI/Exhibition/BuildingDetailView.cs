using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 건물 상세 화면의 표시. 위쪽에는 닫기 버튼과 이름만 띄워 확대한 건물이 그대로 보이게 하고,
    /// 아래쪽 판에 시대·획득일·이야기·함께 지내는 도깨비·배치와 회전 버튼을 그린다. 무엇을 그릴지는 <see cref="BuildingDetailData"/>가 정한다.
    /// </summary>
    /// <remarks>
    /// 도깨비 상세·가챠 창과 같은 홈의 카메라 캔버스에 실행 중에 만든다. 씬 파일은 바꾸지 않는다.
    /// 세로 위치는 화면 위에서부터의 비율로 잡는다: 머리띠 0~8%, 건물 8~42%, 판 44~98%.
    /// 판 밖의 빈 곳을 누르면 뒤의 전시관으로 넘어가고, 그 탭을 무시하는 것은 하우징의 잠금이 맡는다.
    /// 도깨비와 유물의 그림은 도감의 것을 그대로 줄여 쓴다. 얼굴만 자른 그림은 아직 없다.
    /// </remarks>
    public sealed class BuildingDetailView
    {
        /// <summary>판이 시작하는 높이. 화면 위에서부터의 비율이다. 건물은 이 위에 선다.</summary>
        public const float PanelTop = .44f;

        private static readonly Color PanelColor = new Color(1, 1, .96f, .97f);
        private static readonly Color RowColor = new Color(.93f, .92f, .86f);
        private static readonly Color Ink = new Color(.13f, .15f, .14f);
        private static readonly Color SubInk = new Color(.4f, .42f, .4f);
        private static readonly Color ButtonColor = new Color(.25f, .35f, .26f, .96f);
        private static readonly Color CloseColor = new Color(.2f, .22f, .2f, .9f);
        private static readonly Color HaloColor = new Color(1, 1, 1, .85f);

        private readonly RectTransform _canvas;
        private readonly Font _font;
        private readonly RectTransform _root;
        private readonly CanvasGroup _group;
        private readonly RectTransform _header;
        private readonly RectTransform _panel;
        private readonly RectTransform _residents;
        private readonly GameObject _residentsHeading;
        private readonly List<GameObject> _rows = new List<GameObject>();
        private readonly List<Text> _spiritNames = new List<Text>();
        private readonly List<Text> _relicNames = new List<Text>();

        public bool IsVisible => _root && _root.gameObject.activeSelf;
        public Text NameLabel { get; }
        public Text EraLabel { get; }
        public Text AcquiredLabel { get; }
        public Text StoryLabel { get; }
        public Button CloseButton { get; }
        /// <summary>배치 버튼. 누르면 화면을 닫고 그 건물을 집어 옮길 자리를 고르게 한다.</summary>
        public Button MoveButton { get; }
        /// <summary>회전 버튼. 건물을 좌우로 뒤집는다.</summary>
        public Button FlipButton { get; }

        /// <summary>지금 그려진 "함께 지내는 도깨비" 줄 수.</summary>
        public int ResidentCount => _rows.Count;

        public event Action CloseClicked;
        public event Action MoveClicked;
        public event Action FlipClicked;

        /// <exception cref="ArgumentNullException">canvas가 null인 경우.</exception>
        public BuildingDetailView(RectTransform canvas, Font font)
        {
            _canvas = canvas ? canvas : throw new ArgumentNullException(nameof(canvas));
            _font = font;
            _root = UIFactory.Rect("Building Detail", canvas, Vector2.zero, Vector2.one);
            _group = _root.gameObject.AddComponent<CanvasGroup>();

            // 머리띠: 띠 배경 없이 닫기 버튼과 이름만 띄운다.
            _header = UIFactory.Rect("Header", _root, new Vector2(0, .92f), Vector2.one);
            CloseButton = AddButton(_header, "Close", "×", 34, new Vector2(.03f, .12f), new Vector2(.17f, .88f), CloseColor,
                () => CloseClicked?.Invoke());
            NameLabel = UIFactory.Label("Name", _header, font, "", 30, Ink, new Vector2(.19f, 0), new Vector2(.97f, 1),
                alignment: TextAnchor.MiddleLeft);
            NameLabel.fontStyle = FontStyle.Bold;
            NameLabel.supportRichText = false;
            NameLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            var outline = NameLabel.gameObject.AddComponent<Outline>();
            outline.effectColor = HaloColor;
            outline.effectDistance = new Vector2(1, -1);

            var panel = UIFactory.Image("Panel", _root, PanelColor, new Vector2(.04f, .02f), new Vector2(.96f, 1 - PanelTop));
            panel.raycastTarget = true;
            _panel = panel.rectTransform;

            EraLabel = UIFactory.Label("Era", _panel, font, "", 22, Ink, new Vector2(.05f, .9f), new Vector2(.6f, .98f),
                alignment: TextAnchor.MiddleLeft);
            EraLabel.fontStyle = FontStyle.Bold;
            EraLabel.resizeTextForBestFit = true; EraLabel.resizeTextMinSize = 14; EraLabel.resizeTextMaxSize = 22;
            AcquiredLabel = UIFactory.Label("Acquired", _panel, font, "", 18, SubInk, new Vector2(.6f, .9f), new Vector2(.95f, .98f),
                alignment: TextAnchor.MiddleRight);
            StoryLabel = UIFactory.Label("Story", _panel, font, "", 20, Ink, new Vector2(.05f, .64f), new Vector2(.95f, .89f),
                alignment: TextAnchor.UpperLeft);
            // 서버가 준 글이다. 꺾쇠가 들어 있어도 서식으로 해석하지 않는다. 길면 글자를 줄여 넣는다.
            StoryLabel.supportRichText = false;
            StoryLabel.resizeTextForBestFit = true; StoryLabel.resizeTextMinSize = 13; StoryLabel.resizeTextMaxSize = 20;

            var heading = UIFactory.Label("Residents Heading", _panel, font, "함께 지내는 도깨비", 18, SubInk,
                new Vector2(.05f, .56f), new Vector2(.95f, .63f), alignment: TextAnchor.MiddleLeft);
            _residentsHeading = heading.gameObject;
            _residents = UIFactory.Rect("Residents", _panel, new Vector2(.05f, .17f), new Vector2(.95f, .55f));

            MoveButton = AddButton(_panel, "Move", "배치", 24, new Vector2(.05f, .03f), new Vector2(.485f, .14f), ButtonColor,
                () => MoveClicked?.Invoke());
            FlipButton = AddButton(_panel, "Flip", "회전", 24, new Vector2(.515f, .03f), new Vector2(.95f, .14f), ButtonColor,
                () => FlipClicked?.Invoke());

            _root.gameObject.SetActive(false);
        }

        /// <summary>값을 그리고 화면을 띄운다. 이미 떠 있으면 내용만 바꾼다.</summary>
        /// <exception cref="ArgumentNullException">data가 null인 경우.</exception>
        public void Render(BuildingDetailData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (!_root) return;
            NameLabel.text = data.Name;
            EraLabel.text = data.EraLine;
            AcquiredLabel.text = data.AcquiredLine;
            StoryLabel.text = data.Story;
            MoveButton.gameObject.SetActive(data.CanEdit);
            FlipButton.gameObject.SetActive(data.CanEdit);
            RenderResidents(data.Residents);
            if (IsVisible) return;
            _root.SetAsLastSibling();
            // 캔버스의 지금 레이어를 따른다. 셸이 탭 레이어를 이 화면을 만든 뒤에 정할 수 있다.
            MirrorSceneRoot.SetLayer(_root, _canvas.gameObject.layer);
            _root.gameObject.SetActive(true);
        }

        private void RenderResidents(IReadOnlyList<BuildingResident> residents)
        {
            foreach (GameObject row in _rows) Discard(row);
            _rows.Clear(); _spiritNames.Clear(); _relicNames.Clear();
            _residentsHeading.SetActive(residents.Count > 0);
            // 줄 높이는 세 줄을 기준으로 잡고, 더 많으면 나눠 줄인다.
            float step = 1f / Mathf.Max(3, residents.Count);
            for (int i = 0; i < residents.Count; i++)
            {
                BuildingResident resident = residents[i];
                float top = 1 - i * step;
                var row = UIFactory.Image("Resident " + i, _residents, RowColor, new Vector2(0, top - step * .92f), new Vector2(1, top));
                Picture("Face", row.rectTransform, resident.Face, resident.Accent, new Vector2(.02f, .08f), new Vector2(.2f, .92f));
                var spirit = UIFactory.Label("Spirit", row.transform, _font, resident.SpiritName, 20, Ink,
                    new Vector2(.23f, .5f), new Vector2(.8f, .96f), alignment: TextAnchor.MiddleLeft);
                spirit.fontStyle = FontStyle.Bold;
                // 줄의 절반 높이가 글자 한 줄보다 조금 낮다. 잘라 내면 이름이 통째로 사라지므로 넘치게 둔다.
                spirit.verticalOverflow = VerticalWrapMode.Overflow;
                spirit.horizontalOverflow = HorizontalWrapMode.Overflow;
                // 주인이 지은 이름이다. 꺾쇠가 들어 있어도 서식으로 해석하지 않는다.
                spirit.supportRichText = false;
                var relic = UIFactory.Label("Relic", row.transform, _font, resident.RelicName, 17, SubInk,
                    new Vector2(.23f, .06f), new Vector2(.8f, .5f), alignment: TextAnchor.MiddleLeft);
                relic.verticalOverflow = VerticalWrapMode.Overflow;
                relic.horizontalOverflow = HorizontalWrapMode.Overflow;
                Picture("Relic Image", row.rectTransform, resident.RelicImage, resident.Accent, new Vector2(.82f, .1f), new Vector2(.98f, .9f));
                _rows.Add(row.gameObject); _spiritNames.Add(spirit); _relicNames.Add(relic);
            }
            // 화면이 이미 떠 있을 때 새로 만든 줄도 캔버스의 레이어를 따르게 한다.
            if (IsVisible) MirrorSceneRoot.SetLayer(_residents, _canvas.gameObject.layer);
        }

        /// <summary>그림을 비율을 지켜 넣는다. 그림이 없으면 강조색 판으로 대신한다.</summary>
        private static void Picture(string name, RectTransform parent, Sprite sprite, Color accent, Vector2 min, Vector2 max)
        {
            var image = UIFactory.Image(name, parent, sprite ? Color.white : new Color(accent.r, accent.g, accent.b, 1), min, max);
            image.sprite = sprite;
            image.preserveAspect = true;
        }

        /// <summary>줄의 도깨비 이름. 검증에서 무엇이 그려졌는지 볼 때 쓴다.</summary>
        public string ResidentSpiritName(int index) => _spiritNames[index].text;

        /// <summary>줄의 유물 이름.</summary>
        public string ResidentRelicName(int index) => _relicNames[index].text;

        /// <summary>등장 정도를 적용한다. 0이면 머리띠는 위로, 판은 아래로 밀려 투명하고 1이면 제자리에 다 보인다.</summary>
        public void SetReveal(float progress)
        {
            float t = Mathf.Clamp01(progress);
            _group.alpha = t;
            _header.anchoredPosition = new Vector2(0, (1 - t) * 40);
            _panel.anchoredPosition = new Vector2(0, -(1 - t) * 60);
        }

        public void Hide()
        {
            if (_root) _root.gameObject.SetActive(false);
        }

        /// <summary>화면 오브젝트를 없앤다.</summary>
        public void Destroy()
        {
            if (_root) Discard(_root.gameObject);
        }

        // 에디터 테스트에서는 Destroy를 쓸 수 없다.
        private static void Discard(GameObject obj)
        {
            if (!obj) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        private Button AddButton(RectTransform parent, string name, string label, int size, Vector2 min, Vector2 max,
            Color color, Action clicked)
        {
            var image = UIFactory.Image(name, parent, color, min, max);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => clicked());
            UIFactory.Label("Label", image.rectTransform, _font, label, size, Color.white, Vector2.zero, Vector2.one);
            return button;
        }
    }
}
