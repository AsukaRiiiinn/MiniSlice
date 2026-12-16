using System;
using System.Collections;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace MiniSlice.TestScripts.W3
{
    /// <summary>
    /// W3-D3 实验：Prefab 变体 / Instantiate 开销 / 场景 Additive 加载。
    ///
    /// 用法：挂到场景任意对象，按需填字段，右键组件选菜单。
    ///   ① 变体对照：需要 _basePrefab + _variantPrefab 两个引用
    ///   ② 实例化开销：需要 _prefab（任意 prefab 都行）
    ///   ③ 场景加载：需要 _additiveScene 在 Build Settings 里
    ///
    /// 说明：GC Alloc 用 Profiler 看，这个脚本只量「耗时」。
    /// </summary>
    public sealed class PrefabLab : MonoBehaviour
    {
        [Header("① 变体对照（两个引用）")]
        [Tooltip("原 prefab")]
        [SerializeField] private GameObject _basePrefab;
        [Tooltip("它的变体：改过某个字段的那个")]
        [SerializeField] private GameObject _variantPrefab;

        [Header("② 实例化开销")]
        [SerializeField] private GameObject _prefab;
        [SerializeField] private int _iterations = 1000;

        [Header("③ 场景加载（Additive）")]
        [Tooltip("必须在 Build Settings 里")]
        [SerializeField] private string _additiveScene = "";

        private bool _sceneLoaded;

        // ───────────────────── ① 变体对照 ─────────────────────

        [ContextMenu("① 变体对照：各实例化一个")]
        public void CompareVariant()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[PrefabLab] 请在 Play 模式下点菜单（编辑模式下 Instantiate 会把对象丢进场景）", this);
                return;
            }

            if (_basePrefab == null || _variantPrefab == null)
            {
                Debug.LogError("[PrefabLab] 需要同时填 _basePrefab 和 _variantPrefab", this);
                return;
            }

            GameObject a = Instantiate(_basePrefab, new Vector3(-1f, 0f, 0f), Quaternion.identity);
            GameObject b = Instantiate(_variantPrefab, new Vector3(1f, 0f, 0f), Quaternion.identity);

            a.name = "Base instance";
            b.name = "Variant instance";

            Debug.Log($"[变体] 原 prefab 实例：{a.name}，来源 {_basePrefab.name}（{_basePrefab.GetEntityId()}）", this);
            Debug.Log($"[变体] 变体实例：{b.name}，来源 {_variantPrefab.name}（{_variantPrefab.GetEntityId()}）", this);
            Debug.Log("[变体] 在 Project 里选中两个 prefab 对比 Inspector：变体里改过的字段会显示成**粗体/蓝色**", this);
            Debug.Log("[变体] 变体只存差异，不复制资源 —— 所以它和原 prefab 共用一份资源引用", this);
        }

        // ───────────────────── ② 实例化开销 ─────────────────────

        [ContextMenu("② 实例化开销：Instantiate vs new GameObject")]
        public void BenchmarkInstantiate()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[PrefabLab] 请在 Play 模式下点菜单", this);
                return;
            }

            if (_prefab == null)
            {
                Debug.LogError("[PrefabLab] 需要填 _prefab", this);
                return;
            }

            if (_iterations <= 0) _iterations = 1;

            // 预热：第一次会触发 prefab 的资源加载/Awake 缓存
            GameObject warmA = Instantiate(_prefab);
            GameObject warmB = new GameObject("warm");
            Destroy(warmA);
            Destroy(warmB);

            Stopwatch sw = Stopwatch.StartNew();

            GameObject[] prefabInstances = new GameObject[_iterations];
            for (int i = 0; i < _iterations; i++)
                prefabInstances[i] = Instantiate(_prefab);

            sw.Stop();
            double prefabMs = sw.Elapsed.TotalMilliseconds;

            sw.Restart();
            GameObject[] plainInstances = new GameObject[_iterations];
            for (int i = 0; i < _iterations; i++)
                plainInstances[i] = new GameObject("plain");

            sw.Stop();
            double plainMs = sw.Elapsed.TotalMilliseconds;

            for (int i = 0; i < _iterations; i++)
            {
                if (prefabInstances[i] != null) Destroy(prefabInstances[i]);
                if (plainInstances[i] != null) Destroy(plainInstances[i]);
            }

            Debug.Log(
                $"[Instantiate] N = {_iterations}\n" +
                $"  实例化 prefab      {prefabMs,7:F2} ms   {prefabMs * 1_000_000.0 / _iterations:F1} ns/个\n" +
                $"  new GameObject()   {plainMs,7:F2} ms   {plainMs * 1_000_000.0 / _iterations:F1} ns/个\n" +
                $"  倍数 = {prefabMs / Math.Max(0.0001, plainMs):F1} 倍\n" +
                $"  ← GC Alloc 用 Profiler 看：两者都分配，prefab 更多（组件 + Awake + 材质实例…）", this);
        }

        // ───────────────────── ③ 场景 Additive 加载 ─────────────────────

        [ContextMenu("③ 异步 Additive 加载")]
        public void LoadSceneAdditive()
        {
            StartCoroutine(LoadAdditiveRoutine());
        }

        private IEnumerator LoadAdditiveRoutine()
        {
            if (string.IsNullOrWhiteSpace(_additiveScene))
            {
                Debug.LogError("[PrefabLab] 需要填 _additiveScene", this);
                yield break;
            }

            AsyncOperation op = SceneManager.LoadSceneAsync(_additiveScene, LoadSceneMode.Additive);
            if (op == null)
            {
                Debug.LogError($"[PrefabLab] 找不到场景 {_additiveScene}（是否在 Build Settings 里？）", this);
                yield break;
            }

            op.allowSceneActivation = false;

            // 注意：allowSceneActivation=false 时 progress 只到 0.9
            while (op.progress < 0.9f)
                yield return null;

            Debug.Log($"[Additive] {_additiveScene} 加载完成，进度 {op.progress:F2}，现在激活…", this);
            op.allowSceneActivation = true;
            yield return op;

            _sceneLoaded = true;
            Scene scene = SceneManager.GetSceneByName(_additiveScene);
            Debug.Log($"[Additive] 已激活：{scene.name}，isLoaded={scene.isLoaded}，" +
                      $"当前场景数={SceneManager.sceneCount}", this);
        }

        [ContextMenu("③ 卸载 Additive 场景")]
        public void UnloadSceneAdditive()
        {
            if (!_sceneLoaded || string.IsNullOrWhiteSpace(_additiveScene))
            {
                Debug.LogWarning("[PrefabLab] 没有可卸载的场景", this);
                return;
            }

            SceneManager.UnloadSceneAsync(_additiveScene);
            _sceneLoaded = false;
            Debug.Log($"[Additive] 正在卸载 {_additiveScene}", this);
        }

        [ContextMenu("③ 同步加载（对照）")]
        public void LoadSceneSync()
        {
            if (string.IsNullOrWhiteSpace(_additiveScene))
            {
                Debug.LogError("[PrefabLab] 需要填 _additiveScene", this);
                return;
            }

            SceneManager.LoadScene(_additiveScene, LoadSceneMode.Additive);
            Debug.Log("[Additive] 同步加载会阻塞主线程，这就是为什么需要 AsyncOperation", this);
        }
    }
}
