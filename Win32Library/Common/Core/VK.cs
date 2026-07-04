namespace Win32Library.Common.Core
{
    /// <summary>
    /// Windows 虚拟键码常量，对应 SendKey 的 vk 参数。
    /// </summary>
    public static class VK
    {
        // 鼠标按钮
        public const ushort LBUTTON = 0x01;
        public const ushort RBUTTON = 0x02;
        public const ushort CANCEL  = 0x03;
        public const ushort MBUTTON = 0x04;
        public const ushort XBUTTON1 = 0x05;
        public const ushort XBUTTON2 = 0x06;

        // 控制键
        public const ushort BACK      = 0x08; // Backspace
        public const ushort TAB       = 0x09;
        public const ushort CLEAR     = 0x0C;
        public const ushort RETURN    = 0x0D; // Enter
        public const ushort SHIFT     = 0x10;
        public const ushort CONTROL   = 0x11; // Ctrl
        public const ushort MENU      = 0x12; // Alt
        public const ushort PAUSE     = 0x13;
        public const ushort CAPITAL   = 0x14; // Caps Lock
        public const ushort ESCAPE    = 0x1B;

        // 空格与编辑键
        public const ushort SPACE     = 0x20;
        public const ushort PRIOR     = 0x21; // Page Up
        public const ushort NEXT      = 0x22; // Page Down
        public const ushort END       = 0x23;
        public const ushort HOME      = 0x24;
        public const ushort LEFT      = 0x25;
        public const ushort UP        = 0x26;
        public const ushort RIGHT     = 0x27;
        public const ushort DOWN      = 0x28;
        public const ushort SELECT    = 0x29;
        public const ushort PRINT     = 0x2A;
        public const ushort EXECUTE   = 0x2B;
        public const ushort SNAPSHOT  = 0x2C; // Print Screen
        public const ushort INSERT    = 0x2D;
        public const ushort DELETE    = 0x2E;
        public const ushort HELP      = 0x2F;

        // 数字键 0-9
        public const ushort KEY_0 = 0x30;
        public const ushort KEY_1 = 0x31;
        public const ushort KEY_2 = 0x32;
        public const ushort KEY_3 = 0x33;
        public const ushort KEY_4 = 0x34;
        public const ushort KEY_5 = 0x35;
        public const ushort KEY_6 = 0x36;
        public const ushort KEY_7 = 0x37;
        public const ushort KEY_8 = 0x38;
        public const ushort KEY_9 = 0x39;

        // 字母键 A-Z
        public const ushort A = 0x41;
        public const ushort B = 0x42;
        public const ushort C = 0x43;
        public const ushort D = 0x44;
        public const ushort E = 0x45;
        public const ushort F = 0x46;
        public const ushort G = 0x47;
        public const ushort H = 0x48;
        public const ushort I = 0x49;
        public const ushort J = 0x4A;
        public const ushort K = 0x4B;
        public const ushort L = 0x4C;
        public const ushort M = 0x4D;
        public const ushort N = 0x4E;
        public const ushort O = 0x4F;
        public const ushort P = 0x50;
        public const ushort Q = 0x51;
        public const ushort R = 0x52;
        public const ushort S = 0x53;
        public const ushort T = 0x54;
        public const ushort U = 0x55;
        public const ushort V = 0x56;
        public const ushort W = 0x57;
        public const ushort X = 0x58;
        public const ushort Y = 0x59;
        public const ushort Z = 0x5A;

        // Windows 键
        public const ushort LWIN  = 0x5B;
        public const ushort RWIN  = 0x5C;
        public const ushort APPS  = 0x5D;

        // 小键盘
        public const ushort NUMPAD0   = 0x60;
        public const ushort NUMPAD1   = 0x61;
        public const ushort NUMPAD2   = 0x62;
        public const ushort NUMPAD3   = 0x63;
        public const ushort NUMPAD4   = 0x64;
        public const ushort NUMPAD5   = 0x65;
        public const ushort NUMPAD6   = 0x66;
        public const ushort NUMPAD7   = 0x67;
        public const ushort NUMPAD8   = 0x68;
        public const ushort NUMPAD9   = 0x69;
        public const ushort MULTIPLY  = 0x6A;
        public const ushort ADD       = 0x6B;
        public const ushort SEPARATOR = 0x6C;
        public const ushort SUBTRACT  = 0x6D;
        public const ushort DECIMAL   = 0x6E;
        public const ushort DIVIDE    = 0x6F;

        // F1-F24
        public const ushort F1  = 0x70;
        public const ushort F2  = 0x71;
        public const ushort F3  = 0x72;
        public const ushort F4  = 0x73;
        public const ushort F5  = 0x74;
        public const ushort F6  = 0x75;
        public const ushort F7  = 0x76;
        public const ushort F8  = 0x77;
        public const ushort F9  = 0x78;
        public const ushort F10 = 0x79;
        public const ushort F11 = 0x7A;
        public const ushort F12 = 0x7B;
        public const ushort F13 = 0x7C;
        public const ushort F14 = 0x7D;
        public const ushort F15 = 0x7E;
        public const ushort F16 = 0x7F;
        public const ushort F17 = 0x80;
        public const ushort F18 = 0x81;
        public const ushort F19 = 0x82;
        public const ushort F20 = 0x83;
        public const ushort F21 = 0x84;
        public const ushort F22 = 0x85;
        public const ushort F23 = 0x86;
        public const ushort F24 = 0x87;

        // 锁定键
        public const ushort NUMLOCK  = 0x90;
        public const ushort SCROLL   = 0x91;

        // Shift 左右区分
        public const ushort LSHIFT = 0xA0;
        public const ushort RSHIFT = 0xA1;
        public const ushort LCONTROL = 0xA2;
        public const ushort RCONTROL = 0xA3;
        public const ushort LMENU = 0xA4;
        public const ushort RMENU = 0xA5;

        // 浏览器
        public const ushort BROWSER_BACK      = 0xA6;
        public const ushort BROWSER_FORWARD   = 0xA7;
        public const ushort BROWSER_REFRESH   = 0xA8;
        public const ushort BROWSER_STOP      = 0xA9;
        public const ushort BROWSER_SEARCH    = 0xAA;
        public const ushort BROWSER_FAVORITES = 0xAB;
        public const ushort BROWSER_HOME      = 0xAC;

        // 音量
        public const ushort VOLUME_MUTE = 0xAD;
        public const ushort VOLUME_DOWN = 0xAE;
        public const ushort VOLUME_UP   = 0xAF;

        // 媒体
        public const ushort MEDIA_NEXT_TRACK = 0xB0;
        public const ushort MEDIA_PREV_TRACK = 0xB1;
        public const ushort MEDIA_STOP       = 0xB2;
        public const ushort MEDIA_PLAY_PAUSE = 0xB3;

        // 标点符号（美式键盘布局）
        public const ushort OEM_1      = 0xBA; // ;:
        public const ushort OEM_PLUS   = 0xBB; // =+
        public const ushort OEM_COMMA  = 0xBC; // ,<
        public const ushort OEM_MINUS  = 0xBD; // -_
        public const ushort OEM_PERIOD = 0xBE; // .>
        public const ushort OEM_2      = 0xBF; // /?
        public const ushort OEM_3      = 0xC0; // `~
        public const ushort OEM_4      = 0xDB; // [{
        public const ushort OEM_5      = 0xDC; // \|
        public const ushort OEM_6      = 0xDD; // ]}
        public const ushort OEM_7      = 0xDE; // '"
    }
}
