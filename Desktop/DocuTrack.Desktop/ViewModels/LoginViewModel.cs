using DocuTrack.Desktop.Infrastructure;
using DocuTrack.Desktop.Services;

namespace DocuTrack.Desktop.ViewModels;

public sealed class LoginViewModel : ObservableObject
{
    private readonly ApiClient _api;
    private readonly SessionService _session;
    private string _email = string.Empty;
    private string _password = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _isBusy;

    public LoginViewModel(ApiClient api, SessionService session)
    {
        _api = api;
        _session = session;
        LoginCommand = new AsyncRelayCommand(LoginAsync, () => !IsBusy);
    }

    public event Action? LoginSucceeded;

    public string Email
    {
        get => _email;
        set => SetProperty(ref _email, value);
    }

    public string Password
    {
        get => _password;
        set => SetProperty(ref _password, value);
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
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(IsNotBusy));
            }
        }
    }

    public bool IsNotBusy => !IsBusy;

    public string ServerAddress => _api.BaseAddress;

    public AsyncRelayCommand LoginCommand { get; }

    private async Task LoginAsync()
    {
        ErrorMessage = string.Empty;

        var email = Email.Trim();
        if (email.Length == 0 || string.IsNullOrEmpty(Password))
        {
            ErrorMessage = "Enter both your email address and password.";
            return;
        }

        IsBusy = true;

        try
        {
            var response = await _api.LoginAsync(email, Password);
            _session.Start(response);
            _api.SetToken(response.AccessToken);
            Password = string.Empty;
            LoginSucceeded?.Invoke();
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not sign in: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
