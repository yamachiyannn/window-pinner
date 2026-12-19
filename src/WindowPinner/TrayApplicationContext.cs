using System.ComponentModel;

namespace WindowPinner;

/// <summary>
/// Owns the notification-area icon and its dynamically generated context menu.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly WindowManager _windowManager = new();
    private readonly ContextMenuStrip _contextMenu = new();
    private readonly NotifyIcon _trayIcon;
    private bool _isExiting;

    public TrayApplicationContext()
    {
        _contextMenu.Opening += OnContextMenuOpening;

        _trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "WindowPinner",
            ContextMenuStrip = _contextMenu,
            Visible = true
        };
    }

    private void OnContextMenuOpening(object? sender, CancelEventArgs e)
    {
        RebuildContextMenu();
    }

    private void RebuildContextMenu()
    {
        foreach (ToolStripItem oldItem in _contextMenu.Items.Cast<ToolStripItem>().ToArray())
        {
            oldItem.Dispose();
        }
        _contextMenu.Items.Clear();

        _contextMenu.Items.Add(new ToolStripMenuItem("WindowPinner - 最前面に固定 / 解除")
        {
            Enabled = false
        });
        _contextMenu.Items.Add(new ToolStripSeparator());

        IReadOnlyList<WindowInfo> windows = _windowManager.GetVisibleWindows();
        if (windows.Count == 0)
        {
            _contextMenu.Items.Add(new ToolStripMenuItem("表示中のウィンドウがありません")
            {
                Enabled = false
            });
        }
        else
        {
            foreach (WindowInfo window in windows)
            {
                var item = new ToolStripMenuItem(EscapeMenuText(window.Title))
                {
                    Checked = _windowManager.IsPinned(window.Handle),
                    CheckOnClick = false,
                    ToolTipText = window.Title
                };

                IntPtr handle = window.Handle;
                item.Click += (_, _) => _windowManager.TogglePin(handle);
                _contextMenu.Items.Add(item);
            }
        }

        _contextMenu.Items.Add(new ToolStripSeparator());

        var unpinAllItem = new ToolStripMenuItem("すべての固定を解除")
        {
            Enabled = _windowManager.PinnedCount > 0
        };
        unpinAllItem.Click += (_, _) => _windowManager.UnpinAll();
        _contextMenu.Items.Add(unpinAllItem);

        _contextMenu.Items.Add(new ToolStripSeparator());

        var exitItem = new ToolStripMenuItem("終了");
        exitItem.Click += (_, _) => ExitApplication();
        _contextMenu.Items.Add(exitItem);
    }

    private static string EscapeMenuText(string text) => text.Replace("&", "&&", StringComparison.Ordinal);

    private void ExitApplication()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;
        _windowManager.UnpinAll();

        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _contextMenu.Dispose();

        ExitThread();
    }
}
