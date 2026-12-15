using System;
using Avalonia.Controls;

namespace BallRicoshet.UI.Panels;

public partial class SettingsPanel : UserControl
{
    public event EventHandler? LinkEmailClicked;
    public event EventHandler? SignInClicked;

    public SettingsPanel() { InitializeComponent(); }

    private void OnLinkEmailClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => LinkEmailClicked?.Invoke(this, EventArgs.Empty);

    private void OnSignInClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => SignInClicked?.Invoke(this, EventArgs.Empty);
}