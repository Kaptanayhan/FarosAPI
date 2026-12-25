using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.BusinessObjects.Attributes;
using FarosAPI.WebApi.Common.Attributes;
using FarosAPI.WebApi.Common.Entities;
using System;

namespace FarosAPI.WebApi.Modules.CREW.Entities;

[DefaultClassOptions]
[FolderEnabled("Crew / Personel")]
[RefCodeConfig(
    DefaultPrefixTemplate = "CRW",
    DefaultSuffixTemplate = "",
    DefaultNumberPadding = 5,
    DynamicPrefixField = "",
    DynamicSuffixField = ""
)]
public class Crew : CoreEntity
{
    public Crew(Session session) : base(session) { }

    // RefCode otomatik üretilsin (DocumentSequence -> CRW-00001...)
    protected override bool ShouldUseDynamicSequence() => true;

    [NonPersistent]
    [PathField("Identity No")]
    public string CrewRefCode => RefCode;

    // --- 1. Kimlik Bilgileri (UAB ile eşleşen alanlar) ---

    private string _identityNumber;
    [Size(20)]
    [Indexed]
    public string IdentityNumber
    {
        get => _identityNumber;
        set => SetPropertyValue(nameof(IdentityNumber), ref _identityNumber, value);
    }

    private string _firstName;
    [Size(100)]
    public string FirstName
    {
        get => _firstName;
        set => SetPropertyValue(nameof(FirstName), ref _firstName, value);
    }

    private string _lastName;
    [Size(100)]
    public string LastName
    {
        get => _lastName;
        set => SetPropertyValue(nameof(LastName), ref _lastName, value);
    }

    [PersistentAlias("Concat(IsNull(FirstName, ''), ' ', IsNull(LastName, ''))")]
    [PathField("Ad Soyad")]
    public string FullName => $"{FirstName} {LastName}".Trim();

    private string _nationality;
    [Size(50)]
    public string Nationality
    {
        get => _nationality;
        set => SetPropertyValue(nameof(Nationality), ref _nationality, value);
    }

    private DateTime? _dateOfBirth;
    public DateTime? DateOfBirth
    {
        get => _dateOfBirth;
        set => SetPropertyValue(nameof(DateOfBirth), ref _dateOfBirth, value);
    }

    private string _birthPlace;
    [Size(100)]
    public string BirthPlace
    {
        get => _birthPlace;
        set => SetPropertyValue(nameof(BirthPlace), ref _birthPlace, value);
    }

    private string _sex;
    [Size(20)]
    public string Sex
    {
        get => _sex;
        set => SetPropertyValue(nameof(Sex), ref _sex, value);
    }

    private string _fatherName;
    [Size(100)]
    public string FatherName
    {
        get => _fatherName;
        set => SetPropertyValue(nameof(FatherName), ref _fatherName, value);
    }

    private string _registryNumber;
    [Size(50)]
    public string RegistryNumber
    {
        get => _registryNumber;
        set => SetPropertyValue(nameof(RegistryNumber), ref _registryNumber, value);
    }

    private string _harborName;
    [Size(150)]
    public string HarborName
    {
        get => _harborName;
        set => SetPropertyValue(nameof(HarborName), ref _harborName, value);
    }

    // --- 2. Cüzdan (Seaman's Book) Özeti ---

    private string _walletNumber;
    [Size(50)]
    [Indexed]
    public string WalletNumber
    {
        get => _walletNumber;
        set => SetPropertyValue(nameof(WalletNumber), ref _walletNumber, value);
    }

    private DateTime? _walletIssueDate;
    public DateTime? WalletIssueDate
    {
        get => _walletIssueDate;
        set => SetPropertyValue(nameof(WalletIssueDate), ref _walletIssueDate, value);
    }

    private DateTime? _walletExpiryDate;
    public DateTime? WalletExpiryDate
    {
        get => _walletExpiryDate;
        set => SetPropertyValue(nameof(WalletExpiryDate), ref _walletExpiryDate, value);
    }

    private string _walletStatus;
    [Size(30)]
    public string WalletStatus
    {
        get => _walletStatus;
        set => SetPropertyValue(nameof(WalletStatus), ref _walletStatus, value);
    }

    // --- 3. Rütbe (LookupItem -> CREW_RANK) ---

    private string _rankCode;
    [Size(50)]
    [Indexed]
    public string RankCode
    {
        get => _rankCode;
        set => SetPropertyValue(nameof(RankCode), ref _rankCode, value);
    }

    // --- 4. İletişim ve Adres ---

    private string _phone;
    [Size(50)]
    public string Phone
    {
        get => _phone;
        set => SetPropertyValue(nameof(Phone), ref _phone, value);
    }

    private string _email;
    [Size(200)]
    public string Email
    {
        get => _email;
        set => SetPropertyValue(nameof(Email), ref _email, value);
    }

    private string _address;
    [Size(500)]
    public string Address
    {
        get => _address;
        set => SetPropertyValue(nameof(Address), ref _address, value);
    }

    // --- 5. Görsel Alanlar (Fotoğraf & İmza PNG) ---

    private string _photoUrl;
    [Size(500)]
    public string PhotoUrl
    {
        get => _photoUrl;
        set => SetPropertyValue(nameof(PhotoUrl), ref _photoUrl, value);
    }

    private string _signatureUrl;
    [Size(500)]
    public string SignatureUrl
    {
        get => _signatureUrl;
        set => SetPropertyValue(nameof(SignatureUrl), ref _signatureUrl, value);
    }

    // --- 6. UAB Senkron Bilgisi ---

    private DateTime? _uabLastSyncedAtUtc;
    public DateTime? UabLastSyncedAtUtc
    {
        get => _uabLastSyncedAtUtc;
        set => SetPropertyValue(nameof(UabLastSyncedAtUtc), ref _uabLastSyncedAtUtc, value);
    }

    // CoreEntity.cs içinde DriveFolderId zaten varsa burayı açma.
    // Yoksa yorum satırından çıkar:
    // private string _driveFolderId;
    // [Size(128)]
    // public string DriveFolderId
    // {
    //     get => _driveFolderId;
    //     set => SetPropertyValue(nameof(DriveFolderId), ref _driveFolderId, value);
    // }
}