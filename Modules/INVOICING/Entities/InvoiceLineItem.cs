using System;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.INVOICING.Entities
{
    public enum InvoiceLineItemKind
    {
        Service = 0,       // Katalogdan seçilen ana hizmet
        OfficialFee = 1,   // Resmi bayrak/kurum harcı
        Courier = 2,       // Kurye / kargo masrafı
        BankCharge = 3,    // Banka komisyonu
        Tax = 4,           // Vergi / KDV
        Discount = 5       // İndirim (otomatik eksi olarak düşülür)
    }

    [DefaultClassOptions]
    [Persistent("InvoiceLineItem")]
    public class InvoiceLineItem : CoreEntity
    {
        public InvoiceLineItem(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        private InvoiceLine _invoiceLine;
        [Association("InvoiceLine-Items")]
        [Indexed]
        public InvoiceLine InvoiceLine
        {
            get => _invoiceLine;
            set => SetPropertyValue(nameof(InvoiceLine), ref _invoiceLine, value);
        }

        private InvoiceLineItemKind _itemKind = InvoiceLineItemKind.Service;
        public InvoiceLineItemKind ItemKind
        {
            get => _itemKind;
            set => SetPropertyValue(nameof(ItemKind), ref _itemKind, value);
        }

        private Guid? _catalogItemOid;
        [Indexed]
        public Guid? CatalogItemOid
        {
            get => _catalogItemOid;
            set => SetPropertyValue(nameof(CatalogItemOid), ref _catalogItemOid, value);
        }

        private Guid? _vendorOid;
        [Indexed]
        public Guid? VendorOid
        {
            get => _vendorOid;
            set => SetPropertyValue(nameof(VendorOid), ref _vendorOid, value);
        }

        private decimal _costAmount;
        public decimal CostAmount
        {
            get => _costAmount;
            set => SetPropertyValue(nameof(CostAmount), ref _costAmount, value);
        }

        private string _costCurrency = "USD";
        [Size(10)]
        public string CostCurrency
        {
            get => _costCurrency;
            set => SetPropertyValue(nameof(CostCurrency), ref _costCurrency, value);
        }

        private string _description;
        [Size(300)]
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

        [NonPersistent]
        public decimal LineTotal => ItemKind == InvoiceLineItemKind.Discount
            ? -Math.Abs(Quantity * UnitPrice)
            : Quantity * UnitPrice;
    }
}