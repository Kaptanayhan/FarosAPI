using System;
using DevExpress.Persistent.BaseImpl;
using DevExpress.Xpo;

namespace FarosAPI.WebApi.BusinessObjects;

public enum DriveAccessSyncStatus
{
    Pending = 0,
    Synced = 1,
    MissingInDrive = 2,
    Revoked = 3,
    Error = 4
}

// Tenant DB'de tutulur. WithSharedBusinessObjects() veya OData listesine ekleme!
public class UserDriveAccess : BaseObject
{
    public UserDriveAccess(Session session) : base(session) { }

    ApplicationUser _user;
    [Indexed("FolderId", Unique = false)]
    public ApplicationUser User
    {
        get => _user;
        set => SetPropertyValue(nameof(User), ref _user, value);
    }

    // İzni verdiğimiz andaki Google/Gmail adresi (GoogleEmail değişirse eski izni bulup silmek için şart).
    string _googleEmail;
    [Size(256)]
    public string GoogleEmail
    {
        get => _googleEmail;
        set
        {
            if (!IsLoading && !IsSaving)
                value = string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

            SetPropertyValue(nameof(GoogleEmail), ref _googleEmail, value);
        }
    }

    string _folderId;
    [Size(150), Indexed]
    public string FolderId
    {
        get => _folderId;
        set => SetPropertyValue(nameof(FolderId), ref _folderId, value);
    }

    string _folderNameSnapshot;
    [Size(200)]
    public string FolderNameSnapshot
    {
        get => _folderNameSnapshot;
        set => SetPropertyValue(nameof(FolderNameSnapshot), ref _folderNameSnapshot, value);
    }

    // "reader" | "commenter" | "writer"
    string _role;
    [Size(32)]
    public string Role
    {
        get => _role;
        set => SetPropertyValue(nameof(Role), ref _role, value);
    }

    string _permissionId;
    [Size(150)]
    public string PermissionId
    {
        get => _permissionId;
        set => SetPropertyValue(nameof(PermissionId), ref _permissionId, value);
    }

    DriveAccessSyncStatus _syncStatus = DriveAccessSyncStatus.Pending;
    public DriveAccessSyncStatus SyncStatus
    {
        get => _syncStatus;
        set => SetPropertyValue(nameof(SyncStatus), ref _syncStatus, value);
    }

    string _lastError;
    [Size(1000)]
    public string LastError
    {
        get => _lastError;
        set => SetPropertyValue(nameof(LastError), ref _lastError, value);
    }

    DateTime? _lastSyncedUtc;
    public DateTime? LastSyncedUtc
    {
        get => _lastSyncedUtc;
        set => SetPropertyValue(nameof(LastSyncedUtc), ref _lastSyncedUtc, value);
    }

    bool _isActive = true;
    public bool IsActive
    {
        get => _isActive;
        set => SetPropertyValue(nameof(IsActive), ref _isActive, value);
    }
}