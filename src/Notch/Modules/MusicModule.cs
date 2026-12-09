using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Notch.Core;
using Windows.Media.Control;
using MediaManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using MediaSession = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace Notch.Modules;

/// <summary>Lo que suena en cualquier app que informe a Windows (Spotify, navegador, Apple Music…).</summary>
sealed class MusicModule : INotchModule
{
    public string Id => "music";
    public string Title => Strings.Music;
    public string Icon => "";
    public UIElement Compact { get; }
    public UIElement Expanded { get; }
    public bool HasCompactContent { get; private set; }
    public bool KeepsOpen => false;
    public event Action? CompactChanged;
    public event Action? Attention;
    string? lastTrack; // null hasta la primera canción: al arrancar no se anima

    readonly Dispatcher ui = Application.Current.Dispatcher;
    readonly DispatcherTimer progressTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly Image compactArt = new() { Width = 22, Height = 22, Margin = new Thickness(0, 0, 8, 0) };
    readonly TextBlock compactText = Ui.Text(size: 13);
    readonly Image art = new() { Width = 72, Height = 72, Stretch = Stretch.UniformToFill };
    readonly TextBlock title = Ui.Text(Strings.NothingPlaying, 15, FontWeights.SemiBold);
    readonly TextBlock artist = Ui.Text("", 12, dim: true);
    readonly ProgressBar progress = new() { Style = (Style)Application.Current.Resources["ThinProgress"], Maximum = 1 };
    readonly Slider volume = new() { Style = (Style)Application.Current.Resources["ThinSlider"], ToolTip = Strings.Volume, VerticalAlignment = VerticalAlignment.Center };
    readonly Button mute;
    bool showingVolume; // evita que pintar el valor actual lo vuelva a enviar a Windows
    readonly Button playPause;
    readonly StackPanel controls;

    MediaManager? manager;
    MediaSession? session;
    bool playing, expanded;

    public MusicModule()
    {
        Compact = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { new Border { CornerRadius = new CornerRadius(4), ClipToBounds = true, Child = compactArt }, compactText },
        };
        compactText.MaxWidth = 280;
        title.TextWrapping = TextWrapping.Wrap;
        title.MaxHeight = 42; // máximo dos líneas
        compactText.VerticalAlignment = VerticalAlignment.Center;

        playPause = Ui.IconButton("", Strings.PlayPause, () => Do(s => s.TryTogglePlayPauseAsync().AsTask()));
        playPause.Width = playPause.Height = 40;
        playPause.FontSize = 18;
        controls = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                Ui.IconButton("", Strings.Previous, () => Do(s => s.TrySkipPreviousAsync().AsTask())),
                playPause,
                Ui.IconButton("", Strings.Next, () => Do(s => s.TrySkipNextAsync().AsTask())),
            },
        };

        var artFrame = new Border { CornerRadius = new CornerRadius(8), ClipToBounds = true, Child = art, Width = 72, Height = 72 }.Themed(Border.BackgroundProperty, "Faint");
        var info = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Children = { title, artist } };
        var top = new DockPanel { Children = { artFrame, info } };
        DockPanel.SetDock(artFrame, Dock.Left);

        // Zona de clic más alta que la barra (4 px) para poder acertarle.
        var seekArea = new Border
        {
            Background = Brushes.Transparent, Padding = new Thickness(0, 5, 0, 5), Margin = new Thickness(0, 5, 0, 1),
            Child = progress, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = Strings.Seek,
        };
        seekArea.MouseLeftButtonDown += (_, e) => Seek(e.GetPosition(progress).X / Math.Max(1, progress.ActualWidth));

        mute = Ui.IconButton("", Strings.Mute, () => { Volume.SetMuted(!Volume.Muted); ShowVolume(); });
        mute.Width = mute.Height = 26;
        mute.FontSize = 12;
        volume.ValueChanged += (_, e) => { if (!showingVolume) { Volume.SetLevel(e.NewValue); ShowVolume(); } };
        var volumeRow = new DockPanel { Margin = new Thickness(0, 2, 0, 0), Children = { mute, volume } };
        DockPanel.SetDock(mute, Dock.Left);
        volume.Margin = new Thickness(6, 0, 0, 0);

        Expanded = new StackPanel { Children = { Ui.Header(Strings.Music.ToUpperInvariant()), new Border { Height = 8 }, top, seekArea, controls, volumeRow } };
        progressTimer.Tick += (_, _) => UpdateProgress();
        SetEmpty();
    }

    int startId; // invalida un Start() que aún espera a RequestAsync cuando llega Stop()

    public async void Start()
    {
        var id = ++startId;
        try
        {
            var m = await MediaManager.RequestAsync();
            if (id != startId) return; // se detuvo mientras esperábamos
            manager = m;
            manager.CurrentSessionChanged += OnSessionChanged;
            Attach(manager.GetCurrentSession());
        }
        catch (Exception) { SetEmpty(); } // sin servicio de medios (p. ej. Windows N): el módulo queda vacío
    }

    public void Stop()
    {
        startId++;
        if (manager is not null) manager.CurrentSessionChanged -= OnSessionChanged;
        manager = null;
        Attach(null);
        progressTimer.Stop();
    }

    // BeginInvoke: no bloquear el hilo de eventos de Windows esperando a la interfaz.
    void OnSessionChanged(MediaManager m, CurrentSessionChangedEventArgs e) =>
        ui.BeginInvoke(() => { if (manager == m) Attach(m.GetCurrentSession()); });

    public void OnExpandedChanged(bool e)
    {
        expanded = e;
        if (e) ShowVolume(); // pudo cambiar con las teclas de volumen mientras estaba cerrada
        UpdateTimer();
    }

    void Attach(MediaSession? s)
    {
        if (session is not null)
        {
            session.MediaPropertiesChanged -= OnMedia;
            session.PlaybackInfoChanged -= OnPlayback;
            session.TimelinePropertiesChanged -= OnTimeline;
        }
        session = s;
        if (session is null) { SetEmpty(); return; }
        session.MediaPropertiesChanged += OnMedia;
        session.PlaybackInfoChanged += OnPlayback;
        session.TimelinePropertiesChanged += OnTimeline;
        _ = RefreshMedia();
        RefreshPlayback();
        UpdateProgress();
    }

    void OnMedia(MediaSession s, MediaPropertiesChangedEventArgs e) => ui.BeginInvoke(() => _ = RefreshMedia());
    void OnPlayback(MediaSession s, PlaybackInfoChangedEventArgs e) => ui.BeginInvoke(RefreshPlayback);
    void OnTimeline(MediaSession s, TimelinePropertiesChangedEventArgs e) => ui.BeginInvoke(UpdateProgress);

    int refreshId; // solo la última petición pinta: evita la carátula de la canción anterior

    async Task RefreshMedia()
    {
        var s = session;
        if (s is null) return;
        var id = ++refreshId;
        try
        {
            var p = await s.TryGetMediaPropertiesAsync();
            if (s != session || id != refreshId) return; // llegó otra actualización mientras esperábamos
            title.Text = string.IsNullOrWhiteSpace(p.Title) ? Strings.NothingPlaying : p.Title;
            artist.Text = p.Artist;
            compactText.Text = string.IsNullOrWhiteSpace(p.Artist) ? p.Title : $"{p.Title} — {p.Artist}";
            var img = p.Thumbnail is null ? null : await LoadImage(p.Thumbnail);
            if (id != refreshId) return;
            art.Source = compactArt.Source = img;
            Tint(img is null ? null : ArtColor.Pick(Pixels(img)));
            compactArt.Visibility = img is null ? Visibility.Collapsed : Visibility.Visible;
            SetHasCompact(!string.IsNullOrWhiteSpace(p.Title));
            var track = $"{p.Title}|{p.Artist}";
            if (!string.IsNullOrWhiteSpace(p.Title) && lastTrack is not null && track != lastTrack) Attention?.Invoke();
            lastTrack = track;
        }
        catch (Exception) { SetEmpty(); } // la app de música se cerró a mitad de la llamada
    }

    void RefreshPlayback()
    {
        try
        {
            var info = session?.GetPlaybackInfo();
            playing = info?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            playPause.Content = playing ? "" : "";
            UpdateTimer();
        }
        catch (Exception) { SetEmpty(); }
    }

    void UpdateProgress()
    {
        try
        {
            var t = session?.GetTimelineProperties();
            if (t is null || t.EndTime <= t.StartTime) { progress.Value = 0; return; }
            var pos = t.Position + (playing ? DateTimeOffset.Now - t.LastUpdatedTime : TimeSpan.Zero);
            progress.Value = Math.Clamp((pos - t.StartTime) / (t.EndTime - t.StartTime), 0, 1);
        }
        catch (Exception) { progress.Value = 0; }
    }

    // Solo se interpola el progreso cuando se ve y suena: en reposo, cero CPU.
    void UpdateTimer()
    {
        if (expanded && playing) progressTimer.Start(); else progressTimer.Stop();
    }

    void SetEmpty()
    {
        Tint(null);
        title.Text = Strings.NothingPlaying;
        artist.Text = "";
        art.Source = compactArt.Source = null;
        progress.Value = 0;
        playing = false;
        playPause.Content = "";
        controls.IsEnabled = session is not null;
        SetHasCompact(false);
    }

    void SetHasCompact(bool v)
    {
        controls.IsEnabled = session is not null;
        if (HasCompactContent == v) return;
        HasCompactContent = v;
        CompactChanged?.Invoke();
    }

    void ShowVolume()
    {
        var level = Volume.Level;
        VolumeEnabled(level is not null);
        showingVolume = true;
        volume.Value = level ?? 0;
        showingVolume = false;
        mute.Content = Volume.Muted ? "" : "";
    }

    void VolumeEnabled(bool on) => volume.IsEnabled = mute.IsEnabled = on;

    async void Seek(double fraction)
    {
        try
        {
            var s = session;
            var t = s?.GetTimelineProperties();
            if (s is null || t is null || t.EndTime <= t.StartTime) return;
            progress.Value = Math.Clamp(fraction, 0, 1);
            var target = t.StartTime + (t.EndTime - t.StartTime) * progress.Value;
            await s.TryChangePlaybackPositionAsync(target.Ticks); // apps que no permiten saltar lo ignoran
        }
        catch (Exception) { } // la sesión se cerró
    }

    // La barra y el volumen toman el color de la carátula; sin carátula de color, el acento del tema.
    void Tint((byte R, byte G, byte B)? c)
    {
        foreach (var e in new FrameworkElement[] { progress, volume })
        {
            if (c is { } x) e.Resources["Accent"] = new SolidColorBrush(Color.FromRgb(x.R, x.G, x.B));
            else e.Resources.Remove("Accent");
        }
    }

    static byte[] Pixels(BitmapSource img)
    {
        var bgra = new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0);
        var stride = bgra.PixelWidth * 4;
        var data = new byte[stride * bgra.PixelHeight];
        bgra.CopyPixels(data, stride, 0);
        return data;
    }

    async void Do(Func<MediaSession, Task<bool>> action)
    {
        try { if (session is not null) await action(session); }
        catch (Exception) { } // la sesión pudo cerrarse justo al pulsar
    }

    static async Task<BitmapImage?> LoadImage(Windows.Storage.Streams.IRandomAccessStreamReference r)
    {
        try
        {
            using var winStream = await r.OpenReadAsync();
            using var stream = winStream.AsStreamForRead();
            var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            ms.Position = 0;
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.DecodePixelWidth = 144;
            img.StreamSource = ms;
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch (Exception) { return null; }
    }
}
