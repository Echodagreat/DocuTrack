using System.Collections.ObjectModel;
using DocuTrack.Desktop.Infrastructure;
using DocuTrack.Desktop.Services;
using DocuTrack.Shared.Models.Backup;

namespace DocuTrack.Desktop.ViewModels;

/// <summary>
/// Super Admin-only database backup management. The backend restricts the
/// operation to the DocuTrack_Development catalog and verifies restore output.
/// </summary>
public sealed class BackupViewModel : ObservableObject
{
    private readonly ApiClient _api;
    private bool _isBusy;
    private string _errorMessage = string.Empty;
    private string _statusMessage = string.Empty;
    private RestoreVerificationResultDto? _restoreResult;

    public BackupViewModel(ApiClient api)
    {
        _api = api;
        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
        CreateBackupCommand = new AsyncRelayCommand(CreateAsync, () => !IsBusy);
        VerifyRestoreCommand = new AsyncRelayCommand(VerifyAsync, () => !IsBusy);
    }

    public ObservableCollection<BackupFileDto> Backups { get; } = new();

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RefreshCommand.RaiseCanExecuteChanged();
                CreateBackupCommand.RaiseCanExecuteChanged();
                VerifyRestoreCommand.RaiseCanExecuteChanged();
            }
        }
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

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (SetProperty(ref _statusMessage, value))
            {
                OnPropertyChanged(nameof(HasStatusMessage));
            }
        }
    }

    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);

    public RestoreVerificationResultDto? RestoreResult
    {
        get => _restoreResult;
        private set
        {
            if (SetProperty(ref _restoreResult, value))
            {
                OnPropertyChanged(nameof(HasRestoreResult));
                OnPropertyChanged(nameof(RestoreSummary));
            }
        }
    }

    public bool HasRestoreResult => RestoreResult is not null;

    public string RestoreSummary => RestoreResult is null
        ? string.Empty
        : $"{(RestoreResult.Succeeded ? "Restore verified" : "Restore failed")} into {RestoreResult.TargetDatabase}: " +
          $"{RestoreResult.TableCount} table(s), {RestoreResult.UserCount} user(s), " +
          $"{RestoreResult.DocumentCount} document(s). {RestoreResult.Message}";

    public string LatestBackupLabel => Backups.Count == 0
        ? "No backups recorded in the configured backup folder."
        : $"Latest backup: {Backups[0].FileName} ({Backups[0].SizeBytes:N0} bytes, {Backups[0].CreatedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm})";

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand CreateBackupCommand { get; }

    public AsyncRelayCommand VerifyRestoreCommand { get; }

    public async Task LoadAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            var backups = await _api.GetBackupsAsync();
            Backups.Clear();
            foreach (var backup in backups)
            {
                Backups.Add(backup);
            }

            OnPropertyChanged(nameof(LatestBackupLabel));
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.IsUnauthorized
                ? "Your session has expired. Sign out and sign in again."
                : exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not load backups: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task CreateAsync()
    {
        IsBusy = true;
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;
        try
        {
            var result = await _api.CreateBackupAsync();
            StatusMessage = $"{result.Message} File: {result.FileName} ({result.SizeBytes:N0} bytes).";
            await LoadAsync();
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not create a backup: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task VerifyAsync()
    {
        IsBusy = true;
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;
        try
        {
            RestoreResult = await _api.VerifyRestoreAsync();
            StatusMessage = RestoreResult.Succeeded
                ? "The latest backup was restored into an isolated verification database."
                : "Restore verification did not succeed.";
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not verify the restore: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
