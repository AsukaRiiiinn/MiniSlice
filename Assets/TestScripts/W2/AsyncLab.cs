using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace MiniSlice.TestScripts
{
    /// <summary>
    /// W2 异步实验台。
    ///
    /// Start 里跑的是「await 前后线程/帧号」的基础实验；
    /// 三个 ContextMenu 是今天的死锁实验，分别验证：
    ///   1. 捕获上下文 + 主线程 Wait  → 续体回不来（超时）
    ///   2. ConfigureAwait(false)      → 续体跑在线程池（能完成）
    ///   3. 纯线程池任务 + 主线程 .Result → 不会死（因为没有需要回主线程的续体）
    ///
    /// ⚠️ 这三个实验都会阻塞主线程（默认 1 秒），编辑器会卡一下，属正常现象。
    /// ⚠️ 千万不要把带超时的 Wait 改成无参 Wait()——那才是真死锁，只能强杀编辑器。
    /// </summary>
    public class AsyncLab : MonoBehaviour
    {
        [Header("死锁实验")]
        [Tooltip("等待超时（毫秒）。主线程会被阻塞这么久，别设太大")]
        [SerializeField] private int _waitTimeoutMs = 1000;

        private async void Start()
        {
            Debug.Log($"Context = {SynchronizationContext.Current?.GetType().FullName}");
            Debug.Log($"[前] 线程={Thread.CurrentThread.ManagedThreadId} 帧={Time.frameCount}");

            await Task.Delay(100);

            Debug.Log($"[后] 线程={Thread.CurrentThread.ManagedThreadId} 帧={Time.frameCount}");
            Debug.Log($"[后] Context = {SynchronizationContext.Current?.GetType().FullName}");
        }

        // ───────────── 实验 1：死锁（超时验证） ─────────────

        [ContextMenu("1. 死锁：主线程 Wait 一个要回主线程的任务")]
        public void TestDeadlock()
        {
            Debug.Log($"[1] 主线程 {Thread.CurrentThread.ManagedThreadId}，开始 Wait({_waitTimeoutMs}ms)");

            Task task = DelayThenLogAsync("1", captureContext: true);

            // 关键：Wait 期间主线程被占着，续体排在 SynchronizationContext 队列里出不来
            bool completed = task.Wait(_waitTimeoutMs);

            Debug.Log($"[1] {_waitTimeoutMs}ms 内完成？{completed}" +
                      "（期望 False：续体要回主线程，而主线程正卡在 Wait 上）");
            Debug.Log("[1] 往下看：Wait 返回后，下一帧会补打一条「续体执行」——说明它没死，只是在等");
        }

        // ───────────── 实验 2：ConfigureAwait(false) 对照 ─────────────

        [ContextMenu("2. 对照：ConfigureAwait(false) 让续体跑在线程池")]
        public void TestConfigureAwaitFalse()
        {
            Debug.Log($"[2] 主线程 {Thread.CurrentThread.ManagedThreadId}");

            Task task = DelayThenLogAsync("2", captureContext: false);
            bool completed = task.Wait(_waitTimeoutMs);

            Debug.Log($"[2] {_waitTimeoutMs}ms 内完成？{completed}（期望 True）");
            Debug.Log("[2] 再看「续体执行」那行的线程 ID：不是主线程，说明它没排队等主线程");
        }

        // ───────────── 实验 3：纯线程池任务，不会死 ─────────────

        [ContextMenu("3. 对照：纯线程池任务 .Result 不会死")]
        public void TestPureThreadPoolResult()
        {
            Debug.Log($"[3] 主线程 {Thread.CurrentThread.ManagedThreadId}，开始 .Result");

            Task<int> task = Task.Run(() =>
            {
                Thread.Sleep(100);
                return 42;
            });

            // 这个任务完全不需要回主线程，所以主线程阻塞等它也不会死
            Debug.Log($"[3] 结果 = {task.Result}（期望 42）");
        }

        // ───────────── 公共：一个会「回主线程」的异步方法 ─────────────

        private async Task DelayThenLogAsync(string tag, bool captureContext)
        {
            if (captureContext)
            {
                // 默认：捕获当前 SynchronizationContext（Unity 的主线程上下文）
                await Task.Delay(100);
            }
            else
            {
                // 不捕获上下文：续体留在哪个线程就在哪继续
                await Task.Delay(100).ConfigureAwait(false);
            }

            Debug.Log($"[{tag}] 续体执行：线程={Thread.CurrentThread.ManagedThreadId} 帧={Time.frameCount}");
        }
    }
}
