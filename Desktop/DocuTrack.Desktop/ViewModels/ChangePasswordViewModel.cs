using DocuTrack.Desktop.Infrastructure;
using DocuTrack.Desktop.Services;

namespace DocuTrack.Desktop.ViewModels;

public sealed class ChangePasswordViewModel : ObservableObject
{
    private readonly ApiClient _api;
    private string _currentPassword = string.Empty;
    private string _newPassword = string.Empty;
    private string _confirmPassword = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _isBusy;

    public ChangePasswordViewModel(ApiClient api)
    {
        _api = api;
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => !IsBusy);
    }

    public event Action? Saved;

    public string CurrentPassword
    {
        get => _currentPassword;
        set => SetProperty(ref _currentPassword, value);
    }

    public string NewPassword
    {
        get => _newPassword;
        set => SetProperty(ref _newPassword, value);
    }

    public string ConfirmPassword
    {
        get => _confirmPassword;
        set => SetProperty(ref _confirmPassword, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    public AsyncRelayCommand SaveCommand { get; }

    private async Task SaveAsync()
    {
        ErrorMessage = string.Empty;

        if (string.IsNullOrEmpty(CurrentPassword))
        {
            ErrorMessage = "Enter your current password.";
            return;
        }

        if (NewPassword.Length < 12)
        {
            ErrorMessage = "The new password must contain at least 12 characters.";
            return;
        }

        if (!string.Equals(NewPassword, ConfirmPassword, StringComparison.Ordinal))
        {
            ErrorMessage = "The new password and confirmation do not match.";
            return;
        }

        IsBusy = true;

        try
        {
            await _api.ChangePasswordAsync(CurrentPassword, NewPassword);
            Saved?.Invoke();
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not change the password: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
