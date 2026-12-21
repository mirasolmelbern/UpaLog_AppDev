using System.ComponentModel.DataAnnotations;

namespace UpaLog.Web.Models.Entities;

public class PaymentAllocation
{
    public int Id { get; set; }

    public int PaymentId { get; set; }

    public int ChargeId { get; set; }

    /// <summary>Portion of the payment applied to this charge, in whole centavos.</summary>
    [Range(1, long.MaxValue)]
    public long AmountCentavos { get; set; }

    public Payment Payment { get; set; } = null!;
    public Charge Charge { get; set; } = null!;
}
