using System;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.INVOICING.Entities
{
    public enum InvoiceLineStatus
    {
        Draft = 0,
        ReadyForBilling = 1,
        Invoiced = 2,
        Cancelled = 3
    }

    [DefaultClassOptions]
    [Persistent("InvoiceLine")]
    public class InvoiceLine : CoreEntity
    {
        public InvoiceLine(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        // Polimorfik Sahip Bağlantısı (Endorsement, ShipCertificate, JobRequest vb.)
        private string _ownerEntityName;
        [Size(80)]
        [Indexed]
        public string OwnerEntityName
        {
            get => _ownerEntityName;
            set => SetPropertyValue(nameof(OwnerEntityName), ref _ownerEntityName, value);
        }

        private Guid _ownerOid;
        [Indexed]
        public Guid OwnerOid
        {
            get => _ownerOid;
            set => SetPropertyValue(nameof(OwnerOid), ref _ownerOid, value);
        }

        // Üst WorkOrder / Dosya çatısı (ay sonu gruplama için opsiyonel)
        private Guid? _workOrderOid;
        [Indexed]
        public Guid? WorkOrderOid
        {
            get => _workOrderOid;
            set => SetPropertyValue(nameof(WorkOrderOid), ref _workOrderOid, value);
        }

        // Zorunlu CatalogItem referansı (yoksa yeni ekle)
        private Guid _catalogItemOid;
        [Indexed]
        public Guid CatalogItemOid
        {
            get => _catalogItemOid;
            set => SetPropertyValue(nameof(CatalogItemOid), ref _catalogItemOid, value);
        }

        // Gemi seçiliyse Ship.FlagCode default dolar
        private string _flagCode;
        [Size(10)]
        [Indexed]
        public string FlagCode
        {
            get => _flagCode;
            set => SetPropertyValue(nameof(FlagCode), ref _flagCode, value);
        }

        private Guid? _companyOid;
        [Indexed]
        public Guid? CompanyOid
        {
            get => _companyOid;
            set => SetPropertyValue(nameof(CompanyOid), ref _companyOid, value);
        }

        private Guid? _shipOid;
        [Indexed]
        public Guid? ShipOid
        {
            get => _shipOid;
            set => SetPropertyValue(nameof(ShipOid), ref _shipOid, value);
        }

        // Operasyonun işi yaptırdığı tedarikçi (maliyet / kâr hesabı finans merkezinde yapılır)
        private Guid? _vendorOid;
        [Indexed]
        public Guid? VendorOid
        {
            get => _vendorOid;
            set => SetPropertyValue(nameof(VendorOid), ref _vendorOid, value);
        }

        private string _description;
        [Size(500)]
        public string Description
        {
            get => _description;
            set => SetPropertyValue(nameof(Description), ref _description, value);
        }

        private decimal _quantity = 1;
        public decimal Quantity
        {
            get => _quantity;
            set => SetPropertyValue(nameof(Quantity), ref _quantity, value);
        }

        private decimal _unitPrice;
        public decimal UnitPrice
        {
            get => _unitPrice;
            set => SetPropertyValue(nameof(UnitPrice), ref _unitPrice, value);
        }

        private decimal _totalAmount;
        public decimal TotalAmount
        {
            get => _totalAmount;
            set => SetPropertyValue(nameof(TotalAmount), ref _totalAmount, value);
        }

        private string _currency = "USD";
        [Size(10)]
        public string Currency
        {
            get => _currency;
            set => SetPropertyValue(nameof(Currency), ref _currency, value);
        }

        // Fatura Bağlantısı: Doluysa satır faturalanmış sayılır ve bekleyenlerden düşer
        private Guid? _invoiceOid;
        [Indexed]
        public Guid? InvoiceOid
        {
            get => _invoiceOid;
            set
            {
                if (SetPropertyValue(nameof(InvoiceOid), ref _invoiceOid, value))
                {
                    OnChanged(nameof(IsInvoiced));
                    if (value.HasValue)
                        Status = InvoiceLineStatus.Invoiced;
                }
            }
        }

        [PersistentAlias("Not IsNull(InvoiceOid)")]
        public bool IsInvoiced => InvoiceOid.HasValue;

        private InvoiceLineStatus _status = InvoiceLineStatus.Draft;
        [Indexed]
        public InvoiceLineStatus Status
        {
            get => _status;
            set => SetPropertyValue(nameof(Status), ref _status, value);
        }

        private string _notes;
        [Size(500)]
        public string Notes
        {
            get => _notes;
            set => SetPropertyValue(nameof(Notes), ref _notes, value);
        }

        [Association("InvoiceLine-Items"), DevExpress.Xpo.Aggregated]
        public XPCollection<InvoiceLineItem> Items => GetCollection<InvoiceLineItem>(nameof(Items));

        // Alt kalemlerin otomatik toplamı (NonPersistent — her zaman güncel)
        [NonPersistent]
        public decimal NetTotalAmount => Items.Sum(x => x.Quantity * x.UnitPrice);
    }
}