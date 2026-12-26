using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Scripting;

namespace MiniSlice.Core
{
    using UnityEngine;
    using UnityEngine.Profiling;

    public class GCAllocLab : MonoBehaviour
    {
        [SerializeField] private bool runInUpdate;
        [SerializeField] private int caseIndex;

        // 防止编译器把"没用到的分配"优化掉
        private object _sink;

        private void Update()
        {
            if (!runInUpdate) return;
            //RunCaseDay4(caseIndex);
            Case_UnloadUnusedAssets();
        }

        [ContextMenu("跑一遍全部")]
        private void RunAll()
        {
            for (var i = 0; i < 10; i++) RunCase(i);
        }



        private void UpdateDebug()
        {
            Profiler.BeginSample("UpdateDebug");
            Debug.Log($"CurrentFrame:{Time.frameCount}");
            Profiler.EndSample();
        }

        #region Day2Code
        
        private void RunCase(int index)
        {
            switch (index)
            {
                case 0: Case00_Boxing(); break;
                case 1: Case01_UnBoxing(); break;
                case 2: Case02_StringConcat(); break;
                case 3: Case03_StringInput(); break;
                case 4: Case04_StringFormat(); break;
                case 5: Case05_BiBao(); break;
                case 6: Case06_NewAction(); break;
                case 7: Case07_NewList(); break;
                case 8: Case09_EnumerationBoxing(); break;
                case 9: Case10_ParamsObjectArray(); break;
            }
        }

        private void Case00_Boxing()
        {
            Profiler.BeginSample("Case00_Boxing");
            _sink = 1;                      // int → object：一次装箱分配
            Profiler.EndSample();
        }

        private void Case01_UnBoxing()
        {
            Profiler.BeginSample("Case01_UnBoxing");
            int i = (int)_sink;
            Profiler.EndSample();
        }
        
        private void Case02_StringConcat()
        {
            Profiler.BeginSample("Case02_StringConcat");
            var s = "hp:" + Time.frameCount; // 每次拼接都生成新字符串
            _sink = s;
            Profiler.EndSample();
        }

        private void Case03_StringInput()
        {
            Profiler.BeginSample("Case03_StringInput");
            int i = 10;
            var s = $"hp:{i}";  // 插值字符串，同样分配
            _sink = s;
            Profiler.EndSample();
        }

        private void Case04_StringFormat()
        {
            Profiler.BeginSample("Case04_StringFormat");
            int i = 10;
            _sink = string.Format("hp:{0}", i);
            Profiler.EndSample();
        }

        private void Case05_BiBao()
        {
            int i = 10;
            Profiler.BeginSample("Case05_BiBao");
            Action a = () => { i += Time.frameCount; };
            _sink = a;
            Profiler.EndSample();
        }

        private void Case06_NewAction()
        {
            Profiler.BeginSample("Case06_NewAction");
            Action a = new Action(() =>
            {
                Debug.Log("NewAction");
            });
            _sink = a;
            Profiler.EndSample();
        }

        private void Case07_NewList()
        {
            List<int> list = new List<int>()
            {
                1,2,3,4,5,6,7,8,9
            };
            Profiler.BeginSample("Case07_NewList");
            List<int> newlist = list.Where(x => x > 0).ToList();
            Profiler.EndSample();
        }
        
// ── 需要的字段 ──────────────────────────────────────────
        private readonly List<int> _list = new() { 1, 2, 3, 4, 5 };
        private static int    _paramSink;
        private static object[] _cachedArgs;

// ── Case 9：struct 枚举器被装箱 ─────────────────────────
        private void Case09_EnumerationBoxing()
        {
            // 9a：静态类型是 List<int>，foreach 直接调用 List<int>.GetEnumerator()
            //     返回的是 struct Enumerator → 不进堆，0 分配
            Profiler.BeginSample("Case09a_ListDirect");
            var sumA = 0;
            foreach (var n in _list) sumA += n;
            _sink = sumA;
            Profiler.EndSample();

            // 9b：静态类型是 IEnumerable<int>，foreach 走的是接口方法
            //     IEnumerator<int> GetEnumerator() 的返回类型是接口
            //     → struct Enumerator 必须装箱成对象，每次 foreach 一次堆分配
            IEnumerable<int> asInterface = _list;   // 只是引用转换，这里不分配
            Profiler.BeginSample("Case09b_ViaInterface");
            var sumB = 0;
            foreach (var n in asInterface) sumB += n;
            _sink = sumB;
            Profiler.EndSample();
        }

// ── Case 10：params object[] 的数组 + 装箱 ──────────────
        private static void ConsumeParams(params object[] args)
        {
            _paramSink = args?.Length ?? 0;
        }

        private void Case10_ParamsObjectArray()
        {
            // 10a：每次调用都新建 object[3]，并且 3 个 int 各自装箱
            Profiler.BeginSample("Case10a_ParamsRebuild");
            ConsumeParams(1, 2, 3);
            Profiler.EndSample();

            // 10b：传现成的 object[]，编译器直接把数组传进去，不再新建
            //      但元素装箱在构造数组时已经发生过一次
            _cachedArgs ??= new object[] { 1, 2, 3 };
            Profiler.BeginSample("Case10b_ParamsCached");
            ConsumeParams(_cachedArgs);
            Profiler.EndSample();
        }

        #endregion

        #region Day3Code

        private void RunCaseDay3(int index)
        {
            switch (index)
            {
                case 1: Day2Case01_NoCaptureLambda(); break;
                case 2: Day2Case02_OneCaptureLambda(); break;
                case 3: Day2Case03_OneCaptureTwoLambda(); break;
                case 4: Day2Case04_ForGetI(); break;
                case 5: Day2Case05_ForeachGetEch(); break;
                case 6: Case06_NewAction(); break;
                case 7: Case07_NewList(); break;
                case 8: Case09_EnumerationBoxing(); break;
                case 9: Case09_MethodVsLambda(); break;
                case 10: Case10_ParamsObjectArray(); break;
            }
        }
        
        // 0b
        private void Day2Case01_NoCaptureLambda()
        {
            Profiler.BeginSample("Day2Case01_NoCaptureLambda");
            Action a = () =>
            {
                int i = 1;
            };
            Profiler.EndSample();
        }
        
        
        //148b 128 + 20
        private void Day2Case02_OneCaptureLambda()
        {
            int i = 1;
            Profiler.BeginSample("Day2Case02_OneCaptureLambda");
            Action a = () =>
            {
                i = 10;
            };
            Profiler.EndSample();
        }
        
        //276b 128 + 128 + 20
        private void Day2Case03_OneCaptureTwoLambda()
        {
            int i = 1;
            Profiler.BeginSample("Day2Case03_OneCaptureTwoLambda");
            Action a = () =>
            {
                i = 10;
            };
            Action b = () =>
            {
                i = 11;
            };
            Profiler.EndSample();
        }
        
        private void Day2Case04_ForGetI()
        {
            var actions = new List<Action>(4);
            var output  = new List<int>(4);

            Profiler.BeginSample("Day2Case04_ForGetI");
            for (var i = 0; i < 3; i++)
            {
                actions.Add(() => output.Add(i));   // 捕获的是"同一个 i"
            }
            Profiler.EndSample();

            foreach (var a in actions) a();
            Debug.Log($"[Case04] for 捕获：{string.Join(",", output)}");   // 3,3,3
        }
        
        private void Day2Case05_ForeachGetEch()
        {
            var actions = new List<Action>(4);
            var output  = new List<int>(4);
            var source  = new[] { 0, 1, 2 };

            Profiler.BeginSample("Case05_ForeachCapture");
            foreach (var n in source)
            {
                actions.Add(() => output.Add(n));   // 每次迭代一个"新的 n"
            }
            Profiler.EndSample();

            foreach (var a in actions) a();
            Debug.Log($"[Case05] foreach 捕获：{string.Join(",", output)}"); // 0,1,2
        }
        
        private void DebugI(int i)
        {
            Debug.Log(i);
        }
        
        private void Day2Case09_MethodvsLambda()
        {
            Profiler.BeginSample("Day2Case09_Method");
            Action a = Test9;
            Profiler.EndSample();
            Profiler.BeginSample("Day2Case09_Lambda");
            Action b = ()=>Test9();
            Profiler.EndSample();
        }

        private static void Test9()
        {
            
        }
        
        private void Test9Instance() { }
        private static void Test9Static() { }

        private void Case09_MethodVsLambda()
        {
            Profiler.BeginSample("09a_MethodGroup_Instance");
            Action a = Test9Instance;        // 每次 new → 128 B
            Profiler.EndSample();

            Profiler.BeginSample("09b_Lambda_Instance");
            Action b = () => Test9Instance(); // 捕获 this → 每次 new → 128 B
            Profiler.EndSample();

            Profiler.BeginSample("09c_MethodGroup_Static");
            Action c = Test9Static;          // 每次 new → 128 B
            Profiler.EndSample();

            Profiler.BeginSample("09d_Lambda_Static");
            Action d = () => Test9Static();  // 无捕获 → 首帧 128 B，之后 0 B
            Profiler.EndSample();

            _sink = a; _sink = b; _sink = c; _sink = d;
        }

        #endregion

        #region Day4Code
        
        private void RunCaseDay4(int index)
        {
            switch (index)
            {
                case 1: Alloc_StringVsBuilder(); break;
                case 2: Day2Case02_OneCaptureLambda(); break;
                case 3: Day2Case03_OneCaptureTwoLambda(); break;
                case 4: Day2Case04_ForGetI(); break;
                case 5: Day2Case05_ForeachGetEch(); break;
                case 6: Case06_NewAction(); break;
                case 7: Case07_NewList(); break;
                case 8: Case09_EnumerationBoxing(); break;
                case 9: Case09_MethodVsLambda(); break;
                case 10: Case10_ParamsObjectArray(); break;
            }
        }

        private void Alloc_StringVsBuilder()
        {
            Profiler.BeginSample("Alloc/StringConcat1000");
            var s = string.Empty;
            for (var i = 0; i < 1000; i++) s += i;
            _sink = s;
            Profiler.EndSample();

            Profiler.BeginSample("Alloc/StringBuilder1000");
            var sb = new StringBuilder(4096);
            for (var i = 0; i < 1000; i++) sb.Append(i);
            _sink = sb.ToString();
            Profiler.EndSample();
        }        

        #endregion

        #region Day5Code

        private void Case_UnloadUnusedAssets()
        {
            Profiler.BeginSample("GC/UnloadUnusedAssets");
            var op = Resources.UnloadUnusedAssets();   // 扫描整个托管堆
            Profiler.EndSample();

            Profiler.BeginSample("GC/CollectIncremental");
            GarbageCollector.CollectIncremental(1_000_000);  // 1ms 预算
            Profiler.EndSample();
        }

        #endregion
    }
}
