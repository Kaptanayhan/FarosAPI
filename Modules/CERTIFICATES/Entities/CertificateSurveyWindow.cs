using System;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.CERTIFICATES.Entities
{
    [DefaultClassOptions]
    [Persistent("CertificateSurveyWindow")]
    public class CertificateSurveyWindow : CoreEntity
    {
        public CertificateSurveyWindow(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        private ShipCertificate _shipCertificate;
        [Association("ShipCertificate-SurveyWindows")]
        [Indexed]
        public ShipCertificate ShipCertificate
        {
            get => _shipCertificate;
            set => SetPropertyValue(nameof(ShipCertificate), ref _shipCertificate, value);
        }

        private SurveyWindowType _windowType;
        public SurveyWindowType WindowType
        {
            get => _windowType;
            set => SetPropertyValue(nameof(WindowType), ref _windowType, value);
        }

        private int _stepIndex;
        public int StepIndex
        {
            get => _stepIndex;
            set => SetPropertyValue(nameof(StepIndex), ref _stepIndex, value);
        }

        private DateTime? _dueDate;
        public DateTime? DueDate
        {
            get => _dueDate;
            set => SetPropertyValue(nameof(DueDate), ref _dueDate, value);
        }

        private DateTime? _windowStart;
        public DateTime? WindowStart
        {
            get => _windowStart;
            set => SetPropertyValue(nameof(WindowStart), ref _windowStart, value);
        }

        private DateTime? _windowEnd;
        public DateTime? WindowEnd
        {
            get => _windowEnd;
            set => SetPropertyValue(nameof(WindowEnd), ref _windowEnd, value);
        }

        private DateTime? _completedDate;
        public DateTime? CompletedDate
        {
            get => _completedDate;
            set => SetPropertyValue(nameof(CompletedDate), ref _completedDate, value);
        }

        private SurveyWindowState _state = SurveyWindowState.Planned;
        public SurveyWindowState State
        {
            get => _state;
            set => SetPropertyValue(nameof(State), ref _state, value);
        }

        private bool _isMandatory = true;
        public bool IsMandatory
        {
            get => _isMandatory;
            set => SetPropertyValue(nameof(IsMandatory), ref _isMandatory, value);
        }

        private string _endorsementRefNo;
        [Size(100)]
        public string EndorsementRefNo
        {
            get => _endorsementRefNo;
            set => SetPropertyValue(nameof(EndorsementRefNo), ref _endorsementRefNo, value);
        }

        private string _note;
        [Size(500)]
        public string Note
        {
            get => _note;
            set => SetPropertyValue(nameof(Note), ref _note, value);
        }
        
        // Annual2OrIntermediate / Annual3OrIntermediate kapatıldığında "Annual" veya "Intermediate" değerini tutar
        private string _completedAs;
        [Size(30)]
        public string CompletedAs
        {
            get => _completedAs;
            set => SetPropertyValue(nameof(CompletedAs), ref _completedAs, value);
        }
    }
}