using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Profiling;
using Debug = UnityEngine.Debug;

namespace MiniSlice.TestScripts.W3
{
    /// <summary>
    /// W3-D1 实验：三种「调用一个方法」的方式，比一比开销。
    ///
    ///   1. 直接调用    —— 编译期绑定
    ///   2. SendMessage —— 按名字反射查找，字符串查找 + 缓存
    ///   3. 缓存委托    —— 委托调用，几乎等于直接调用
    ///
    /// 用法：挂到场景任意对象，Play 后右键组件 → 跑一次对比；看 Console 和 Profiler。
    ///
    /// 预期：SendMessage 比直接调用慢一到两个数量级（编辑器和真机都慢，IL2CPP 也快不了多少）。
    /// </summary>
    public sealed class MessageLab : MonoBehaviour
    {
        [Tooltip("每组调用的次数")]
        [SerializeField] private int _iterations = 10000;

        private Action _cachedDelegate;
        private int _sink;

        private void Awake()
        {
            // 委托只创建一次，之后每次调用不分配
            _cachedDelegate = Target;
        }

        [ContextMenu("跑一次对比")]
        public void Run()
        {
            if (_iterations <= 0) _iterations = 1;

            // 预热：让 JIT 把三种路径都编译、让 Unity 内部缓存好方法表
            Target();
            SendMessage("Target", SendMessageOptions.DontRequireReceiver);
            _cachedDelegate();

            // ① 直接调用
            Stopwatch sw = Stopwatch.StartNew();
            Profiler.BeginSample("Lab/Message/Direct");
            for (var i = 0; i < _iterations; i++) Target();
            Profiler.EndSample();
            sw.Stop();
            double directMs = sw.Elapsed.TotalMilliseconds;

            // ② SendMessage
            sw.Restart();
            Profiler.BeginSample("Lab/Message/SendMessage");
            for (var i = 0; i < _iterations; i++)
                SendMessage("Target", SendMessageOptions.DontRequireReceiver);
            Profiler.EndSample();
            sw.Stop();
            double sendMs = sw.Elapsed.TotalMilliseconds;

            // ③ 缓存委托
            sw.Restart();
            Profiler.BeginSample("Lab/Message/CachedDelegate");
            for (var i = 0; i < _iterations; i++) _cachedDelegate();
            Profiler.EndSample();
            sw.Stop();
            double delegateMs = sw.Elapsed.TotalMilliseconds;

            Debug.Log(
                $"[MessageLab] N = {_iterations}\n" +
                $"  直接调用     {directMs,8:F2} ms   {NsPerCall(directMs):F0} ns/次\n" +
                $"  SendMessage  {sendMs,8:F2} ms   {NsPerCall(sendMs):F0} ns/次   ×{sendMs / directMs:F0} 倍\n" +
                $"  缓存委托     {delegateMs,8:F2} ms   {NsPerCall(delegateMs):F0} ns/次\n" +
                $"  _sink = {_sink}（防止优化掉调用）", this);
        }

        private double NsPerCall(double totalMs)
        {
            return totalMs * 1_000_000.0 / _iterations;
        }

        /// <summary>
        /// 被调用的目标方法。
        /// 禁掉内联：否则「直接调用」会被编译器优化到 0 ns，对比不公平。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Target()
        {
            _sink++;
        }
    }
}
