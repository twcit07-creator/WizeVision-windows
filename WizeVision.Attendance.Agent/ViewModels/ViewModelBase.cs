using CommunityToolkit.Mvvm.ComponentModel;

namespace WizeVision.Attendance.Agent.ViewModels;

/// <summary>
/// Base class for all ViewModels.
/// Uses CommunityToolkit.Mvvm to provide INotifyPropertyChanged support.
/// </summary>
public abstract partial class ViewModelBase : ObservableObject
{
    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private string? _statusMessage;

    protected void SetError(string message)
    {
        ErrorMessage = message;
        StatusMessage = null;
    }

    protected void SetStatus(string message)
    {
        StatusMessage = message;
        ErrorMessage = null;
    }

    protected void ClearMessages()
    {
        ErrorMessage = null;
        StatusMessage = null;
    }
}