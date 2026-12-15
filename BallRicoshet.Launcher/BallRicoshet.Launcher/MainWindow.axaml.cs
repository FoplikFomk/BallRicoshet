using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using BallRicoshet.Launcher.Services;

namespace BallRicoshet.Launcher;

public partial class MainWindow : Window
{
    private readonly UpdateService _update = new();
    private Manifest? _pending;
    private readonly CancellationTokenSource _cts = new();

    public MainWindow()
    {
        InitializeComponent();
        PlayButton.Click += OnPlay;
        UpdateButton.Click += OnUpdate;
        _ = InitAsync();
    }

    private async Task InitAsync()
    {
        var m = await _update.FetchAsync(_cts.Token);
        if (m is null)
        {
            StatusText.Text = "Сервер недоступен. Играть локальной версией.";
            PlayButton.IsEnabled = System.IO.File.Exists(_update.GameExe);
            return;
        }
        if (m.Version == _update.LocalVersion)
        {
            StatusText.Text = $"Игра обновлена (v{_update.LocalVersion})";
            PlayButton.IsEnabled = true;
            return;
        }
        _pending = m;
        StatusText.Text = $"Доступно обновление v{m.Version} (у тебя v{_update.LocalVersion})";
        UpdateButton.IsVisible = true;
        PlayButton.IsEnabled = true;
    }

    private async void OnUpdate(object? sender, RoutedEventArgs e)
    {
        if (_pending is null) return;
        UpdateButton.IsVisible = false;
        PlayButton.IsEnabled = false;
        Progress.IsVisible = true;
        Progress.Maximum = _pending.Files.Length;
        StatusText.Text = "Обновление...";

        var progress = new Progress<(int done, int total, string file)>(p =>
        {
            Progress.Value = p.done;
            StatusText.Text = $"Скачивание {p.done}/{p.total}: {p.file}";
        });

        await _update.ApplyAsync(_pending, progress, _cts.Token);
        Progress.IsVisible = false;
        StatusText.Text = $"Обновлено до v{_pending.Version}";
        PlayButton.IsEnabled = true;
    }

    private void OnPlay(object? sender, RoutedEventArgs e)
    {
        var psi = new ProcessStartInfo
        {
            FileName = _update.GameExe,
            WorkingDirectory = _update.GameDir,
            UseShellExecute = false
        };
        Process.Start(psi);
        Close();
    }
}