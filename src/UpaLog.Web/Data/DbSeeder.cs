using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using UpaLog.Web.Models.Entities;

namespace UpaLog.Web.Data;

public static class AppRoles
{
    public const string Landlord = "Landlord";
    public const string Caretaker = "Caretaker";
}

public static class DbSeeder
{
    private const string DemoLandlordEmail = "rosario.aquino@gmail.com";
    private const string DemoCaretakerEmail = "ramon.cruz@gmail.com";

    // Used ONLY when ASPNETCORE_ENVIRONMENT == Development and no Seed:*Password user-secret is set.
    private const string DevFallbackLandlordPassword = "Landlord@2026";
    private const string DevFallbackCaretakerPassword = "Caretaker@2026";

    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration config,
        IHostEnvironment env,
        ILogger logger)
    {
        var connectionString = config.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            logger.LogInformation("ConnectionStrings:DefaultConnection is not configured. Skipping Identity role/account seeding.");
            return;
        }

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        try
        {
            if (!await db.Database.CanConnectAsync())
            {
                logger.LogWarning("Cannot connect to PostgreSQL database. Skipping Identity seeding.");
                return;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Database connectivity check failed. Skipping Identity seeding.");
            return;
        }

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        try
        {
            foreach (var role in new[] { AppRoles.Landlord, AppRoles.Caretaker })
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    var roleResult = await roleManager.CreateAsync(new IdentityRole(role));
                    if (!roleResult.Succeeded)
                    {
                        logger.LogWarning("Failed to create role {Role}: {Errors}",
                            role, string.Join(", ", roleResult.Errors.Select(e => e.Description)));
                    }
                }
            }

            var landlordPassword = ResolveSeedPassword(config["Seed:LandlordPassword"], DevFallbackLandlordPassword, env);
            var caretakerPassword = ResolveSeedPassword(config["Seed:CaretakerPassword"], DevFallbackCaretakerPassword, env);

            var landlord = await EnsureUserAsync(
                userManager,
                logger,
                email: DemoLandlordEmail,
                fullName: "Rosario Aquino",
                role: AppRoles.Landlord,
                landlordId: null,
                password: landlordPassword);

            if (landlord is not null)
            {
                var caretaker = await EnsureUserAsync(
                    userManager,
                    logger,
                    email: DemoCaretakerEmail,
                    fullName: "Ramon Cruz",
                    role: AppRoles.Caretaker,
                    landlordId: landlord.Id,
                    password: caretakerPassword);

                await SeedDemoDataAsync(db, landlord, caretaker, logger);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Database seeding skipped (apply EF Core migrations first with 'dotnet ef database update').");
        }
    }

    private static async Task SeedDemoDataAsync(
        AppDbContext db,
        ApplicationUser landlord,
        ApplicationUser? caretaker,
        ILogger logger)
    {
        if (await db.Properties.AnyAsync())
            return;

        var landlordUserId = landlord.Id;
        var caretakerUserId = caretaker?.Id ?? landlord.Id;

        await using var tx = await db.Database.BeginTransactionAsync();

        var property = new Property
        {
            LandlordId = landlordUserId,
            Name = "Sampaguita Boarding House",
            Address = "123 Mabini Street, Barangay San Roque, Quezon City"
        };

        var room1 = new Room { Property = property, RoomNumber = "Room 1", MonthlyRentCentavos = 450_000, DueDay = 5, IsOccupied = true };
        var room2 = new Room { Property = property, RoomNumber = "Room 2", MonthlyRentCentavos = 450_000, DueDay = 5, IsOccupied = true };
        var room3 = new Room { Property = property, RoomNumber = "Room 3", MonthlyRentCentavos = 500_000, DueDay = 10, IsOccupied = true };
        var room4 = new Room { Property = property, RoomNumber = "Room 4", MonthlyRentCentavos = 500_000, DueDay = 18, IsOccupied = true };
        var room5 = new Room { Property = property, RoomNumber = "Room 5", MonthlyRentCentavos = 450_000, DueDay = 5, IsOccupied = false };
        var room6 = new Room { Property = property, RoomNumber = "Room 6", MonthlyRentCentavos = 400_000, DueDay = 15, IsOccupied = true };
        var room7 = new Room { Property = property, RoomNumber = "Room 7", MonthlyRentCentavos = 400_000, DueDay = 13, IsOccupied = true };
        var room8 = new Room { Property = property, RoomNumber = "Room 8", MonthlyRentCentavos = 550_000, DueDay = 10, IsOccupied = true };

        var tenant1 = new Tenant { Room = room1, FullName = "Maria Santos", ContactNumber = "0917 555 0101", MoveInDate = new DateOnly(2025, 3, 1), AdvanceCentavos = 450_000, DepositCentavos = 450_000, IsActive = true };
        var tenant2 = new Tenant { Room = room2, FullName = "Jose Reyes", ContactNumber = "0918 555 0102", MoveInDate = new DateOnly(2025, 4, 1), AdvanceCentavos = 450_000, DepositCentavos = 450_000, IsActive = true };
        var tenant3 = new Tenant { Room = room3, FullName = "Ana Dela Cruz", ContactNumber = "0919 555 0103", MoveInDate = new DateOnly(2025, 5, 10), AdvanceCentavos = 500_000, DepositCentavos = 500_000, IsActive = true };
        var tenant4 = new Tenant { Room = room4, FullName = "Carlo Mendoza", ContactNumber = "0920 555 0104", MoveInDate = new DateOnly(2025, 6, 18), AdvanceCentavos = 500_000, DepositCentavos = 500_000, IsActive = true };
        var tenant6 = new Tenant { Room = room6, FullName = "Liza Ramos", ContactNumber = "0921 555 0106", MoveInDate = new DateOnly(2025, 7, 15), AdvanceCentavos = 400_000, DepositCentavos = 400_000, IsActive = true };
        var tenant7 = new Tenant { Room = room7, FullName = "Paolo Garcia", ContactNumber = "0922 555 0107", MoveInDate = new DateOnly(2025, 8, 13), AdvanceCentavos = 400_000, DepositCentavos = 400_000, IsActive = true };
        var tenant8 = new Tenant { Room = room8, FullName = "Grace Villanueva", ContactNumber = "0923 555 0108", MoveInDate = new DateOnly(2025, 9, 10), AdvanceCentavos = 550_000, DepositCentavos = 550_000, IsActive = true };

        var billDecElec = new UtilityBill
        {
            Property = property,
            UtilityType = "Electricity",
            Provider = "Meralco",
            AccountNumber = "3001 2345 67",
            BillNumber = "MR-2612-884421",
            BillPeriod = "Nov 12 – Dec 11, 2026",
            TotalAmountCentavos = 386_240,
            DueDate = new DateOnly(2026, 12, 22),
            Unit = "kWh",
            AttachmentFileName = "Meralco-Dec-2026.pdf",
            AttachmentSizeBytes = 219_136,
            IsSplitConfirmed = false,
            CreatedByUserId = landlordUserId
        };

        var billNovElec = new UtilityBill
        {
            Property = property,
            UtilityType = "Electricity",
            Provider = "Meralco",
            AccountNumber = "3001 2345 67",
            BillNumber = "MR-2611-773210",
            BillPeriod = "Oct 12 – Nov 11, 2026",
            TotalAmountCentavos = 354_010,
            DueDate = new DateOnly(2026, 12, 10),
            Unit = "kWh",
            AttachmentFileName = "Meralco-Nov-2026.pdf",
            IsSplitConfirmed = true,
            ConfirmedAtUtc = new DateTime(2026, 11, 14, 10, 0, 0, DateTimeKind.Utc),
            CreatedByUserId = landlordUserId
        };

        var billNovWater = new UtilityBill
        {
            Property = property,
            UtilityType = "Water",
            Provider = "Maynilad",
            AccountNumber = "2004 8812 01",
            BillNumber = "MY-2611-441092",
            BillPeriod = "Oct 15 – Nov 14, 2026",
            TotalAmountCentavos = 185_000,
            DueDate = new DateOnly(2026, 12, 10),
            Unit = "m³",
            AttachmentFileName = "Maynilad-Nov-2026.pdf",
            IsSplitConfirmed = true,
            ConfirmedAtUtc = new DateTime(2026, 11, 15, 10, 0, 0, DateTimeKind.Utc),
            CreatedByUserId = landlordUserId
        };

        var billOctElec = new UtilityBill
        {
            Property = property,
            UtilityType = "Electricity",
            Provider = "Meralco",
            AccountNumber = "3001 2345 67",
            BillNumber = "MR-2610-662105",
            BillPeriod = "Sep 12 – Oct 11, 2026",
            TotalAmountCentavos = 371_255,
            DueDate = new DateOnly(2026, 11, 10),
            Unit = "kWh",
            AttachmentFileName = "Meralco-Oct-2026.pdf",
            IsSplitConfirmed = true,
            ConfirmedAtUtc = new DateTime(2026, 10, 14, 10, 0, 0, DateTimeKind.Utc),
            CreatedByUserId = landlordUserId
        };

        var billOctWater = new UtilityBill
        {
            Property = property,
            UtilityType = "Water",
            Provider = "Maynilad",
            AccountNumber = "2004 8812 01",
            BillNumber = "MY-2610-330981",
            BillPeriod = "Sep 15 – Oct 14, 2026",
            TotalAmountCentavos = 179_000,
            DueDate = new DateOnly(2026, 11, 10),
            Unit = "m³",
            AttachmentFileName = "Maynilad-Oct-2026.pdf",
            IsSplitConfirmed = true,
            ConfirmedAtUtc = new DateTime(2026, 10, 15, 10, 0, 0, DateTimeKind.Utc),
            CreatedByUserId = landlordUserId
        };

        var readings = new[]
        {
            new MeterReading { Room = room1, UtilityBill = billDecElec, PreviousReading = 1204m, CurrentReading = 1262m, Consumption = 58m, ShareCentavos = 50_004 },
            new MeterReading { Room = room2, UtilityBill = billDecElec, PreviousReading = 980m, CurrentReading = 1051m, Consumption = 71m, ShareCentavos = 61_212 },
            new MeterReading { Room = room3, UtilityBill = billDecElec, PreviousReading = 1530m, CurrentReading = 1598m, Consumption = 68m, ShareCentavos = 58_626 },
            new MeterReading { Room = room4, UtilityBill = billDecElec, PreviousReading = 1102m, CurrentReading = 1171m, Consumption = 69m, ShareCentavos = 59_488 },
            new MeterReading { Room = room6, UtilityBill = billDecElec, PreviousReading = 760m, CurrentReading = 812m, Consumption = 52m, ShareCentavos = 44_831 },
            new MeterReading { Room = room7, UtilityBill = billDecElec, PreviousReading = 1340m, CurrentReading = 1391m, Consumption = 51m, ShareCentavos = 43_969 },
            new MeterReading { Room = room8, UtilityBill = billDecElec, PreviousReading = 905m, CurrentReading = 984m, Consumption = 79m, ShareCentavos = 68_110 }
        };

        // Room 1 (Maria Santos) charges: unpaid total = ₱5,230.50 (523,050 centavos)
        var r1AugElec = new Charge { Room = room1, Tenant = tenant1, ChargeType = "Electricity", BillingPeriod = "Aug 2026", AmountCentavos = 45_000, DueDate = new DateOnly(2026, 9, 5) };
        var r1SepRent = new Charge { Room = room1, Tenant = tenant1, ChargeType = "Rent", BillingPeriod = "Sep 2026", AmountCentavos = 450_000, DueDate = new DateOnly(2026, 9, 5) };
        var r1OctRent = new Charge { Room = room1, Tenant = tenant1, ChargeType = "Rent", BillingPeriod = "Oct 2026", AmountCentavos = 450_000, DueDate = new DateOnly(2026, 10, 5) };
        var r1NovRent = new Charge { Room = room1, Tenant = tenant1, ChargeType = "Rent", BillingPeriod = "Nov 2026", AmountCentavos = 450_000, DueDate = new DateOnly(2026, 11, 5) };
        var r1NovElec = new Charge { Room = room1, Tenant = tenant1, UtilityBill = billNovElec, ChargeType = "Electricity", BillingPeriod = "Nov 2026", AmountCentavos = 48_050, DueDate = new DateOnly(2026, 12, 10) };
        var r1NovWater = new Charge { Room = room1, Tenant = tenant1, UtilityBill = billNovWater, ChargeType = "Water", BillingPeriod = "Nov 2026", AmountCentavos = 25_000, DueDate = new DateOnly(2026, 12, 10) };
        var r1DecRent = new Charge { Room = room1, Tenant = tenant1, ChargeType = "Rent", BillingPeriod = "Dec 2026", AmountCentavos = 450_000, DueDate = new DateOnly(2026, 12, 5) };

        // Room 2 (Jose Reyes): paid (₱0.00)
        var r2DecRent = new Charge { Room = room2, Tenant = tenant2, ChargeType = "Rent", BillingPeriod = "Dec 2026", AmountCentavos = 450_000, DueDate = new DateOnly(2026, 12, 5) };

        // Room 3 (Ana Dela Cruz): partial (₱1,200.00 remaining)
        var r3DecRent = new Charge { Room = room3, Tenant = tenant3, ChargeType = "Rent", BillingPeriod = "Dec 2026", AmountCentavos = 500_000, DueDate = new DateOnly(2026, 12, 10) };

        // Room 4 (Carlo Mendoza): unpaid (₱5,000.00)
        var r4DecRent = new Charge { Room = room4, Tenant = tenant4, ChargeType = "Rent", BillingPeriod = "Dec 2026", AmountCentavos = 500_000, DueDate = new DateOnly(2026, 12, 18) };

        // Room 6 (Liza Ramos): paid (₱0.00)
        var r6DecRent = new Charge { Room = room6, Tenant = tenant6, ChargeType = "Rent", BillingPeriod = "Dec 2026", AmountCentavos = 400_000, DueDate = new DateOnly(2026, 12, 15) };

        // Room 7 (Paolo Garcia): unpaid total = ₱4,615.25 (461,525 centavos)
        var r7NovElec = new Charge { Room = room7, Tenant = tenant7, UtilityBill = billNovElec, ChargeType = "Electricity", BillingPeriod = "Nov 2026", AmountCentavos = 39_025, DueDate = new DateOnly(2026, 12, 10) };
        var r7NovWater = new Charge { Room = room7, Tenant = tenant7, UtilityBill = billNovWater, ChargeType = "Water", BillingPeriod = "Nov 2026", AmountCentavos = 22_500, DueDate = new DateOnly(2026, 12, 10) };
        var r7DecRent = new Charge { Room = room7, Tenant = tenant7, ChargeType = "Rent", BillingPeriod = "Dec 2026", AmountCentavos = 400_000, DueDate = new DateOnly(2026, 12, 13) };

        // Room 8 (Grace Villanueva): paid (₱0.00)
        var r8DecRent = new Charge { Room = room8, Tenant = tenant8, ChargeType = "Rent", BillingPeriod = "Dec 2026", AmountCentavos = 550_000, DueDate = new DateOnly(2026, 12, 10) };

        // Payments
        var pR1Sep = new Payment { Room = room1, Tenant = tenant1, RecordedByUserId = caretakerUserId, AmountCentavos = 495_000, PaymentDate = new DateOnly(2026, 9, 4), Method = "Cash" };
        var pR1Oct = new Payment { Room = room1, Tenant = tenant1, RecordedByUserId = landlordUserId, AmountCentavos = 450_000, PaymentDate = new DateOnly(2026, 10, 3), Method = "GCash", ReferenceNumber = "GC-48210377" };
        var pR1Nov = new Payment { Room = room1, Tenant = tenant1, RecordedByUserId = caretakerUserId, AmountCentavos = 450_000, PaymentDate = new DateOnly(2026, 11, 4), Method = "Cash" };
        var pR2Dec = new Payment { Room = room2, Tenant = tenant2, RecordedByUserId = caretakerUserId, AmountCentavos = 450_000, PaymentDate = new DateOnly(2026, 12, 7), Method = "Cash" };
        var pR8Dec = new Payment { Room = room8, Tenant = tenant8, RecordedByUserId = landlordUserId, AmountCentavos = 550_000, PaymentDate = new DateOnly(2026, 12, 10), Method = "Bank transfer", ReferenceNumber = "BDO-3381920" };
        var pR3Dec = new Payment { Room = room3, Tenant = tenant3, RecordedByUserId = caretakerUserId, AmountCentavos = 380_000, PaymentDate = new DateOnly(2026, 12, 12), Method = "Cash" };
        var pR6Dec = new Payment { Room = room6, Tenant = tenant6, RecordedByUserId = landlordUserId, AmountCentavos = 400_000, PaymentDate = new DateOnly(2026, 12, 14), Method = "GCash", ReferenceNumber = "GC-70215508" };

        // Payment allocations
        var allocations = new[]
        {
            new PaymentAllocation { Payment = pR1Sep, Charge = r1AugElec, AmountCentavos = 45_000 },
            new PaymentAllocation { Payment = pR1Sep, Charge = r1SepRent, AmountCentavos = 450_000 },
            new PaymentAllocation { Payment = pR1Oct, Charge = r1OctRent, AmountCentavos = 450_000 },
            new PaymentAllocation { Payment = pR1Nov, Charge = r1NovRent, AmountCentavos = 450_000 },
            new PaymentAllocation { Payment = pR2Dec, Charge = r2DecRent, AmountCentavos = 450_000 },
            new PaymentAllocation { Payment = pR8Dec, Charge = r8DecRent, AmountCentavos = 550_000 },
            new PaymentAllocation { Payment = pR3Dec, Charge = r3DecRent, AmountCentavos = 380_000 },
            new PaymentAllocation { Payment = pR6Dec, Charge = r6DecRent, AmountCentavos = 400_000 }
        };

        // Billing statements matching FakeData.Statements.History
        var statements = new[]
        {
            new BillingStatement
            {
                Tenant = tenant1,
                Room = room1,
                StatementNumber = "UL-2612-R01",
                BillingPeriod = "December 2026",
                DueDate = new DateOnly(2026, 12, 22),
                IssuedDate = new DateOnly(2026, 12, 15),
                PreviousBalanceCentavos = 73_050,
                CurrentChargesCentavos = 500_004,
                PaymentsReceivedCentavos = 0,
                TotalDueCentavos = 573_054,
                GeneratedByUserId = landlordUserId
            },
            new BillingStatement
            {
                Tenant = tenant1,
                Room = room1,
                StatementNumber = "UL-2611-R01",
                BillingPeriod = "November 2026",
                DueDate = new DateOnly(2026, 11, 22),
                IssuedDate = new DateOnly(2026, 11, 14),
                PreviousBalanceCentavos = 0,
                CurrentChargesCentavos = 524_060,
                PaymentsReceivedCentavos = 0,
                TotalDueCentavos = 524_060,
                GeneratedByUserId = landlordUserId
            },
            new BillingStatement
            {
                Tenant = tenant1,
                Room = room1,
                StatementNumber = "UL-2610-R01",
                BillingPeriod = "October 2026",
                DueDate = new DateOnly(2026, 10, 22),
                IssuedDate = new DateOnly(2026, 10, 14),
                PreviousBalanceCentavos = 0,
                CurrentChargesCentavos = 519_030,
                PaymentsReceivedCentavos = 0,
                TotalDueCentavos = 519_030,
                GeneratedByUserId = landlordUserId
            },
            new BillingStatement
            {
                Tenant = tenant2,
                Room = room2,
                StatementNumber = "UL-2612-R02",
                BillingPeriod = "December 2026",
                DueDate = new DateOnly(2026, 12, 22),
                IssuedDate = new DateOnly(2026, 12, 15),
                PreviousBalanceCentavos = 0,
                CurrentChargesCentavos = 512_045,
                PaymentsReceivedCentavos = 0,
                TotalDueCentavos = 512_045,
                GeneratedByUserId = landlordUserId
            }
        };

        db.Properties.Add(property);
        db.Rooms.AddRange(room1, room2, room3, room4, room5, room6, room7, room8);
        db.Tenants.AddRange(tenant1, tenant2, tenant3, tenant4, tenant6, tenant7, tenant8);
        db.UtilityBills.AddRange(billDecElec, billNovElec, billNovWater, billOctElec, billOctWater);
        db.MeterReadings.AddRange(readings);
        db.Charges.AddRange(
            r1AugElec, r1SepRent, r1OctRent, r1NovRent, r1NovElec, r1NovWater, r1DecRent,
            r2DecRent, r3DecRent, r4DecRent, r6DecRent,
            r7NovElec, r7NovWater, r7DecRent, r8DecRent);
        db.Payments.AddRange(pR1Sep, pR1Oct, pR1Nov, pR2Dec, pR8Dec, pR3Dec, pR6Dec);
        db.PaymentAllocations.AddRange(allocations);
        db.BillingStatements.AddRange(statements);

        await db.SaveChangesAsync();
        await tx.CommitAsync();

        logger.LogInformation("Seeded demo boarding house data for landlord {Email}.", landlord.Email);
    }

    private static string? ResolveSeedPassword(string? configuredPassword, string devFallback, IHostEnvironment env)
    {
        if (!string.IsNullOrWhiteSpace(configuredPassword))
            return configuredPassword;

        return env.IsDevelopment() ? devFallback : null;
    }

    private static async Task<ApplicationUser?> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        ILogger logger,
        string email,
        string fullName,
        string role,
        string? landlordId,
        string? password)
    {
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            if (!await userManager.IsInRoleAsync(existing, role))
                await userManager.AddToRoleAsync(existing, role);

            return existing;
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogInformation("Skipping demo account {Email} because no seed password is configured outside Development.", email);
            return null;
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            LandlordId = landlordId,
            IsActive = true
        };

        var createResult = await userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            logger.LogWarning("Failed to seed user {Email}: {Errors}",
                email, string.Join(", ", createResult.Errors.Select(e => e.Description)));
            return null;
        }

        await userManager.AddToRoleAsync(user, role);
        logger.LogInformation("Seeded demo {Role} account: {Email}", role, email);
        return user;
    }
}
