using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Win32Library.Common.Core
{
    public class WindowPoint
    {
        public int X { get; }
        public int Y { get; }

        public WindowPoint(int x, int y)
        {
            X = x;
            Y = y;
        }

        public override string ToString() => $"({X}, {Y})";
    }
}
