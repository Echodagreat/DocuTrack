using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using DocuTrack.Desktop.Infrastructure;
using DocuTrack.Desktop.Services;
using DocuTrack.Shared.Models.Approvals;
using DocuTrack.Shared.Models.Categories;
using DocuTrack.Shared.Models.Documents;
using Microsoft.Win32;

namespace DocuTrack.Desktop.ViewModels;

/// <summary>
/// Document workspace shared by every non-administrative role. The backend makes
/// every visibility, ownership, and workflow decision; this view model only
/// reflects the flags the server returns.
/// </summary>
public sealed class DocumentsViewModel : ObservableObject
{
    private static readonly string[] VisibilityValues =
    {
        "Private", "Department", "ManagersOnly"
    };

    private static readonly string[] StatusLabels =
    {
        "All statuses", "Draft", "Pending approval", "Approved", "Rejected", "Archived"
    };

    private readonly ApiClient _api;
    private readonly SessionService _session;
    private bool _loaded;

    private string _searchText = string.Empty;
    private string _selectedStatus = "All statuses";
    private bool _mineOnly;
    private bool _isBusy;
    private string _errorMessage = string.Empty;
    private string _statusMessage = string.Empty;

    private DocumentDto? _selectedDocument;
    private bool _isDetailBusy;

    private bool _isEditorOpen;
    private string _editorHeading = "Register document";
    private string _editorTitle = string.Empty;
    private string _editorDescription = string.Empty;
    private string _editorReferenceNo = string.Empty;
    private DateTime _editorDocumentDate = DateTime.Today;
    private CategoryDto? _editorCategory;
    private string _editorVisibility = "Department";
    private bool _editorOfflineAllowed;
    private string _editorChangeDescription = "Initial version";
    private string _selectedFilePath = string.Empty;
    private string _editorErrorMessage = string.Empty;
    private int? _editingDocumentId;

    private string _versionChangeDescription = string.Empty;

    public DocumentsViewModel(ApiClient api, SessionService session)
    {
        _api = api;
        _session = session;

        var user = session.CurrentUser;
        IsSuperAdmin = SessionRoleChecks.IsSuperAdmin(user);
        CanCreate = !IsSuperAdmin && user?.DepartmentId is not null;

        StatusOptions = new ObservableCollection<string>(StatusLabels);
        VisibilityOptions = new ObservableCollection<string>(VisibilityValues);
        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
        NewDocumentCommand = new RelayCommand(BeginCreate, () => CanCreate);
        EditDocumentCommand = new RelayCommand(BeginEdit, () => SelectedDocument?.CanManage == true);
        SaveDocumentCommand = new AsyncRelayCommand(SaveAsync, () => !IsBusy && IsEditorOpen);
        CancelEditorCommand = new RelayCommand(CloseEditor);
        SubmitCommand = new AsyncRelayCommand(SubmitAsync, () => SelectedDocument?.CanSubmit == true);
        WithdrawCommand = new AsyncRelayCommand(WithdrawAsync, () => SelectedDocument?.Status == "PendingApproval");
        UploadVersionCommand = new AsyncRelayCommand(UploadVersionAsync, () => SelectedDocument?.CanManage == true && !string.IsNullOrWhiteSpace(_selectedFilePath));
        DownloadCommand = new AsyncRelayCommand<DocumentVersionDto>(DownloadAsync);
        ClearFiltersCommand = new RelayCommand(ClearFilters);
    }

    public bool IsSuperAdmin { get; }

    public bool CanCreate { get; }

    public bool IsDepartmentWorkspace => !IsSuperAdmin;

    public ObservableCollection<DocumentDto> Documents { get; } = new();

    public ObservableCollection<CategoryDto> Categories { get; } = new();

    public ObservableCollection<DocumentVersionDto> Versions { get; } = new();

    public ObservableCollection<ApprovalHistoryDto> ApprovalHistory { get; } = new();

    public ObservableCollection<ArchiveRecordDto> ArchiveRecords { get; } = new();

    public ObservableCollection<string> StatusOptions { get; }

    public ObservableCollection<string> VisibilityOptions { get; }

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    public string SelectedStatus
    {
        get => _selectedStatus;
        set => SetProperty(ref _selectedStatus, value);
    }

    public bool MineOnly
    {
        get => _mineOnly;
        set => SetProperty(ref _mineOnly, value);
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

    public bool IsDetailBusy
    {
        get => _isDetailBusy;
        private set => SetProperty(ref _isDetailBusy, value);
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

    public DocumentDto? SelectedDocument
    {
        get => _selectedDocument;
        set
        {
            if (SetProperty(ref _selectedDocument, value))
            {
                EditDocumentCommand.RaiseCanExecuteChanged();
                SubmitCommand.RaiseCanExecuteChanged();
                WithdrawCommand.RaiseCanExecuteChanged();
                UploadVersionCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(HasSelection));
                OnPropertyChanged(nameof(CanEditSelected));
                OnPropertyChanged(nameof(CanSubmitSelected));
                OnPropertyChanged(nameof(HasApprovalHistory));
                OnPropertyChanged(nameof(HasArchiveHistory));
                OnPropertyChanged(nameof(HasVersions));

                if (value is not null)
                {
                    _ = LoadDetailAsync(value.DocumentId);
                }
                else
                {
                    Versions.Clear();
                    ApprovalHistory.Clear();
                    ArchiveRecords.Clear();
                }
            }
        }
    }

    public bool HasSelection => SelectedDocument is not null;

    public bool CanEditSelected => SelectedDocument?.CanManage == true;

    public bool CanSubmitSelected => SelectedDocument?.CanSubmit == true;

    public bool HasVersions => Versions.Count > 0;

    public bool HasApprovalHistory => ApprovalHistory.Count > 0;

    public bool HasArchiveHistory => ArchiveRecords.Count > 0;

    public bool IsEditorOpen
    {
        get => _isEditorOpen;
        private set
        {
            if (SetProperty(ref _isEditorOpen, value))
            {
                SaveDocumentCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string EditorHeading
    {
        get => _editorHeading;
        private set => SetProperty(ref _editorHeading, value);
    }

    public string EditorTitle
    {
        get => _editorTitle;
        set => SetProperty(ref _editorTitle, value);
    }

    public string EditorDescription
    {
        get => _editorDescription;
        set => SetProperty(ref _editorDescription, value);
    }

    public string EditorReferenceNo
    {
        get => _editorReferenceNo;
        set => SetProperty(ref _editorReferenceNo, value);
    }

    public DateTime EditorDocumentDate
    {
        get => _editorDocumentDate;
        set => SetProperty(ref _editorDocumentDate, value);
    }

    public CategoryDto? EditorCategory
    {
        get => _editorCategory;
        set => SetProperty(ref _editorCategory, value);
    }

    public string EditorVisibility
    {
        get => _editorVisibility;
        set => SetProperty(ref _editorVisibility, value);
    }

    public bool EditorOfflineAllowed
    {
        get => _editorOfflineAllowed;
        set => SetProperty(ref _editorOfflineAllowed, value);
    }

    public string EditorChangeDescription
    {
        get => _editorChangeDescription;
        set => SetProperty(ref _editorChangeDescription, value);
    }

    public string SelectedFilePath
    {
        get => _selectedFilePath;
        private set
        {
            if (SetProperty(ref _selectedFilePath, value))
            {
                OnPropertyChanged(nameof(SelectedFileName));
                UploadVersionCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string SelectedFileName =>
        string.IsNullOrWhiteSpace(SelectedFilePath) ? "No file chosen" : Path.GetFileName(SelectedFilePath);

    public string EditorErrorMessage
    {
        get => _editorErrorMessage;
        private set
        {
            if (SetProperty(ref _editorErrorMessage, value))
            {
                OnPropertyChanged(nameof(HasEditorError));
            }
        }
    }

    public bool HasEditorError => !string.IsNullOrWhiteSpace(EditorErrorMessage);

    public string VersionChangeDescription
    {
        get => _versionChangeDescription;
        set => SetProperty(ref _versionChangeDescription, value);
    }

    public AsyncRelayCommand RefreshCommand { get; }

    public RelayCommand NewDocumentCommand { get; }

    public RelayCommand EditDocumentCommand { get; }

    public AsyncRelayCommand SaveDocumentCommand { get; }

    public RelayCommand CancelEditorCommand { get; }

    public AsyncRelayCommand SubmitCommand { get; }

    public AsyncRelayCommand WithdrawCommand { get; }

    public AsyncRelayCommand UploadVersionCommand { get; }

    public AsyncRelayCommand<DocumentVersionDto> DownloadCommand { get; }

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
            if (!_loaded)
            {
                await LoadCategoriesAsync();
                _loaded = true;
            }

            var status = MapStatus(SelectedStatus);
            var documents = await _api.GetDocumentsAsync(
                string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim(),
                null,
                null,
                status,
                includeArchived: SelectedStatus == "Archived");

            var userId = _session.CurrentUser?.UserId;
            var filtered = MineOnly && userId is int currentUserId
                ? documents.Where(document => document.CreatedBy == currentUserId)
                : documents;

            var previousId = SelectedDocument?.DocumentId;
            Documents.Clear();
            foreach (var document in filtered)
            {
                Documents.Add(document);
            }

            SelectedDocument = previousId is int id
                ? Documents.FirstOrDefault(document => document.DocumentId == id)
                : Documents.FirstOrDefault();

            OnPropertyChanged(nameof(HasDocuments));
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.IsUnauthorized
                ? "Your session has expired. Sign out and sign in again."
                : exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not load documents: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(HasDocuments));
            OnPropertyChanged(nameof(ShowEmptyState));
        }
    }

    public bool HasDocuments => Documents.Count > 0;

    public bool ShowEmptyState => !IsBusy && Documents.Count == 0;

    public void ChooseFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose a document file",
            Filter = "Documents|*.pdf;*.doc;*.docx;*.xls;*.xlsx;*.txt;*.csv;*.png;*.jpg;*.jpeg|All files|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog() == true)
        {
            SelectedFilePath = dialog.FileName;
            if (EditorChangeDescription.Length == 0)
            {
                EditorChangeDescription = "Initial version";
            }
        }
    }

    private async Task LoadCategoriesAsync()
    {
        try
        {
            var departmentId = IsSuperAdmin ? (int?)null : _session.CurrentUser?.DepartmentId;
            var categories = await _api.GetCategoriesAsync(departmentId: departmentId);
            Categories.Clear();
            foreach (var category in categories)
            {
                Categories.Add(category);
            }
        }
        catch
        {
            Categories.Clear();
        }
    }

    private async Task LoadDetailAsync(int documentId)
    {
        IsDetailBusy = true;
        try
        {
            var detail = await _api.GetDocumentAsync(documentId);
            if (SelectedDocument?.DocumentId != documentId)
            {
                return;
            }

            Versions.Clear();
            foreach (var version in detail.Versions)
            {
                Versions.Add(version);
            }

            ApprovalHistory.Clear();
            foreach (var request in detail.ApprovalHistory)
            {
                ApprovalHistory.Add(request);
            }

            ArchiveRecords.Clear();
            foreach (var record in detail.ArchiveRecords)
            {
                ArchiveRecords.Add(record);
            }

            OnPropertyChanged(nameof(HasVersions));
            OnPropertyChanged(nameof(HasApprovalHistory));
            OnPropertyChanged(nameof(HasArchiveHistory));
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not load document details: " + exception.Message;
        }
        finally
        {
            IsDetailBusy = false;
        }
    }

    private void BeginCreate()
    {
        _editingDocumentId = null;
        EditorHeading = "Register document";
        EditorTitle = string.Empty;
        EditorDescription = string.Empty;
        EditorReferenceNo = string.Empty;
        EditorDocumentDate = DateTime.Today;
        EditorCategory = Categories.FirstOrDefault();
        EditorVisibility = "Department";
        EditorOfflineAllowed = false;
        EditorChangeDescription = "Initial version";
        SelectedFilePath = string.Empty;
        EditorErrorMessage = string.Empty;
        IsEditorOpen = true;
    }

    private void BeginEdit()
    {
        var document = SelectedDocument;
        if (document is null)
        {
            return;
        }

        _editingDocumentId = document.DocumentId;
        EditorHeading = "Edit document metadata";
        EditorTitle = document.Title;
        EditorDescription = document.Description ?? string.Empty;
        EditorReferenceNo = document.ReferenceNo;
        EditorDocumentDate = document.DocumentDate.ToDateTime(TimeOnly.MinValue);
        EditorCategory = Categories.FirstOrDefault(category => category.CategoryId == document.CategoryId)
            ?? new CategoryDto { CategoryId = document.CategoryId, CategoryName = document.CategoryName };
        if (EditorCategory is not null && !Categories.Contains(EditorCategory))
        {
            Categories.Add(EditorCategory);
        }

        EditorVisibility = document.VisibilityScope;
        EditorOfflineAllowed = document.OfflineAllowed;
        EditorErrorMessage = string.Empty;
        SelectedFilePath = string.Empty;
        IsEditorOpen = true;
    }

    private void CloseEditor()
    {
        IsEditorOpen = false;
        EditorErrorMessage = string.Empty;
    }

    private async Task SaveAsync()
    {
        EditorErrorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(EditorTitle))
        {
            EditorErrorMessage = "Enter a document title.";
            return;
        }

        if (EditorCategory is null || EditorCategory.CategoryId <= 0)
        {
            EditorErrorMessage = "Choose a category. A Department Admin must create categories for this department first.";
            return;
        }

        if (_editingDocumentId is null && string.IsNullOrWhiteSpace(SelectedFilePath))
        {
            EditorErrorMessage = "Choose the file to upload for the initial document version.";
            return;
        }

        IsBusy = true;
        try
        {
            if (_editingDocumentId is int documentId)
            {
                var updated = await _api.UpdateDocumentAsync(
                    documentId,
                    new UpdateDocumentRequest
                    {
                        Title = EditorTitle.Trim(),
                        Description = NullIfBlank(EditorDescription),
                        ReferenceNo = NullIfBlank(EditorReferenceNo),
                        DocumentDate = DateOnly.FromDateTime(EditorDocumentDate),
                        CategoryId = EditorCategory.CategoryId,
                        VisibilityScope = EditorVisibility,
                        OfflineAllowed = EditorOfflineAllowed
                    });

                StatusMessage = $"Updated '{updated.Title}'.";
            }
            else
            {
                var created = await _api.CreateDocumentAsync(
                    new CreateDocumentRequest
                    {
                        Title = EditorTitle.Trim(),
                        Description = NullIfBlank(EditorDescription),
                        ReferenceNo = NullIfBlank(EditorReferenceNo),
                        DocumentDate = DateOnly.FromDateTime(EditorDocumentDate),
                        CategoryId = EditorCategory.CategoryId,
                        DepartmentId = IsSuperAdmin ? null : _session.CurrentUser?.DepartmentId,
                        VisibilityScope = EditorVisibility,
                        OfflineAllowed = EditorOfflineAllowed,
                        ChangeDescription = NullIfBlank(EditorChangeDescription) ?? "Initial version"
                    },
                    SelectedFilePath);

                StatusMessage = $"Registered '{created.Title}' with the first version.";
            }

            IsEditorOpen = false;
            SelectedFilePath = string.Empty;
            await LoadAsync();
        }
        catch (ApiException exception)
        {
            EditorErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            EditorErrorMessage = "Could not save the document: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task UploadVersionAsync()
    {
        var document = SelectedDocument;
        if (document is null || string.IsNullOrWhiteSpace(SelectedFilePath))
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            await _api.UploadVersionAsync(
                document.DocumentId,
                SelectedFilePath,
                NullIfBlank(VersionChangeDescription) ?? "Revision");

            StatusMessage = $"Uploaded a new version of '{document.Title}'.";
            SelectedFilePath = string.Empty;
            VersionChangeDescription = string.Empty;
            await LoadAsync();
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not upload the version: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SubmitAsync()
    {
        var document = SelectedDocument;
        if (document is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            var requests = await _api.SubmitForApprovalAsync(document.DocumentId, document.LatestVersionId);
            StatusMessage = requests.Count == 0
                ? "Approval was submitted."
                : $"Submitted '{document.Title}' for approval using {requests[0].WorkflowMode}.";
            await LoadAsync();
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not submit for approval: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task WithdrawAsync()
    {
        var document = SelectedDocument;
        if (document is null)
        {
            return;
        }

        if (MessageBox.Show(
                "Withdraw the open approval cycle for this document?",
                "Withdraw approval",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            await _api.WithdrawApprovalAsync(document.DocumentId, "Withdrawn from the desktop workspace.");
            StatusMessage = "The approval cycle was withdrawn.";
            await LoadAsync();
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not withdraw the approval: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task DownloadAsync(DocumentVersionDto version)
    {
        var document = SelectedDocument;
        if (document is null)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Save document version",
            FileName = version.FileName,
            Filter = "All files|*.*"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            await _api.DownloadDocumentVersionAsync(
                document.DocumentId,
                version.VersionId,
                dialog.FileName);

            StatusMessage = $"Saved version {version.VersionNumber} to {dialog.FileName}.";
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not download the file: " + exception.Message;
        }
    }

    private void ClearFilters()
    {
        SearchText = string.Empty;
        SelectedStatus = "All statuses";
        MineOnly = false;
        _ = LoadAsync();
    }

    private static string? MapStatus(string label) => label switch
    {
        "Draft" => "Draft",
        "Pending approval" => "PendingApproval",
        "Approved" => "Approved",
        "Rejected" => "Rejected",
        "Archived" => "Archived",
        _ => null
    };

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
