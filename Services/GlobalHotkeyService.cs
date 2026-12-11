using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia.Input;

namespace TesseractAvalonia.Services;

public interface IGlobalHotkeyService : IDisposable
{
    event Action? HotkeyPressed;
    void UpdateKey(string keyName);
}

public static class GlobalHotkeyService
{
    public static IGlobalHotkeyService Create(string initialKey = "F9")
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsGlobalHotkeyService(initialKey);
        }

        return new NullGlobalHotkeyService();
    }
}

internal sealed class NullGlobalHotkeyService : IGlobalHotkeyService
{
    public event Action? HotkeyPressed
    {
        add { }
        remove { }
    }

    public void UpdateKey(string keyName) { }
    public void Dispose() { }
}

[SupportedOSPlatform("windows")]
internal sealed class WindowsGlobalHotkeyService : IGlobalHotkeyService
{
    private const int HotkeyId = 0x9001;
    private const uint WmHotkey = 0x0312;
    private const uint WmClose = 0x0010;
    private const uint WmDestroy = 0x0002;
    private const uint ModNorepeat = 0x4000;

    private readonly SynchronizationContext? _uiContext;
    private readonly Thread _messageThread;
    private readonly ManualResetEventSlim _ready = new(false);

    private IntPtr _hwnd = IntPtr.Zero;
    private uint _currentVk;
    private bool _disposed;
    private WndProcDelegate? _wndProcKeepAlive;

    public event Action? HotkeyPressed;

    public WindowsGlobalHotkeyService(string initialKey = "F9")
    {
        _uiContext = SynchronizationContext.Current;
        _currentVk = MapKeyToVirtualKey(initialKey);

        _messageThread = new Thread(MessageLoop)
        {
            IsBackground = true,
            Name = "GlobalHotkeyMessageThread"
        };
        _messageThread.SetApartmentState(ApartmentState.STA);
        _messageThread.Start();

        _ready.Wait(TimeSpan.FromSeconds(3));
    }

    public void UpdateKey(string keyName)
    {
        uint newVk = MapKeyToVirtualKey(keyName);
        if (newVk == _currentVk)
            return;

        _currentVk = newVk;
        if (_hwnd != IntPtr.Zero)
        {
            UnregisterHotKey(_hwnd, HotkeyId);
            RegisterHotKey(_hwnd, HotkeyId, ModNorepeat, _currentVk);
        }
    }

    private void MessageLoop()
    {
        _wndProcKeepAlive = WndProc;
        string className = "TesseractAvaloniaHotkeyWnd_" + Guid.NewGuid().ToString("N");

        var wc = new WNDCLASS
        {
            lpfnWndProc = _wndProcKeepAlive,
            lpszClassName = className
        };

        RegisterClass(ref wc);
        _hwnd = CreateWindowEx(
            0,
            className,
            "HotkeyWindow",
            0,
            0, 0, 0, 0,
            IntPtr.Zero,
            IntPtr.Zero,
            GetModuleHandle(null),
            IntPtr.Zero);

        if (_hwnd != IntPtr.Zero)
        {
            RegisterHotKey(_hwnd, HotkeyId, ModNorepeat, _currentVk);
        }

        _ready.Set();

        while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            if (_uiContext is not null)
            {
                _uiContext.Post(_ => HotkeyPressed?.Invoke(), null);
            }
            else
            {
                HotkeyPressed?.Invoke();
            }
            return IntPtr.Zero;
        }

        if (msg == WmDestroy)
        {
            UnregisterHotKey(hWnd, HotkeyId);
            PostQuitMessage(0);
            return IntPtr.Zero;
        }

        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private static uint MapKeyToVirtualKey(string keyName)
    {
        if (Enum.TryParse<Key>(keyName, ignoreCase: true, out var key))
        {
            return key switch
            {
                Key.F6 => 0x75,
                Key.F8 => 0x77,
                Key.F9 => 0x78,
                _ => 0x78
            };
        }
        return 0x78;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_hwnd != IntPtr.Zero)
        {
            PostMessage(_hwnd, WmClose, IntPtr.Zero, IntPtr.Zero);
            if (_messageThread.IsAlive)
            {
                _messageThread.Join(TimeSpan.FromSeconds(1));
            }
            _hwnd = IntPtr.Zero;
        }
        _ready.Dispose();
    }

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct WNDCLASS
    {
        public uint style;
        public WndProcDelegate lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern ushort RegisterClass(ref WNDCLASS lpWndClass);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CreateWindowEx(
        uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern void PostQuitMessage(int nExitCode);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
}