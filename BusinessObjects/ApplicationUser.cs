using System.ComponentModel;
using System.Text;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Security;
using DevExpress.Persistent.Base;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using DevExpress.Xpo;

namespace FarosAPI.WebApi.BusinessObjects;

[MapInheritance(MapInheritanceType.ParentTable)]
[DefaultProperty(nameof(UserName))]
public class ApplicationUser : PermissionPolicyUser, ISecurityUserWithLoginInfo, ISecurityUserLockout
{
    private int accessFailedCount;
    private DateTime lockoutEnd;
    private string email;
    private string googleEmail;

    public ApplicationUser(Session session) : base(session) { }

    [Browsable(false)]
    public int AccessFailedCount
    {
        get { return accessFailedCount; }
        set { SetPropertyValue(nameof(AccessFailedCount), ref accessFailedCount, value); }
    }

    [Browsable(false)]
    public DateTime LockoutEnd
    {
        get { return lockoutEnd; }
        set { SetPropertyValue(nameof(LockoutEnd), ref lockoutEnd, value); }
    }

    // Kullanıcının kendisinin de güncelleyebildiği iletişim e-postası (mevcut Admin/seed kayıtları bozulmasın diye DB'de nullable).
    [Size(256)]
    public string Email
    {
        get { return email; }
        set
        {
            if (!IsLoading && !IsSaving)
                value = string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

            SetPropertyValue(nameof(Email), ref email, value);
        }
    }

    // Drive paylaşımında kullanılan Google/Gmail hesabı — yalnızca Tenant Admin atayabilir.
    [Size(256)]
    public string GoogleEmail
    {
        get { return googleEmail; }
        set
        {
            if (!IsLoading && !IsSaving)
                value = string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

            SetPropertyValue(nameof(GoogleEmail), ref googleEmail, value);
        }
    }

    [Browsable(false)]
    [NonCloneable]
    [Aggregated, Association("User-LoginInfo")]
    public XPCollection<ApplicationUserLoginInfo> LoginInfo
    {
        get { return GetCollection<ApplicationUserLoginInfo>(nameof(LoginInfo)); }
    }

    IEnumerable<ISecurityUserLoginInfo> IOAuthSecurityUser.UserLogins => LoginInfo.OfType<ISecurityUserLoginInfo>();

    ISecurityUserLoginInfo ISecurityUserWithLoginInfo.CreateUserLoginInfo(string loginProviderName, string providerUserKey)
    {
        ApplicationUserLoginInfo result = new ApplicationUserLoginInfo(Session);
        result.LoginProviderName = loginProviderName;
        result.ProviderUserKey = providerUserKey;
        result.User = this;
        return result;
    }
}