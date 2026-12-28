using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.INVOICING.Entities
{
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
        public decimal LineTotal => Quantity * UnitPrice;
    }
}