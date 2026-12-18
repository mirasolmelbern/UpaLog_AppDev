using Microsoft.AspNetCore.Http;

namespace UpaLog.Web.Models;

// What the forms post. These are the only types controllers bind from the request.
public class LoginInput { public string Email { get; set; } = ""; public string Password { get; set; } = ""; public bool RememberMe { get; set; } public string? ReturnUrl { get; set; } }
public class NewRoomInput { public string RoomNumber { get; set; } = ""; public decimal MonthlyRent { get; set; } public int DueDay { get; set; } }
public class PaymentInput { public int RoomId { get; set; } public decimal Amount { get; set; } public DateOnly Date { get; set; } public string Method { get; set; } = "Cash"; public string? Reference { get; set; } }
public class BillInput
{
    public string Utility { get; set; } = ""; public string Provider { get; set; } = ""; public string AccountNumber { get; set; } = "";
    public string BillNumber { get; set; } = ""; public string BillPeriod { get; set; } = ""; public decimal BillTotal { get; set; }
    public DateOnly DueDate { get; set; } public IFormFile? BillFile { get; set; }
}
public class MoveOutInput { public int RoomId { get; set; } public DateOnly MoveOutDate { get; set; } public decimal Deductions { get; set; } public string? Reason { get; set; } public string RefundMethod { get; set; } = "Cash"; }
public class StatementRequest { public int TenantId { get; set; } public string Period { get; set; } = ""; }
