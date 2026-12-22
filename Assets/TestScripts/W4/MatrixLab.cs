using UnityEngine;

namespace MiniSlice.TestScripts.W4
{
    /// <summary>
    /// W4-D2 实验：矩阵 / 变换顺序 / TRS / 局部世界互转 / 法线变换。
    ///
    /// 用法：
    ///   1. 挂到场景对象上，_target 拖一个带旋转和非均匀缩放的物体（如 (2,1,1)）
    ///   2. Play，右键组件点 ①②③ 看 Console
    ///
    /// 三个结论：
    ///   · Unity 的 TRS 顺序 = 先缩放、再旋转、最后平移（矩阵左乘：T * R * S）
    ///   · 矩阵乘法不满足交换律（T*R ≠ R*T），顺序写反结果就会不同
    ///   · 法线用**逆转置矩阵**变换，模型矩阵会因非均匀缩放把法线带歪
    /// </summary>
    public sealed class MatrixLab : MonoBehaviour
    {
        [Header("引用")]
        [Tooltip("要检验的物体：建议带旋转 + 非均匀缩放（如 scale (2,1,1)）")]
        [SerializeField] private Transform _target;

        [Header("测试数据")]
        [SerializeField] private Vector3 _localPoint = new Vector3(1f, 0f, 0f);
        [SerializeField] private Vector3 _localNormal = new Vector3(1f, 1f, 0f);

        private void Awake()
        {
            if (_target == null) _target = transform;
        }

        // ───────────────────── ① TRS 与变换顺序 ─────────────────────

        [ContextMenu("① TRS：localToWorldMatrix 与 TRS 对得上吗")]
        public void TestTrs()
        {
            Transform t = _target;
            Matrix4x4 matrix = Matrix4x4.TRS(t.position, t.rotation, t.localScale);
            Matrix4x4 unity = t.localToWorldMatrix;

            float diff = 0f;
            for (int row = 0; row < 4; row++)
            {
                for (int col = 0; col < 4; col++)
                    diff += Mathf.Abs(matrix[row, col] - unity[row, col]);
            }

            Debug.Log($"[TRS] TRS 矩阵与 localToWorldMatrix 逐元素绝对差之和 = {diff:F6}（应为 0）", this);
            Debug.Log($"[TRS] 元素：m00={unity.m00:F2} m11={unity.m11:F2} m22={unity.m22:F2} " +
                      $"m03={unity.m03:F2} m13={unity.m13:F2} m23={unity.m23:F2}", this);
            Debug.Log("[TRS] Unity 顺序 = 先缩放 → 再旋转 → 最后平移（T * R * S）", this);

            // 顺序不能换：T * R 与 R * T 对同一个点结果不同
            Matrix4x4 T = Matrix4x4.Translate(new Vector3(0f, 1f, 0f));
            Matrix4x4 R = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, 90f));
            Vector3 p = new Vector3(1f, 0f, 0f);

            Vector3 tr = (T * R).MultiplyPoint3x4(p);   // 先 R 后 T
            Vector3 rt = (R * T).MultiplyPoint3x4(p);   // 先 T 后 R

            Debug.Log($"[顺序] T*R 作用在 {p} = {tr}   （先转 90° 到 (0,1,0)，再上移 → (0,2,0)）", this);
            Debug.Log($"[顺序] R*T 作用在 {p} = {rt}   （先上移 → (1,1,0)，再转 → (-1,1,0)）", this);
            Debug.Log($"[顺序] 结果不同 → 矩阵乘法不满足交换律：有平移时 T*R ≠ R*T", this);
        }

        // ───────────────────── ② 局部 / 世界互转 ─────────────────────

        [ContextMenu("② 局部世界互转：TransformPoint vs MultiplyPoint3x4")]
        public void TestLocalWorld()
        {
            Transform t = _target;
            Matrix4x4 m = t.localToWorldMatrix;

            Vector3 worldByMatrix = m.MultiplyPoint3x4(_localPoint);
            Vector3 worldByTransform = t.TransformPoint(_localPoint);
            Vector3 back = t.InverseTransformPoint(worldByTransform);

            Debug.Log($"[互转] 局部点 {_localPoint} → 世界：矩阵 {worldByMatrix}，TransformPoint {worldByTransform}", this);
            Debug.Log($"[互转] 转回局部：{back}（应还原成 {_localPoint}）", this);

            // 方向（不含平移）：matrix.MultiplyVector / TransformDirection
            Vector3 worldDirByMatrix = m.MultiplyVector(_localNormal);
            Vector3 worldDirByTransform = t.TransformDirection(_localNormal);
            Debug.Log($"[互转] 方向（无平移）：矩阵 {worldDirByMatrix}，TransformDirection {worldDirByTransform}", this);
            Debug.Log($"[互转] MultiplyPoint3x4 含平移，MultiplyVector 不含 —— 别用错", this);
        }

        // ───────────────────── ③ 法线变换 ─────────────────────

        [ContextMenu("③ 法线变换：模型矩阵 vs 逆转置矩阵")]
        public void TestNormalTransform()
        {
            Transform t = _target;

            // 强制一个非均匀缩放，方便观察（不改场景物体，只构造矩阵）
            Matrix4x4 model = Matrix4x4.TRS(t.position, t.rotation, new Vector3(2f, 1f, 1f));
            Matrix4x4 normalMatrix = model.inverse.transpose;

            Vector3 viaModel = model.MultiplyVector(_localNormal);
            Vector3 viaNormal = normalMatrix.MultiplyVector(_localNormal);

            viaModel.Normalize();
            viaNormal.Normalize();

            Debug.Log($"[法线] 局部法线 {_localNormal}，缩放 (2,1,1)", this);
            Debug.Log($"[法线] 用模型矩阵变换      → {viaModel}   ← 错的（被缩放拉歪）", this);
            Debug.Log($"[法线] 用逆转置矩阵 (inverse.transpose) → {viaNormal}   ← 对的", this);
            Debug.Log($"[法线] 两者夹角 = {Vector3.Angle(viaModel, viaNormal):F1}°；" +
                      $"均匀缩放时夹角为 0，非均匀缩放时才要看这个", this);

            // Unity 里常见的正确写法
            Debug.Log("[法线] 常用：normalMatrix = model.inverse.transpose；" +
                      "或 Shader 里用 UnityObjectToWorldNormal(v.normal)", this);
        }
    }
}
