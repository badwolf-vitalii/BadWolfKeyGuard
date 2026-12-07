using System.Drawing;
using System.Windows;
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

    public void Update(bool enabled, bool available, bool active)
    {
        _protection.Enabled = available;
        _protection.Checked = enabled && available;
        _notify.Text = !available ? "BadWolfKeyGuard - monitoring unavailable"
            : active ? "BadWolfKeyGuard - filtering active"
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
        var resource = Application.GetResourceStream(new Uri(
            "pack://application:,,,/BadWolfKeyGuard;component/Assets/BadWolfKeyGuard.ico", UriKind.Absolute))
            ?? throw new InvalidOperationException("The application icon resource is unavailable.");
        using var stream = resource.Stream;
        using var icon = new Icon(stream, Forms.SystemInformation.SmallIconSize);
        return (Icon)icon.Clone();
    }
}
