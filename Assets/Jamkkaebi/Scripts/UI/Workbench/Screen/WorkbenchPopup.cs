using System;
using Jamkkaebi.Scripts.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 작업대의 범용 팝업. 화면 전체를 어둡게 가리고, 가운데에 틀(흰 테·#706969 테·밝은 바탕)을 띄운다.
    /// 틀 위쪽에는 테두리와 같은 색의 제목 띠가 있고, 띠 가운데에 제목, 오른쪽에 닫기(X)가 있다.
    /// </summary>
    /// <remarks>
    /// 내용은 <see cref="Panel"/>에 틀 왼쪽 위를 원점으로 하는 좌표(시안 px, 아래로 +)로 놓는다. 제목 띠 아래(<see cref="HeaderHeight"/>)부터 쓴다.
    /// X를 누르면 만든 쪽이 준 닫기 동작을 부른다. 어두운 바깥도 닫기로 쓸지는 만든 쪽이 고른다(<c>closeOnDim</c>).
    /// 바깥을 닫기로 쓰지 않아도 어두운 바탕은 누르기를 막아 뒤의 화면이 눌리지 않는다. 지우기는 만든 쪽이 <see cref="Destroy"/>로 한다.
    /// 틀 안을 누르면 바깥 누르기로 새지 않도록 틀과 어두운 바탕을 형제로 둔다(부모로 두면 누르기가 부모의 버튼까지 올라간다).
    /// </remarks>
    public sealed class WorkbenchPopup
    {
        /// <summary>틀 너비. 시안(1080)의 양옆에 48씩 남긴다.</summary>
        public const float Width = 984;

        /// <summary>제목 띠 높이(틀 위 끝부터).</summary>
        public const float HeaderHeight = 150;

        private const float DimAlpha = .7f;
        private const float TitleSize = 62.5f;
        // 글자(외곽선 포함)의 위아래 가운데가 어두운 띠(틀의 어두운 테 위 끝 7 ~ 띠 아래 150)의 가운데 78.5에 오는 기준선.
        private const float TitleBaseline = 107.5f;
        // 닫기: X 그림(72×72)을 띠 오른쪽에 두고, 누르는 자리는 사방 26씩 넓힌다.
        private const float CloseLeft = 872;
        private const float CloseTop = 39;
        private const float CloseSize = 72;
        private const float CloseHitMargin = 26;

        private static readonly Color FrameFallback = new Color32(244, 243, 243, 255); // #f4f3f3
        private static readonly Color HeaderFallback = new Color32(112, 105, 105, 255); // #706969

        /// <summary>어두운 바탕과 틀을 담은 층. 부모 전체를 덮는다.</summary>
        public RectTransform Root { get; }

        /// <summary>틀. 내용은 여기에 놓는다.</summary>
        public RectTransform Panel { get; }

        public Button CloseButton { get; }

        /// <summary>어두운 바깥. closeOnDim이면 누르면 닫기와 같고, 아니면 누르기만 막고 아무 일도 하지 않는다.</summary>
        public Button DimButton { get; }

        private WorkbenchPopup(RectTransform root, RectTransform panel, Button close, Button dim)
        {
            Root = root;
            Panel = panel;
            CloseButton = close;
            DimButton = dim;
        }

        /// <summary>부모 맨 위에 팝업을 띄운다. 틀은 부모의 가운데에 놓인다.</summary>
        /// <param name="parent">팝업이 덮을 곳(캔버스 전체).</param>
        /// <param name="art">틀·띠·X 그림과 제목 글꼴. 없으면 단색 상자와 TMP 기본 글꼴로 그린다(EditMode 테스트).</param>
        /// <param name="name">층 오브젝트 이름.</param>
        /// <param name="title">제목 띠에 쓸 글자.</param>
        /// <param name="height">틀 높이(제목 띠 포함).</param>
        /// <param name="close">X를 눌렀을 때(closeOnDim이면 바깥을 눌렀을 때도) 부를 동작.</param>
        /// <param name="closeOnDim">어두운 바깥을 눌러도 닫을지. false면 X로만 닫힌다.</param>
        public static WorkbenchPopup Open(RectTransform parent, WorkbenchHomeArt art, string name, string title, float height,
            Action close, bool closeOnDim = true)
        {
            if (!parent) throw new ArgumentNullException(nameof(parent));
            if (close == null) throw new ArgumentNullException(nameof(close));

            RectTransform root = UIFactory.Rect(name, parent, Vector2.zero, Vector2.one);
            root.SetAsLastSibling();

            Image dim = UIFactory.Image("Dim", root, new Color(0, 0, 0, DimAlpha), Vector2.zero, Vector2.one);
            // 바깥으로 닫지 않는 팝업도 바탕이 누르기를 받아 뒤의 화면으로 새지 않게 한다.
            Button dimButton = WorkbenchUI.Button(dim, closeOnDim ? close : () => { });
            dimButton.transition = Selectable.Transition.None;
            dimButton.navigation = new Navigation { mode = Navigation.Mode.None };

            // 틀: 부모 가운데. 틀 그림이 누르기를 받아 바깥 누르기로 새지 않게 한다.
            Image frame = UIFactory.Image("Frame", root, art && art.popupFrame ? Color.white : FrameFallback,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            frame.sprite = art ? art.popupFrame : null;
            if (frame.sprite) frame.type = Image.Type.Sliced;
            frame.raycastTarget = true;
            RectTransform panel = frame.rectTransform;
            panel.pivot = new Vector2(.5f, .5f);
            panel.anchoredPosition = Vector2.zero;
            panel.sizeDelta = new Vector2(Width, height);

            Image header = WorkbenchHomeView.Fill("Header", panel, art ? art.popupHeader : null, HeaderFallback, 0, 0, Width,
                HeaderHeight);
            if (header.sprite) header.type = Image.Type.Sliced;
            header.raycastTarget = false;

            TMP_FontAsset font = art ? (art.successTitleFont ? art.successTitleFont : art.titleFont) : null;
            TMP_Text label = WorkbenchDetailView.DesignText("Title", panel, font, title, TitleSize, Color.white, Width / 2,
                TitleBaseline, Width - 2 * (Width - CloseLeft));
            if (art && art.successTitleOutline) label.fontSharedMaterial = art.successTitleOutline;

            // 닫기: 투명한 넓은 자리가 누르기를 받고, X 그림은 그 가운데에 있다.
            Image hit = WorkbenchHomeView.Fill("Close", panel, null, Color.clear, CloseLeft - CloseHitMargin,
                CloseTop - CloseHitMargin, CloseSize + CloseHitMargin * 2, CloseSize + CloseHitMargin * 2);
            Image x = WorkbenchHomeView.Fill("X", hit.rectTransform, art ? art.popupClose : null, Color.white, CloseHitMargin,
                CloseHitMargin, CloseSize, CloseSize);
            x.raycastTarget = false;
            Button closeButton = WorkbenchUI.Button(hit, close);
            closeButton.targetGraphic = x;
            closeButton.navigation = new Navigation { mode = Navigation.Mode.None };

            return new WorkbenchPopup(root, panel, closeButton, dimButton);
        }

        /// <summary>팝업을 지운다. 여러 번 불러도 된다.</summary>
        public void Destroy()
        {
            if (!Root) return;
            Root.gameObject.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(Root.gameObject);
            else UnityEngine.Object.DestroyImmediate(Root.gameObject);
        }
    }
}
