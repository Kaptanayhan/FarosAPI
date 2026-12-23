using System;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;
using FarosAPI.WebApi.Modules.COMPANIES.Entities;

namespace FarosAPI.WebApi.Modules.SHIPS.Entities;

public enum ShipHistoryChangeType
{
    Name = 1,
    Flag = 2,
    Owner = 3,
    Manager = 4,
    Account = 5,
    Class = 6
}

[DefaultClassOptions]
public class ShipHistory : CoreEntity
{
    public ShipHistory(Session session) : base(session) { }

    protected override bool ShouldUseDynamicSequence() => false;

    private Ship _ship;
    [Association("Ship-History")]
    [Indexed]
    public Ship Ship
    {
        get => _ship;
        set => SetPropertyValue(nameof(Ship), ref _ship, value);
    }

    private ShipHistoryChangeType _changeType;
    [Indexed]
    public ShipHistoryChangeType ChangeType
    {
        get => _changeType;
        set => SetPropertyValue(nameof(ChangeType), ref _changeType, value);
    }

    private DateTime _effectiveFrom;
    [Indexed]
    public DateTime EffectiveFrom
    {
        get => _effectiveFrom;
        set => SetPropertyValue(nameof(EffectiveFrom), ref _effectiveFrom, value);
    }

    private DateTime? _effectiveTo;
    public DateTime? EffectiveTo
    {
        get => _effectiveTo;
        set => SetPropertyValue(nameof(EffectiveTo), ref _effectiveTo, value);
    }

    private string _oldValue;
    [Size(250)]
    public string OldValue
    {
        get => _oldValue;
        set => SetPropertyValue(nameof(OldValue), ref _oldValue, value);
    }

    private string _newValue;
    [Size(250)]
    public string NewValue
    {
        get => _newValue;
        set => SetPropertyValue(nameof(NewValue), ref _newValue, value);
    }

    private Company _oldCompany;
    public Company OldCompany
    {
        get => _oldCompany;
        set => SetPropertyValue(nameof(OldCompany), ref _oldCompany, value);
    }

    private Company _newCompany;
    public Company NewCompany
    {
        get => _newCompany;
        set => SetPropertyValue(nameof(NewCompany), ref _newCompany, value);
    }

    private string _detailsJson;
    [Size(SizeAttribute.Unlimited)]
    public string DetailsJson
    {
        get => _detailsJson;
        set => SetPropertyValue(nameof(DetailsJson), ref _detailsJson, value);
    }

    private string _docRef;
    [Size(150)]
    public string DocRef
    {
        get => _docRef;
        set => SetPropertyValue(nameof(DocRef), ref _docRef, value);
    }

    private string _driveFileId;
    [Size(200)]
    public string DriveFileId
    {
        get => _driveFileId;
        set => SetPropertyValue(nameof(DriveFileId), ref _driveFileId, value);
    }

    private string _notes;
    [Size(SizeAttribute.Unlimited)]
    public string Notes
    {
        get => _notes;
        set => SetPropertyValue(nameof(Notes), ref _notes, value);
    }
}