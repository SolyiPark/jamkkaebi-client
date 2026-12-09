using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Minigame;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Tutorial;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// Minigame 씬을 셸 위에 추가 로드해 한 판을 돌리고, 보고와 함께 내린다.
    /// 로드한 씬의 EventSystem·AudioListener는 끄고(셸 것만 쓴다. EventSystem은 씬에서 이미 꺼져 온다), 셸 화면은 가리고(CoverShell), 탭 이동은 잠근다.
    /// 탭 잠금은 풀지 않는다. 보고·결과 화면까지 잠가 둘지는 작업대 컨트롤러가 정한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>탭 씬과 달리 기본 물리 씬으로 로드한다. 미니게임 타일은 OnMouseDown으로 눌리는데, 이 입력은 기본 물리 씬에서만 동작한다.</item>
    /// <item>
    /// 공용 로딩 화면(<see cref="LoadingOverlay"/>)이 작업대를 덮은 채 씬을 읽고 판을 연다. 그동안 미니게임의 카메라와 HUD 캔버스는 꺼 둔다.
    /// 로딩 화면이 다 차면 켜고 셸을 가린다. 카메라가 꺼져 있는 동안은 타일의 OnMouseDown도 오지 않는다.
    /// </item>
    /// <item>나가면 결과를 받을 때까지 끝난 판을 그대로 두고 로딩 화면을 덮는다. 받은 쪽이 그 로딩을 끝내면 로딩 화면이 다 찬 뒤에 내린다.</item>
    /// </list>
    /// </remarks>
    public sealed class MinigameLauncher : MonoBehaviour
    {
        public const string ScenePath = "Assets/Jamkkaebi/Scenes/Minigame.unity";

        // 셸 카메라(depth 0)보다 뒤에 그려지도록. 셸 카메라는 가려진 동안 꺼지지만, 꺼지지 않아도 미니게임이 위에 보이게 한다.
        private const float CameraDepth = 10f;

        // 셸 Overlay 캔버스(정렬 0)보다 위.
        private const int OverlaySortingOrder = 100;

        private MirrorSceneRoot _root;
        private Scene _scene;
        private MinigameSessionAdapter _adapter;
        private MinigameHudPresenter _hud;
        private PlayReport _report;
        private bool _exitRequested;
        private Func<PlayReport, string> _forgive; // 실패한 판을 성공으로 넘길지 묻는다(튜토리얼 봐주기). 넘기면 보일 글
        private bool _judged;                      // 이 판의 실패를 이미 물었는지. 같은 판을 두 번 세지 않는다.
        private bool _forgiven;                    // 이 판을 봐주기로 성공 보고로 바꿨는지
        private float _startedAt;                  // 이 판을 열기 시작한 실제 시각(초). 서버의 정화 시작보다 늦다.

        /// <summary>
        /// 봐주기로 성공으로 바꾼 판을 보내기 전에 판을 열기 시작한 뒤로 기다릴 최소 시간(초).
        /// 서버는 성공 보고에만 최소 플레이 시간(기본 5초, 정화 시작부터)을 보므로, 빨리 끝난 실패를 성공으로 바꾸면 거절될 수 있다.
        /// 판을 열기 시작한 때는 서버의 시작보다 늦으므로 여기서 잰 시간이 이것을 넘으면 서버에서도 넘는다. 1초는 여유다.
        /// </summary>
        public const float ForgivenMinSeconds = 6f;

        /// <summary>
        /// 끝난 판을 이제 보내도 되는지. 그대로인 보고는 바로 보내고, 봐주기로 성공이 된 보고는 판을 열기 시작한 뒤
        /// <see cref="ForgivenMinSeconds"/>가 지나야 보낸다.
        /// </summary>
        /// <param name="forgiven">봐주기로 성공 보고로 바꾼 판인지.</param>
        /// <param name="elapsed">판을 열기 시작한 뒤 지난 실제 시간(초).</param>
        internal static bool ReportDue(bool forgiven, float elapsed) => !forgiven || elapsed >= ForgivenMinSeconds;
        private bool _closing;
        // 내리고 있는 앞 판의 씬. 작업대가 꺼져 Close가 멈춰도 Unity가 끝까지 내리므로, 다음 판은 이것이 끝날 때까지 기다린다.
        private AsyncOperation _unloading;
        // 로딩 화면이 다 찰 때까지 꺼 두는 미니게임의 카메라·HUD 캔버스·HUD 표시기.
        private readonly List<Behaviour> _visibleParts = new List<Behaviour>();

        /// <summary>미니게임 씬이 올라와 있는지(읽는 중, 하는 중, 끝나고 결과를 기다리는 중). 그동안 다시 부르면 실패로 알린다.</summary>
        public bool IsRunning { get; private set; }

        public void Initialize(MirrorSceneRoot root)
        {
            _root = root ? root : throw new ArgumentNullException(nameof(root));
        }

        /// <summary>
        /// 한 판을 띄우고, 나가면 보고를 completed로 돌려준다. 보고는 나가기보다 먼저 오므로(HUD가 보장) 나갈 때 항상 있다.
        /// 띄우지 못하면 로딩을 취소하고 failed.
        /// </summary>
        /// <param name="loading">작업대를 덮고 있는 로딩 화면(정화 시작부터 이어 온 것). 판을 다 열면 이것을 끝내 미니게임을 보인다. 없으면 여기서 띄운다.</param>
        /// <param name="shown">미니게임이 보이는 순간 부른다. 미니게임 뒤에 깔릴 작업대 화면을 그린다.</param>
        /// <param name="completed">
        /// 보고와, 끝난 판을 덮은 로딩 화면의 표. 다음 화면을 받으면 표를 끝낸다(Complete). 로딩 화면이 다 찬 뒤 미니게임을 내리고 다음 화면을 연다.
        /// Cancel로 끝내도 미니게임은 내린다. 끝난 판으로 돌아갈 곳은 없다.
        /// </param>
        /// <param name="forgive">
        /// 실패한 판을 받을 때 부른다. 글을 돌려주면 그 판을 성공 보고로 바꾸고, 미니게임은 결과 창 대신 그 글을 띄운 뒤 나간다(튜토리얼 봐주기).
        /// null을 돌려주거나 생략하면 그대로다.
        /// </param>
        public IEnumerator Run(PlaySetup setup, LoadingTicket loading, Action shown, Action<PlayReport, LoadingTicket> completed,
            Action<string> failed, Func<PlayReport, string> forgive = null)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            if (!_root) throw new InvalidOperationException("Initialize를 먼저 불러야 합니다.");
            loading ??= LoadingOverlay.Begin(this);
            // 앞 판을 내리는 중이면(로딩 화면이 내리기보다 먼저 사라질 수 있다) 다 내릴 때까지 기다린 뒤에 본다.
            while (_closing || (_unloading != null && !_unloading.isDone)) yield return null;
            _unloading = null;
            if (IsRunning)
            {
                Fail(loading, failed, "미니게임이 이미 열려 있어요.");
                yield break;
            }

            IsRunning = true;
            _report = null;
            _exitRequested = false;
            _forgive = forgive;
            _judged = false;
            _forgiven = false;
            _startedAt = Time.realtimeSinceStartup;
            // 셸은 미니게임을 보일 때 가린다. 그때까지는 로딩 화면 아래로 작업대가 보인다.
            _root.SetNavigationLocked(true);

            // 빌드에 없는 씬 등으로 로드를 시작하지 못하면 Unity 버전에 따라 null을 돌려주거나 예외를 던진다.
            // 이미 탭을 잠갔으므로 둘 다 같은 실패 경로로 정리한다(yield가 있는 줄은 try에 넣을 수 없어 호출만 감싼다).
            AsyncOperation load = null;
            try
            {
                load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
            if (load == null)
            {
                yield return Close();
                Fail(loading, failed, "미니게임을 불러오지 못했어요.");
                yield break;
            }
            yield return load;
            _scene = SceneManager.GetSceneByPath(ScenePath);

            PrepareScene();
            if (!_adapter || !_hud)
            {
                Debug.LogError($"{nameof(MinigameLauncher)}: {ScenePath}에서 미니게임 어댑터나 HUD를 찾지 못했습니다.", this);
                yield return Close();
                Fail(loading, failed, "미니게임을 불러오지 못했어요.");
                yield break;
            }

            // 구독한 뒤에 연다. 여는 도중 일어난 알림도 놓치지 않는다.
            _adapter.PlayFinished += OnPlayFinished;
            _hud.ExitRequested += OnExitRequested;
            bool begun;
            try
            {
                begun = _adapter.Begin(setup);
            }
            catch (Exception exception)
            {
                // 보드 생성 실패 같은 예외도 셸을 가리고 탭을 잠근 채로 남기지 않는다.
                Debug.LogException(exception);
                begun = false;
            }
            if (!begun)
            {
                // 판이 열리지 않으면 포기·나가기도 올 수 없다. 기다리지 않고 셸을 되돌린다.
                yield return Close();
                Fail(loading, failed, "미니게임을 시작하지 못했어요.");
                yield break;
            }

            // 판을 다 열었다. 로딩 화면이 다 차면 미니게임을 보인다(로딩 화면이 뜨기 전이면 바로 보인다).
            loading.Complete(() => Reveal(shown));

            while (!_exitRequested) yield return null;

            PlayReport report = _report;
            // 이제 알림은 받지 않는다. 씬을 내릴 때 어댑터의 OnDisable이 다시 알려도 받지 않는다.
            Unsubscribe();

            if (report == null)
            {
                // HUD는 보고를 보낸 뒤에 나가기를 알리므로 정상 흐름에서는 오지 않는다.
                yield return Close();
                failed("미니게임 결과를 받지 못했어요.");
                yield break;
            }

            // 결과를 받을 때까지 끝난 판을 그대로 두고 로딩 화면을 덮는다. 받은 쪽이 표를 끝내면 로딩 화면이 다 찬 뒤에 내린다.
            LoadingTicket leaving = LoadingOverlay.Begin(this);
            // 봐주기로 성공이 된 판은 서버의 최소 플레이 시간을 채운 뒤 보낸다(실패 보고에는 없던 제한이다). 로딩 화면 아래에서 기다린다.
            while (!ReportDue(_forgiven, Time.realtimeSinceStartup - _startedAt)) yield return null;
            completed(report, new LoadingTicket(showNext => leaving.Complete(() =>
            {
                Dismiss();
                showNext?.Invoke();
            })));
        }

        /// <summary>
        /// 띄우지 못했다고 알린 뒤 로딩을 끝낸다. 알리는 쪽이 새 로딩(상세 다시 받기)을 시작하면 로딩 화면이 사라졌다 다시 뜨지 않고 이어진다.
        /// </summary>
        private static void Fail(LoadingTicket loading, Action<string> failed, string message)
        {
            try
            {
                failed(message);
            }
            finally
            {
                loading.Cancel();
            }
        }

        /// <summary>꺼 둔 미니게임의 카메라와 HUD를 켜고 셸을 가린다.</summary>
        private void Reveal(Action shown)
        {
            if (!IsRunning || _closing) return;
            SetSceneVisible(true);
            if (_root) _root.SetCoverShell(true);
            shown?.Invoke();
        }

        /// <summary>
        /// 끝난 판을 내린다. 로딩 화면이 덮은 지금 미니게임을 감추고 셸을 되돌린 뒤 씬을 내린다.
        /// 씬이 다 내려갈 때까지 기다리면 그사이 다음 화면 위에 미니게임이 겹쳐 보인다.
        /// </summary>
        private void Dismiss()
        {
            if (!IsRunning || _closing) return;
            SetSceneVisible(false);
            if (_root) _root.SetCoverShell(false);
            // 다음 화면이 보이는 지금 작업대 곡으로 돌린다. 씬이 다 내려갈 때까지 미니게임 곡이 남지 않게 한다.
            ResumeTabMusic();
            if (isActiveAndEnabled) StartCoroutine(Close());
            else
            {
                // 코루틴을 돌릴 수 없다(작업대가 꺼짐). 내리기만 시작하고 끝을 기다리지 않는다.
                if (_scene.IsValid() && _scene.isLoaded) SceneManager.UnloadSceneAsync(_scene);
                _scene = default;
                IsRunning = false;
            }
        }

        private void SetSceneVisible(bool visible)
        {
            foreach (Behaviour part in _visibleParts)
                if (part) part.enabled = visible;
        }

        /// <summary>
        /// 작업대가 꺼지면(셸이 내려감 등) 코루틴이 멈춰 판을 내릴 곳이 없다. 결과를 기다리던 로딩도 저절로 취소되어 미니게임을 내리지 않으므로
        /// 여기서 감추고 내린다. 판을 하는 중에는 탭이 잠겨 있어 보통은 오지 않는다.
        /// </summary>
        private void OnDisable()
        {
            if (!IsRunning) return;
            Unsubscribe();
            SetSceneVisible(false);
            _visibleParts.Clear();
            // 이미 내리는 중(Close)이면 그 내리기가 이어서 끝난다(_unloading에 남아 있다). 다시 내리라고 하지 않는다.
            if (!_closing && _scene.IsValid() && _scene.isLoaded) _unloading = SceneManager.UnloadSceneAsync(_scene);
            _scene = default;
            if (_root) _root.SetCoverShell(false);
            IsRunning = false;
            _closing = false;
        }

        private void OnDestroy()
        {
            // 작업대 씬이 먼저 내려가면(복귀 재시작 등) 미니게임 씬과 셸 가리기를 남기지 않는다.
            Unsubscribe();
            if (IsRunning && _scene.IsValid() && _scene.isLoaded) SceneManager.UnloadSceneAsync(_scene);
            if (_root) _root.SetCoverShell(false);
        }

        /// <summary>로드한 씬에서 셸과 겹치는 것을 끄고, 어댑터와 HUD를 찾는다. 다른 씬은 건드리지 않는다.</summary>
        private void PrepareScene()
        {
            _adapter = null;
            _hud = null;
            _visibleParts.Clear();
            if (!_scene.IsValid() || !_scene.isLoaded) return;

            GameObject[] roots = _scene.GetRootGameObjects();
            int sceneMask = SceneLayerMask(roots);

            foreach (GameObject obj in roots)
            {
                // 씬의 EventSystem은 꺼진 채로 저장되고 단독 Play일 때만 켜진다(StandaloneEventSystem).
                // 로드가 끝난 뒤라 경고는 막지 못하지만, 씬 설정이 어긋나도 셸 것 하나만 남도록 한 번 더 끈다.
                foreach (EventSystem events in obj.GetComponentsInChildren<EventSystem>(true))
                    events.gameObject.SetActive(false);
                foreach (AudioListener listener in obj.GetComponentsInChildren<AudioListener>(true))
                    listener.enabled = false;
                foreach (Camera sceneCamera in obj.GetComponentsInChildren<Camera>(true))
                {
                    sceneCamera.depth = CameraDepth;
                    // 씬 카메라는 Everything을 찍는다. 셸 위에서는 같은 월드 좌표의 다른 탭(전용 레이어 8~11)까지 찍혀 보드를 덮으므로
                    // 미니게임 씬이 쓰는 레이어만 남긴다. 타일은 보드 컨테이너의 레이어를 물려받아 이 안에 든다.
                    sceneCamera.cullingMask &= sceneMask;
                    if (sceneCamera.enabled) _visibleParts.Add(sceneCamera);
                }
                // 셸의 Overlay 캔버스와 정렬 순서가 같으면 어느 쪽이 위에 그려질지 정해지지 않는다. 미니게임 HUD를 위로 올린다.
                // Overlay 캔버스는 카메라와 상관없이 그려지므로 따로 꺼 둔다.
                foreach (Canvas canvas in obj.GetComponentsInChildren<Canvas>(true))
                    if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        canvas.sortingOrder = Mathf.Max(canvas.sortingOrder, OverlaySortingOrder);
                        if (canvas.enabled) _visibleParts.Add(canvas);
                    }

                if (!_adapter) _adapter = obj.GetComponentInChildren<MinigameSessionAdapter>(true);
                if (!_hud) _hud = obj.GetComponentInChildren<MinigameHudPresenter>(true);
            }
            // HUD 표시기는 새 판을 알아채면 단계 소개(족자)를 시작한다. 캔버스만 끄면 그 연출이 로딩 화면 뒤에서 먼저 지나가므로
            // 보일 때까지 표시기도 멈춘다(꺼도 피해 알림 구독만 잠시 풀린다).
            if (_hud && _hud.enabled) _visibleParts.Add(_hud);
            // 로딩 화면이 다 찰 때까지 감춘다. 판은 감춘 채로 연다.
            SetSceneVisible(false);
        }

        /// <summary>씬 안의 모든 오브젝트(꺼진 것 포함)가 쓰는 레이어를 비트 마스크로 모은다.</summary>
        private static int SceneLayerMask(GameObject[] roots)
        {
            int mask = 0;
            foreach (GameObject obj in roots)
                foreach (Transform child in obj.GetComponentsInChildren<Transform>(true))
                    mask |= 1 << child.gameObject.layer;
            return mask;
        }

        /// <summary>구독을 풀고 씬을 내린 뒤 셸 화면을 되돌린다. 성공·실패 경로가 함께 쓴다.</summary>
        private IEnumerator Close()
        {
            _closing = true;
            // 언로드 중 어댑터의 OnDisable이 다시 알려도 받지 않도록 먼저 해제한다.
            Unsubscribe();
            if (_scene.IsValid() && _scene.isLoaded)
            {
                _unloading = SceneManager.UnloadSceneAsync(_scene);
                if (_unloading != null) yield return _unloading;
                _unloading = null;
            }
            _scene = default;
            _visibleParts.Clear();
            if (_root) _root.SetCoverShell(false);
            // 판을 열지 못한 경로도 씬이 켜지며 미니게임 곡으로 바뀌었을 수 있다. 이미 작업대 곡이면 그대로 둔다.
            ResumeTabMusic();
            IsRunning = false;
            _closing = false;
        }

        /// <summary>
        /// 미니게임 씬은 셸의 탭 밖이라 켜질 때 미니게임 곡(<see cref="SceneMusic"/>)으로 바꾼다. 판을 내리면 작업대 탭의 곡으로 되돌린다.
        /// 작업대가 숨어 멈췄으면 다음에 보일 때 셸이 튼다(TabHost.Show).
        /// </summary>
        private void ResumeTabMusic()
        {
            if (!_root || !_root.gameObject.activeInHierarchy) return;
            var music = _root.GetComponentInChildren<SceneMusic>();
            if (music) music.Play();
        }

        private void Unsubscribe()
        {
            if (_adapter) _adapter.PlayFinished -= OnPlayFinished;
            if (_hud) _hud.ExitRequested -= OnExitRequested;
            _adapter = null;
            _hud = null;
        }

        private void OnPlayFinished(PlayReport report)
        {
            if (report != null && report.Result == PlayResult.Failure && _forgive != null && !_judged)
            {
                _judged = true;
                string mercy = _forgive(report);
                if (mercy != null)
                {
                    report = TutorialMercy.Forgiven(report);
                    _forgiven = true;
                    if (_hud) _hud.Forgive(mercy);
                }
            }
            _report = report;
        }
        private void OnExitRequested() => _exitRequested = true;
    }
}
