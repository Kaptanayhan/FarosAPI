// Path: FarosAPI.WebApi/BusinessObjects/TenantMenuLayout.cs
using System;
using DevExpress.Persistent.BaseImpl;
using DevExpress.Xpo;

namespace FarosAPI.WebApi.BusinessObjects;

// Tenant DB'de tutulur. WithSharedBusinessObjects() veya OData listesine ekleme!
public class TenantMenuLayout : BaseObject
{
    public TenantMenuLayout(Session session) : base(session) { }

    string _layoutKey = "left-main";
    [Indexed(Unique = true), Size(50)]
    public string LayoutKey
    {
        get => _layoutKey;
        set => SetPropertyValue(nameof(LayoutKey), ref _layoutKey, value);
    }

    // Tenant'a özel sıra / grup / özel etiket / gizleme JSON'ı (RouteKey ve yetki burada tutulmaz).
    string _layoutJson;
    [Size(SizeAttribute.Unlimited)]
    public string LayoutJson
    {
        get => _layoutJson;
        set => SetPropertyValue(nameof(LayoutJson), ref _layoutJson, value);
    }

    int _version = 1;
    public int Version
    {
        get => _version;
        set => SetPropertyValue(nameof(Version), ref _version, value);
    }

    DateTime _updatedUtc = DateTime.UtcNow;
    public DateTime UpdatedUtc
    {
        get => _updatedUtc;
        set => SetPropertyValue(nameof(UpdatedUtc), ref _updatedUtc, value);
    }

    string _updatedByUserName;
    [Size(120)]
    public string UpdatedByUserName
    {
        get => _updatedByUserName;
        set => SetPropertyValue(nameof(UpdatedByUserName), ref _updatedByUserName, value);
    }
}