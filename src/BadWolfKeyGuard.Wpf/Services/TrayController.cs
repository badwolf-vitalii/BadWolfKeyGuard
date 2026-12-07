using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace BadWolfKeyGuard.Wpf.Services;

internal sealed class TrayController : IDisposable
{
    private readonly Forms.NotifyIcon _notify;
    private readonly Forms.ContextMenuStrip _menu;
    private readonly Forms.ToolStripMenuItem _protection;
    private readonly Icon _icon;
    private bool _disposed;

    public TrayController(Dispatcher dispatcher, Action show, Action toggleProtection, Action exit)
    {
        void Post(Action action)
        {
            if (!_disposed && !dispatcher.HasShutdownStarted)
                dispatcher.BeginInvoke(action);
        }

        _icon = CreateIcon();
        _menu = new Forms.ContextMenuStrip();
        _menu.Items.Add("Open BadWolfKeyGuard", null, (_, _) => Post(show));
        _protection = new Forms.ToolStripMenuItem("Enable keyboard filtering", null, (_, _) => Post(toggleProtection));
        _menu.Items.Add(_protection);
        _menu.Items.Add(new Forms.ToolStripSeparator());
        _menu.Items.Add("Exit", null, (_, _) => Post(exit));
        _notify = new Forms.NotifyIcon
        {
            Icon = _icon,
            Text = "BadWolfKeyGuard",
            ContextMenuStrip = _menu,
            Visible = true
        };
        _notify.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                Post(show);
        };
    }

    public BitmapSource CreateWindowIcon()
    {
        var result = Imaging.CreateBitmapSourceFromHIcon(_icon.Handle, Int32Rect.Empty,
            BitmapSizeOptions.FromEmptyOptions());
        result.Freeze();
        return result;
    }

    public void Update(bool enabled, bool available)
    {
        _protection.Enabled = available;
        _protection.Checked = enabled && available;
        _notify.Text = !available ? "BadWolfKeyGuard - monitoring unavailable"
            : enabled ? "BadWolfKeyGuard - filtering active"
            : "BadWolfKeyGuard - monitoring only";
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _notify.Visible = false;
        _notify.Dispose();
        _menu.Dispose();
        _icon.Dispose();
    }

    private static Icon CreateIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(Color.Transparent);
        using var shield = new SolidBrush(Color.FromArgb(54, 89, 200));
        using var white = new Pen(Color.White, 1.7f) { LineJoin = LineJoin.Round };
        using var keys = new SolidBrush(Color.White);
        graphics.FillPolygon(shield, new PointF[]
        {
            new(16, 1), new(29, 6), new(28, 19), new(24, 25),
            new(16, 31), new(8, 25), new(4, 19), new(3, 6)
        });
        graphics.DrawRectangle(white, 7, 9, 18, 12);
        for (int row = 0; row < 2; row++)
            for (int col = 0; col < 4; col++)
                graphics.FillRectangle(keys, 10 + col * 3.6f, 12 + row * 3, 2, 1.5f);
        graphics.FillRectangle(keys, 12, 18, 8, 1.3f);

        IntPtr handle = bitmap.GetHicon();
        try
        {
            using var temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}
