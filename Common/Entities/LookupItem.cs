using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using System;

namespace FarosAPI.WebApi.Common.Entities;

[DefaultClassOptions]
public class LookupItem : CoreEntity
{
    public LookupItem(Session session) : base(session) { }

    // Örn: COMPANY_TYPE, ENTITY_KIND, COMPANY_GROUP, CONTACT_TITLE, CONTACT_DEPARTMENT, CURRENCY, LANGUAGE
    // İleride: SHIP_TYPE, FLAG_STATE, CREW_RANK, SHIP_CHANGE_TYPE, JOB_STATUS

    private string _category;
    [Size(60)]
    [Indexed("Code;GCRecord", Unique = true)]
    public string Category
    {
        get => _category;
        set => SetPropertyValue(nameof(Category), ref _category, value);
    }

    // DB'de saklanan değişmez teknik kod (örn: CREW_AGENCY, VIP, TR_OWNERS)
    private string _code;
    [Size(60)]
    [Indexed]
    public string Code
    {
        get => _code;
        set => SetPropertyValue(nameof(Code), ref _code, value);
    }

    private string _labelTr;
    [Size(150)]
    public string LabelTr
    {
        get => _labelTr;
        set => SetPropertyValue(nameof(LabelTr), ref _labelTr, value);
    }

    private string _labelEn;
    [Size(150)]
    public string LabelEn
    {
        get => _labelEn;
        set => SetPropertyValue(nameof(LabelEn), ref _labelEn, value);
    }

    // Rozet rengi (örn: blue, emerald, amber, rose, slate veya #2563eb)
    private string _color;
    [Size(30)]
    public string Color
    {
        get => _color;
        set => SetPropertyValue(nameof(Color), ref _color, value);
    }

    private int _sortOrder = 10;
    public int SortOrder
    {
        get => _sortOrder;
        set => SetPropertyValue(nameof(SortOrder), ref _sortOrder, value);
    }

    // true ise koda bağlı sistem değeridir (UI'dan silinemez/kodu değişmez; örn. ORG/PERSON)
    private bool _isSystem;
    public bool IsSystem
    {
        get => _isSystem;
        set => SetPropertyValue(nameof(IsSystem), ref _isSystem, value);
    }

    // Opsiyonel üst kod (ileride bağımlı listeler için)
    private string _parentCode;
    [Size(60)]
    public string ParentCode
    {
        get => _parentCode;
        set => SetPropertyValue(nameof(ParentCode), ref _parentCode, value);
    }

    private string _description;
    [Size(300)]
    public string Description
    {
        get => _description;
        set => SetPropertyValue(nameof(Description), ref _description, value);
    }

    int _lookupPresetVersion;
    public int LookupPresetVersion
    {
        get => _lookupPresetVersion;
        set => SetPropertyValue(nameof(LookupPresetVersion), ref _lookupPresetVersion, value);
    }

    string _lookupPresetBusinessType;
    [Size(80)]
    public string LookupPresetBusinessType
    {
        get => _lookupPresetBusinessType;
        set => SetPropertyValue(nameof(LookupPresetBusinessType), ref _lookupPresetBusinessType, value);
    }

    protected override void OnSaving()
    {
        base.OnSaving();
        if (IsDeleted)
            return;

        Category = (Category ?? string.Empty).Trim().ToUpperInvariant();
        Code = (Code ?? string.Empty).Trim().ToUpperInvariant().Replace(" ", "_");

        if (string.IsNullOrWhiteSpace(Category))
            throw new InvalidOperationException("Tanım kategorisi (Category) boş olamaz.");

        if (string.IsNullOrWhiteSpace(Code))
            throw new InvalidOperationException("Tanım kodu (Code) boş olamaz.");
    }
}