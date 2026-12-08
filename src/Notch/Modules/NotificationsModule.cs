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

    const int MaxShown = 3; // las que caben en el alto por defecto
    readonly DispatcherTimer poll = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly DispatcherTimer popupEnd = new() { Interval = TimeSpan.FromSeconds(6) };
    NotificationTracker tracker = new();
    readonly TextBlock compactText = Ui.Text(size: 13, weight: FontWeights.SemiBold);
    readonly StackPanel list = new();
    readonly TextBlock message = Ui.Text(size: 12, color: Ui.Dim);
    UserNotificationListener? listener;
    DateTime popupUntil;
    bool busy;

    public NotificationsModule()
    {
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
            var latest = all.OrderByDescending(n => n.CreationTime).Take(MaxShown).ToList();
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
    }

    void Render(List<UserNotification> items)
    {
        list.Children.Clear();
        message.Text = items.Count == 0 ? Strings.NoNotifications : "";
        foreach (var n in items)
        {
            var (title, body) = Texts(n);
            var close = Ui.IconButton("", "Descartar", () => { listener?.RemoveNotification(n.Id); _ = Poll(); });
            DockPanel.SetDock(close, Dock.Right);
            var text = new StackPanel
            {
                Children =
                {
                    Ui.Text($"{AppName(n)} · {n.CreationTime.LocalDateTime:HH:mm}", 11, color: Ui.Dim),
                    Ui.Text(title, 12, FontWeights.SemiBold),
                },
            };
            if (body.Length > 0) text.Children.Add(Ui.Text(body, 12, color: Ui.Dim));
            list.Children.Add(new DockPanel { Margin = new Thickness(0, 8, 0, 0), Children = { close, text } });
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
