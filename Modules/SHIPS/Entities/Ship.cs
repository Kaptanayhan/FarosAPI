using DevExpress.ClipboardSource.SpreadsheetML;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.BusinessObjects.Attributes;
using FarosAPI.WebApi.Common.Attributes;
using FarosAPI.WebApi.Common.Entities;
using FarosAPI.WebApi.Modules.COMPANIES.Entities;
using System.Linq;

namespace FarosAPI.WebApi.Modules.SHIPS.Entities;

[DefaultClassOptions]
[FolderEnabled("Gemi (Ship)")]
[RefCodeConfig(
    DefaultPrefixTemplate = "VSL",
    DefaultSuffixTemplate = "",
    DefaultNumberPadding = 4,
    DynamicPrefixField = "",
    DynamicSuffixField = ""
)]
public class Ship : CoreEntity
{
    public Ship(Session session) : base(session) { }

    protected override bool ShouldUseDynamicSequence() => true;

    [NonPersistent]
    [PathField("Identity No")]
    public string CrewRefCode => RefCode;

    private string _vesselName;
    [Size(150)]
    [Indexed]
    [PathField("Gemi Adı")]
    public string VesselName
    {
        get => _vesselName;
        set => SetPropertyValue(nameof(VesselName), ref _vesselName, value);
    }

    private string _imoNumber;
    [Size(7)]
    [Indexed("GCRecord", Unique = true)]
    [PathField("IMO Numarası")]
    public string ImoNumber
    {
        get => _imoNumber;
        set => SetPropertyValue(nameof(ImoNumber), ref _imoNumber, NormalizeImo(value));
    }

    private string _officialNo;
    [Size(50)]
    [Indexed]
    public string OfficialNo
    {
        get => _officialNo;
        set => SetPropertyValue(nameof(OfficialNo), ref _officialNo, value);
    }

    private string _mmsi;
    [Size(9)]
    [Indexed]
    public string MMSI
    {
        get => _mmsi;
        set => SetPropertyValue(nameof(MMSI), ref _mmsi, value);
    }

    private string _callSign;
    [Size(50)]
    public string CallSign
    {
        get => _callSign;
        set => SetPropertyValue(nameof(CallSign), ref _callSign, value);
    }

    private string _shipTypeCode;
    [Size(50)]
    [Indexed]
    public string ShipTypeCode
    {
        get => _shipTypeCode;
        set => SetPropertyValue(nameof(ShipTypeCode), ref _shipTypeCode, value);
    }

    private string _statusCode;
    [Size(50)]
    [Indexed]
    public string StatusCode
    {
        get => _statusCode;
        set => SetPropertyValue(nameof(StatusCode), ref _statusCode, value);
    }

    private string _flagCode;
    [Size(10)]
    [Indexed]
    public string FlagCode
    {
        get => _flagCode;
        set => SetPropertyValue(nameof(FlagCode), ref _flagCode, value);
    }

    private string _classSocietyCode;
    [Size(50)]
    public string ClassSocietyCode
    {
        get => _classSocietyCode;
        set => SetPropertyValue(nameof(ClassSocietyCode), ref _classSocietyCode, value);
    }

    private int? _dwt;
    public int? DWT
    {
        get => _dwt;
        set => SetPropertyValue(nameof(DWT), ref _dwt, value);
    }

    private int? _grt;
    public int? GRT
    {
        get => _grt;
        set => SetPropertyValue(nameof(GRT), ref _grt, value);
    }

    private int? _nrt;
    public int? NRT
    {
        get => _nrt;
        set => SetPropertyValue(nameof(NRT), ref _nrt, value);
    }

    private int? _enginePowerKW;
    public int? EnginePowerKW
    {
        get => _enginePowerKW;
        set => SetPropertyValue(nameof(EnginePowerKW), ref _enginePowerKW, value);
    }

    private decimal? _maxSpeed;
    public decimal? MaxSpeed
    {
        get => _maxSpeed;
        set => SetPropertyValue(nameof(MaxSpeed), ref _maxSpeed, value);
    }

    private decimal? _avgSpeed;
    public decimal? AvgSpeed
    {
        get => _avgSpeed;
        set => SetPropertyValue(nameof(AvgSpeed), ref _avgSpeed, value);
    }

    private string _dimensions;
    [Size(100)]
    public string Dimensions
    {
        get => _dimensions;
        set => SetPropertyValue(nameof(Dimensions), ref _dimensions, value);
    }

    private string _portOfRegistry;
    [Size(150)]
    public string PortOfRegistry
    {
        get => _portOfRegistry;
        set => SetPropertyValue(nameof(PortOfRegistry), ref _portOfRegistry, value);
    }

    private string _builtCountryCode;
    [Size(10)]
    public string BuiltCountryCode
    {
        get => _builtCountryCode;
        set => SetPropertyValue(nameof(BuiltCountryCode), ref _builtCountryCode, value);
    }

    private int? _builtYear;
    public int? BuiltYear
    {
        get => _builtYear;
        set => SetPropertyValue(nameof(BuiltYear), ref _builtYear, value);
    }

    private string _formerNames;
    [Size(SizeAttribute.Unlimited)]
    public string FormerNames
    {
        get => _formerNames;
        set => SetPropertyValue(nameof(FormerNames), ref _formerNames, value);
    }

    private string _description;
    [Size(SizeAttribute.Unlimited)]
    public string Description
    {
        get => _description;
        set => SetPropertyValue(nameof(Description), ref _description, value);
    }

    private Company _ownerCompany;
    [Association("OwnerCompany-Ships")]
    public Company OwnerCompany
    {
        get => _ownerCompany;
        set => SetPropertyValue(nameof(OwnerCompany), ref _ownerCompany, value);
    }

    private Company _managerCompany;
    public Company ManagerCompany
    {
        get => _managerCompany;
        set => SetPropertyValue(nameof(ManagerCompany), ref _managerCompany, value);
    }

    private Company _billingCompany;
    public Company BillingCompany
    {
        get => _billingCompany;
        set => SetPropertyValue(nameof(BillingCompany), ref _billingCompany, value);
    }

    private Company _mainCompany;
    public Company MainCompany
    {
        get => _mainCompany;
        set => SetPropertyValue(nameof(MainCompany), ref _mainCompany, value);
    }

    [Association("Ship-History"), Aggregated]
    public XPCollection<ShipHistory> History => GetCollection<ShipHistory>(nameof(History));

    protected override void OnChanged(string propertyName, object oldValue, object newValue)
    {
        base.OnChanged(propertyName, oldValue, newValue);

        if (IsLoading || IsSaving)
            return;

        if (propertyName == nameof(OwnerCompany) && OwnerCompany != null && MainCompany == null)
        {
            MainCompany = OwnerCompany.ParentCompany ?? OwnerCompany;
        }
    }

    private static string NormalizeImo(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var digits = new string(value.Where(char.IsDigit).ToArray());
        return string.IsNullOrWhiteSpace(digits) ? null : digits;
    }
}
