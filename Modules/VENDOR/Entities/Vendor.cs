using DevExpress.ExpressApp.DC;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.BusinessObjects;
using FarosAPI.WebApi.BusinessObjects.Attributes;
using FarosAPI.WebApi.Common.Attributes;
using FarosAPI.WebApi.Common.Entities;
using FarosAPI.WebApi.Modules.VENDORS.Entities;
using System;

namespace FarosAPI.WebApi.Modules.VENDOR.Entities
{
    [DefaultClassOptions]
    [FolderEnabled("Vendor / Tedarikçi")]
    [RefCodeConfig(
        DefaultPrefixTemplate = "VND",
        DefaultSuffixTemplate = "",
        DefaultNumberPadding = 5,
        DynamicPrefixField = "",
        DynamicSuffixField = ""
    )]
    public class Vendor : CoreEntity
    {
        public Vendor(Session session) : base(session) { }

        // RefCode otomatik üretilsin (DocumentSequence -> VND-00001...)
        protected override bool ShouldUseDynamicSequence() => true;

        // StorageRulesController.GetMetadata listesinde RefCode'un görünmesi için alias
        [NonPersistent]
        [PathField("Vendor Ref Code")]
        public string VendorRefCode => RefCode;

        private string _name;
        [Size(200)]
        [Indexed]
        [PathField("Firma / Kurum Adı")]
        public string Name
        {
            get => _name;
            set => SetPropertyValue(nameof(Name), ref _name, value);
        }

        private string _shortName;
        [Size(60)]
        [Indexed]
        [PathField("Kısa Ad")]
        public string ShortName
        {
            get => _shortName;
            set => SetPropertyValue(nameof(ShortName), ref _shortName, value);
        }

        private string _categoryCode;
        [Size(50)]
        [Indexed]
        public string CategoryCode
        {
            get => _categoryCode;
            set => SetPropertyValue(nameof(CategoryCode), ref _categoryCode, value);
        }

        private string _subCategoryCode;
        [Size(50)]
        [Indexed]
        public string SubCategoryCode
        {
            get => _subCategoryCode;
            set => SetPropertyValue(nameof(SubCategoryCode), ref _subCategoryCode, value);
        }

        private string _country;
        [Size(100)]

        public string Country
        {
            get => _country;
            set => SetPropertyValue(nameof(Country), ref _country, value);
        }

        private string _serviceScope;
        [Size(500)]
        public string ServiceScope
        {
            get => _serviceScope;
            set => SetPropertyValue(nameof(ServiceScope), ref _serviceScope, value);
        }

        private int? _leadTimeDays;
        public int? LeadTimeDays
        {
            get => _leadTimeDays;
            set => SetPropertyValue(nameof(LeadTimeDays), ref _leadTimeDays, value);
        }

        private DateTime? _contractExpiry;
        public DateTime? ContractExpiry
        {
            get => _contractExpiry;
            set => SetPropertyValue(nameof(ContractExpiry), ref _contractExpiry, value);
        }

        // --- Hesap, Fatura ve Ödeme Bilgileri (Faz 8 / 14 / 15 / 17 uyumu) ---

        private string _taxNumber;
        [Size(50)]
        public string TaxNumber
        {
            get => _taxNumber;
            set => SetPropertyValue(nameof(TaxNumber), ref _taxNumber, value);
        }

        private string _taxOffice;
        [Size(100)]
        public string TaxOffice
        {
            get => _taxOffice;
            set => SetPropertyValue(nameof(TaxOffice), ref _taxOffice, value);
        }

        private string _defaultCurrency;
        [Size(10)]
        public string DefaultCurrency
        {
            get => _defaultCurrency;
            set => SetPropertyValue(nameof(DefaultCurrency), ref _defaultCurrency, value);
        }

        private string _bankAccount;
        [Size(250)]
        public string BankAccount
        {
            get => _bankAccount;
            set => SetPropertyValue(nameof(BankAccount), ref _bankAccount, value);
        }

        // --- İletişim Bilgileri ---

        private string _contactPerson;
        [Size(150)]
        public string ContactPerson
        {
            get => _contactPerson;
            set => SetPropertyValue(nameof(ContactPerson), ref _contactPerson, value);
        }

        private string _email;
        [Size(150)]
        public string Email
        {
            get => _email;
            set => SetPropertyValue(nameof(Email), ref _email, value);
        }

        private string _phone;
        [Size(50)]
        public string Phone
        {
            get => _phone;
            set => SetPropertyValue(nameof(Phone), ref _phone, value);
        }

        private string _address;
        [Size(500)]
        public string Address
        {
            get => _address;
            set => SetPropertyValue(nameof(Address), ref _address, value);
        }

        private string _notes;
        [Size(SizeAttribute.Unlimited)]
        public string Notes
        {
            get => _notes;
            set => SetPropertyValue(nameof(Notes), ref _notes, value);
        }

        [Association("Vendor-RateCards"), DevExpress.Xpo.Aggregated]
        public XPCollection<VendorRateCard> RateCards => GetCollection<VendorRateCard>(nameof(RateCards));

        [Association("Vendor-Contacts"), DevExpress.Xpo.Aggregated]
        public XPCollection<VendorContact> Contacts => GetCollection<VendorContact>(nameof(Contacts));
    }
}