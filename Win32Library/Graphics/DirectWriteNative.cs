using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Win32Library.Graphics
{
    /// <summary>
    /// DirectWrite 工厂创建的最小封装，供主程序读取系统字体集合。
    /// 说明：CsWin32 对 DWriteCreateFactory 只给出 <c>out object</c> 的 RCW 友好重载，
    /// 会改变现有“IntPtr + Marshal.Release”的引用计数语义，因此这里保留原始指针签名。
    /// </summary>
    [SupportedOSPlatform("windows6.1")]
    public static class DirectWriteNative
    {
        /// <summary>创建 DirectWrite 工厂；返回 HRESULT（0 为成功），工厂指针由调用方接管并负责释放。</summary>
        public static int CreateFactory(int factoryType, ref Guid iid, out IntPtr factory)
        {
            return DWriteCreateFactory(factoryType, ref iid, out factory);
        }

        [DllImport("dwrite.dll", ExactSpelling = true)]
        private static extern int DWriteCreateFactory(int factoryType, ref Guid iid, out IntPtr factory);
    }
}
