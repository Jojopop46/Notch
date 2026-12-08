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
            Icon = LoadIcon(),
            Text = Strings.AppName,
            ContextMenuStrip = menu,
            Visible = true,
        };
        icon.DoubleClick += (_, _) => openSettings();
    }

    // El .ico va como recurso; se pide el tamaño pequeño del sistema para que se vea nítido en la bandeja.
    static System.Drawing.Icon LoadIcon()
    {
        var info = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/notch.ico"));
        using var stream = info.Stream;
        return new System.Drawing.Icon(stream, SystemInformation.SmallIconSize);
    }

    public void Balloon(string text, ToolTipIcon kind = ToolTipIcon.Warning) => icon.ShowBalloonTip(5000, Strings.AppName, text, kind);

    public void SetVersion(string version) => icon.Text = $"{Strings.AppName} {version}";

    /// <summary>Añade "Reiniciar para actualizar" arriba del menú y avisa.</summary>
    public void ShowUpdate(string version, Action restart)
    {
        var menu = icon.ContextMenuStrip!;
        if (menu.Items[0].Tag as string != "update")
        {
            menu.Items.Insert(0, new ToolStripSeparator());
            menu.Items.Insert(0, new ToolStripMenuItem(string.Format(Strings.RestartToUpdate, version), null, (_, _) => restart()) { Tag = "update" });
        }
        Balloon(string.Format(Strings.UpdateReady, version), ToolTipIcon.Info);
    }

    public void Dispose() => icon.Dispose();
}
