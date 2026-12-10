using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace MiniSlice.TestScripts
{
    /// <summary>
    /// W2-D4 实验：同一个加载流程，分别用「协程」和「UniTask」实现，对比三件事：
    ///   1. 进度上报怎么写
    ///   2. 取消怎么传播（谁会抛 OperationCanceledException）
    ///   3. 取消之后，已经加载的那部分资源归谁释放
    ///
    /// 用法：挂到场景任意对象，在 Inspector 里右键组件，选对应的菜单项；看 Console。
    ///
    /// 结论预告（跑完自己验证）：
    ///   · 协程：取消要自己检查、自己 TrySetCanceled，忘一处就卡死
    ///   · UniTask：把 CancellationToken 传进 Delay 即可，取消自动抛异常
    ///   · 两者都**不会**自动回收已完成的部分 —— 这是业务要负责的
    /// </summary>
    public sealed class LoadingLab : MonoBehaviour
    {
        [Tooltip("总步数（模拟资源分块）")]
        [SerializeField] private int _stepCount = 3;

        [Tooltip("每步耗时（毫秒）")]
        [SerializeField] private int _stepDelayMs = 100;

        [Tooltip("在第几步抛异常，-1 表示不抛（模拟加载失败）")]
        [SerializeField] private int _failAtStep = -1;

        private readonly List<float> _progressLog = new List<float>(16);

        // ───────────────────────── 菜单入口 ─────────────────────────

        [ContextMenu("1. 协程版 · 正常跑")]
        public void RunCoroutine() => Execute(useCoroutine: true, cancelAfterMs: -1).Forget();

        [ContextMenu("2. UniTask 版 · 正常跑")]
        public void RunUniTask() => Execute(useCoroutine: false, cancelAfterMs: -1).Forget();

        [ContextMenu("3. 协程版 · 150ms 后取消")]
        public void CancelCoroutine() => Execute(useCoroutine: true, cancelAfterMs: 150).Forget();

        [ContextMenu("4. UniTask 版 · 150ms 后取消")]
        public void CancelUniTask() => Execute(useCoroutine: false, cancelAfterMs: 150).Forget();

        // ───────────────────────── 统一调度 ─────────────────────────

        private async UniTask Execute(bool useCoroutine, int cancelAfterMs)
        {
            string label = useCoroutine ? "协程" : "UniTask";
            _progressLog.Clear();

            CancellationTokenSource cts = new CancellationTokenSource();
            if (cancelAfterMs > 0) cts.CancelAfter(cancelAfterMs);

            int loadedSteps = 0;

            try
            {
                bool ok = useCoroutine
                    ? await LoadByCoroutineAsync(cts.Token, step => loadedSteps = step)
                    : await LoadByUniTaskAsync(cts.Token, step => loadedSteps = step);

                Debug.Log($"[{label}] 完成 ok={ok}，进度点 = {FormatProgress()}");
            }
            catch (System.OperationCanceledException)
            {
                Debug.Log($"[{label}] 已取消，停在 {loadedSteps}/{_stepCount}，进度点 = {FormatProgress()}");
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[{label}] 失败：{ex.Message}，停在 {loadedSteps}/{_stepCount}");
            }
            finally
            {
                // 关键问题：取消/失败后，前面 loadedSteps 个资源归谁释放？
                if (loadedSteps < _stepCount) ReleasePartial(loadedSteps);
                cts.Dispose();
            }
        }

        // ───────────────────────── 协程版 ─────────────────────────

        /// <summary>协程没有返回值，用 TaskCompletionSource 把它包装成可 await 的 Task。</summary>
        private Task<bool> LoadByCoroutineAsync(CancellationToken ct, System.Action<int> onStepDone)
        {
            TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
            StartCoroutine(LoadRoutine(tcs, ct, onStepDone));
            return tcs.Task;
        }

        private IEnumerator LoadRoutine(TaskCompletionSource<bool> tcs, CancellationToken ct, System.Action<int> onStepDone)
        {
            for (int step = 0; step < _stepCount; step++)
            {
                // ① 协程版的取消：必须自己检查，没有“自动传播”这回事
                if (ct.IsCancellationRequested)
                {
                    tcs.TrySetCanceled(ct);
                    yield break;
                }

                yield return new WaitForSeconds(_stepDelayMs / 1000f);

                // ② 异常也要自己接住，否则会静默死掉
                if (step == _failAtStep)
                {
                    tcs.TrySetException(new System.Exception($"第 {step} 步加载失败"));
                    yield break;
                }

                onStepDone(step + 1);
                ReportProgress(step);
            }

            tcs.TrySetResult(true);
        }

        // ───────────────────────── UniTask 版 ─────────────────────────

        private async UniTask<bool> LoadByUniTaskAsync(CancellationToken ct, System.Action<int> onStepDone)
        {
            for (int step = 0; step < _stepCount; step++)
            {
                // ① UniTask 版的取消：把 token 传下去，取消时自动抛 OperationCanceledException
                await UniTask.Delay(_stepDelayMs, cancellationToken: ct);

                if (step == _failAtStep)
                    throw new System.Exception($"第 {step} 步加载失败");

                onStepDone(step + 1);
                ReportProgress(step);
            }

            return true;
        }

        // ───────────────────────── 公共部分 ─────────────────────────

        private void ReportProgress(int step)
        {
            _progressLog.Add((step + 1) / (float)_stepCount);
        }

        private string FormatProgress()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < _progressLog.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append((_progressLog[i] * 100f).ToString("0"));
            }
            return sb.Length == 0 ? "（无）" : sb.ToString();
        }

        /// <summary>
        /// 回收「已加载但整体未完成」的部分。
        /// 现在只是打日志；W3 接 AB 之后，这里要 Unload 对应 bundle、释放已实例化的对象。
        /// </summary>
        private void ReleasePartial(int loadedSteps)
        {
            if (loadedSteps <= 0) return;
            Debug.Log($"       ↳ 回收已完成的 {loadedSteps} 个资源（真实项目里要卸载 AB / 销毁实例）");
        }
    }
}
