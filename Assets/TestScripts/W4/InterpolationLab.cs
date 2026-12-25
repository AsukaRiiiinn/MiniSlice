using UnityEngine;

namespace MiniSlice.TestScripts.W4
{
    /// <summary>
    /// W4-D5 实验：为什么 Lerp 的 lerpFactor 每帧调用会依赖帧率，以及帧率无关的两种写法。
    ///
    /// 用法：
    ///   · Play 后右键组件点 ① ② 看 Console
    ///   · 把 _cube 和 _target 拖进来，点 ③ 可看 SmoothDamp 的实际跟随
    ///
    /// 三个结论：
    ///   · `pos = Lerp(pos, target, 0.1f)` 每帧一次 → 帧率越低，1 秒内迭代次数越少，走得更慢
    ///   · 帧率无关：用 SmoothDamp（自带阻尼模型）或 `t = 1 - exp(-k * dt)` 的指数插值
    ///   · 距离、旋转都适用：Slerp 也一样，不能每帧传固定 t
    /// </summary>
    public sealed class InterpolationLab : MonoBehaviour
    {
        [Header("实时跟随（③ 用）")]
        [SerializeField] private Transform _cube;
        [SerializeField] private Transform _target;
        [SerializeField] private float _smoothTime = 0.2f;

        [Header("模拟参数")]
        [Tooltip("每帧 Lerp 的固定系数（错误用法）")]
        [SerializeField] private float _lerpFactorPerFrame = 0.1f;
        [Tooltip("指数插值的锐度 k（1/秒）")]
        [SerializeField] private float _sharpness = 10f;

        private Vector3 _velocity;
        private bool _follow;

        // ───────────────────── ① 帧率依赖 ─────────────────────

        [ContextMenu("① Lerp 每帧固定系数：1 秒后的差距")]
        public void TestLerpFrameRate()
        {
            Vector3 from = Vector3.zero;
            Vector3 to = Vector3.forward * 10f;

            // 同样跑 1 秒：60fps 迭代 60 次，30fps 迭代 30 次
            Vector3 p60 = from;
            for (int i = 0; i < 60; i++)
                p60 = Vector3.Lerp(p60, to, _lerpFactorPerFrame);

            Vector3 p30 = from;
            for (int i = 0; i < 30; i++)
                p30 = Vector3.Lerp(p30, to, _lerpFactorPerFrame);

            float remain60 = Vector3.Distance(p60, to);
            float remain30 = Vector3.Distance(p30, to);

            Debug.Log($"[Lerp] 每帧系数 {_lerpFactorPerFrame}，跑 1 秒：", this);
            Debug.Log($"  60fps（60 次）：位置 {p60.z:F3}，剩 {remain60:F3}", this);
            Debug.Log($"  30fps（30 次）：位置 {p30.z:F3}，剩 {remain30:F3}", this);
            Debug.Log("[Lerp] 同样 1 秒，30fps 走得更少 → 帧率越低越慢。" +
                      "**固定 t 的 Lerp 不是帧率无关的**", this);
        }

        // ───────────────────── ② 帧率无关 ─────────────────────

        [ContextMenu("② 帧率无关：SmoothDamp vs 指数 Lerp")]
        public void TestFrameRateIndependent()
        {
            float end = 10f;

            // SmoothDamp：定义里带 dt，自带阻尼模型
            float sd60 = 0f;
            float v60 = 0f;
            for (int i = 0; i < 60; i++)
                sd60 = Mathf.SmoothDamp(sd60, end, ref v60, _smoothTime, Mathf.Infinity, 1f / 60f);

            float sd30 = 0f;
            float v30 = 0f;
            for (int i = 0; i < 30; i++)
                sd30 = Mathf.SmoothDamp(sd30, end, ref v30, _smoothTime, Mathf.Infinity, 1f / 30f);

            // 指数插值：t = 1 - exp(-k*dt)，对同样的时间累计量相等（数学上）
            float e60 = 0f;
            for (int i = 0; i < 60; i++)
                e60 = Mathf.Lerp(e60, end, 1f - Mathf.Exp(-_sharpness * (1f / 60f)));

            float e30 = 0f;
            for (int i = 0; i < 30; i++)
                e30 = Mathf.Lerp(e30, end, 1f - Mathf.Exp(-_sharpness * (1f / 30f)));

            Debug.Log($"[帧率无关] 1 秒后（目标 {end}）：", this);
            Debug.Log($"  SmoothDamp  60fps = {sd60:F3}，30fps = {sd30:F3}", this);
            Debug.Log($"  指数 Lerp   60fps = {e60:F3}，30fps = {e30:F3}（数学上应相等）", this);
            Debug.Log("[帧率无关] 注意：SmoothDamp 还依赖 smoothTime 和速度状态；" +
                      "指数插值是纯数学，不依赖速度", this);
        }

        // ───────────────────── ③ 实时跟随 ─────────────────────

        [ContextMenu("③ 开始实时跟随（SmoothDamp）")]
        public void StartFollow()
        {
            if (_cube == null || _target == null)
            {
                Debug.LogWarning("[插值] 需要 _cube 和 _target", this);
                return;
            }

            _follow = true;
            _velocity = Vector3.zero;
            Debug.Log("[插值] 已开始跟随", this);
        }

        [ContextMenu("停止跟随")]
        public void StopFollow()
        {
            _follow = false;
            Debug.Log("[插值] 已停止跟随", this);
        }

        private void Update()
        {
            if (!_follow || _cube == null || _target == null) return;

            _cube.position = Vector3.SmoothDamp(
                _cube.position, _target.position, ref _velocity, _smoothTime,
                Mathf.Infinity, Time.deltaTime);
        }

        // ───────────────────── ④ 错误写法对照 ─────────────────────

        [ContextMenu("④ 错误写法：Update 里固定 t 的 Lerp")]
        public void TestWrongUpdateLerp()
        {
            Debug.Log("[错误] 如果你在 Update 里写：", this);
            Debug.Log("        _cube.position = Vector3.Lerp(_cube.position, _target.position, 0.1f);", this);
            Debug.Log("[错误] 换低帧率/卡顿一下，物体速度就变了。正确做法：", this);
            Debug.Log("        t = 1 - Mathf.Exp(-k * Time.deltaTime);", this);
            Debug.Log("        _cube.position = Vector3.Lerp(_cube.position, _target.position, t);", this);
            Debug.Log("    或者直接用 Vector3.SmoothDamp 并传入 Time.deltaTime", this);
        }

        private void OnDrawGizmos()
        {
            if (_cube == null || _target == null) return;

            Gizmos.color = Color.gray;
            Gizmos.DrawLine(_cube.position, _target.position);

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(_target.position, 0.2f);
        }
    }
}
