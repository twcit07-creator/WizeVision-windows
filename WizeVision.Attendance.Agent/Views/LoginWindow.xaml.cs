using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WizeVision.Attendance.Agent.ViewModels;

namespace WizeVision.Attendance.Agent.Views;

public partial class LoginWindow : Window
{
    private readonly LoginViewModel _viewModel;
    private bool _allowClose;

    public LoginWindow(
        LoginViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel;
        DataContext = _viewModel;

        Closing += LoginWindow_OnClosing;
    }

    public void ShowForLogin(
    string? message = null)
    {
        _viewModel.PrepareForLogin(
            message);

        var passwordBox = FindVisualChild<PasswordBox>(this);
        passwordBox?.Clear();

        Show();
        Activate();
        Focus();

        passwordBox?.Focus();
    }

    private async void LoginButton_OnClick(
        object sender,
        RoutedEventArgs e)
    {
        await TryLoginAsync();
    }

    private async void PinPasswordBox_OnKeyDown(
        object sender,
        System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        e.Handled = true;

        await TryLoginAsync();
    }

    private async Task TryLoginAsync()
    {
        if (LoginButton.IsEnabled == false)
            return;

        LoginButton.IsEnabled = false;

        try
        {
            var passwordBox = FindVisualChild<PasswordBox>(this);
            var pin = passwordBox?.Password ?? string.Empty;

            var success = await _viewModel.LoginAsync(
                pin,
                CancellationToken.None);

            if (!success)
                return;

            passwordBox?.Clear();
            Hide();
        }
        finally
        {
            LoginButton.IsEnabled = true;
        }
    }

    private void LoginWindow_OnClosing(
        object? sender,
        CancelEventArgs e)
    {
        if (_allowClose)
            return;

        e.Cancel = true;
        Hide();
    }

    public void AllowCloseForShutdown()
    {
        _allowClose = true;
    }

    private static T? FindVisualChild<T>(
        DependencyObject parent)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);

            if (child is T typedChild)
                return typedChild;

            var result = FindVisualChild<T>(child);

            if (result is not null)
                return result;
        }

        return null;
    }

    private void Close_Click(object s, RoutedEventArgs e)
    {
        var openApps = GetOpenUserApplications();

        if (openApps.Count > 0)
        {
            var appList = string.Join(
                Environment.NewLine,
                openApps.Select(app => $"• {app}")
            );

            var result = System.Windows.MessageBox.Show(
                "Some Applications are still running. Still want to continue?" +
                Environment.NewLine +
                Environment.NewLine +
                "Open applications:" +
                Environment.NewLine +
                appList,
                "Applications Still Open",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes)
                return;

            Process.Start(new ProcessStartInfo
            {
                FileName = "shutdown",
                Arguments = "/s /t 10 /c \"System is shutting down from WizeVision Attendance.\"",
                CreateNoWindow = true,
                UseShellExecute = false
            });
        }
    }

    private void EmailTextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        e.Handled = true;
        PinPasswordBox.Focus();

    }

    private static List<string> GetOpenUserApplications()
    {
        var currentProcessId = Environment.ProcessId;

        return Process.GetProcesses()
            .Where(process =>
            {
                try
                {
                    if (process.Id == currentProcessId)
                        return false;

                    if (process.MainWindowHandle == IntPtr.Zero)
                        return false;

                    if (string.IsNullOrWhiteSpace(process.MainWindowTitle))
                        return false;

                    return true;
                }
                catch
                {
                    return false;
                }
            })
            .Select(process => process.MainWindowTitle)
            .Distinct()
            .OrderBy(title => title)
            .ToList();
    }
}