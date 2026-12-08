using System.Collections;
using UnityEngine;

namespace MiniSlice.TestScripts.W2
{
    /// <summary>
    /// 执行顺序实验：把 MonoBehaviour 的每个生命周期回调 + 协程恢复点打进 Console，
    /// 用帧号自己验证「谁先谁后」。
    ///
    /// 用法：挂到场景里任意 GameObject，Play，看 Console。
    ///
    /// 观察清单（建议先在纸上写你的猜测，再对照输出）：
    ///   1. Awake / OnEnable 是否都在 Start 之前？
    ///   2. StartCoroutine 之后，协程体是「同步执行到第一个 yield」，还是下一帧才开始？
    ///   3. yield return null 的恢复点：在 Update 之后、LateUpdate 之前？
    ///   4. FixedUpdate 一帧可能 0 次也可能多次（和帧率、Fixed Timestep 有关）
    ///   5. WaitForEndOfFrame 是否晚于 LateUpdate（渲染之后）
    ///
    /// 想看 Script Execution Order 的话：再建一个同类脚本，在
    /// Project Settings → Script Execution Order 里给它设 -100 / +100，对比日志先后。
    /// </summary>
    public sealed class OrderLab : MonoBehaviour
    {
        [Tooltip("是否在 OnGUI 里也打日志（每帧多次调用，比较吵）")]
        [SerializeField] private bool _logOnGui;

        [Tooltip("是否跑协程链路")]
        [SerializeField] private bool _probeCoroutine = true;

        private int _guiLoggedFrame = -1;

        private void Awake() => Log("Awake");
        private void OnEnable() => Log("OnEnable");

        private void Start()
        {
            Log("Start");

            if (_probeCoroutine) StartCoroutine(Probe());
        }

        private void FixedUpdate() => Log("FixedUpdate");
        private void Update() => Log("Update");
        private void LateUpdate() => Log("LateUpdate");

        private void OnGUI()
        {
            if (!_logOnGui) return;

            // OnGUI 每帧会走 Layout / Repaint 等多个事件，只在 Layout 打一次，避免刷屏
            if (Event.current == null || Event.current.type != EventType.Layout) return;
            if (_guiLoggedFrame == Time.frameCount) return;

            _guiLoggedFrame = Time.frameCount;
            Log("OnGUI(Layout)");
        }

        private IEnumerator Probe()
        {
            Log("Coroutine/开始执行（注意：这一步是同步发生的）");

            yield return null;
            Log("Coroutine/恢复于 yield return null");

            yield return new WaitForFixedUpdate();
            Log("Coroutine/恢复于 WaitForFixedUpdate");

            yield return new WaitForEndOfFrame();
            Log("Coroutine/恢复于 WaitForEndOfFrame");

            yield return new WaitForSeconds(0.1f);
            Log("Coroutine/恢复于 WaitForSeconds(0.1)");
        }

        private void OnDisable() => Log("OnDisable");
        private void OnDestroy() => Log("OnDestroy");

        private void Log(string evt)
        {
            // 实验代码：字符串插值会产生分配，这里不关心
            Debug.Log($"[F{Time.frameCount,4} t={Time.time:F3} dt={Time.deltaTime:F4}] {evt}", this);
        }
    }
}
