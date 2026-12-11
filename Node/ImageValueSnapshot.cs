using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using TDJS_Vision.Node._1_Acquisition.ImageSource;
using TDJS_Vision.Node._6_LogicTool.SharedVariable;

namespace TDJS_Vision.Node
{
    /// <summary>为共享变量和模块端口建立像素零复制快照；仅接管自己创建的 OutputImage 使用权。</summary>
    public sealed class ImageValueSnapshot : IDisposable
    {
        /// <summary>当前快照创建的图像外观；同一图像出现多次只创建一次。</summary>
        private List<OutputImage> _images = new List<OutputImage>();

        /// <summary>捕获后的值，保留包装、数组和常规列表类型。</summary>
        public object Value { get; private set; }

        /// <summary>是否持有需要跨运行边界保护的图像；纯数值结果无需登记工件资源。</summary>
        public bool HasImages => _images != null && _images.Count != 0;

        /// <summary>构造期间禁止外部看到未完成的快照。</summary>
        private ImageValueSnapshot() { }

        /// <summary>捕获值及受支持容器中的图像，失败时归还已申请的全部租约。</summary>
        public static ImageValueSnapshot Capture(object value)
        {
            var snapshot = new ImageValueSnapshot();
            try
            {
                snapshot.Value = snapshot.Copy(value, new Dictionary<object, object>(ReferenceComparer.Instance));
                return snapshot;
            }
            catch { snapshot.Dispose(); throw; }
        }

        /// <summary>按对象引用保留别名和循环容器，不遍历任意业务对象的属性。</summary>
        private object Copy(object value, Dictionary<object, object> copies)
        {
            if (value == null) return null;
            object existing;
            if (copies.TryGetValue(value, out existing)) return existing;
            if (value is OutputImage image)
            {
                OutputImage copy = image.CreateSnapshot();
                _images.Add(copy);
                copies.Add(value, copy);
                return copy;
            }
            if (value is SharedVarValue shared)
            {
                var copy = new SharedVarValue(null, shared.Type);
                copies.Add(value, copy);
                copy.Data = Copy(shared.Data, copies);
                return copy;
            }
            if (value is Array array && array.Rank == 1)
            {
                var copy = (Array)array.Clone();
                copies.Add(value, copy);
                for (int i = array.GetLowerBound(0); i <= array.GetUpperBound(0); i++)
                    copy.SetValue(Copy(array.GetValue(i), copies), i);
                return copy;
            }
            if (value is Dictionary<string, object> dictionary)
            {
                var copy = new Dictionary<string, object>(dictionary.Comparer);
                copies.Add(value, copy);
                foreach (var pair in dictionary) copy.Add(pair.Key, Copy(pair.Value, copies));
                return copy;
            }
            Type type = value.GetType();
            if (value is IList list && (type == typeof(ArrayList) ||
                type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)))
            {
                var copy = (IList)Activator.CreateInstance(type);
                copies.Add(value, copy);
                foreach (object item in list) copy.Add(Copy(item, copies));
                return copy;
            }
            // 标量和旧接口的裸 Mat/Bitmap 保持原有语义；跨线程像素所有权使用 OutputImage 契约。
            return value;
        }

        /// <summary>幂等释放本次捕获的图像，绝不释放调用方传入的原始对象。</summary>
        public void Dispose()
        {
            List<OutputImage> images = Interlocked.Exchange(ref _images, null);
            if (images == null) return;
            foreach (OutputImage image in images) image.Dispose();
        }

        /// <summary>容器遍历按引用识别，避免业务 Equals 改变资源身份。</summary>
        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            /// <summary>无状态引用比较器。</summary>
            internal static readonly ReferenceComparer Instance = new ReferenceComparer();
            /// <summary>仅同一实例相等。</summary>
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            /// <summary>获取实例哈希。</summary>
            public int GetHashCode(object value) => RuntimeHelpers.GetHashCode(value);
        }
    }

    /// <summary>包含动态端口图像的结果主动声明发布和释放行为，避免反射任意结果图。</summary>
    public interface INodeResultResourcePublisher : INodeResultResourceOwner
    {
        /// <summary>在结果对下游可见之前建立资源使用权；重复调用必须无害。</summary>
        void PrepareResources();
    }
}
