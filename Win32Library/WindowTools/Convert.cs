using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Win32Library.Common.Core;

using Windows.Win32.Foundation;

namespace Win32Library.WindowTools
{
    // Win32Library.Internal
    internal static class Convert
    {
        public static WindowRECT ConvertToWindowRect(RECT rc)
            => new WindowRECT(rc.left, rc.top, rc.right, rc.bottom);
    }

}
