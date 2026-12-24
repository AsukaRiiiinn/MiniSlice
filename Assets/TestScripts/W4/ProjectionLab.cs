using UnityEngine;
using UnityEngine.InputSystem;

namespace MiniSlice.TestScripts.W4
{
    /// <summary>
    /// W4-D4 实验：相机投影 / 屏幕与世界互转 / 视锥 / 三种物理检测选型。
    ///
    /// 用法：挂到场景任意对象，_camera 留空会用 Camera.main，_target 拖一个物体。
    /// Play 后右键组件依次点 ①~④。
    ///
    /// 要记住的三件事：
    ///   · WorldToScreenPoint 的 z = 相机到该点的**深度**（沿相机 forward 的分量）
    ///   · ScreenToWorldPoint 的 z = 往相机前方走多远；传 0 得到的是**相机位置**
    ///   · Raycast 无体积 / SphereCast 有体积 / OverlapSphere 是静止范围，没有方向
    /// </summary>
    public sealed class ProjectionLab : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField] private Camera _camera;
        [SerializeField] private Transform _target;

        [Header("检测参数")]
        [SerializeField] private float _probeDistance = 20f;
        [SerializeField] private float _sphereRadius = 0.5f;

        private void Awake()
        {
            if (_camera == null) _camera = Camera.main;
        }

        // ───────────────────── ① 屏幕 ↔ 世界 ─────────────────────

        [ContextMenu("① 屏幕↔世界往返 + z 的含义")]
        public void TestScreenWorld()
        {
            if (_camera == null || _target == null)
            {
                Debug.LogWarning("[Projection] 需要 _camera 和 _target", this);
                return;
            }

            Vector3 world = _target.position;
            Vector3 screen = _camera.WorldToScreenPoint(world);

            Debug.Log($"[投影] 世界点 {world} → 屏幕点 {screen}（x/y 是像素，z 是深度）", this);

            // z 的几何意义：到相机前方平面的距离
            float depth = Vector3.Dot(world - _camera.transform.position, _camera.transform.forward);
            Debug.Log($"[投影] 屏幕 z = {screen.z:F2}；手算的深度 = {depth:F2}（应一致）", this);

            Vector3 back = _camera.ScreenToWorldPoint(screen);
            Debug.Log($"[投影] 往返还原：{back}，与原点的误差 {(back - world).magnitude:F4}（应≈0）", this);

            // 坑：z 传 0 → 得到相机位置（不是射线原点那种"屏幕近平面"）
            Vector3 zeroZ = _camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
            Debug.Log($"[投影] z=0 时得到 {zeroZ}，相机位置 {_camera.transform.position}（这就是为什么传 0 是坑）", this);

            // 正确的常用写法：给一个固定深度，比如 10
            Vector3 at10 = _camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f));
            Debug.Log($"[投影] z=10 时得到 {at10}（屏幕点沿射线方向推 10m）", this);
        }

        // ───────────────────── ② 视锥 ─────────────────────

        [ContextMenu("② 视锥：目标是否在相机视野内")]
        public void TestFrustum()
        {
            if (_camera == null || _target == null)
            {
                Debug.LogWarning("[Projection] 需要 _camera 和 _target", this);
                return;
            }

            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(_camera);
            Bounds bounds = new Bounds(_target.position, Vector3.one * 0.5f);
            bool insideFrustum = GeometryUtility.TestPlanesAABB(planes, bounds);

            Debug.Log($"[视锥] TestPlanesAABB（用 0.5m 包围盒近似点）= {insideFrustum}", this);

            Vector3 viewport = _camera.WorldToViewportPoint(_target.position);
            bool inFront = viewport.z > 0f;
            bool inRange = viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;

            Debug.Log($"[视锥] 视口坐标 {viewport}；在相机前方={inFront}，在屏幕范围内={inRange}；" +
                      $"综合 = {inFront && inRange}", this);
            Debug.Log("[视锥] 注意：视口判断只管屏幕范围，**背面的物体会被裁剪掉 z<0**；" +
                      "GeometryUtility 的测试才是真正的视锥判定", this);
        }

        // ───────────────────── ③ 三种检测选型 ─────────────────────

        [ContextMenu("③ Raycast / SphereCast / OverlapSphere 对比")]
        public void TestCasts()
        {
            Vector3 origin = _camera != null ? _camera.transform.position : transform.position;
            Vector3 direction = _target != null
                ? (_target.position - origin).normalized
                : (transform.forward == Vector3.zero ? Vector3.forward : transform.forward);

            // Raycast：一条线，没有体积，容易漏掉擦边的物体
            if (Physics.Raycast(origin, direction, out RaycastHit rayHit, _probeDistance))
                Debug.Log($"[检测] Raycast      命中 {rayHit.collider.name} @ {rayHit.distance:F2}m", this);
            else
                Debug.Log("[检测] Raycast      未命中（射线没体积，边缘会漏）", this);

            // SphereCast：从当前位置扫一个球过去，有体积，不会穿小缝
            if (Physics.SphereCast(origin, _sphereRadius, direction, out RaycastHit sphereHit, _probeDistance))
                Debug.Log($"[检测] SphereCast   命中 {sphereHit.collider.name} @ {sphereHit.distance:F2}m" +
                          $"（半径 {_sphereRadius:F2}）", this);
            else
                Debug.Log($"[检测] SphereCast   未命中", this);

            // OverlapSphere：以原点为球心的一次性范围检测，没有方向、不扫动
            Collider[] overlaps = Physics.OverlapSphere(origin, _sphereRadius);
            Debug.Log($"[检测] OverlapSphere 以原点为心、半径 {_sphereRadius:F2} 内有 {overlaps.Length} 个碰撞体", this);
            Debug.Log("[检测] 选型：子弹→Raycast；角色碰撞/相机→SphereCast；范围技能/触发区→OverlapSphere", this);
            Debug.Log("[检测] 每帧检测注意：OverlapSphere 会返回新数组（GC），" +
                      "热路径用 NonAlloc / 复用 List 的版本", this);
        }

        // ───────────────────── ④ 屏幕射线拾取 ─────────────────────

        [ContextMenu("④ 屏幕射线：鼠标位置 → 世界射线 → Raycast")]
        public void TestScreenRay()
        {
            if (_camera == null)
            {
                Debug.LogWarning("[Projection] 没有相机", this);
                return;
            }

            Vector2 screenPos = Mouse.current != null
                ? Mouse.current.position.ReadValue()
                : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            Ray ray = _camera.ScreenPointToRay(screenPos);

            if (Physics.Raycast(ray, out RaycastHit hit, _probeDistance))
                Debug.Log($"[拾取] 屏幕 {screenPos} 的射线命中 {hit.collider.name} @ {hit.distance:F2}m，点 {hit.point}", this);
            else
                Debug.Log($"[拾取] 屏幕 {screenPos} 的射线未命中（Play 时把鼠标移到场景物体上再试）", this);
        }

        // ───────────────────── Scene 视图可视化 ─────────────────────

        private void OnDrawGizmos()
        {
            Camera cam = _camera != null ? _camera : Camera.main;
            if (cam == null) return;

            Vector3 origin = cam.transform.position;
            Vector3 direction = _target != null
                ? (_target.position - origin).normalized
                : cam.transform.forward;

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(origin, origin + direction * _probeDistance);

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(origin, _sphereRadius);

            if (_target != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawLine(origin, _target.position);
                Gizmos.DrawWireSphere(_target.position, 0.2f);
            }
        }
    }
}
