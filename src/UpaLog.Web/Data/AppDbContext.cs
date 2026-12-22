using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using UpaLog.Web.Models.Entities;

namespace UpaLog.Web.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Property> Properties => Set<Property>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Charge> Charges => Set<Charge>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<MeterReading> MeterReadings => Set<MeterReading>();
    public DbSet<UtilityBill> UtilityBills => Set<UtilityBill>();
    public DbSet<BillingStatement> BillingStatements => Set<BillingStatement>();
    public DbSet<MoveOut> MoveOuts => Set<MoveOut>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(e =>
        {
            e.HasOne(u => u.Landlord)
                .WithMany(u => u.Caretakers)
                .HasForeignKey(u => u.LandlordId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Property>(e =>
        {
            e.HasOne(p => p.Landlord)
                .WithMany(u => u.Properties)
                .HasForeignKey(p => p.LandlordId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Room>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_Rooms_DueDay", "\"DueDay\" >= 1 AND \"DueDay\" <= 28"));
            e.HasIndex(r => new { r.PropertyId, r.RoomNumber })
                .IsUnique()
                .HasFilter("\"IsArchived\" = false");
            e.HasOne(r => r.Property)
                .WithMany(p => p.Rooms)
                .HasForeignKey(r => r.PropertyId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Tenant>(e =>
        {
            e.HasOne(t => t.Room)
                .WithMany(r => r.Tenants)
                .HasForeignKey(t => t.RoomId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Charge>(e =>
        {
            e.HasOne(c => c.Room)
                .WithMany(r => r.Charges)
                .HasForeignKey(c => c.RoomId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(c => c.Tenant)
                .WithMany(t => t.Charges)
                .HasForeignKey(c => c.TenantId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(c => c.UtilityBill)
                .WithMany(b => b.Charges)
                .HasForeignKey(c => c.UtilityBillId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Payment>(e =>
        {
            e.HasOne(p => p.Room)
                .WithMany()
                .HasForeignKey(p => p.RoomId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(p => p.Tenant)
                .WithMany(t => t.Payments)
                .HasForeignKey(p => p.TenantId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(p => p.RecordedByUser)
                .WithMany()
                .HasForeignKey(p => p.RecordedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<PaymentAllocation>(e =>
        {
            e.HasOne(a => a.Payment)
                .WithMany(p => p.Allocations)
                .HasForeignKey(a => a.PaymentId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(a => a.Charge)
                .WithMany(c => c.PaymentAllocations)
                .HasForeignKey(a => a.ChargeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<UtilityBill>(e =>
        {
            e.HasOne(b => b.Property)
                .WithMany(p => p.UtilityBills)
                .HasForeignKey(b => b.PropertyId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(b => b.CreatedByUser)
                .WithMany()
                .HasForeignKey(b => b.CreatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<MeterReading>(e =>
        {
            e.Property(m => m.PreviousReading).HasPrecision(12, 2);
            e.Property(m => m.CurrentReading).HasPrecision(12, 2);
            e.Property(m => m.Consumption).HasPrecision(12, 2);
            e.HasIndex(m => new { m.UtilityBillId, m.RoomId }).IsUnique();

            e.HasOne(m => m.Room)
                .WithMany(r => r.MeterReadings)
                .HasForeignKey(m => m.RoomId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(m => m.UtilityBill)
                .WithMany(b => b.MeterReadings)
                .HasForeignKey(m => m.UtilityBillId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<BillingStatement>(e =>
        {
            e.HasIndex(s => s.StatementNumber).IsUnique();

            e.HasOne(s => s.Tenant)
                .WithMany(t => t.BillingStatements)
                .HasForeignKey(s => s.TenantId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(s => s.Room)
                .WithMany()
                .HasForeignKey(s => s.RoomId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(s => s.GeneratedByUser)
                .WithMany()
                .HasForeignKey(s => s.GeneratedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<MoveOut>(e =>
        {
            e.HasIndex(m => m.TenantId).IsUnique();

            e.HasOne(m => m.Tenant)
                .WithOne(t => t.MoveOut)
                .HasForeignKey<MoveOut>(m => m.TenantId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(m => m.Room)
                .WithMany()
                .HasForeignKey(m => m.RoomId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(m => m.ProcessedByUser)
                .WithMany()
                .HasForeignKey(m => m.ProcessedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
