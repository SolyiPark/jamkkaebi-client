using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 탭 카메라의 렌더 텍스처에 그리는 캔버스를 셸의 바와 같은 배율(<see cref="DesignUI.FitScale"/>)로 그린다.
    /// 바를 겹치지 않는 탭(도감·친구)처럼 표시 영역이 화면보다 짧아도, 캔버스 1단위가 화면에서 셸 캔버스 1단위와 같은 크기가 된다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>표시 영역은 화면 너비 전체이고 렌더 텍스처는 그 비율을 지킨다. 그래서 렌더 텍스처 1px은 화면의 (화면 너비 ÷ 텍스처 너비)px이고,
    /// 캔버스 배율은 맞춤 배율 × 텍스처 너비 ÷ 화면 너비다.</item>
    /// <item>렌더 텍스처가 없으면(콘텐츠 씬만 단독으로 연 경우) 맞춤 배율을 그대로 쓴다.</item>
    /// <item>20:9(1080×2400)에서는 배율 1이라 예전(1080 너비 맞춤)과 같고, 넓은 화면에서는 캔버스가 1080보다 넓어진다.</item>
    /// </list>
    /// </remarks>
    [RequireComponent(typeof(CanvasScaler))]
    [DisallowMultipleComponent]
    public sealed class ShellScaledCanvas : MonoBehaviour
    {
        private CanvasScaler _scaler;
        private Canvas _canvas;

        /// <summary>캔버스 배율을 이 규칙으로 바꾸고 바로 한 번 맞춘다.</summary>
        public static ShellScaledCanvas Attach(Canvas canvas)
        {
            ShellScaledCanvas fit = canvas.gameObject.AddComponent<ShellScaledCanvas>();
            fit.Apply();
            return fit;
        }

        /// <summary>렌더 텍스처 너비와 화면 크기로 정한 배율. 계산 규칙만 따로 시험할 수 있게 공개한다.</summary>
        public static float ScaleFor(int screenWidth, int screenHeight, int textureWidth) =>
            DesignUI.FitScale(screenWidth, screenHeight) * (textureWidth > 0 ? (float)textureWidth / screenWidth : 1);

        private void LateUpdate() => Apply();

        /// <summary>지금 화면과 렌더 텍스처 크기로 배율을 다시 맞춘다.</summary>
        public void Apply()
        {
            if (!_scaler) _scaler = GetComponent<CanvasScaler>();
            if (!_canvas) _canvas = GetComponent<Canvas>();
            if (!_scaler || Screen.width <= 0 || Screen.height <= 0) return;
            RenderTexture texture = _canvas && _canvas.worldCamera ? _canvas.worldCamera.targetTexture : null;
            float scale = ScaleFor(Screen.width, Screen.height, texture ? texture.width : 0);
            if (_scaler.uiScaleMode != CanvasScaler.ScaleMode.ConstantPixelSize)
                _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            if (!Mathf.Approximately(_scaler.scaleFactor, scale)) _scaler.scaleFactor = scale;
        }
    }
}
