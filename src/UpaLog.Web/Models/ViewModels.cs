namespace UpaLog.Web.Models;

// Display-shaped view models. Services map entities to these later; views never see entities.

public class LoginViewModel
{
    public string Email { get; set; } = "";
    public string ReturnUrl { get; set; } = "";
    public string Error { get; set; } = "";
    public bool RememberMe { get; set; }
}

public class AttentionRow
{
    public int RoomId { get; set; }
    public string Room { get; set; } = "";
    public string Tenant { get; set; } = "";
    public string Initials { get; set; } = "";
    public string AvatarClass { get; set; } = "";
    public string Status { get; set; } = "";
    public string StatusText { get; set; } = "";
    public string Balance { get; set; } = "";
}

public class PaymentRow
{
    public int Id { get; set; }
    public int RoomId { get; set; }
    public string Room { get; set; } = "";
    public string Tenant { get; set; } = "";
    public string Date { get; set; } = "";
    public string Amount { get; set; } = "";
    public string Method { get; set; } = "";
    public string Reference { get; set; } = "";
    public string RecordedBy { get; set; } = "";
}

public class TrendBar
{
    public string Label { get; set; } = "";
    public int Height { get; set; }
    public string Amount { get; set; } = "";
    public string Class { get; set; } = "";
}

public class DashboardViewModel
{
    public string Greeting { get; set; } = "";
    public string MonthLabel { get; set; } = "";
    public string TotalUnpaid { get; set; } = "";
    public string UnpaidNote { get; set; } = "";
    public string Collected { get; set; } = "";
    public int CollectedPct { get; set; }
    public string CollectedNote { get; set; } = "";
    public string Occupancy { get; set; } = "";
    public string OccupancyNote { get; set; } = "";
    public string PendingBills { get; set; } = "";
    public string PendingNote { get; set; } = "";
    public List<AttentionRow> Attention { get; set; } = new();
    public List<TrendBar> Trend { get; set; } = new();
    public List<PaymentRow> RecentPayments { get; set; } = new();
}

public class FilterChip
{
    public string Label { get; set; } = "";
    public int Count { get; set; }
    public string Url { get; set; } = "";
    public string Class { get; set; } = "";
}

public class RoomRow
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public string Tenant { get; set; } = "";
    public string Initials { get; set; } = "";
    public string AvatarClass { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Rent { get; set; } = "";
    public string DueText { get; set; } = "";
    public string Status { get; set; } = "";
    public string StatusText { get; set; } = "";
    public string Balance { get; set; } = "";
    public string RowClass { get; set; } = "";
}

public class RoomsViewModel
{
    public string Summary { get; set; } = "";
    public string Query { get; set; } = "";
    public List<FilterChip> Filters { get; set; } = new();
    public List<RoomRow> Rooms { get; set; } = new();
}

public class ChargeRow
{
    public string Period { get; set; } = "";
    public string Type { get; set; } = "";
    public string Amount { get; set; } = "";
    public string Paid { get; set; } = "";
    public string Due { get; set; } = "";
    public string Status { get; set; } = "";
    public string StatusText { get; set; } = "";
    public string RowClass { get; set; } = "";
}

public class RoomDetailViewModel
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public string Tenant { get; set; } = "";
    public string Initials { get; set; } = "";
    public string Contact { get; set; } = "";
    public string MoveIn { get; set; } = "";
    public string Rent { get; set; } = "";
    public string DueDay { get; set; } = "";
    public string Advance { get; set; } = "";
    public string Deposit { get; set; } = "";
    public string Balance { get; set; } = "";
    public string Status { get; set; } = "";
    public string StatusText { get; set; } = "";
    public string PaymentDate { get; set; } = "";
    public string ReminderText { get; set; } = "";
    public List<ChargeRow> Charges { get; set; } = new();
    public List<PaymentRow> Payments { get; set; } = new();
}

public class SettlementLine
{
    public string Label { get; set; } = "";
    public string Detail { get; set; } = "";
    public string Amount { get; set; } = "";
}

public class MoveOutViewModel
{
    public int RoomId { get; set; }
    public string Number { get; set; } = "";
    public string Tenant { get; set; } = "";
    public string Initials { get; set; } = "";
    public string MoveInDate { get; set; } = "";
    public string MoveOutDate { get; set; } = "";
    public string BalanceDue { get; set; } = "";
    public string RefundDue { get; set; } = "";
    public List<ChargeRow> Charges { get; set; } = new();
    public List<SettlementLine> Lines { get; set; } = new();
}

public class ReadingRow
{
    public int RoomId { get; set; }
    public string Room { get; set; } = "";
    public string Tenant { get; set; } = "";
    public string Previous { get; set; } = "";
    public string Current { get; set; } = "";
    public string Used { get; set; } = "";
    public string Share { get; set; } = "";
}

public class BillRow
{
    public string Utility { get; set; } = "";
    public string Provider { get; set; } = "";
    public string Period { get; set; } = "";
    public string Total { get; set; } = "";
    public string Status { get; set; } = "";
    public string StatusText { get; set; } = "";
    public string FileName { get; set; } = "";
    public string? StorageKey { get; set; }
}

public class UtilitiesViewModel
{
    public string BillUtility { get; set; } = "";
    public string Provider { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public string BillNumber { get; set; } = "";
    public string BillPeriod { get; set; } = "";
    public string BillTotal { get; set; } = "";
    public string DueDate { get; set; } = "";
    public string AttachedFile { get; set; } = "";
    public string AttachedSize { get; set; } = "";
    public string? AttachedStorageKey { get; set; }
    public string UsedUnit { get; set; } = "";
    public string TotalUsed { get; set; } = "";
    public string TotalShare { get; set; } = "";
    public List<ReadingRow> Readings { get; set; } = new();
    public List<BillRow> Recent { get; set; } = new();
}

public class TenantOption
{
    public string Value { get; set; } = "";
    public string Text { get; set; } = "";
}

public class StatementRow
{
    public int Id { get; set; }
    public string Room { get; set; } = "";
    public string Tenant { get; set; } = "";
    public string Period { get; set; } = "";
    public string Total { get; set; } = "";
    public string Generated { get; set; } = "";
}

public class StatementItem
{
    public string Item { get; set; } = "";
    public string Detail { get; set; } = "";
    public string Amount { get; set; } = "";
}

public class ProviderRef
{
    public string Utility { get; set; } = "";
    public string Provider { get; set; } = "";
    public string Account { get; set; } = "";
    public string BillNo { get; set; } = "";
    public string Period { get; set; } = "";
    public string BillTotal { get; set; } = "";
}

public class StatementDetail
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public string Property { get; set; } = "";
    public string Address { get; set; } = "";
    public string Room { get; set; } = "";
    public string Tenant { get; set; } = "";
    public string Period { get; set; } = "";
    public string DueDate { get; set; } = "";
    public string Issued { get; set; } = "";
    public string PreviousBalance { get; set; } = "";
    public string PaymentsReceived { get; set; } = "";
    public string TotalDue { get; set; } = "";
    public List<StatementItem> Items { get; set; } = new();
    public List<ProviderRef> Refs { get; set; } = new();
}

public class StatementsViewModel
{
    public List<TenantOption> Tenants { get; set; } = new();
    public string DefaultPeriod { get; set; } = "";
    public List<StatementRow> History { get; set; } = new();
    public StatementDetail Selected { get; set; } = new();
}
