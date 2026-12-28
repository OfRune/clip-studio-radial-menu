using System.Runtime.InteropServices;

namespace PaletteNudge;

/// <summary>Windows API 호출을 모아 두는 곳. 다른 클래스에서 P/Invoke를 직접 선언하지 않는다.</summary>
internal static class NativeMethods
{
    /// <summary>관리자 권한으로 실행된 프로세스에도 허용되는 가장 낮은 조회 권한.</summary>
    private const uint ProcessQueryLimitedInformation = 0x1000;

    private const uint TokenQuery = 0x0008;
    private const int TokenIntegrityLevel = 25;

    /// <summary>키를 누르고 있어도 한 번만 알린다.</summary>
    private const uint ModNoRepeat = 0x4000;
    private const uint MouseEventMove = 0x0001;
    private const uint MouseEventLeftDown = 0x0002;
    private const uint MouseEventLeftUp = 0x0004;
    private const uint MouseEventVirtualDesk = 0x4000;
    private const uint MouseEventAbsolute = 0x8000;
    private const int VirtualScreenLeft = 76;
    private const int VirtualScreenTop = 77;
    private const int VirtualScreenWidth = 78;
    private const int VirtualScreenHeight = 79;

    /// <summary>등록한 키가 눌렸다는 창 메시지. wParam은 등록 번호다.</summary>
    internal const int HotkeyMessage = 0x0312;

    private const uint InputKeyboard = 1;
    private const uint KeyEventExtendedKey = 0x0001;
    private const uint KeyEventKeyUp = 0x0002;

    /// <summary>창 제목 표시줄을 어두운 모양으로 그린다(DWMWA_USE_IMMERSIVE_DARK_MODE, Windows 10 20H1 이후).</summary>
    private const int DwmUseImmersiveDarkMode = 20;

    /// <summary>제목 표시줄의 색(Windows 11부터).</summary>
    private const int DwmCaptionColor = 35;

    /// <summary>제목 표시줄은 두 테마 모두 #313131이다. 0x00BBGGRR 순서로 적는다(main-app design 6.6절).</summary>
    private const int CaptionColor = 0x00313131;

    /// <summary>최소화된 창을 원래 크기로 되돌린다(SW_RESTORE).</summary>
    private const int ShowRestore = 9;

    /// <summary><c>AllowSetForegroundWindow</c>의 모든 프로세스(ASFW_ANY).</summary>
    private const uint AnyProcess = unchecked((uint)-1);

    /// <summary>활성 창의 핸들. 활성 창이 없으면 0.</summary>
    [DllImport("user32.dll")]
    internal static extern nint GetForegroundWindow();

    /// <summary>창을 앞으로 가져오려고 시도한다. 최소화되어 있으면 먼저 되돌린다. Windows가 막으면 아무것도 바뀌지 않는다.</summary>
    internal static void BringForward(nint window)
    {
        if (IsIconic(window))
        {
            ShowWindow(window, ShowRestore);
        }

        SetForegroundWindow(window);
    }

    /// <summary>어느 프로세스든 다음 한 번은 창을 앞으로 가져올 수 있게 한다. 앞으로 가져올 권한이 있는 프로세스만 성공한다.</summary>
    internal static void AllowAnyForegroundWindow() => AllowSetForegroundWindow(AnyProcess);

    /// <summary>창을 만든 스레드 ID를 돌려주고 프로세스 ID를 채운다. 창이 없으면 0.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    internal static extern uint GetWindowThreadProcessId(nint hWnd, out uint processId);

    /// <summary>프로세스의 실행 파일 전체 경로. 이미 끝났거나 조회할 수 없으면 null.</summary>
    internal static string? GetProcessImagePath(uint processId)
    {
        var process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (process == 0)
        {
            return null;
        }

        try
        {
            var buffer = new char[32768];
            var length = (uint)buffer.Length;
            return QueryFullProcessImageName(process, 0, buffer, ref length)
                ? new string(buffer, 0, (int)length)
                : null;
        }
        finally
        {
            CloseHandle(process);
        }
    }

    /// <summary>수정키 없이 누른 키를 이 창이 대신 받게 한다. 등록했으면 null, 아니면 Windows 오류 코드.</summary>
    internal static int? RegisterKey(nint window, int id, int virtualKey) =>
        RegisterHotKey(window, id, ModNoRepeat, (uint)virtualKey) ? null : Marshal.GetLastPInvokeError();

    [DllImport("user32.dll", EntryPoint = "UnregisterHotKey", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UnregisterKey(nint window, int id);

    /// <summary>마우스 왼쪽, 오른쪽, 가운데 버튼 중 하나라도 지금 눌려 있는지(FR-007).</summary>
    internal static bool IsMouseButtonDown() =>
        // 맨 위 비트가 지금 눌려 있다는 표시라서 음수가 된다
        GetAsyncKeyState(0x01) < 0 || GetAsyncKeyState(0x02) < 0 || GetAsyncKeyState(0x04) < 0;

    /// <summary>키가 지금 눌려 있는지.</summary>
    internal static bool IsKeyDown(int virtualKey) => GetAsyncKeyState(virtualKey) < 0;

    /// <summary>프로세스의 무결성 수준. 일반 실행보다 관리자 권한 실행이 크다. 조회할 수 없으면 null.</summary>
    internal static uint? GetIntegrityLevel(int processId)
    {
        var process = OpenProcess(ProcessQueryLimitedInformation, false, (uint)processId);
        if (process == 0)
        {
            return null;
        }

        try
        {
            if (!OpenProcessToken(process, TokenQuery, out var token))
            {
                return null;
            }

            try
            {
                return ReadIntegrityLevel(token);
            }
            finally
            {
                CloseHandle(token);
            }
        }
        finally
        {
            CloseHandle(process);
        }
    }

    private static uint? ReadIntegrityLevel(nint token)
    {
        // TOKEN_MANDATORY_LABEL과 그 뒤에 붙는 SID가 들어갈 크기
        const int size = 256;
        var label = Marshal.AllocHGlobal(size);
        try
        {
            if (!GetTokenInformation(token, TokenIntegrityLevel, label, size, out _))
            {
                return null;
            }

            // 수준은 SID의 마지막 값이다
            var sid = Marshal.ReadIntPtr(label);
            var count = Marshal.ReadByte(GetSidSubAuthorityCount(sid));
            return (uint)Marshal.ReadInt32(GetSidSubAuthority(sid, (uint)count - 1));
        }
        finally
        {
            Marshal.FreeHGlobal(label);
        }
    }

    /// <summary>
    /// 단계마다 수정키를 누른 채 키를 차례로 눌렀다 떼는 입력을 활성 창에 보낸다. 다른 입력이 사이에 끼지 않도록 한 번에 보낸다(FR-006).
    /// Windows가 모두 받아들였으면 true.
    /// </summary>
    internal static bool SendKeys(IReadOnlyList<(IReadOnlyList<ushort> VirtualKeys, IReadOnlyList<ushort> Modifiers)> steps)
    {
        var inputs = CreateKeyInputs(steps);
        var sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<KeyInput>());
        if (sent == inputs.Length)
        {
            return true;
        }

        var modifiers = steps.SelectMany(step => step.Modifiers).Distinct().ToList();
        if (sent > 0 && modifiers.Count > 0)
        {
            // 일부만 들어갔으면 수정키가 눌린 채로 남을 수 있다. 원래 실패의 오류 코드는 지킨다
            var errorCode = Marshal.GetLastPInvokeError();
            var releases = modifiers.Select(key => CreateKeyInput(key, KeyEventKeyUp)).ToArray();
            SendInput((uint)releases.Length, releases, Marshal.SizeOf<KeyInput>());
            Marshal.SetLastPInvokeError(errorCode);
        }

        return false;
    }

    /// <summary>
    /// 화면 좌표(물리 픽셀)로 커서를 옮겨 왼쪽 버튼을 한 번 누른다. 원형 퀵슬롯에서 색을 고를 때만 쓴다(key-relay FR-006의 예외).
    /// Windows가 모두 받아들였으면 null, 아니면 오류 코드.
    /// </summary>
    internal static int? Click((int X, int Y) point)
    {
        const uint at = MouseEventMove | MouseEventAbsolute | MouseEventVirtualDesk;
        var x = ToAbsolute(point.X, GetSystemMetrics(VirtualScreenLeft), GetSystemMetrics(VirtualScreenWidth));
        var y = ToAbsolute(point.Y, GetSystemMetrics(VirtualScreenTop), GetSystemMetrics(VirtualScreenHeight));
        MouseInput[] inputs =
        [
            new() { X = x, Y = y, Flags = at },
            new() { X = x, Y = y, Flags = at | MouseEventLeftDown },
            new() { X = x, Y = y, Flags = at | MouseEventLeftUp },
        ];
        var sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<MouseInput>());
        if (sent == inputs.Length)
        {
            return null;
        }

        var errorCode = Marshal.GetLastPInvokeError();
        if (sent == 2)
        {
            // 버튼이 눌린 채로 남지 않게 한다
            SendInput(1, [inputs[2]], Marshal.SizeOf<MouseInput>());
        }

        return errorCode;
    }

    /// <summary>화면 좌표를 SendInput의 0~65535 좌표로 바꾼다. Windows가 되돌릴 때 버림을 하므로 올림해야 같은 픽셀이 된다.</summary>
    internal static int ToAbsolute(int value, int start, int length) =>
        (int)Math.Ceiling((value - start) * 65536.0 / Math.Max(1, length));

    /// <summary>지금 키보드 배열에서 키가 입력하는 글자. 글자 키가 아니면 null.</summary>
    internal static char? GetKeyCharacter(int virtualKey)
    {
        // 맨 위 비트는 다음 글자와 합쳐지는 키(데드 키)라는 표시다
        var character = (char)(MapVirtualKey((uint)virtualKey, 2) & 0xFFFF);
        return character > ' ' ? character : null;
    }

    /// <summary>단계를 차례로 잇는다. 단계마다 수정키를 누르고 떼므로 앞 단계의 수정키가 다음 단계에 붙지 않는다.</summary>
    internal static KeyInput[] CreateKeyInputs(IReadOnlyList<(IReadOnlyList<ushort> VirtualKeys, IReadOnlyList<ushort> Modifiers)> steps) =>
        [.. steps.SelectMany(step => CreateKeyInputs(step.VirtualKeys, step.Modifiers))];

    internal static KeyInput[] CreateKeyInputs(IReadOnlyList<ushort> virtualKeys, IReadOnlyList<ushort> modifiers) =>
    [
        .. modifiers.Select(key => CreateKeyInput(key, 0)),
        .. virtualKeys.SelectMany(key => new[] { CreateKeyInput(key, 0), CreateKeyInput(key, KeyEventKeyUp) }),
        .. modifiers.Reverse().Select(key => CreateKeyInput(key, KeyEventKeyUp)),
    ];

    private static KeyInput CreateKeyInput(ushort key, uint flags) => new()
    {
        Type = InputKeyboard,
        VirtualKey = key,
        ScanCode = (ushort)MapVirtualKey(key, 0),
        Flags = flags | (IsExtended(key) ? KeyEventExtendedKey : 0),
    };

    /// <summary>방향키와 Home, Delete 같은 키. 표시하지 않으면 키패드의 같은 키로 들어간다.</summary>
    private static bool IsExtended(ushort key) => key is >= 0x21 and <= 0x28 or 0x2D or 0x2E or 0x6F;

    /// <summary>INPUT 구조체의 키보드 입력. 크기와 위치는 64비트 Windows 기준이다.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    internal struct KeyInput
    {
        [FieldOffset(0)]
        public uint Type;

        [FieldOffset(8)]
        public ushort VirtualKey;

        [FieldOffset(10)]
        public ushort ScanCode;

        [FieldOffset(12)]
        public uint Flags;
    }

    /// <summary>INPUT 구조체의 마우스 입력. Type이 0이면 마우스다.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct MouseInput
    {
        [FieldOffset(0)]
        public uint Type;

        [FieldOffset(8)]
        public int X;

        [FieldOffset(12)]
        public int Y;

        [FieldOffset(20)]
        public uint Flags;
    }

    /// <summary>창을 누르거나 보여도 활성 창이 되지 않게 하고, 작업 표시줄과 Alt+Tab에 보이지 않게 한다(ui-ux FR-039).</summary>
    internal static void MakeNoActivate(nint window)
    {
        var style = GetWindowLongPtr(window, ExtendedStyleIndex);
        SetWindowLongPtr(window, ExtendedStyleIndex, style | ExStyleNoActivate | ExStyleToolWindow);
    }

    /// <summary>창이 눌러도 활성 창이 되지 않는 창인지.</summary>
    internal static bool IsNoActivate(nint window) => (GetWindowLongPtr(window, ExtendedStyleIndex) & ExStyleNoActivate) != 0;

    /// <summary>창 왼쪽 위의 화면 좌표와 크기(물리 픽셀).</summary>
    internal static (int X, int Y, int Width, int Height) GetWindowBounds(nint window) =>
        GetWindowRect(window, out var rect) ? (rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top) : (0, 0, 0, 0);

    /// <summary>창을 활성으로 만들지 않고 옮긴다(물리 픽셀).</summary>
    internal static void MoveWindow(nint window, int x, int y) =>
        SetWindowPos(window, 0, x, y, 0, 0, SetPosNoSize | SetPosNoZOrder | SetPosNoActivate);

    /// <summary>활성 창에서 커서 아래에 있는 부분으로 휠을 보낸다. 원이 그 위를 덮고 있어 Windows가 원으로 보낸 휠이다(ui-ux FR-039).</summary>
    /// <param name="delta">굴린 양. 위쪽이 양수다.</param>
    internal static void SendWheelToActiveWindow(int delta)
    {
        var (x, y) = GetCursorPosition();
        var window = GetForegroundWindow();
        while (window != 0)
        {
            var local = new Point { X = x, Y = y };
            ScreenToClient(window, ref local);
            var child = ChildWindowFromPointEx(window, local, SkipUnusableChildren);
            if (child == 0 || child == window)
            {
                break;
            }

            window = child;
        }

        var keys = (IsKeyDown(0x10) ? WheelWithShift : 0) | (IsKeyDown(0x11) ? WheelWithControl : 0);
        PostMessage(window, MouseWheelMessage, (delta << 16) | keys, (y << 16) | (x & 0xFFFF));
    }

    /// <summary>마우스 커서의 화면 좌표(물리 픽셀).</summary>
    internal static (int X, int Y) GetCursorPosition() => GetCursorPos(out var point) ? (point.X, point.Y) : (0, 0);

    /// <summary>연결된 모니터와 작업 영역(물리 픽셀).</summary>
    internal static IReadOnlyList<QuickSlot.MonitorArea> GetMonitors()
    {
        var monitors = new List<QuickSlot.MonitorArea>();
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            if (GetMonitorInfo(monitor, out var info))
            {
                var work = info.Work;
                monitors.Add(new QuickSlot.MonitorArea(info.Device, work.Left, work.Top, work.Right, work.Bottom, (info.Flags & MonitorInfoPrimary) != 0));
            }

            return true;
        }, 0);
        return monitors;
    }

    private const int MouseWheelMessage = 0x020A;
    private const int WheelWithShift = 0x0004;
    private const int WheelWithControl = 0x0008;

    /// <summary>보이지 않거나 쓸 수 없거나 투명한 자식 창은 건너뛴다.</summary>
    private const uint SkipUnusableChildren = 0x0007;

    private const int ExtendedStyleIndex = -20;
    private const nint ExStyleNoActivate = 0x08000000;
    private const nint ExStyleToolWindow = 0x00000080;
    private const uint SetPosNoSize = 0x0001;
    private const uint SetPosNoZOrder = 0x0004;
    private const uint SetPosNoActivate = 0x0010;
    private const uint MonitorInfoPrimary = 1;

    /// <summary>창을 눌렀을 때 활성으로 만들지 묻는 창 메시지(WM_MOUSEACTIVATE).</summary>
    internal const int MouseActivateMessage = 0x0021;

    /// <summary>WM_MOUSEACTIVATE에 돌려주는 값: 활성으로 만들지 않고 누름은 받는다(MA_NOACTIVATE).</summary>
    internal const int NoActivate = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Device;
    }

    private delegate bool MonitorCallback(nint monitor, nint deviceContext, nint rect, nint data);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint window, int index, nint value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out Rect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ScreenToClient(nint window, ref Point point);

    [DllImport("user32.dll")]
    private static extern nint ChildWindowFromPointEx(nint parent, Point point, uint flags);

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(nint window, int message, nint wParam, nint lParam);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfoCore(nint monitor, ref MonitorInfo info);

    private static bool GetMonitorInfo(nint monitor, out MonitorInfo info)
    {
        info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>(), Device = "" };
        return GetMonitorInfoCore(monitor, ref info);
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(nint deviceContext, nint clip, MonitorCallback callback, nint data);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, KeyInput[] inputs, int size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, MouseInput[] inputs, int size);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(uint processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")]
    private static extern uint MapVirtualKey(uint code, uint mapType);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint processId);

    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(nint process, uint flags, [Out] char[] path, ref uint length);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenProcessToken(nint process, uint access, out nint token);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetTokenInformation(nint token, int informationClass, nint information, int size, out int neededSize);

    [DllImport("advapi32.dll")]
    private static extern nint GetSidSubAuthorityCount(nint sid);

    [DllImport("advapi32.dll")]
    private static extern nint GetSidSubAuthority(nint sid, uint index);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint handle);

    /// <summary>창의 제목 표시줄을 어둡게 그린다. 지원하지 않는 Windows에서는 그대로 둔다.</summary>
    internal static void UseDarkTitleBar(System.Windows.Window window)
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        if (handle != 0)
        {
            var on = 1;
            _ = DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref on, sizeof(int));
            var caption = CaptionColor;
            _ = DwmSetWindowAttribute(handle, DwmCaptionColor, ref caption, sizeof(int));
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
