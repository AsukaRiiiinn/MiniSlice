using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MiniSlice.TestScripts.W2
{
    /// <summary>
    /// SimpleLoadLab 的 UniTask 版：同样两件事（Resources 加载 / 场景加载），换成 await 写法。
    ///
    /// 重点看场景加载那段：
    ///   allowSceneActivation = false 时 AsyncOperation 永远不会 isDone，
    ///   所以不能直接 await op.ToUniTask()，必须先自己轮询到 0.9 再放行激活。
    /// </summary>
    public sealed class SimpleLoadLabUniTask : MonoBehaviour
    {
        [Header("Resources 加载")]
        [Tooltip("相对 Resources 目录的路径，不带扩展名，例如 Prefabs/Hero")]
        [SerializeField] private string _prefabPath = "Prefabs/Hero";

        [Header("场景加载")]
        [Tooltip("必须在 Build Settings 的 Scenes In Build 里")]
        [SerializeField] private string _sceneName = "Main";
        [Tooltip("进度条，可以留空（留空时只打日志）")]
        [SerializeField] private Slider _progressBar;

        private float _lastLoggedProgress = -1f;

        // ───────────────────── 1. Resources 加载 ─────────────────────

        [ContextMenu("1. Resources 加载 prefab（UniTask）")]
        public void LoadPrefab()
        {
            LoadPrefabAsync().Forget();
        }

        private async UniTaskVoid LoadPrefabAsync()
        {
            ResourceRequest request = Resources.LoadAsync<GameObject>(_prefabPath);

            // AsyncOperation 不是 awaitable，要转一下；等价于协程的 yield return request
            await request.ToUniTask();

            GameObject prefab = request.asset as GameObject;
            if (prefab == null)
            {
                Debug.LogError($"[Resources] 加载失败：Resources/{_prefabPath}（路径或类型不对）", this);
                return;
            }

            Instantiate(prefab, Vector3.zero, Quaternion.identity);
            Debug.Log($"[Resources] 已实例化 {prefab.name}", this);
        }

        // ───────────────────── 2. 场景异步加载 ─────────────────────

        [ContextMenu("2. 异步加载场景（UniTask + 进度条）")]
        public void LoadScene()
        {
            LoadSceneAsync().Forget();
        }

        private async UniTaskVoid LoadSceneAsync()
        {
            if (string.IsNullOrWhiteSpace(_sceneName))
            {
                Debug.LogError("[Scene] _sceneName 为空", this);
                return;
            }

            AsyncOperation op = SceneManager.LoadSceneAsync(_sceneName);
            if (op == null)
            {
                Debug.LogError($"[Scene] 无法加载 {_sceneName}，检查它是否在 Build Settings 的 Scenes In Build 里", this);
                return;
            }

            op.allowSceneActivation = false;
            _lastLoggedProgress = -1f;
            SetProgress(0f);

            // ⚠️ 这里不能用 await op.ToUniTask(progress: ...)：
            //    allowSceneActivation = false 时 AsyncOperation 永远不 isDone，await 会永久挂起。
            //    必须自己轮询到 0.9，再放行激活。
            while (op.progress < 0.9f)
            {
                SetProgress(op.progress / 0.9f);
                await UniTask.Yield(PlayerLoopTiming.Update);
            }

            SetProgress(1f);
            Debug.Log($"[Scene] 加载完成，等待激活：{_sceneName}", this);

            // 真实项目里这里通常等玩家点「开始」或播完过场动画
            await UniTask.Delay(500);

            op.allowSceneActivation = true;

            // 激活本身也是异步的，等它真正完成（本对象通常在这之后被销毁）
            await op.ToUniTask();
        }

        // ───────────────────── 公共部分 ─────────────────────

        private void SetProgress(float value)
        {
            value = Mathf.Clamp01(value);

            if (_progressBar != null) _progressBar.value = value;

            // 没有进度条时，按 10% 一档打日志，避免刷屏
            if (Mathf.Abs(value - _lastLoggedProgress) >= 0.1f || value >= 1f)
            {
                _lastLoggedProgress = value;
                Debug.Log($"[进度] {value:P0}", this);
            }
        }
    }
}
