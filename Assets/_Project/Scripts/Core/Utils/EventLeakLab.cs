using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace MiniSlice.Core.Utils
{
    /// <summary>
    /// 实验 10：用 WeakReference 证明「事件不注销 = 内存泄漏」。
    ///
    /// 用法：挂到场景里任一 GameObject 上，Play 后看 Console；
    ///       或在 Inspector 里右键组件 → 菜单单独跑某一项。
    ///
    /// 预期：
    ///   泄漏版 → 监听者还活着 = True，并且仍能收到事件
    ///   修复版 → 监听者还活着 = False，事件发出去没人接
    /// </summary>
    public class EventLeakLab : MonoBehaviour
    {
        // 静态事件：生命周期和 AppDomain 一样长，是泄漏的重灾区
        public static event Action<int> OnTick;

        private void Start()
        {
            Debug.Log("================ 实验 10：事件泄漏验证 ================");
            RunLeak();
            RunFixed();
            Debug.Log("================ 实验 10 结束 ================");
        }

        [ContextMenu("1. 演示泄漏（订阅后不注销）")]
        public void RunLeak()
        {
            Debug.Log("---- [泄漏版] 订阅静态事件，然后丢弃引用 ----");

            WeakReference weak = CreateAndDropListener(unsubscribe: false);

            FullGc();
            Debug.Log($"     监听者还活着？ {weak.IsAlive}   （期望 True，说明被事件「拉住」了）");

            // 再发一次事件：如果它还能收到，就证明对象确实没被回收，而且还在干活
            OnTick?.Invoke(1);

            // 实验室清理，避免污染后面的实验（真实项目里这就是"记得注销"）
            OnTick = null;
        }

        [ContextMenu("2. 正确注销（修复版）")]
        public void RunFixed()
        {
            Debug.Log("---- [修复版] 订阅 → 注销 → 丢弃引用 ----");

            WeakReference weak = CreateAndDropListener(unsubscribe: true);

            FullGc();
            Debug.Log($"     监听者还活着？ {weak.IsAlive}   （期望 False，说明正常回收）");

            OnTick?.Invoke(2);
            Debug.Log("     若上一行没有任何输出，说明监听者确实不复存在了");

            OnTick = null;
        }

        /// <summary>
        /// 关键：把「创建对象」和「丢弃引用」放进独立方法。
        /// 如果写在同一个方法里，JIT 可能延长局部变量生命周期，
        /// 导致对象被误判为"还在用"，测出来的结果是假的。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference CreateAndDropListener(bool unsubscribe)
        {
            Listener listener = new Listener();            // 强引用
            WeakReference weak = new WeakReference(listener);   // 弱引用：不阻止回收，只用来观察

            OnTick += listener.Handle;                // 订阅（事件源持有 listener）
            if (unsubscribe)
                OnTick -= listener.Handle;            // 正确注销

            listener = null;                          // 业务上认为"用完了"
            return weak;
        }

        private static void FullGc()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        /// <summary>被测对象：普通 C# 类，避免 MonoBehaviour 和 Unity 内部引用干扰。</summary>
        private sealed class Listener
        {
            public void Handle(int value)
            {
                Debug.Log($"     >>> Listener 收到事件 {value}，说明它没被回收");
            }
        }
    }
}
