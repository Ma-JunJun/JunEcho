using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Windows.Win32.Foundation;

namespace Win32Library.Common.Core
{
    public class WindowRECT
    {
        public int Left { get; }
        public int Top { get; }
        public int Right { get; }
        public int Bottom { get; }

        public int Width => Right - Left;
        public int Height => Bottom - Top;

        public WindowRECT(int left, int top, int right, int bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }

        public override string ToString()
        {
            return $"Left : {Left} Top:{Top} Right:{Right} Bottom:{Bottom} Height:{Height} Width:{Width}";
        }
    }

}
