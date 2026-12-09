using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Notch.Core;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Notch.Modules;

/// <summary>Avisos de Windows dentro de la notch. Sondea cada 2 s: el evento NotificationChanged solo funciona en apps de la Store.</summary>
sealed class NotificationsModule : INotchModule
{
    public string Id => "notifications";
    public string Title => Strings.Notifications;
    public string Icon => "";
    public UIElement Compact { get; }
    public UIElement Expanded { get; }
    public bool HasCompactContent => popupUntil > DateTime.Now;
    public bool CompactUrgent => HasCompactContent;
    public bool KeepsOpen => false;
    public event Action? CompactChanged;
    public event Action? Attention;

    const int MaxShown = 3; // las que caben en el alto por defecto
    readonly DispatcherTimer poll = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly DispatcherTimer popupEnd = new() { Interval = TimeSpan.FromSeconds(6) };
    NotificationTracker tracker = new();
    readonly TextBlock compactText = Ui.Text(size: 13, weight: FontWeights.SemiBold);
    readonly StackPanel list = new();
    readonly TextBlock message = Ui.Text(size: 12, dim: true);
    readonly Action<Func<AppSettings, AppSettings>> changeSettings;
    string[] muted = [];
    UserNotificationListener? listener;
    DateTime popupUntil;
    bool busy;

    public NotificationsModule(Action<Func<AppSettings, AppSettings>> changeSettings)
    {
        this.changeSettings = changeSettings;
        compactText.MaxWidth = 300;
        var icon = Ui.Text(Icon, 12);
        icon.FontFamily = new FontFamily("Segoe MDL2 Assets");
        icon.Margin = new Thickness(0, 0, 8, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;
        Compact = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { icon, compactText },
        };
        message.TextWrapping = TextWrapping.Wrap;
        Expanded = new StackPanel { Children = { Ui.Header(Strings.Notifications.ToUpperInvariant()), list, message } };
        poll.Tick += async (_, _) => await Poll();
        popupEnd.Tick += (_, _) => { popupEnd.Stop(); popupUntil = default; CompactChanged?.Invoke(); };
    }

    public async void Start()
    {
        try
        {
            listener = UserNotificationListener.Current;
            if (await listener.RequestAccessAsync() != UserNotificationListenerAccessStatus.Allowed)
            {
                listener = null;
                message.Text = Strings.NotificationsDenied;
                return;
            }
        }
        catch (Exception) { listener = null; message.Text = Strings.NotificationsDenied; return; }
        await Poll();
        poll.Start();
    }

    // Al reactivarlo, lo que llegó mientras estaba apagado no salta como nuevo.
    public void Stop() { poll.Stop(); popupEnd.Stop(); popupUntil = default; tracker = new(); }

    async Task Poll()
    {
        if (listener is null || busy) return;
        busy = true;
        try
        {
            var all = await listener.GetNotificationsAsync(NotificationKinds.Toast);
            var fresh = tracker.NewIds(all.Select(n => n.Id));
            var latest = all.Where(n => !muted.Contains(AppName(n))).OrderByDescending(n => n.CreationTime).Take(MaxShown).ToList();
            Render(latest);
            var newest = latest.FirstOrDefault(n => fresh.Contains(n.Id));
            if (newest is not null && poll.IsEnabled) Popup(newest);
        }
        catch (Exception) { /* el centro de notificaciones puede fallar puntualmente; se reintenta en 2 s */ }
        finally { busy = false; }
    }

    void Popup(UserNotification n)
    {
        var (title, _) = Texts(n);
        compactText.Text = $"{AppName(n)} · {title}";
        popupUntil = DateTime.Now + popupEnd.Interval;
        popupEnd.Stop();
        popupEnd.Start();
        CompactChanged?.Invoke();
        Attention?.Invoke();
    }

    public void OnSettingsChanged(AppSettings s)
    {
        if (muted.SequenceEqual(s.MutedApps)) return;
        muted = s.MutedApps;
        _ = Poll();
    }

    void Mute(string app) => changeSettings(x => x.MutedApps.Contains(app) ? x : x with { MutedApps = [.. x.MutedApps, app] });

    /// <summary>Abre la app que envió el aviso (por su AppUserModelId, como hace el menú Inicio).</summary>
    static void Open(UserNotification n)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $@"shell:AppsFolder\{n.AppInfo.AppUserModelId}")); }
        catch (Exception) { /* app desinstalada o sin acceso directo: no se puede abrir */ }
    }

    void Render(List<UserNotification> items)
    {
        list.Children.Clear();
        message.Text = items.Count == 0 ? Strings.NoNotifications : "";
        foreach (var n in items)
        {
            var (title, body) = Texts(n);
            var close = Ui.IconButton("", Strings.Dismiss, () => { listener?.RemoveNotification(n.Id); _ = Poll(); });
            var app = AppName(n);
            var mute = Ui.IconButton("", string.Format(Strings.MuteApp, app), () => Mute(app));
            mute.IsEnabled = app.Length > 0;
            DockPanel.SetDock(close, Dock.Right);
            DockPanel.SetDock(mute, Dock.Right);
            var text = new StackPanel
            {
                Cursor = System.Windows.Input.Cursors.Hand,
                Background = Brushes.Transparent, // todo el texto recibe el clic
                ToolTip = string.Format(Strings.OpenApp, app),
                Children =
                {
                    Ui.Text($"{app} · {n.CreationTime.LocalDateTime:HH:mm}", 11, dim: true),
                    Ui.Text(title, 12, FontWeights.SemiBold),
                },
            };
            if (body.Length > 0) text.Children.Add(Ui.Text(body, 12, dim: true));
            text.MouseLeftButtonUp += (_, _) => Open(n);
            list.Children.Add(new DockPanel { Margin = new Thickness(0, 8, 0, 0), Children = { close, mute, text } });
        }
    }

    static string AppName(UserNotification n)
    {
        try { return n.AppInfo.DisplayInfo.DisplayName; } catch (Exception) { return ""; }
    }

    static (string Title, string Body) Texts(UserNotification n)
    {
        var lines = n.Notification.Visual?.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements().Select(t => t.Text).ToList() ?? [];
        return (lines.FirstOrDefault() ?? "", string.Join(" ", lines.Skip(1)).Replace('\n', ' '));
    }
}
