using System;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈의 촬영 모드. 홈 왼쪽 아래 카메라 아이콘(<see cref="HomeHud.ScreenshotRequested"/>)으로 켠다. UI를 모두 걷고 전시관만 남긴 뒤,
    /// 아래 가운데의 셔터를 누르면 전시관을 찍어 결과 팝업에 보이고, 마음에 들면 기기 갤러리에 저장한다(<see cref="ScreenshotGallery"/>).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>켜면 홈 입력을 잠가(<see cref="ExhibitionHousing.SetInteractionLocked"/>) 홈 아이콘·보물상자 아이콘·선택 표시를 걷고,
    /// 탭 이동을 잠가 하단 탭 줄을, <see cref="MirrorSceneRoot.SetHideShellBars"/>로 상단 프로필 바를 숨긴다. 도깨비는 계속 돌아다닌다.
    /// 시점 옮기기·확대는 홈처럼 열어 둔다(<see cref="ExhibitionHousing.SetCameraOpenWhileLocked"/>).</item>
    /// <item>위쪽에 「촬영 모드가 켜져 있어요」 띠와 나가기 X를 띄운다. 찍는 순간에는 띠·X·셔터를 끄고 홈 카메라를 한 번 따로 그려
    /// (<see cref="CaptureCamera"/>) 사진에는 전시관만 담긴다. 같은 프레임 안에서 끄고 켜므로 화면에서는 깜빡이지 않는다.
    /// 셸의 바는 홈 카메라 그림 밖이라 처음부터 담기지 않는다.</item>
    /// <item>사진은 홈 렌더 텍스처 크기 그대로다. 결과 팝업은 흰 테두리 사진 아래에 「공유」·「저장」 버튼을 둔다. 사진 오른쪽 위 X는
    /// 사진을 버리고 촬영으로 돌아가고, 「공유」는 OS 공유 시트(<see cref="ScreenshotShare"/>)로 넘기고, 「저장」은 갤러리에 저장한다.
    /// 바깥을 눌러서는 닫지 않는다(실수로 사진을 버리지 않게).
    /// 저장 중과 저장한 뒤에는 저장 버튼을 끄고 결과를 토스트로 알린다. 권한이 없거나 실패하면 이유를 알리고 다시 누를 수 있다.</item>
    /// <item>X나 뒤로 가기(Escape)로 나간다. 팝업이 떠 있으면 뒤로 가기는 팝업만 닫는다. 꺼지면(씬을 내림) 잠근 것을 모두 푼다.</item>
    /// </list>
    /// </remarks>
    public sealed class ScreenshotMode : MonoBehaviour
    {
        public const string Saving = "저장하는 중…";
        public const string Saved = "갤러리에 저장했어요";
        public const string PermissionDenied = "사진 권한이 없어 저장하지 못했어요";
        public const string SaveFailed = "저장하지 못했어요. 다시 시도해 주세요";
        public const string ShareFailed = "공유하지 못했어요. 다시 시도해 주세요";
        /// <summary>결과 토스트가 떠 있는 시간(초).</summary>
        public const float ToastSeconds = 1.25f;

        /// <summary>
        /// 저장 결과를 기다리는 가장 긴 시간(초). 갤러리 패키지가 기기 저장 공간 부족 같은 쓰기 실패를 알리지 못하면 결과가 오지 않으므로,
        /// 이만큼 지나면 실패로 보고 다시 누를 수 있게 한다. 권한 창에 답하는 시간도 들어 있어 넉넉히 둔다.
        /// </summary>
        public const float SaveTimeoutSeconds = 30f;

        private ExhibitionHousing _housing;
        private MirrorSceneRoot _root;
        private HomeHud _hud;
        private ScreenshotModeView _view;
        private Texture2D _photo;
        private bool _saving;
        private int _saveSequence;
        private double _saveDeadline;
        private int _photoGeneration;

        public ScreenshotModeView View => _view;
        /// <summary>촬영 모드가 켜져 있는지.</summary>
        public bool IsActive { get; private set; }
        /// <summary>결과 팝업의 사진. 없으면 null.</summary>
        public Texture2D Photo => _photo;
        /// <summary>찍는 방법. 기본은 <see cref="CaptureCamera"/>다. EditMode 테스트가 카메라 없이 바꿔 쓴다.</summary>
        public Func<Texture2D> Capture { get; set; }
        /// <summary>저장하는 방법. 기본은 <see cref="ScreenshotGallery.Save"/>다. 테스트가 바꿔 쓴다.</summary>
        public Action<byte[], string, Action<GallerySaveResult, string>> SaveToGallery { get; set; } = ScreenshotGallery.Save;
        /// <summary>공유 시트로 넘기는 방법(PNG, 파일 이름). 기본은 <see cref="ScreenshotShare.Share"/>다. 에디터에는 공유 시트가 없어 테스트가 바꿔 쓴다.</summary>
        public Action<byte[], string> ShareToApps { get; set; } = ScreenshotShare.Share;

        /// <summary>하우징이 화면을 만들 때 한 번 부른다.</summary>
        /// <param name="housing">홈 하우징. 입력 잠금과 홈 카메라를 쓴다.</param>
        /// <param name="canvas">홈의 카메라 캔버스(화면 전체).</param>
        /// <param name="hud">카메라 아이콘이 있는 홈 아이콘. 없으면 <see cref="Enter"/>로만 켠다.</param>
        /// <param name="art">셔터 그림과 공용 팝업 그림. 없으면 단색으로 그린다.</param>
        /// <exception cref="ArgumentNullException">housing이나 canvas가 null인 경우.</exception>
        public void Configure(ExhibitionHousing housing, RectTransform canvas, HomeHud hud = null, HomeHudArt art = null)
        {
            if (!housing) throw new ArgumentNullException(nameof(housing));
            if (!canvas) throw new ArgumentNullException(nameof(canvas));
            if (_view != null) return;
            _housing = housing;
            _root = housing.GetComponent<MirrorSceneRoot>();
            _hud = hud;
            Capture ??= () => CaptureCamera(_housing.SceneCamera, _view.Chrome);
            _view = new ScreenshotModeView(canvas, art);
            _view.CloseClicked += Exit;
            _view.ShutterClicked += Shoot;
            _view.PopupCloseClicked += ClosePhoto;
            _view.SaveClicked += Save;
            _view.ShareClicked += Share;
            if (_hud) _hud.ScreenshotRequested += Enter;
        }

        /// <summary>촬영 모드를 켠다. 홈 아이콘을 보일 수 없는 때(다른 창이 열림 등)나 이미 켜져 있으면 아무것도 하지 않는다.</summary>
        public void Enter()
        {
            if (IsActive || _view == null || !_housing || _housing.InteractionLocked) return;
            if (_hud && !_hud.CanShow()) return;
            IsActive = true;
            _housing.SetInteractionLocked(true);
            // 홈처럼 손가락으로 옮기고 확대하며 구도를 잡는다.
            _housing.SetCameraOpenWhileLocked(true);
            if (_root)
            {
                _root.SetNavigationLocked(true);
                _root.SetHideShellBars(true);
            }
            _view.SetVisible(true);
            _view.SetShutterVisible(true);
        }

        /// <summary>촬영 모드를 끄고 잠근 것을 모두 푼다. 찍은 사진은 버린다.</summary>
        public void Exit()
        {
            if (!IsActive) return;
            IsActive = false;
            DropPhoto();
            _view?.SetVisible(false);
            if (_housing)
            {
                _housing.SetCameraOpenWhileLocked(false);
                _housing.SetInteractionLocked(false);
            }
            if (_root)
            {
                _root.SetHideShellBars(false);
                _root.SetNavigationLocked(false);
            }
        }

        /// <summary>전시관을 찍어 결과 팝업에 띄운다. 팝업이 떠 있으면 찍지 않는다.</summary>
        public void Shoot()
        {
            if (!IsActive || _photo || Capture == null) return;
            // 토스트는 띠 묶음 밖이라 찍기 전에 걷어야 사진에 담기지 않는다.
            _view.HideToast();
            Texture2D photo;
            try { photo = Capture(); }
            catch (Exception error)
            {
                Debug.LogWarning("[촬영] 사진을 찍지 못했습니다: " + error.Message);
                return;
            }
            if (!photo) return;
            _photo = photo;
            _photoGeneration++;
            _saving = false;
            _view.Flash();
            _view.SetShutterVisible(false);
            _view.ShowPopup(_photo);
            _view.SetSaveEnabled(true);
        }

        /// <summary>결과 팝업을 닫고 사진을 버린 뒤 촬영으로 돌아간다.</summary>
        public void ClosePhoto()
        {
            if (!_photo) return;
            // 저장 결과를 기다리던 중이면 그 결과는 버리므로 「저장하는 중…」도 걷는다.
            if (_saving) _view.HideToast();
            DropPhoto();
            _view.HidePopup();
            _view.SetShutterVisible(true);
        }

        /// <summary>결과 팝업의 사진을 갤러리에 저장한다. 저장 중에는 다시 보내지 않는다.</summary>
        public void Save()
        {
            if (!_photo || _saving || SaveToGallery == null) return;
            _saving = true;
            _saveDeadline = Time.realtimeSinceStartupAsDouble + SaveTimeoutSeconds;
            _view.SetSaveEnabled(false);
            _view.ShowToast(Saving, 0);
            int generation = _photoGeneration;
            int sequence = ++_saveSequence;
            byte[] png = _photo.EncodeToPNG();
            try
            {
                SaveToGallery(png, ScreenshotGallery.FileName(DateTime.Now), (result, path) =>
                {
                    // 저장을 기다리는 사이 팝업을 닫았거나, 새로 찍었거나, 기다리다 실패로 본 뒤의 늦은 결과는 그리지 않는다.
                    if (this == null || generation != _photoGeneration || sequence != _saveSequence || !_photo) return;
                    _saving = false;
                    _view.SetSaveEnabled(result != GallerySaveResult.Saved);
                    _view.ShowToast(result == GallerySaveResult.Saved ? Saved
                        : result == GallerySaveResult.PermissionDenied ? PermissionDenied : SaveFailed, ToastSeconds);
                });
            }
            catch (Exception error)
            {
                Debug.LogWarning("[촬영] 사진을 저장하지 못했습니다: " + error.Message);
                if (sequence == _saveSequence) FailSave();
            }
        }

        /// <summary>저장 결과를 <see cref="SaveTimeoutSeconds"/> 넘게 기다렸으면 실패로 보고 다시 누를 수 있게 한다.</summary>
        /// <param name="now">지금 시각(<see cref="Time.realtimeSinceStartupAsDouble"/>).</param>
        /// <returns>실패로 돌렸으면 true.</returns>
        internal bool ExpireSave(double now)
        {
            if (!_saving || now < _saveDeadline) return false;
            Debug.LogWarning("[촬영] 저장 결과가 오지 않아 실패로 봅니다.");
            FailSave();
            return true;
        }

        private void FailSave()
        {
            _saving = false;
            _saveSequence++;
            if (!_photo) return;
            _view.SetSaveEnabled(true);
            _view.ShowToast(SaveFailed, ToastSeconds);
        }

        /// <summary>결과 팝업의 사진을 OS 공유 시트로 넘긴다. 팝업은 그대로 두어 공유한 뒤 저장할 수도 있다.</summary>
        public void Share()
        {
            if (!_photo || ShareToApps == null) return;
            try { ShareToApps(_photo.EncodeToPNG(), ScreenshotGallery.FileName(DateTime.Now)); }
            catch (Exception error)
            {
                Debug.LogWarning("[촬영] 사진을 공유하지 못했습니다: " + error.Message);
                _view.ShowToast(ShareFailed, ToastSeconds);
            }
        }

        /// <summary>
        /// 홈 카메라를 같은 크기의 임시 텍스처에 한 번 더 그려 읽는다. 그동안 hide(띠·X·셔터)를 꺼서 사진에 담기지 않게 하고 곧바로 다시 켠다.
        /// </summary>
        /// <returns>찍은 사진(RGB24). 카메라가 없으면 null. 버리는 쪽이 Destroy한다.</returns>
        public static Texture2D CaptureCamera(Camera camera, GameObject hide)
        {
            if (!camera) return null;
            RenderTexture source = camera.targetTexture;
            int width = source ? source.width : Screen.width;
            int height = source ? source.height : Screen.height;
            bool wasActive = hide && hide.activeSelf;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            try
            {
                if (wasActive) hide.SetActive(false);
                Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                RenderTexture.active = target;
                var photo = new Texture2D(width, height, TextureFormat.RGB24, false) { name = "Screenshot" };
                photo.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                photo.Apply();
                return photo;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (wasActive) hide.SetActive(true);
                Canvas.ForceUpdateCanvases();
            }
        }

        private void DropPhoto()
        {
            _photoGeneration++;
            _saving = false;
            if (_photo)
            {
                if (Application.isPlaying) Destroy(_photo);
                else DestroyImmediate(_photo);
            }
            _photo = null;
        }

        private void Update()
        {
            if (!IsActive || _view == null) return;
            // 뒤로 가기: 팝업이 있으면 팝업만, 없으면 촬영 모드를 닫는다. 가져가서 종료 묻기 창이 함께 뜨지 않게 한다.
            if (BackKey.TryConsume())
            {
                if (_photo) ClosePhoto();
                else Exit();
            }
            ExpireSave(Time.realtimeSinceStartupAsDouble);
            _view?.Tick(Time.unscaledDeltaTime);
        }

        private void OnDisable() => Exit();

        private void OnDestroy()
        {
            Exit();
            if (_hud) _hud.ScreenshotRequested -= Enter;
            if (_view == null) return;
            _view.CloseClicked -= Exit;
            _view.ShutterClicked -= Shoot;
            _view.PopupCloseClicked -= ClosePhoto;
            _view.SaveClicked -= Save;
            _view.ShareClicked -= Share;
            _view.Destroy();
            _view = null;
        }
    }
}
