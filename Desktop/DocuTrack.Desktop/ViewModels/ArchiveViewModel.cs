using System.Collections.ObjectModel;
using System.Windows;
using DocuTrack.Desktop.Infrastructure;
using DocuTrack.Desktop.Services;
using DocuTrack.Shared.Models.Documents;
using Microsoft.Win32;

namespace DocuTrack.Desktop.ViewModels;

/// <summary>
/// Records-management archive. Only an active Records Manager in the document's
/// department may archive, and only an approved document is eligible.
/// </summary>
public sealed class ArchiveViewModel : ObservableObject
{
    private readonly ApiClient _api;
    private readonly SessionService _session;
    private bool _loaded;

    private string _searchText = string.Empty;
    private DateTime? _fromDate;
    private DateTime? _toDate;
    private bool _isBusy;
    private string _errorMessage = string.Empty;
    private string _statusMessage = string.Empty;

    private DocumentDto? _selectedDocument;
    private string _archiveReason = string.Empty;
    private string _archiveRemarks = string.Empty;
    private string _archiveError = string.Empty;
    private bool _isArchiving;

    public ArchiveViewModel(ApiClient api, SessionService session)
    {
        _api = api;
        _session = session;

        var user = session.CurrentUser;
        CanArchive = SessionRoleChecks.HasDepartmentRole(user, "Records Manager");

        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
        ArchiveSelectedCommand = new AsyncRelayCommand(ArchiveSelectedAsync, () => CanArchive && SelectedDocument is not null && !IsArchiving);
        DownloadCommand = new AsyncRelayCommand<ArchiveRecordDto>(DownloadAsync);
        ClearFiltersCommand = new RelayCommand(ClearFilters);
    }

    public bool CanArchive { get; }

    public bool IsSuperAdmin => SessionRoleChecks.IsSuperAdmin(_session.CurrentUser);

    public ObservableCollection<ArchiveRecordDto> Records { get; } = new();

    public ObservableCollection<DocumentDto> EligibleDocuments { get; } = new();

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    public DateTime? FromDate
    {
        get => _fromDate;
        set => SetProperty(ref _fromDate, value);
    }

    public DateTime? ToDate
    {
        get => _toDate;
        set => SetProperty(ref _toDate, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(ShowEmptyState));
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

    public bool ShowEmptyState => !IsBusy && Records.Count == 0;

    public DocumentDto? SelectedDocument
    {
        get => _selectedDocument;
        set
        {
            if (SetProperty(ref _selectedDocument, value))
            {
                ArchiveSelectedCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string ArchiveReason
    {
        get => _archiveReason;
        set => SetProperty(ref _archiveReason, value);
    }

    public string ArchiveRemarks
    {
        get => _archiveRemarks;
        set => SetProperty(ref _archiveRemarks, value);
    }

    public string ArchiveError
    {
        get => _archiveError;
        private set
        {
            if (SetProperty(ref _archiveError, value))
            {
                OnPropertyChanged(nameof(HasArchiveError));
            }
        }
    }

    public bool HasArchiveError => !string.IsNullOrWhiteSpace(ArchiveError);

    public bool IsArchiving
    {
        get => _isArchiving;
        private set
        {
            if (SetProperty(ref _isArchiving, value))
            {
                ArchiveSelectedCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand ArchiveSelectedCommand { get; }

    public AsyncRelayCommand<ArchiveRecordDto> DownloadCommand { get; }

    public RelayCommand ClearFiltersCommand { get; }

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
            var records = await _api.GetArchiveAsync(
                string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim(),
                null,
                FromDate is DateTime from ? DateOnly.FromDateTime(from) : null,
                ToDate is DateTime to ? DateOnly.FromDateTime(to) : null);

            Records.Clear();
            foreach (var record in records)
            {
                Records.Add(record);
            }

            if (CanArchive && !_loaded)
            {
                await LoadEligibleDocumentsAsync();
            }

            _loaded = true;
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.IsUnauthorized
                ? "Your session has expired. Sign out and sign in again."
                : exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not load the archive: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(ShowEmptyState));
        }
    }

    private async Task LoadEligibleDocumentsAsync()
    {
        try
        {
            var documents = await _api.GetDocumentsAsync(status: "Approved", includeArchived: false);
            EligibleDocuments.Clear();
            foreach (var document in documents)
            {
                EligibleDocuments.Add(document);
            }

            SelectedDocument = EligibleDocuments.FirstOrDefault();
        }
        catch
        {
            EligibleDocuments.Clear();
        }
    }

    private async Task ArchiveSelectedAsync()
    {
        var document = SelectedDocument;
        if (document is null)
        {
            return;
        }

        ArchiveError = string.Empty;
        if (string.IsNullOrWhiteSpace(ArchiveReason))
        {
            ArchiveError = "Enter the retention reason for this archive action.";
            return;
        }

        IsArchiving = true;
        try
        {
            await _api.ArchiveDocumentAsync(new ArchiveDocumentRequest
            {
                DocumentId = document.DocumentId,
                ArchiveReason = ArchiveReason.Trim(),
                Remarks = string.IsNullOrWhiteSpace(ArchiveRemarks) ? null : ArchiveRemarks.Trim()
            });

            StatusMessage = $"Archived '{document.Title}'. The approved version and its history were retained.";
            ArchiveReason = string.Empty;
            ArchiveRemarks = string.Empty;
            EligibleDocuments.Remove(document);
            SelectedDocument = EligibleDocuments.FirstOrDefault();
            await LoadAsync();
        }
        catch (ApiException exception)
        {
            ArchiveError = exception.Message;
        }
        catch (Exception exception)
        {
            ArchiveError = "Could not archive the document: " + exception.Message;
        }
        finally
        {
            IsArchiving = false;
        }
    }

    private async Task DownloadAsync(ArchiveRecordDto record)
    {
        if (record.VersionId <= 0)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Save archived version",
            FileName = $"archive-{record.DocumentId}-v{record.VersionNumber}",
            Filter = "All files|*.*"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            await _api.DownloadDocumentVersionAsync(record.DocumentId, record.VersionId, dialog.FileName);
            StatusMessage = "Archived version downloaded.";
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not download the archived file: " + exception.Message;
        }
    }

    private void ClearFilters()
    {
        SearchText = string.Empty;
        FromDate = null;
        ToDate = null;
        _ = LoadAsync();
    }
}
