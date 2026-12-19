using System.Runtime.InteropServices;
using System.Text;

namespace WindowPinner;

internal readonly record struct WindowInfo(IntPtr Handle, string Title);

/// <summary>
/// Enumerates visible top-level windows and manages the windows pinned by this app.
/// </summary>
internal sealed class WindowManager
{
    private static readonly IntPtr HwndTopmost = new(-1);
    private static readonly IntPtr HwndNotTopmost = new(-2);

    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpNoOwnerZOrder = 0x0200;

    private static readonly HashSet<string> ExcludedWindowClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd"
    };

    private readonly HashSet<IntPtr> _pinnedWindows = [];

    public int PinnedCount => _pinnedWindows.Count;

    public bool IsPinned(IntPtr handle) => _pinnedWindows.Contains(handle);

    /// <summary>
    /// Returns visible, titled top-level windows belonging to other processes.
    /// </summary>
    public IReadOnlyList<WindowInfo> GetVisibleWindows()
    {
        RemoveInvalidHandles();

        var windows = new List<WindowInfo>();
        uint ownProcessId = (uint)Environment.ProcessId;

        EnumWindowsProc callback = (handle, lParam) =>
        {
            if (!IsWindowVisible(handle))
            {
                return true;
            }

            _ = GetWindowThreadProcessId(handle, out uint processId);
            if (processId == ownProcessId || IsExcludedShellWindow(handle))
            {
                return true;
            }

            int titleLength = GetWindowTextLength(handle);
            if (titleLength <= 0)
            {
                return true;
            }

            var titleBuilder = new StringBuilder(titleLength + 1);
            _ = GetWindowText(handle, titleBuilder, titleBuilder.Capacity);
            string title = titleBuilder.ToString();

            if (!string.IsNullOrWhiteSpace(title))
            {
                windows.Add(new WindowInfo(handle, title));
            }

            return true;
        };

        _ = EnumWindows(callback, IntPtr.Zero);

        return windows
            .OrderBy(window => window.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    /// <summary>
    /// Toggles topmost state for a window. The return value is its resulting
    /// WindowPinner-managed state; a failed Win32 operation leaves the old state intact.
    /// </summary>
    public bool TogglePin(IntPtr handle)
    {
        if (!IsWindow(handle))
        {
            _pinnedWindows.Remove(handle);
            return false;
        }

        if (_pinnedWindows.Contains(handle))
        {
            if (SetWindowPos(handle, HwndNotTopmost, 0, 0, 0, 0, PositionFlags))
            {
                _pinnedWindows.Remove(handle);
                return false;
            }

            return true;
        }

        if (SetWindowPos(handle, HwndTopmost, 0, 0, 0, 0, PositionFlags))
        {
            _pinnedWindows.Add(handle);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Removes topmost state from every still-existing window pinned by this app.
    /// </summary>
    public void UnpinAll()
    {
        foreach (IntPtr handle in _pinnedWindows.ToArray())
        {
            if (!IsWindow(handle) || SetWindowPos(handle, HwndNotTopmost, 0, 0, 0, 0, PositionFlags))
            {
                _pinnedWindows.Remove(handle);
            }
        }
    }

    private const uint PositionFlags = SwpNoSize | SwpNoMove | SwpNoActivate | SwpNoOwnerZOrder;

    private void RemoveInvalidHandles()
    {
        foreach (IntPtr handle in _pinnedWindows.ToArray())
        {
            if (!IsWindow(handle))
            {
                _pinnedWindows.Remove(handle);
            }
        }
    }

    private static bool IsExcludedShellWindow(IntPtr handle)
    {
        var className = new StringBuilder(256);
        _ = GetClassName(handle, className, className.Capacity);
        return ExcludedWindowClasses.Contains(className.ToString());
    }

    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool EnumWindowsProc(IntPtr handle, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr handle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr handle);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowTextLength(IntPtr handle);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowText(IntPtr handle, StringBuilder text, int maxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetClassName(IntPtr handle, StringBuilder className, int maxCount);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr handle,
        IntPtr insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);
}
