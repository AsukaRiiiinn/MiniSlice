using UnityEngine;

namespace MiniSlice.TestScripts.W4
{
    /// <summary>
    /// W4-D3 实验：四元数乘法顺序 / LookRotation / Slerp vs Lerp / 万向锁 / 欧拉角读回。
    ///
    /// 用法：挂到场景任意对象上 → Play → 右键组件依次点 ①~⑤ 看 Console。
    ///
    /// 四个结论：
    ///   · q1 * q2 表示「先转 q2，再转 q1」（右乘先作用）
    ///   · Quaternion.Euler 的旋转顺序是 Z → X → Y（代码里 z 先转）
    ///   · pitch = ±90° 时 yaw 和 roll 等价 —— 这就是万向锁
    ///   · 同一个旋转的欧拉角表示不唯一，读回来可能和你写进去的不一样
    /// </summary>
    public sealed class QuaternionLab : MonoBehaviour
    {
        [Header("LookRotation 用")]
        [SerializeField] private Vector3 _lookDirection = new Vector3(1f, 0f, 1f);

        // ───────────────────── ① 乘法顺序 ─────────────────────

        [ContextMenu("① 乘法顺序：q1*q2 ≠ q2*q1")]
        public void TestMultiplyOrder()
        {
            Quaternion yaw = Quaternion.Euler(0f, 90f, 0f);     // 绕 Y 转 90°
            Quaternion pitch = Quaternion.Euler(90f, 0f, 0f);   // 绕 X 转 90°
            Vector3 v = Vector3.forward;

            Vector3 a = (yaw * pitch) * v;
            Vector3 b = (pitch * yaw) * v;

            Debug.Log($"[顺序] yaw * pitch 作用在 {v} = {a}", this);
            Debug.Log($"[顺序] pitch * yaw 作用在 {v} = {b}", this);
            Debug.Log("[顺序] 两者不同 → 四元数乘法不满足交换律", this);
            Debug.Log("[顺序] (yaw * pitch) * v == yaw * (pitch * v)：右乘的**先**作用", this);

            // 验证结合律：先算 q1*q2 再乘 v，和先算 q2*v 再乘 q1 一样
            Vector3 chained = yaw * (pitch * v);
            Debug.Log($"[顺序] 链式验证 yaw * (pitch * v) = {chained}（应等于上面第一个结果）", this);
        }

        // ───────────────────── ② LookRotation ─────────────────────

        [ContextMenu("② LookRotation：forward 对齐目标方向")]
        public void TestLookRotation()
        {
            Vector3 dir = _lookDirection.normalized;

            if (dir.sqrMagnitude < 0.0001f)
            {
                Debug.LogWarning("[Look] 方向是零向量，LookRotation 无意义", this);
                return;
            }

            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            Vector3 forward = look * Vector3.forward;

            Debug.Log($"[Look] 方向 {dir} → 四元数前向 {forward}，误差角 {Vector3.Angle(dir, forward):F3}°", this);
            Debug.Log($"[Look] 变换后的 up = {look * Vector3.up}（应接近 Vector3.up）", this);

            if (Mathf.Abs(dir.y) > 0.999f)
            {
                Debug.LogWarning("[Look] 方向与 up 平行时 LookRotation 无解，Unity 会报错", this);
            }

            Debug.Log("[Look] 常用来：把方向向量变成朝向（盯目标 / 转身 / 相机看向某点）", this);
        }

        // ───────────────────── ③ Slerp vs Lerp ─────────────────────

        [ContextMenu("③ Slerp vs Lerp：t=0.25 时的角度")]
        public void TestSlerpVsLerp()
        {
            Quaternion from = Quaternion.identity;
            Quaternion to = Quaternion.Euler(0f, 90f, 0f);
            float t = 0.25f;

            Quaternion slerped = Quaternion.Slerp(from, to, t);
            Quaternion lerped = Quaternion.Lerp(from, to, t);

            float slerpAngle = Quaternion.Angle(from, slerped);
            float lerpAngle = Quaternion.Angle(from, lerped);

            Debug.Log($"[插值] 0° → 90°，t = {t}", this);
            Debug.Log($"[插值] Slerp：{slerpAngle:F2}°（应为 22.5°，角度匀速）", this);
            Debug.Log($"[插值] Lerp ：{lerpAngle:F2}°（略偏小，分量线性插值后长度不守恒）", this);
            Debug.Log("[插值] 表现：Slerp 走大圆弧、恒速；Lerp 走直线、在中间会略微变慢", this);
        }

        // ───────────────────── ④ 万向锁 ─────────────────────

        [ContextMenu("④ 万向锁：pitch=90° 时 yaw 和 roll 等价")]
        public void TestGimbalLock()
        {
            Quaternion a = Quaternion.Euler(90f, 30f, 0f);   // pitch 90, yaw 30
            Quaternion b = Quaternion.Euler(90f, 0f, 30f);   // pitch 90, roll 30

            float angle = Quaternion.Angle(a, b);

            Debug.Log($"[万向锁] Euler(90,30,0) 与 Euler(90,0,30) 的夹角 = {angle:F4}°", this);
            Debug.Log("[万向锁] ≈ 0° → 两个不同的欧拉角输入得到**同一个**旋转，yaw 和 roll 变成同一个自由度", this);
            Debug.Log("[万向锁] 现象：抬头 90° 后，再改 yaw 你看不出效果（和改 roll 一样）", this);
            Debug.Log("[万向锁] 四元数内部没有这问题，但 Quaternion.Euler 进出时仍会经过欧拉角", this);
        }

        // ───────────────────── ⑤ 欧拉角读回 ─────────────────────

        [ContextMenu("⑤ 欧拉角读回：读出来和你写的不一样")]
        public void TestEulerReadback()
        {
            Quaternion q = Quaternion.Euler(90f, 30f, 0f);
            Vector3 readBack = q.eulerAngles;

            Debug.Log($"[读回] 写入 Euler(90, 30, 0) → 读回 {readBack}", this);
            Debug.Log($"[读回] 同一个 q 的另一种合法写法：{Quaternion.Euler(90f, 0f, 30f).eulerAngles}", this);
            Debug.Log($"[读回] 两者四元数夹角 = {Quaternion.Angle(q, Quaternion.Euler(90f, 0f, 30f)):F4}°（同一个朝向）", this);

            // 另一个常见坑：角度归一化到 0~360
            Quaternion q2 = Quaternion.Euler(0f, -90f, 0f);
            Debug.Log($"[读回] 写入 y = -90 → 读回 y = {q2.eulerAngles.y:F1}（归一化到 0~360）", this);
            Debug.Log("[读回] 所以**不要**用 eulerAngles 做角度差 / 累加；用 Quaternion.Angle 或自己存 yaw/pitch", this);
        }
    }
}
