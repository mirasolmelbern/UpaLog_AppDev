
using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace UpaLog.Web.Models;

// What the forms post. These are the only types controllers bind from the request.

public class LoginInput
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

public class NewRoomInput
{
    public string RoomNumber { get; set; } = "";
    public decimal MonthlyRent { get; set; }
    public int DueDay { get; set; }
}

public class PaymentInput
{
    public int RoomId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public string Method { get; set; } = "Cash";
    public string? Reference { get; set; }
}

public class BillInput
{
    [Required(ErrorMessage = "Please select a utility.")]
    [RegularExpression("^(Electricity|Water)$",
        ErrorMessage = "Select Electricity or Water.")]
    public string Utility { get; set; } = "";

    [Required(ErrorMessage = "Provider name is required.")]
    [StringLength(150)]
    public string Provider { get; set; } = "";

    [Required(ErrorMessage = "Account number is required.")]
    [StringLength(100)]
    public string AccountNumber { get; set; } = "";

    [Required(ErrorMessage = "Bill number is required.")]
    [StringLength(100)]
    public string BillNumber { get; set; } = "";

    [Required(ErrorMessage = "Billing period is required.")]
    [StringLength(100)]
    public string BillPeriod { get; set; } = "";

    [Range(typeof(decimal), "0.01", "999999999",
        ErrorMessage = "Bill total must be greater than zero.")]
    public decimal BillTotal { get; set; }

    public DateOnly DueDate { get; set; }

    public IFormFile? BillFile { get; set; }
}

public class MoveOutInput
{
    public int RoomId { get; set; }
    public DateOnly MoveOutDate { get; set; }
    public decimal Deductions { get; set; }
    public string? Reason { get; set; }
    public string RefundMethod { get; set; } = "Cash";
}

public class StatementRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Please select a tenant.")]
    public int TenantId { get; set; }

    [Required(ErrorMessage = "Billing period is required.")]
    [StringLength(100)]
    public string Period { get; set; } = "";
}
