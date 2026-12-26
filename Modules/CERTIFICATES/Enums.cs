namespace FarosAPI.WebApi.Modules.CERTIFICATES.Entities
{
    public enum CertificateCategory
    {
        Statutory = 0,      // SOLAS, MARPOL, Load Line, MLC, IOPP vb.
        Class = 1,          // Klas sertifikaları
        FlagState = 2,      // Registry, Radio License, MSMC, CSR
        Trading = 3,        // CLC, Bunker, Wreck Removal
        CompanyDoc = 4,     // DOC (Document of Compliance)
        Other = 5
    }

    /// <summary>
    /// HSSC ve ISM/ISPS/MLC uyumlu yaşam döngüsü hesaplama deseni.
    /// </summary>
    public enum CertificatePatternType
    {
        Hssc5Year = 0,          // Annual 1-4 (±3 ay), Intermediate (2. yıl -3 ay ↔ 3. yıl +3 ay), Renewal (son 3 ay)
        Audit5YearInt = 1,      // ISM / ISPS / MLC: Annual yok, Intermediate (2-3. yıl arası), Renewal (son 3 ay)
        FixedExpiry = 2,        // CLC, Bunker, Wreck, Radio: Ara sörvey yok, sadece Expiry takibi
        Permanent = 3,          // Tonnage, CSR: Süresiz, sörvey yok
        ShortTermOnly = 4       // Sadece kısa süreli / geçici
    }

    public enum CertificateIssueType
    {
        FullTerm = 0,
        ShortTerm = 1,
        Interim = 2,
        Conditional = 3,
        Extension = 4
    }

    public enum CertificateLifecycleStatus
    {
        Draft = 0,
        Pending = 1,
        InterimActive = 2,
        ShortTermActive = 3,
        Valid = 4,
        ExpiringSoon = 5,
        Expired = 6,
        Suspended = 7,
        Cancelled = 8
    }

    public enum SurveyWindowType
    {
        Initial = 0,
        Annual1 = 1,                  // 1st Annual
        Annual2OrIntermediate = 2,    // 2nd Annual or Intermediate
        Annual3OrIntermediate = 3,    // 3rd Annual or Intermediate
        Annual4 = 4,                  // 4th Annual
        Renewal = 5,                  // Renewal (son 3 ay)
        Intermediate = 6              // Sadece Audit5YearInt (ISM/ISPS/MLC) için
    }

    public enum SurveyWindowState
    {
        Planned = 0,
        InWindow = 1,
        Completed = 2,
        Overdue = 3,
        Waived = 4,
        SupersededByIntermediate = 5 // Intermediate yapıldığında Annual 2 veya 3'ü kapatır
    }

    public enum ExtensionStatus
    {
        Requested = 0,
        Approved = 1,
        Rejected = 2
    }
}