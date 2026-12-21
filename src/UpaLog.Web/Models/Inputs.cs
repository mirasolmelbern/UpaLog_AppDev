using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace UpaLog.Web.Models;

// What the forms post. These are the only types controllers bind from the request.
public class LoginInput { public string Email { get; set; } = ""; public string Password { get; set; } = ""; public bool RememberMe { get; set; } public string? ReturnUrl { get; set; } }

// ---------- Rooms (FR-01, 02, 04, 13). Messages follow spec section 8. ----------

public class NewRoomInput
{
    [Required(ErrorMessage = "Please fill in room number.")]
    [StringLength(30, ErrorMessage = "Keep the room number under 30 characters.")]
    public string RoomNumber { get; set; } = "";

    [Required(ErrorMessage = "Please fill in monthly rent.")]
    [Range(typeof(decimal), "0.01", "1000000", ErrorMessage = "Enter an amount greater than 0.")]
    public decimal? MonthlyRent { get; set; }

    [Required(ErrorMessage = "Please fill in due day.")]
    [Range(1, 28, ErrorMessage = "Choose a day from 1 to 28.")]
    public int? DueDay { get; set; }
}

public class EditRoomInput : NewRoomInput
{
    public int RoomId { get; set; }
}

public class NewTenantInput
{
    public int RoomId { get; set; }

    [Required(ErrorMessage = "Please fill in tenant name.")]
    [StringLength(100)]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Please fill in contact number.")]
    [RegularExpression(@"^(09\d{2} ?\d{3} ?\d{4}|\+639\d{9})$", ErrorMessage = "Enter a mobile number like 0917 555 0101.")]
    public string Contact { get; set; } = "";

    [Required(ErrorMessage = "Please fill in move-in date.")]
    public DateOnly? MoveInDate { get; set; }

    [Required(ErrorMessage = "Please fill in advance.")]
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "The advance can't be negative.")]
    public decimal? Advance { get; set; }

    [Required(ErrorMessage = "Please fill in deposit.")]
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "The deposit can't be negative.")]
    public decimal? Deposit { get; set; }
}

public class PaymentInput
{
    public int RoomId { get; set; }

    [Required(ErrorMessage = "Please fill in amount.")]
    [Range(typeof(decimal), "0.01", "10000000", ErrorMessage = "Enter an amount greater than 0.")]
    public decimal? Amount { get; set; }

    [Required(ErrorMessage = "Please fill in date received.")]
    public DateOnly? Date { get; set; }

    public string Method { get; set; } = "Cash";

    [StringLength(50)]
    public string? Reference { get; set; }

    /// <summary>True when the user answered yes to "Record the extra as advance?".</summary>
    public bool ExtraAsAdvance { get; set; }
}

public class MoveOutInput
{
    public int RoomId { get; set; }

    [Required(ErrorMessage = "Please fill in move-out date.")]
    public DateOnly? MoveOutDate { get; set; }

    [Range(typeof(decimal), "0", "10000000", ErrorMessage = "Deductions can't be negative.")]
    public decimal? Deductions { get; set; }

    [StringLength(200)]
    public string? Reason { get; set; }

    public string RefundMethod { get; set; } = "Cash";
}

public class BillInput
{
    public string Utility { get; set; } = ""; public string Provider { get; set; } = ""; public string AccountNumber { get; set; } = "";
    public string BillNumber { get; set; } = ""; public string BillPeriod { get; set; } = ""; public decimal BillTotal { get; set; }
    public DateOnly DueDate { get; set; } public IFormFile? BillFile { get; set; }
}
public class StatementRequest { public int TenantId { get; set; } public string Period { get; set; } = ""; }
