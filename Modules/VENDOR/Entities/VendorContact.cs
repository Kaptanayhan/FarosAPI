using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;
using FarosAPI.WebApi.Modules.VENDOR.Entities;

namespace FarosAPI.WebApi.Modules.VENDORS.Entities
{
    [DefaultClassOptions]
    [Persistent("VendorContact")]
    public class VendorContact : CoreEntity
    {
        public VendorContact(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        private Vendor _vendor;
        [Association("Vendor-Contacts")]
        [Indexed]
        public Vendor Vendor
        {
            get => _vendor;
            set => SetPropertyValue(nameof(Vendor), ref _vendor, value);
        }

        private string _fullName;
        [Size(150)]
        public string FullName
        {
            get => _fullName;
            set => SetPropertyValue(nameof(FullName), ref _fullName, value);
        }

        // OPERATIONS, ACCOUNTING, MANAGEMENT, DISPATCH vb.
        private string _roleCode;
        [Size(50)]
        public string RoleCode
        {
            get => _roleCode;
            set => SetPropertyValue(nameof(RoleCode), ref _roleCode, value);
        }

        private string _title;
        [Size(100)]
        public string Title
        {
            get => _title;
            set => SetPropertyValue(nameof(Title), ref _title, value);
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

        private bool _isPrimary;
        public bool IsPrimary
        {
            get => _isPrimary;
            set => SetPropertyValue(nameof(IsPrimary), ref _isPrimary, value);
        }

        private string _notes;
        [Size(300)]
        public string Notes
        {
            get => _notes;
            set => SetPropertyValue(nameof(Notes), ref _notes, value);
        }
    }
}