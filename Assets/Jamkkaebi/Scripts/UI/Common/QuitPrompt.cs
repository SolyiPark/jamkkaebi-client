using Jamkkaebi.Scripts.UI.Common.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 뒤로 가기를 누르면 "게임을 종료할까요?"를 묻는 공용 팝업(<see cref="CommonPopup"/>의 문장형 확인 창).
    /// 앱에 하나만 두고(<see cref="Ensure"/>) 씬이 바뀌어도 남는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>뒤로 가기를 먼저 쓰는 화면이 있으면 그 화면이 가져간다(<see cref="BackKey"/>). 이 창은 LateUpdate에서 남은 누르기만 받는다.</item>
    /// <item>창이 열려 있을 때 다시 누르면 닫는다. '취소'와 바깥 누르기도 닫는다. '종료'를 누르면 앱을 끝낸다.
    /// '취소'가 X와 같은 일을 해서 X는 두지 않는다.</item>
    /// <item>자기 Overlay 캔버스를 맨 위(<see cref="SortingOrder"/>)에 둔다. 미니게임처럼 셸 캔버스를 끈 화면에서도 보이고, 뒤의 화면 누르기를 막는다.</item>
    /// </list>
    /// </remarks>
    public sealed class QuitPrompt : MonoBehaviour
    {
        /// <summary>창 캔버스의 정렬 순서. 로딩 화면·타이틀(2000)·탭 화면보다 위다.</summary>
        public const int SortingOrder = 30000;
        public const string Title = "게임 종료";
        public const string Message = "게임을 종료할까요?";
        public const string CancelCaption = "취소";
        public const string QuitCaption = "종료";
        public const string PopupName = "Quit Popup";
        /// <summary>
        /// 본문을 공용 문장형 자리(<see cref="CommonPopup.MessageTop"/>)보다 내리는 거리. 한 줄 본문이 제목 띠 쪽에 붙어 보여
        /// 버튼과의 사이 가운데 쪽으로 옮긴다. 버튼 자리와 창 높이는 그대로다.
        /// </summary>
        public const float MessageDrop = 20;

        /// <summary>앱의 종료 묻기 창. Play 중 <see cref="Ensure"/>가 만든 것이다.</summary>
        public static QuitPrompt Current { get; private set; }

        private CommonPopupArt _art;
        private RectTransform _root;
        private CommonPopup _popup;

        /// <summary>창이 열려 있는지.</summary>
        public bool IsOpen => _popup != null;

        /// <summary>
        /// 앱의 종료 묻기 창을 준비한다. 처음 부를 때 만들어 씬이 바뀌어도 남게 하고, 그 뒤로는 있는 것을 준다.
        /// 그림 없이 먼저 만들었으면 나중에 받은 그림을 채운다. Play 중이 아니면(EditMode 테스트) 만들지 않고 null을 준다.
        /// </summary>
        /// <param name="art">공용 팝업 그림(Configuration/CommonPopupArt). 없으면 단색 상자와 TMP 기본 글꼴로 그린다.</param>
        public static QuitPrompt Ensure(CommonPopupArt art)
        {
            if (!Application.isPlaying) return null;
            if (!Current)
            {
                Current = Create(art);
                DontDestroyOnLoad(Current.gameObject);
            }
            else if (art && !Current._art) Current._art = art;
            return Current;
        }

        /// <summary>창을 담을 Overlay 캔버스와 창을 만든다. <see cref="Current"/>로 등록하지 않는다(테스트가 쓴다).</summary>
        public static QuitPrompt Create(CommonPopupArt art)
        {
            var canvasObject = new GameObject("Quit Prompt", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            DesignUI.FitDesign(canvasObject.GetComponent<CanvasScaler>());
            var prompt = canvasObject.AddComponent<QuitPrompt>();
            prompt._art = art;
            prompt._root = (RectTransform)canvasObject.transform;
            return prompt;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        // 다른 화면이 Update에서 뒤로 가기를 먼저 가져갈 수 있게 LateUpdate에서 받는다.
        private void LateUpdate()
        {
            if (BackKey.TryConsume()) Toggle();
        }

        /// <summary>닫혀 있으면 열고, 열려 있으면 닫는다. 뒤로 가기가 부른다.</summary>
        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        /// <summary>창을 연다. 이미 열려 있으면 그대로 둔다.</summary>
        public void Open()
        {
            if (IsOpen) return;
            _popup = CommonPopup.Open(_root, _art, PopupName, Title, CommonPopup.MessageHeight, Close);
            _popup.CloseButton.gameObject.SetActive(false);
            RectTransform panel = _popup.Panel;
            TMP_Text body = CommonPopup.AddMessage(panel, _art, Message);
            // 한 줄 질문이라 공용 본문(40)보다 키워 '취소'·'종료'와 같은 크기로 쓴다. 버튼 자리는 키운 글로 잰다.
            body.fontSize = CommonPopup.ButtonTextSize;
            float top = CommonPopup.ButtonTopBelow(body);
            _popup.SetHeight(CommonPopup.HeightForButtonTop(top));
            // 버튼 자리를 구한 뒤에 본문만 내린다. 글 상자는 같은 만큼 줄여 버튼 위 끝을 넘지 않게 한다.
            RectTransform message = body.rectTransform;
            message.anchoredPosition += new Vector2(0, -MessageDrop);
            message.sizeDelta -= new Vector2(0, MessageDrop);
            // 그만두는 버튼이 왼쪽, 하겠다는 버튼이 오른쪽이다(공용 팝업의 다른 확인 창과 같은 순서).
            float left = CommonPopup.ButtonRowLeft(2);
            // 그만두는 버튼은 다른 취소 버튼처럼 뒤로 가기 소리를 낸다.
            ButtonSound.Attach(CommonPopup.AddButton(panel, _art, "Cancel", CancelCaption, CommonPopup.HintInk, left, top, Close),
                SoundEffect.UiBack);
            CommonPopup.AddButton(panel, _art, "Quit", QuitCaption, CommonPopup.ConfirmInk,
                left + CommonPopup.ButtonWidth + CommonPopup.ButtonGap, top, Quit);
        }

        /// <summary>창을 닫는다. 열려 있지 않으면 아무 일도 하지 않는다.</summary>
        public void Close()
        {
            if (_popup == null) return;
            // 파괴는 프레임 끝에 일어난다. 그때까지 같은 이름의 새 창과 섞이지 않게 한다.
            if (_popup.Root) _popup.Root.name = "Removed " + PopupName;
            _popup.Destroy();
            _popup = null;
        }

        private void Quit()
        {
            Close();
            Application.Quit();
        }
    }
}
