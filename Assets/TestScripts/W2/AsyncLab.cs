using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace MiniSlice.TestScripts
{
    public class AsyncLab : MonoBehaviour
    {
        private async void Start()
        {
            Debug.Log($"Context = {SynchronizationContext.Current?.GetType().FullName}");
            Debug.Log($"[前] 线程={Thread.CurrentThread.ManagedThreadId} 帧={Time.frameCount}");

            await Task.Delay(100);

            Debug.Log($"[后] 线程={Thread.CurrentThread.ManagedThreadId} 帧={Time.frameCount}");
            Debug.Log($"[后] Context = {SynchronizationContext.Current?.GetType().FullName}");
        }
}
}
