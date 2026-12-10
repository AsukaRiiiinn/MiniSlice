using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MiniSlice.TestScripts.W2
{
    /// <summary>
    /// W2 实验：两个最常用的「简单异步」例子，对比加载流程的最小形态。
    ///
    /// 为什么这两个比 AudioFetchLab 简单：
    ///   AsyncOperation 本身就带 progress 和 isDone，不需要 TCS、不需要手写取消、
    ///   不需要管 Dispose —— 引擎内部操作，API 已经替你把状态封装好了。
    ///
    /// 用法：挂到场景任意对象，Inspector 里右键组件选菜单。
    /// </summary>
    public sealed class SimpleLoadLab : MonoBehaviour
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

        [ContextMenu("1. Resources 加载 prefab")]
        public void LoadPrefab()
        {
            StartCoroutine(LoadPrefabRoutine());
        }

        private IEnumerator LoadPrefabRoutine()
        {
            ResourceRequest request = Resources.LoadAsync<GameObject>(_prefabPath);

            // 最简单的一行：等它完成。不需要 TCS，也不需要 while 循环。
            yield return request;

            GameObject prefab = request.asset as GameObject;
            if (prefab == null)
            {
                Debug.LogError($"[Resources] 加载失败：Resources/{_prefabPath}（路径或类型不对）", this);
                yield break;
            }

            Instantiate(prefab, Vector3.zero, Quaternion.identity);
            Debug.Log($"[Resources] 已实例化 {prefab.name}", this);
        }

        // ───────────────────── 2. 场景异步加载 ─────────────────────

        [ContextMenu("2. 异步加载场景（带进度条）")]
        public void LoadScene()
        {
            StartCoroutine(LoadSceneRoutine());
        }

        private IEnumerator LoadSceneRoutine()
        {
            if (string.IsNullOrWhiteSpace(_sceneName))
            {
                Debug.LogError("[Scene] _sceneName 为空", this);
                yield break;
            }

            AsyncOperation op = SceneManager.LoadSceneAsync(_sceneName);
            if (op == null)
            {
                // 最常见的原因：场景没有加进 Build Settings
                Debug.LogError($"[Scene] 无法加载 {_sceneName}，检查它是否在 Build Settings 的 Scenes In Build 里", this);
                yield break;
            }

            // 先别激活，等进度条走完
            op.allowSceneActivation = false;
            _lastLoggedProgress = -1f;
            SetProgress(0f);

            // 注意：allowSceneActivation = false 时 isDone 永远是 false，
            // 所以循环条件必须用 progress，不能用 isDone
            while (op.progress < 0.9f)
            {
                // progress 到 0.9 就停住，除以 0.9 映射到 0~1
                SetProgress(op.progress / 0.9f);
                yield return null;
            }

            SetProgress(1f);
            Debug.Log($"[Scene] 加载完成，等待激活：{_sceneName}", this);

            // 真实项目里这里通常等玩家点「开始」或播完过场动画
            yield return new WaitForSeconds(0.5f);

            op.allowSceneActivation = true;   // 真正切场景（本对象会被销毁）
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
