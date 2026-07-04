namespace Win32Library.Common.Core
{
    [Flags]
    public enum ModifierKey
    {
        None  = 0,
        Ctrl  = 1 << 0,
        Shift = 1 << 1,
        Alt   = 1 << 2,
    }
}
