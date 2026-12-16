using System;
using System.Threading.Tasks;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace RpcAll;

public class Preferences
{
    public string ApplicationId { get; set; } = "";
    public bool ShowDetails { get; set; } = true;
    public bool UseImages { get; set; } = true;
    public string FallbackImage { get; set; } = "";
    public bool StartEnabled { get; set; } = true;
}

public partial class MainWindow : Window
{
    private readonly string configPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RPC-ALL", "settings.json");
    private Preferences prefs = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DiscordPipe discord = new();
    private bool enabled, busy, closing, exitRequested;
    private System.Windows.Forms.NotifyIcon? tray;
    private string app = "", detail = "";
    private DateTime lastSent = DateTime.MinValue;
    private string lastPayload = "";
    private string processName = "";
    private IntPtr foreground;
    private IntPtr urlWindow, taskWindow;
    private string? browserUrl;
    private Task<string?>? urlTask;
    private DateTime lastUrlRead = DateTime.MinValue;
    private DateTime started = DateTimeOffset.UtcNow.UtcDateTime;

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int count);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    public MainWindow()
    {
        InitializeComponent();
        tray = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "RPC-ALL",
            Visible = true,
            ContextMenuStrip = new System.Windows.Forms.ContextMenuStrip()
        };
        tray.ContextMenuStrip.Items.Add("Открыть", null, (_, _) => RestoreWindow());
        tray.ContextMenuStrip.Items.Add("Выход", null, (_, _) => { exitRequested = true; Close(); });
        tray.DoubleClick += (_, _) => RestoreWindow();
        Closing += (_, e) =>
        {
            if (!exitRequested && !System.Windows.Application.Current.Dispatcher.HasShutdownStarted)
            { e.Cancel = true; Hide(); }
        };
        try { if (File.Exists(configPath)) prefs = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(configPath)) ?? new(); } catch { }
        IdBox.Text = prefs.ApplicationId;
        DetailsCheck.IsChecked = prefs.ShowDetails;
        EnabledCheck.IsChecked = prefs.StartEnabled;
        ImagesCheck.IsChecked = prefs.UseImages;
        FallbackBox.Text = prefs.FallbackImage;
        enabled = prefs.StartEnabled;
        UpdateToggle();
        timer.Tick += async (_, _) => await TickAsync();
        Loaded += async (_, _) => { timer.Start(); await TickAsync(); };
        Closed += (_, _) => { closing = true; timer.Stop(); discord.Dispose(); tray?.Dispose(); };
    }

    private void Capture()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return;
        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == Environment.ProcessId || pid == 0) return;
        var title = new StringBuilder(2048);
        GetWindowText(hwnd, title, title.Capacity);
        try
        {
            using var process = Process.GetProcessById((int)pid);
            processName = process.ProcessName;
            foreground = hwnd;
            var name = FriendlyName(processName);
            var nextDetail = title.ToString().Trim();
            if (nextDetail.Length == 0) nextDetail = "Активное окно";
            if (name != app) started = DateTime.UtcNow;
            app = name;
            detail = nextDetail;
        }
        catch { }
    }

    private static string FriendlyName(string name) => name.ToLowerInvariant() switch
    {
        "devenv" => "Visual Studio", "code" => "Visual Studio Code",
        "chrome" => "Google Chrome", "msedge" => "Microsoft Edge",
        "firefox" => "Firefox", "winword" => "Microsoft Word",
        "excel" => "Microsoft Excel", "explorer" => "Проводник",
        "discord" => "Discord", "obs64" => "OBS Studio",
        _ => System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(name.Replace('_', ' '))
    };

    private static string LimitText(string value, int max)
    {
        if (value.Length <= max) return value;
        int n = max;
        if (char.IsHighSurrogate(value[n - 1])) n--;
        return value[..n];
    }

    private async Task TickAsync()
    {
        if (busy || closing) return;
        busy = true;
        try
        {
            Capture();
            AppName.Text = app.Length == 0 ? "Ожидание окна" : app;
            WindowDetail.Text = prefs.ShowDetails && detail.Length > 0 ? detail : "Заголовок скрыт";
            if (!enabled) { SetStatus("●  Присутствие приостановлено", false); return; }
            if (string.IsNullOrWhiteSpace(prefs.ApplicationId))
            { SetStatus("●  Укажите Application ID в настройках", false); return; }
            if (app.Length == 0) { SetStatus("●  Ожидание активного окна", false); return; }
            bool connected = await discord.ConnectAsync(prefs.ApplicationId);
            if (!connected) { SetStatus("●  Discord не подключён", false); return; }
            if (!enabled) return;
            if (prefs.UseImages && PresenceImages.IsBrowser(processName))
            {
                if (urlWindow != foreground) { urlWindow = foreground; browserUrl = null; lastUrlRead = DateTime.MinValue; }
                if (urlTask?.IsCompleted == true)
                {
                    if (urlTask.IsCompletedSuccessfully && taskWindow == foreground) browserUrl = urlTask.Result;
                    urlTask = null;
                }
                if (urlTask == null && DateTime.UtcNow - lastUrlRead > TimeSpan.FromSeconds(8))
                {
                    var handle = foreground;
                    taskWindow = handle;
                    urlTask = Task.Run(() => PresenceImages.BrowserUrl(handle));
                    lastUrlRead = DateTime.UtcNow;
                }
            }
            string? image = prefs.UseImages ? PresenceImages.ImageFor(processName,
                PresenceImages.IsBrowser(processName) && urlWindow == foreground ? browserUrl : null, prefs.FallbackImage) : null;
            var payload = JsonSerializer.Serialize(new
            {
                cmd = "SET_ACTIVITY",
                args = new { pid = Environment.ProcessId, activity = new
                {
                    type = 0, name = LimitText(app, 128),
                    assets = image == null ? null : new { large_image = image, large_text = LimitText(app, 128) },
                    details = prefs.ShowDetails && detail.Length >= 2 ? LimitText(detail, 128) : null,
                    state = LimitText(app.Length >= 2 ? app : app + " ", 128),
                    timestamps = new { start = new DateTimeOffset(started).ToUnixTimeSeconds() }
                }},
                nonce = Guid.NewGuid().ToString()
            });
            // Discord derives the large activity name from the registered application.
            // Avoid sending identical updates on every foreground poll.
            var fingerprint = $"{app}\n{(prefs.ShowDetails ? detail : "")}\n{started.Ticks}\n{image}";
            if (fingerprint != lastPayload || DateTime.UtcNow - lastSent > TimeSpan.FromSeconds(60))
            {
                await discord.SendAsync(payload);
                lastPayload = fingerprint;
                lastSent = DateTime.UtcNow;
            }
            SetStatus("●  Discord подключён", true);
        }
        catch { discord.Dispose(); lastPayload = ""; SetStatus("●  Ошибка подключения Discord", false); }
        finally { busy = false; }
    }

    private void SetStatus(string text, bool ok)
    {
        Connection.Text = text;
        Connection.Foreground = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(ok ? "#A9E3C4" : "#B9B0C2"));
    }
    private void UpdateToggle() => ToggleButton.Content = enabled ? "Приостановить" : "Запустить";
    private async void TogglePresence(object sender, RoutedEventArgs e)
    {
        enabled = !enabled; UpdateToggle();
        if (!enabled)
        {
            try { await discord.ClearAsync(); } catch { }
            discord.Dispose(); lastPayload = "";
        }
        await TickAsync();
    }
    private void ShowHome(object sender, RoutedEventArgs e) { HomePage.Visibility = Visibility.Visible; SettingsPage.Visibility = Visibility.Collapsed; FadeIn(HomePage); }
    private void ShowSettings(object sender, RoutedEventArgs e) { HomePage.Visibility = Visibility.Collapsed; SettingsPage.Visibility = Visibility.Visible; FadeIn(SettingsPage); }
    private static void FadeIn(UIElement element) { element.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220))); }
    private async void SaveSettings(object sender, RoutedEventArgs e)
    {
        var id = IdBox.Text.Trim();
        if (id.Length > 0 && (!ulong.TryParse(id, out _) || id.Length < 17))
        { SettingsError.Text = "Введите числовой Application ID из Developer Portal."; return; }
        var next = new Preferences { ApplicationId = id, ShowDetails = DetailsCheck.IsChecked == true, StartEnabled = EnabledCheck.IsChecked == true,
            UseImages = ImagesCheck.IsChecked == true, FallbackImage = FallbackBox.Text.Trim() };
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
            File.WriteAllText(configPath, JsonSerializer.Serialize(next, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { SettingsError.Text = "Не удалось сохранить: " + ex.Message; return; }
        if (prefs.ApplicationId != id) { try { await discord.ClearAsync(); } catch { } discord.Dispose(); }
        prefs = next; lastPayload = ""; SettingsError.Text = "Настройки сохранены.";
        await TickAsync();
    }
    private void DragTitle(object sender, MouseButtonEventArgs e) { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); }
    private void Minimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void RestoreWindow() { Show(); WindowState = WindowState.Normal; Activate(); }
    private void CloseWindow(object sender, RoutedEventArgs e) => Hide();
}


