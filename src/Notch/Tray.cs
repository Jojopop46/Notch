using System.Windows.Forms;

namespace Notch;

sealed class Tray : IDisposable
{
    readonly NotifyIcon icon;

    public Tray(Action openSettings, Action<bool> setPaused, Action exit)
    {
        var pause = new ToolStripMenuItem(Strings.Pause) { CheckOnClick = true };
        pause.CheckedChanged += (_, _) => { pause.Text = pause.Checked ? Strings.Show : Strings.Pause; setPaused(pause.Checked); };
        var startup = new ToolStripMenuItem(Strings.StartWithWindows) { Checked = Startup.IsEnabled(), CheckOnClick = true };
        startup.CheckedChanged += (_, _) => Startup.Set(startup.Checked);

        var menu = new ContextMenuStrip();
        menu.Items.Add(Strings.Settings, null, (_, _) => openSettings());
        menu.Items.Add(pause);
        menu.Items.Add(startup);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Strings.Exit, null, (_, _) => exit());
        menu.Opening += (_, _) => startup.Checked = Startup.IsEnabled(); // puede cambiar desde Ajustes

        icon = new NotifyIcon
        {
            // shortcut: ícono genérico de Windows; poner un .ico propio antes de publicar en la Store.
            Icon = System.Drawing.SystemIcons.Application,
            Text = Strings.AppName,
            ContextMenuStrip = menu,
            Visible = true,
        };
        icon.DoubleClick += (_, _) => openSettings();
    }

    public void Balloon(string text) => icon.ShowBalloonTip(5000, Strings.AppName, text, ToolTipIcon.Warning);

    public void Dispose() => icon.Dispose();
}
