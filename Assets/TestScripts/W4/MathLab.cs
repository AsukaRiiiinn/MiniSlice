using UnityEngine;

namespace MiniSlice.TestScripts.W4
{
    /// <summary>
    /// W4-D1 实验：点乘 / 叉乘 / 投影 / 扇形视野 / 归一化陷阱。
    ///
    /// 用法：
    ///   1. 把脚本挂到场景对象上，_viewer 拖角色（或本对象）、_target 拖一个目标
    ///   2. Play 后右键组件，依次点 ①②③④ 看 Console
    ///   3. Scene 里看黄色扇形 + 绿/红连线（OnDrawGizmos 画的）
    ///
    /// 今天只需理解三件事：
    ///   · dot = |a||b|cosθ，大于 0 同向，等于 0 垂直，小于 0 反向
    ///   · 视野判定 = 距离比较 + dot 与 cos(半角) 比较
    ///   · **归一化不做**，dot 就不是 cos，判定会悄悄失效
    /// </summary>
    public sealed class MathLab : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField] private Transform _viewer;
        [SerializeField] private Transform _target;

        [Header("视野参数")]
        [Tooltip("视野全角（度）")]
        [SerializeField] private float _viewAngle = 60f;
        [SerializeField] private float _viewDistance = 10f;

        private void Awake()
        {
            if (_viewer == null) _viewer = transform;
        }

        // ───────────────────── ① 点乘的三个判据 ─────────────────────

        [ContextMenu("① 点乘：同向 / 垂直 / 反向")]
        public void TestDotBasics()
        {
            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;
            Vector3 back = Vector3.back;

            Debug.Log($"[Dot] forward·right   = {Vector3.Dot(forward, right),5:F2}   0 = 垂直", this);
            Debug.Log($"[Dot] forward·back    = {Vector3.Dot(forward, back),5:F2}   -1 = 反向", this);
            Debug.Log($"[Dot] forward·forward = {Vector3.Dot(forward, forward),5:F2}   1 = 同向", this);

            // 夹角公式：cosθ = dot / (|a||b|)，单位向量时直接 acos(dot)
            float cos = Vector3.Dot(forward, right);
            float angle = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
            Debug.Log($"[Dot] acos(dot) = {angle:F1}°；Vector3.Angle = {Vector3.Angle(forward, right):F1}°", this);
        }

        // ───────────────────── ② 扇形视野判定 ─────────────────────

        [ContextMenu("② 扇形视野判定：距离 + 角度")]
        public void TestFieldOfView()
        {
            if (_viewer == null || _target == null)
            {
                Debug.LogWarning("[FOV] 请先给 _viewer 和 _target 赋值", this);
                return;
            }

            Vector3 toTarget = _target.position - _viewer.position;
            float distance = toTarget.magnitude;

            if (distance < 0.0001f)
            {
                Debug.LogWarning("[FOV] 目标与观察者重合，方向无意义", this);
                return;
            }

            Vector3 direction = toTarget / distance;              // 归一化
            float halfAngle = _viewAngle * 0.5f;
            float cosHalf = Mathf.Cos(halfAngle * Mathf.Deg2Rad);

            float dot = Vector3.Dot(_viewer.forward, direction);
            bool inRange = distance <= _viewDistance;
            bool inAngle = dot >= cosHalf;

            Debug.Log($"[FOV] 距离 {distance:F2}/{_viewDistance} → {(inRange ? "范围内" : "超范围")}；" +
                      $"dot={dot:F3} vs cos({halfAngle:F1}°)={cosHalf:F3} → {(inAngle ? "角度内" : "角度外")}；" +
                      $"结论：{(inRange && inAngle ? "看得见" : "看不见")}", this);
        }

        // ───────────────────── ③ 投影 ─────────────────────

        [ContextMenu("③ 投影：Project / ProjectOnPlane")]
        public void TestProjection()
        {
            Vector3 normal = Vector3.up;
            Vector3 v = new Vector3(3f, 4f, 0f);

            Vector3 onNormal = Vector3.Project(v, normal);        // 投影到法线方向
            Vector3 onPlane = Vector3.ProjectOnPlane(v, normal);  // 投影到平面

            Debug.Log($"[Project] v = {v}，法线 = {normal}", this);
            Debug.Log($"[Project] 投影到法线 = {onNormal}（长度 {onNormal.magnitude:F2}）", this);
            Debug.Log($"[Project] 投影到平面 = {onPlane}（长度 {onPlane.magnitude:F2}）", this);
            Debug.Log($"[Project] 分解校验：onNormal + onPlane = {onNormal + onPlane}（应等于 v）", this);

            // 常用：把朝向压平到水平面（去掉 Y，用于相机相对移动 / 转身）
            Vector3 flat = Vector3.ProjectOnPlane(v, Vector3.up);
            Debug.Log($"[Project] 压平 Y：{flat}，长度 {flat.magnitude:F2}", this);
        }

        // ───────────────────── ④ 归一化陷阱 ─────────────────────

        [ContextMenu("④ 归一化陷阱")]
        public void TestNormalizationTrap()
        {
            Vector3 a = new Vector3(0f, 0f, 10f);   // 故意不归一化
            Vector3 b = new Vector3(0f, 0f, 1f);    // 故意不归一化

            float rawDot = Vector3.Dot(a, b);
            float unitDot = Vector3.Dot(a.normalized, b.normalized);

            Debug.Log($"[Trap] Dot(a,b) = {rawDot:F2}  ← 是 |a||b|cos，不是 cos", this);
            Debug.Log($"[Trap] Dot(a.normalized, b.normalized) = {unitDot:F2}  ← 这才是 cos", this);

            // 拿未归一化的 dot 直接和 cos 阈值比 —— 判定永远为真
            float cosHalf = Mathf.Cos(30f * Mathf.Deg2Rad);
            Debug.Log($"[Trap] 判定 Dot > cos30({cosHalf:F2})：原始 dot {rawDot:F2} → {rawDot >= cosHalf}" +
                      $"（永远为真，判定失效）", this);

            // 零向量：normalized 静默返回零，dot 恒为 0
            Vector3 zero = Vector3.zero;
            Debug.Log($"[Trap] zero.normalized = {zero.normalized}（不报错，dot 恒 0 → 永远\"不在角度内\"）", this);
            Debug.Log($"[Trap] a.normalized 在长度 < 1e-5 时同样返回 zero", this);

            // 距离比较：用 sqrMagnitude 省一次开方
            Debug.Log($"[Trap] a.magnitude = {a.magnitude:F2}，a.sqrMagnitude = {a.sqrMagnitude:F2}（比较距离用平方）", this);
        }

        // ───────────────────── Scene 视图可视化 ─────────────────────

        private void OnDrawGizmos()
        {
            Transform viewer = _viewer != null ? _viewer : transform;
            if (viewer == null || _target == null) return;

            // 视野扇形画在水平面上（把 forward 的 Y 压掉）
            Vector3 forwardFlat = Vector3.ProjectOnPlane(viewer.forward, Vector3.up);
            if (forwardFlat.sqrMagnitude < 0.0001f) forwardFlat = Vector3.forward;
            forwardFlat.Normalize();

            float half = _viewAngle * 0.5f;
            Vector3 left = Quaternion.AngleAxis(-half, Vector3.up) * forwardFlat * _viewDistance;
            Vector3 right = Quaternion.AngleAxis(half, Vector3.up) * forwardFlat * _viewDistance;

            Vector3 origin = viewer.position;
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(origin, origin + left);
            Gizmos.DrawLine(origin, origin + right);

            // 到目标的连线：看得见绿色，看不见红色
            Vector3 toTarget = _target.position - origin;
            bool inAngle = Vector3.Dot(forwardFlat, toTarget.normalized) >=
                           Mathf.Cos(half * Mathf.Deg2Rad);
            bool inRange = toTarget.magnitude <= _viewDistance;

            Gizmos.color = inAngle && inRange ? Color.green : Color.red;
            Gizmos.DrawLine(origin, _target.position);
            Gizmos.DrawWireSphere(_target.position, 0.3f);
        }
    }
}
