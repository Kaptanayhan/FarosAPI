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
}