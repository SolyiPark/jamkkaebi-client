using System;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Common.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    // Keep all scene content under this root. A pause deactivates this root only;
    // Time.timeScale and the other scenes are deliberately unaffected.
    public class MirrorSceneRoot : MonoBehaviour, ISceneMusicHost
    {
        public Camera sceneCamera;
        public GraphicRaycaster[] uiRaycasters;
        public int RenderLayer { get; private set; }
        public bool IsPaused => !gameObject.activeSelf;
        public bool NavigationLocked { get; private set; }
        /// <summary>콘텐츠의 전용 화면이 열려 있는 동안 공통 탭 이동을 잠급니다.</summary>
        public void SetNavigationLocked(bool locked) => NavigationLocked = locked;
        /// <summary>
        /// 콘텐츠가 서버의 상태를 바꾸는 요청(상자 열기·정화 시작·결과 보고)의 응답을 기다리는 중인지.
        /// 셸은 이 동안 씬을 다시 부르는 일(계정 창의 로그아웃)을 시작하지 않는다. 응답으로 판이 시작된 뒤에 끊기지 않게 하려는 것이다.
        /// </summary>
        public bool CommandPending { get; private set; }
        public void SetCommandPending(bool pending) => CommandPending = pending;
        /// <summary>
        /// 콘텐츠가 화면 전체를 어두운 막으로 덮는 동안 셸의 상단 바와 하단 탭 줄도 같은 세기(0~1)로 어둡게 해 달라는 요청입니다.
        /// 0이 아니면 탭 이동을 잠가도 탭 줄을 숨기지 않고 어둡게 보이며, 바는 누르기를 받지 않아 그 아래 콘텐츠로 넘깁니다.
        /// </summary>
        public float ShellDim { get; private set; }
        /// <param name="dim">어둡게 할 세기(0~1).</param>
        public void SetShellDim(float dim) => ShellDim = Mathf.Clamp01(dim);
        /// <summary>
        /// 콘텐츠 화면(미러)은 그대로 두고 셸의 상단 프로필 바만 숨겨 달라는 요청입니다(홈의 촬영 모드). 하단 탭 줄은 탭 이동을 잠그면
        /// 이미 숨으므로 함께 <see cref="SetNavigationLocked"/>을 건다. 건 쪽이 false로 되돌린다.
        /// </summary>
        public bool HideShellBars { get; private set; }
        public void SetHideShellBars(bool hide) => HideShellBars = hide;
        /// <summary>콘텐츠가 화면 전체를 직접 그리는 동안(추가 로드한 미니게임 등) 셸의 미러, 프로필, 탭 바를 숨겨 달라는 요청입니다.</summary>
        public bool CoverShell { get; private set; }
        public void SetCoverShell(bool covers) => CoverShell = covers;
        /// <summary>
        /// 셸이 두 바를 숨겨 둔 동안(<see cref="TabHost.HoldBars"/>, 앱을 켤 때 타이틀 화면이 덮는 동안)인지. 셸이 정한다.
        /// 콘텐츠는 이 동안 화면 위에 떠 있는 아이콘(홈 아이콘·보물상자)도 숨긴다.
        /// </summary>
        public bool ShellBarsHeld { get; private set; }
        public void SetShellBarsHeld(bool held) => ShellBarsHeld = held;
        /// <summary>셸의 상단 바가 이 탭 화면 위쪽을 덮는 높이. 탭 화면 높이에 대한 비율(0~1)이다. 바가 겹치지 않는 탭은 0이다.</summary>
        public float TopInset { get; private set; }
        /// <summary>셸의 하단 탭이 이 탭 화면 아래쪽을 덮는 높이. 탭 화면 높이에 대한 비율(0~1)이다. 탭 줄을 숨기면 0이다.</summary>
        public float BottomInset { get; private set; }
        /// <summary><see cref="TopInset"/>이나 <see cref="BottomInset"/>이 바뀌었다.</summary>
        public event Action InsetsChanged;
        /// <summary>셸이 바가 덮는 높이를 알린다. 콘텐츠는 이 높이만큼 누를 것을 비켜 놓는다.</summary>
        public void SetShellInsets(float top, float bottom)
        {
            top = Mathf.Clamp01(top); bottom = Mathf.Clamp01(bottom);
            if (Mathf.Approximately(top, TopInset) && Mathf.Approximately(bottom, BottomInset)) return;
            TopInset = top; BottomInset = bottom;
            InsetsChanged?.Invoke();
        }
        
        public void Configure(int layer, RenderTexture target)
        {
            RenderLayer = layer;
            SetLayer(transform, layer);
            sceneCamera.cullingMask = 1 << layer;
            sceneCamera.targetTexture = target;
            sceneCamera.enabled = false;
            foreach (var listener in GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            uiRaycasters = GetComponentsInChildren<GraphicRaycaster>(true);
            // Only the mirror input bridge may raycast these canvases.
            foreach (var raycaster in uiRaycasters) raycaster.enabled = false;
            ApplyCanvasScales();
        }

        /// <summary>
        /// 셸 배율을 따르는 캔버스(<see cref="ShellScaledCanvas"/>)를 지금 렌더 텍스처 크기로 다시 맞춘다.
        /// 멈춘 탭은 LateUpdate가 돌지 않으므로, 렌더 텍스처를 연결한 직후와 미리보기를 그리기 직전에 부른다.
        /// </summary>
        public void ApplyCanvasScales()
        {
            foreach (var fit in GetComponentsInChildren<ShellScaledCanvas>(true)) fit.Apply();
        }
        
        public void RegisterSpawnedObject(GameObject obj)
        {
            obj.transform.SetParent(transform, true);
            SetLayer(obj.transform, RenderLayer);
        }
        
        public static void SetLayer(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            foreach (Transform child in root) SetLayer(child, layer);
        }
        
        public void SetPaused(bool paused) => gameObject.SetActive(!paused);
        
        public void Simulate(float step)
        {
            var physics = gameObject.scene.GetPhysicsScene2D();
            if (!IsPaused && physics.IsValid() && physics != Physics2D.defaultPhysicsScene) physics.Simulate(step);
        }
    }
}
