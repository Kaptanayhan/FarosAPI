namespace FarosAPI.WebApi.Modules.WORKORDER.Entities
{
    public enum WorkOrderRequestType
    {
        CrewEnd = 0,        // Endorsement / Personel işlemleri
        ShipCert = 1,       // Gemi sertifikaları
        ShipChange = 2,     // Bayrak / İsim / Armatör / Yönetici değişimi
        CompanyCorp = 3     // Şirket / Offshore açılış-kapanış
    }

    public enum WorkOrderOriginType
    {
        Standard = 0,       // Klasik / Tekliften gelen iş
        IncidentPsc = 1,    // PSC tutuklanması / acil olay
        AdHocInquiry = 2,   // Belirsiz ön inceleme
        LetterRequest = 3   // Tek seferlik yazı / letter talebi
    }

    public enum WorkOrderOperationStatus
    {
        Draft = 0,
        Open = 1,
        InProgress = 2,
        WaitingDocs = 3,
        Completed = 4,
        Cancelled = 5
    }

    public enum WorkOrderBillingStatus
    {
        Unbilled = 0,
        PartiallyInvoiced = 1,
        Invoiced = 2,
        NotBillable = 3
    }

    public enum WorkOrderPriority
    {
        Low = 0,
        Normal = 1,
        High = 2,
        Urgent = 3
    }

    public enum JobItemLineKind
    {
        Main = 0,           // Ana iş kalemi (ör. GMDSS CRA, COC Duplicate)
        SubFee = 1,         // Satıra bağlı alt ücret/harç (ör. Verification, ek harç)
        AdHoc = 2           // Plan dışı / ön inceleme / geçici satır
    }

    public enum JobItemOperationStatus
    {
        Draft = 0,
        Open = 1,
        InProgress = 2,
        PendingAuthority = 3, // CRA / Full-Term / Bayrak onayı bekleniyor
        Completed = 4,
        Cancelled = 5
    }

    public enum JobItemBillingStatus
    {
        Unbilled = 0,
        DraftReady = 1,
        Invoiced = 2,
        NotBillable = 3,
        Cancelled = 4
    }

    // --- YENİ: 2 Kademeli Sabit İş Kategorileri ---

    /// <summary>
    /// Ana İş Kategorisi (Scope) — Sabit
    /// </summary>
    public enum WorkOrderScope
    {
        Comp = 0,   // Şirket / Offshore işlemleri
        Ship = 1,   // Gemi / Bayrak / Klas işlemleri
        Crew = 2,   // Personel / Endorsement / STCW işlemleri
        Misc = 3    // Kurye, tercüme, tekil harç / diğer
    }

    /// <summary>
    /// Alt İş Tipi (SubCategory) — Sabit
    /// </summary>
    public enum WorkOrderSubCategory
    {
        // COMP
        Formation = 10,
        Closure = 11,
        AnnualRenewal = 12,
        GoodStanding = 13,
        PoaCorp = 14,

        // SHIP
        CertRenew = 20,
        Survey = 21,
        Registration = 22,
        Tom = 23,           // Transfer / Change of Management
        Toc = 24,           // Change of Class
        Too = 25,           // Change of Owner
        NameChange = 26,
        Deletion = 27,
        Mortgage = 28,
        Exemption = 29,
        PscIncident = 30,

        // CREW
        Endorsement = 40,
        StcwRenew = 41,
        Medical = 42,
        NewCoc = 43,

        // MISC
        Courier = 90,
        Translation = 91,
        OfficialFee = 92,
        Other = 99
    }
}