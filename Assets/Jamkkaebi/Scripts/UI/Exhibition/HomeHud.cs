using System;
using Jamkkaebi.Scripts.UI.Shell;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈 왼쪽 아래의 세 아이콘(도깨비 배치·유물/건물 배치·스크린샷 모드). 하우징이 화면을 만들 때 붙인다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>도깨비 배치는 <see cref="SpiritArrangeRequested"/>를 알리고, 배치 모드(<see cref="ArrangeMode"/>)가 도깨비 서랍으로 켜진다.
    /// 듣는 쪽이 없으면 예전처럼 목록을 도깨비 탭으로 연다.</item>
    /// <item>유물·건물 배치는 <see cref="ArrangeRequested"/>를 알리고, 배치 모드(<see cref="ArrangeMode"/>)가 켜진다.
    /// 듣는 쪽이 없으면 예전처럼 목록을 건물 탭으로 연다.</item>
    /// <item>스크린샷 모드는 누르면 <see cref="ScreenshotRequested"/>를 알리고, 촬영 모드(<see cref="ScreenshotMode"/>)가 켜진다.</item>
    /// <item>내 홈에서만 보이고(배치를 고칠 수 있는 정책), 등장 연출 중·도깨비 상세·건물 상세·가챠 창·배치 목록·끌기·편집 중에는 숨긴다.
    /// 보물상자 아이콘과 같은 규칙이다.</item>
    /// </list>
    /// </remarks>
    public sealed class HomeHud : MonoBehaviour
    {
        private ExhibitionHousing _housing;
        private ExhibitionIntro _intro;
        private HomeHudView _view;
        private float _laidOutUnit = -1;
        private float _laidOutTop;
        private float _laidOutBottom;
        private MirrorSceneRoot _root;

        public HomeHudView View => _view;

        /// <summary>스크린샷 모드 아이콘을 눌렀다. 촬영 모드(<see cref="ScreenshotMode"/>)가 듣는다.</summary>
        public event Action ScreenshotRequested;

        /// <summary>유물·건물 배치 아이콘을 눌렀다. 배치 모드(<see cref="ArrangeMode"/>)가 듣는다.</summary>
        public event Action ArrangeRequested;

        /// <summary>도깨비 배치 아이콘을 눌렀다. 배치 모드(<see cref="ArrangeMode.EnterSpirits"/>)가 듣는다.</summary>
        public event Action SpiritArrangeRequested;

        /// <summary>하우징이 화면을 만들 때 한 번 부른다.</summary>
        /// <exception cref="ArgumentNullException">housing이나 canvas가 null인 경우.</exception>
        public void Configure(ExhibitionHousing housing, RectTransform canvas, HomeHudArt art)
        {
            if (!housing) throw new ArgumentNullException(nameof(housing));
            if (!canvas) throw new ArgumentNullException(nameof(canvas));
            if (_view != null) return;
            _housing = housing;
            _intro = housing.GetComponent<ExhibitionIntro>();
            _root = housing.GetComponent<MirrorSceneRoot>();
            _view = new HomeHudView(canvas, art);
            _view.DokkaebiClicked += OpenSpirits;
            _view.BuildingClicked += OpenBuildings;
            _view.ScreenshotClicked += RequestScreenshot;
            Refresh();
        }

        /// <summary>아이콘을 보일 수 있는지. 보물상자 아이콘과 같은 조건이다.</summary>
        public bool CanShow()
        {
            if (_view == null || !isActiveAndEnabled || !_housing) return false;
            var policy = _housing.BehaviorPolicy;
            if (policy && !policy.AllowLayoutEditing) return false;
            if (_intro && !_intro.IsComplete) return false;
            return !_housing.InteractionLocked && !_housing.IsPicking && !_housing.IsDraggingSpirit && !_housing.IsEditingCell;
        }

        private void OpenSpirits()
        {
            if (SpiritArrangeRequested != null) SpiritArrangeRequested.Invoke();
            else _housing.OpenPlacementPicker(ExhibitionHousing.SpiritTab);
        }

        private void OpenBuildings()
        {
            if (ArrangeRequested != null) ArrangeRequested.Invoke();
            else _housing.OpenPlacementPicker(ExhibitionHousing.BuildingTab);
        }

        private void RequestScreenshot() => ScreenshotRequested?.Invoke();

        private void LateUpdate() => Refresh();

        /// <summary>캔버스 크기나 셸의 바 자리(노치·홈 표시줄)가 바뀌었으면 자리를 다시 잡고, 보일지를 정한다.</summary>
        private void Refresh()
        {
            if (_view == null) return;
            float unit = _view.Unit;
            // 탭 줄이 숨으면(아래 비율 0) 아이콘도 숨으므로, 그때는 마지막 자리를 그대로 둔다.
            float top = _root ? _view.ShiftFor(_root.TopInset, HomeHudView.DesignHeaderHeight) : 0;
            float bottom = _root && _root.BottomInset > 0 ? _view.ShiftFor(_root.BottomInset, HomeHudView.DesignToolbarHeight) : _laidOutBottom;
            if (!Mathf.Approximately(unit, _laidOutUnit) || !Mathf.Approximately(top, _laidOutTop) || !Mathf.Approximately(bottom, _laidOutBottom))
            {
                _laidOutUnit = unit;
                _laidOutTop = top;
                _laidOutBottom = bottom;
                _view.Relayout(top, bottom);
            }
            _view.SetVisible(CanShow());
        }

        private void OnDestroy()
        {
            if (_view == null) return;
            _view.DokkaebiClicked -= OpenSpirits;
            _view.BuildingClicked -= OpenBuildings;
            _view.ScreenshotClicked -= RequestScreenshot;
        }
    }
}
