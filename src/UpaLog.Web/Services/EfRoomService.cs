using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using UpaLog.Web.Data;
using UpaLog.Web.Models;
using UpaLog.Web.Models.Entities;

namespace UpaLog.Web.Services;

public class EfRoomService : IRoomService
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly string[] AvatarClasses = ["av1", "av2", "av3", "av4"];

    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public EfRoomService(AppDbContext db, IHttpContextAccessor httpContextAccessor)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
    }

    public RoomsViewModel List(string? query, string? filter)
    {
        var landlordId = GetCurrentLandlordId();
        var today = RoomRules.TodayInManila(TimeProvider.System);
        var normalizedFilter = (filter ?? "all").Trim().ToLowerInvariant();
        if (normalizedFilter is not ("all" or "occupied" or "vacant" or "overdue"))
            normalizedFilter = "all";

        var trimmedQuery = query?.Trim() ?? "";

        var rooms = _db.Rooms
            .AsNoTracking()
            .Where(r => r.Property.LandlordId == landlordId && !r.IsArchived)
            .Include(r => r.Tenants.Where(t => t.IsActive))
            .Include(r => r.Charges)
                .ThenInclude(c => c.PaymentAllocations)
            .OrderBy(r => r.Id)
            .ToList();

        var evaluated = new List<(Room Room, Tenant? ActiveTenant, RoomRow Row, bool IsOverdue)>(rooms.Count);

        foreach (var room in rooms)
        {
            var activeTenant = room.IsOccupied
                ? room.Tenants.FirstOrDefault(t => t.IsActive)
                : null;

            if (activeTenant is null)
            {
                evaluated.Add((room, null, new RoomRow
                {
                    Id = room.Id,
                    Number = room.RoomNumber,
                    Tenant = "Vacant",
                    Initials = "—",
                    AvatarClass = "av-vac",
                    Contact = "—",
                    Rent = RoomRules.Peso(room.MonthlyRentCentavos),
                    DueText = "—",
                    Status = "b-vac",
                    StatusText = "Vacant",
                    Balance = "—",
                    RowClass = ""
                }, false));
                continue;
            }

            var tenantCharges = room.Charges
                .Where(c => c.TenantId == activeTenant.Id)
                .ToList();

            var info = EvaluateRoomStatus(room.DueDay, tenantCharges, today);

            var row = new RoomRow
            {
                Id = room.Id,
                Number = room.RoomNumber,
                Tenant = activeTenant.FullName,
                Initials = GetInitials(activeTenant.FullName),
                AvatarClass = GetAvatarClass(room.Id),
                Contact = activeTenant.ContactNumber,
                Rent = RoomRules.Peso(room.MonthlyRentCentavos),
                DueText = $"Every {RoomRules.Ordinal(room.DueDay)}",
                Status = info.Badge,
                StatusText = info.StatusText,
                Balance = RoomRules.Peso(info.BalanceCentavos),
                RowClass = info.DaysLate > 0 ? "hot" : ""
            };

            evaluated.Add((room, activeTenant, row, info.DaysLate > 0));
        }

        var totalCount = evaluated.Count;
        var occupiedCount = evaluated.Count(x => x.ActiveTenant is not null);
        var vacantCount = totalCount - occupiedCount;
        var overdueCount = evaluated.Count(x => x.IsOverdue);

        var filtered = evaluated.AsEnumerable();

        filtered = normalizedFilter switch
        {
            "occupied" => filtered.Where(x => x.ActiveTenant is not null),
            "vacant" => filtered.Where(x => x.ActiveTenant is null),
            "overdue" => filtered.Where(x => x.IsOverdue),
            _ => filtered
        };

        if (!string.IsNullOrEmpty(trimmedQuery))
        {
            filtered = filtered.Where(x =>
                x.Row.Number.Contains(trimmedQuery, StringComparison.OrdinalIgnoreCase) ||
                x.Row.Tenant.Contains(trimmedQuery, StringComparison.OrdinalIgnoreCase));
        }

        var querySuffix = string.IsNullOrEmpty(trimmedQuery)
            ? ""
            : $"&q={Uri.EscapeDataString(trimmedQuery)}";

        return new RoomsViewModel
        {
            Summary = $"{totalCount} {(totalCount == 1 ? "room" : "rooms")} · {occupiedCount} occupied · {vacantCount} vacant",
            Query = trimmedQuery,
            Filters = new List<FilterChip>
            {
                new() { Label = "All", Count = totalCount, Url = $"?filter=all{querySuffix}", Class = normalizedFilter == "all" ? "active" : "" },
                new() { Label = "Occupied", Count = occupiedCount, Url = $"?filter=occupied{querySuffix}", Class = normalizedFilter == "occupied" ? "active" : "" },
                new() { Label = "Vacant", Count = vacantCount, Url = $"?filter=vacant{querySuffix}", Class = normalizedFilter == "vacant" ? "active" : "" },
                new() { Label = "Overdue", Count = overdueCount, Url = $"?filter=overdue{querySuffix}", Class = normalizedFilter == "overdue" ? "active" : "" }
            },
            Rooms = filtered.Select(x => x.Row).ToList()
        };
    }

    public RoomDetailViewModel? Get(int id)
    {
        var landlordId = GetCurrentLandlordId();
        var today = RoomRules.TodayInManila(TimeProvider.System);

        var room = _db.Rooms
            .AsNoTracking()
            .Where(r => r.Id == id && r.Property.LandlordId == landlordId && !r.IsArchived)
            .Include(r => r.Property)
            .Include(r => r.Tenants)
            .Include(r => r.Charges)
                .ThenInclude(c => c.PaymentAllocations)
            .FirstOrDefault();

        if (room is null)
            return null;

        var activeTenant = room.IsOccupied
            ? room.Tenants.FirstOrDefault(t => t.IsActive)
            : null;

        var vm = new RoomDetailViewModel
        {
            Id = room.Id,
            Number = room.RoomNumber,
            Rent = RoomRules.Peso(room.MonthlyRentCentavos),
            DueDay = $"Every {RoomRules.Ordinal(room.DueDay)} of the month",
            PaymentDate = today.ToString("yyyy-MM-dd", Invariant),
            IsVacant = activeTenant is null,
            Payment = new PaymentInput { RoomId = room.Id, Date = today },
            EditRoom = new EditRoomInput
            {
                RoomId = room.Id,
                RoomNumber = room.RoomNumber,
                MonthlyRent = RoomRules.ToPesos(room.MonthlyRentCentavos),
                DueDay = room.DueDay
            },
            NewTenant = new NewTenantInput
            {
                RoomId = room.Id,
                MoveInDate = today,
                Advance = RoomRules.ToPesos(room.MonthlyRentCentavos),
                Deposit = RoomRules.ToPesos(room.MonthlyRentCentavos)
            }
        };

        if (activeTenant is null)
        {
            vm.Tenant = "Vacant";
            vm.Initials = "—";
            vm.Contact = "—";
            vm.MoveIn = "—";
            vm.Advance = RoomRules.Peso(0);
            vm.Deposit = RoomRules.Peso(0);
            vm.Balance = RoomRules.Peso(0);
            vm.OverdueAmount = RoomRules.Peso(0);
            vm.Status = "b-vac";
            vm.StatusText = "Vacant";
            return vm;
        }

        var tenantCharges = room.Charges
            .Where(c => c.TenantId == activeTenant.Id)
            .OrderByDescending(c => c.DueDate)
            .ThenBy(c => c.Id)
            .ToList();

        var info = EvaluateRoomStatus(room.DueDay, tenantCharges, today);
        var overdueCharges = tenantCharges
            .Where(c => RoomRules.GetState(c.AmountCentavos, GetPaidCentavos(c), c.DueDate, today).Status == ChargeStatus.Overdue)
            .ToList();
        long overdueAmountCentavos = overdueCharges.Sum(GetRemainingCentavos);

        var tenantPayments = _db.Payments
            .AsNoTracking()
            .Where(p => p.RoomId == room.Id && p.TenantId == activeTenant.Id && p.Room.Property.LandlordId == landlordId)
            .Include(p => p.Tenant)
            .Include(p => p.RecordedByUser)
            .OrderByDescending(p => p.PaymentDate)
            .ThenByDescending(p => p.Id)
            .ToList();

        vm.Tenant = activeTenant.FullName;
        vm.Initials = GetInitials(activeTenant.FullName);
        vm.Contact = activeTenant.ContactNumber;
        vm.MoveIn = activeTenant.MoveInDate.ToString("MMM d, yyyy", Invariant);
        vm.Advance = RoomRules.Peso(activeTenant.AdvanceCentavos);
        vm.Deposit = RoomRules.Peso(activeTenant.DepositCentavos);
        vm.Balance = RoomRules.Peso(info.BalanceCentavos);
        vm.OverdueAmount = RoomRules.Peso(overdueAmountCentavos);
        vm.Status = info.Badge;
        vm.StatusText = info.StatusText;
        vm.ReminderText = overdueCharges.Count == 0
            ? ""
            : RoomRules.ReminderText(
                activeTenant.FullName,
                room.RoomNumber,
                room.Property.Name,
                overdueAmountCentavos,
                overdueCharges.Min(c => c.DueDate));
        vm.Charges = tenantCharges.Select(c => MapChargeRow(c, today)).ToList();
        vm.Payments = tenantPayments.Select(p => MapPaymentRow(p, room.RoomNumber)).ToList();

        return vm;
    }

    public ServiceResult Create(NewRoomInput input)
    {
        var landlordId = GetCurrentLandlordId();

        var roomNumber = input.RoomNumber?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(roomNumber))
            return ServiceResult.Fail("Please fill in room number.", nameof(input.RoomNumber));

        if (!input.MonthlyRent.HasValue || input.MonthlyRent.Value <= 0m)
            return ServiceResult.Fail("Enter an amount greater than 0.", nameof(input.MonthlyRent));

        if (!input.DueDay.HasValue || input.DueDay.Value is < RoomRules.MinDueDay or > RoomRules.MaxDueDay)
            return ServiceResult.Fail("Choose a day from 1 to 28.", nameof(input.DueDay));

        var rentCentavos = RoomRules.ToCentavos(input.MonthlyRent.Value);

        var property = _db.Properties.FirstOrDefault(p => p.LandlordId == landlordId);
        if (property is null)
        {
            property = new Property
            {
                LandlordId = landlordId,
                Name = "My Boarding House",
                Address = "Address not set"
            };
            _db.Properties.Add(property);
        }
        else if (IsRoomNumberTaken(property.Id, roomNumber, exceptRoomId: null))
        {
            return ServiceResult.Fail("There's already a room with this number.", nameof(input.RoomNumber));
        }

        var room = new Room
        {
            Property = property,
            RoomNumber = roomNumber,
            MonthlyRentCentavos = rentCentavos,
            DueDay = input.DueDay.Value,
            IsOccupied = false,
            IsArchived = false
        };

        _db.Rooms.Add(room);
        _db.SaveChanges();

        return ServiceResult.Success(room.Id);
    }

    public ServiceResult Update(EditRoomInput input)
    {
        var landlordId = GetCurrentLandlordId();

        var room = _db.Rooms
            .FirstOrDefault(r => r.Id == input.RoomId && r.Property.LandlordId == landlordId && !r.IsArchived);

        if (room is null)
            return ServiceResult.Fail("Room not found.");

        var roomNumber = input.RoomNumber?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(roomNumber))
            return ServiceResult.Fail("Please fill in room number.", nameof(input.RoomNumber));

        if (!input.MonthlyRent.HasValue || input.MonthlyRent.Value <= 0m)
            return ServiceResult.Fail("Enter an amount greater than 0.", nameof(input.MonthlyRent));

        if (!input.DueDay.HasValue || input.DueDay.Value is < RoomRules.MinDueDay or > RoomRules.MaxDueDay)
            return ServiceResult.Fail("Choose a day from 1 to 28.", nameof(input.DueDay));

        if (IsRoomNumberTaken(room.PropertyId, roomNumber, exceptRoomId: room.Id))
            return ServiceResult.Fail("There's already a room with this number.", nameof(input.RoomNumber));

        room.RoomNumber = roomNumber;
        room.MonthlyRentCentavos = RoomRules.ToCentavos(input.MonthlyRent.Value);
        room.DueDay = input.DueDay.Value;

        _db.SaveChanges();
        return ServiceResult.Success(room.Id);
    }

    public ServiceResult Archive(int id)
    {
        var landlordId = GetCurrentLandlordId();

        var room = _db.Rooms
            .Where(r => r.Id == id && r.Property.LandlordId == landlordId && !r.IsArchived)
            .Include(r => r.Tenants.Where(t => t.IsActive))
            .FirstOrDefault();

        if (room is null)
            return ServiceResult.Fail("Room not found.");

        if (room.IsOccupied || room.Tenants.Any(t => t.IsActive))
            return ServiceResult.Fail("Move the tenant out before archiving this room.");

        room.IsArchived = true;
        _db.SaveChanges();
        return ServiceResult.Success(room.Id);
    }

    public ServiceResult AddTenant(NewTenantInput input)
    {
        var landlordId = GetCurrentLandlordId();

        var fullName = input.Name?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(fullName))
            return ServiceResult.Fail("Please fill in tenant name.", nameof(input.Name));

        var rawContact = input.Contact?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(rawContact))
            return ServiceResult.Fail("Please fill in contact number.", nameof(input.Contact));

        if (!input.MoveInDate.HasValue)
            return ServiceResult.Fail("Please fill in move-in date.", nameof(input.MoveInDate));

        if (!input.Advance.HasValue || input.Advance.Value < 0m)
            return ServiceResult.Fail("The advance can't be negative.", nameof(input.Advance));

        if (!input.Deposit.HasValue || input.Deposit.Value < 0m)
            return ServiceResult.Fail("The deposit can't be negative.", nameof(input.Deposit));

        using var tx = _db.Database.BeginTransaction();

        var room = _db.Rooms
            .Where(r => r.Id == input.RoomId && r.Property.LandlordId == landlordId && !r.IsArchived)
            .Include(r => r.Tenants.Where(t => t.IsActive))
            .FirstOrDefault();

        if (room is null)
            return ServiceResult.Fail("Room not found.");

        if (room.IsOccupied || room.Tenants.Any(t => t.IsActive))
            return ServiceResult.Fail("This room already has a tenant. Move them out first.");

        var tenant = new Tenant
        {
            RoomId = room.Id,
            FullName = fullName,
            ContactNumber = FormatMobile(rawContact),
            MoveInDate = input.MoveInDate.Value,
            AdvanceCentavos = RoomRules.ToCentavos(input.Advance.Value),
            DepositCentavos = RoomRules.ToCentavos(input.Deposit.Value),
            IsActive = true
        };

        room.IsOccupied = true;
        _db.Tenants.Add(tenant);
        _db.SaveChanges();
        tx.Commit();

        return ServiceResult.Success(room.Id);
    }

    public PaymentResult RecordPayment(PaymentInput input, string recordedBy)
    {
        var landlordId = GetCurrentLandlordId();
        var currentUserId = GetCurrentUserId();
        var today = RoomRules.TodayInManila(TimeProvider.System);

        if (!input.Amount.HasValue || input.Amount.Value <= 0m)
            return new PaymentResult(PaymentOutcome.Failed, Error: "Enter an amount greater than 0.", Field: nameof(input.Amount));

        if (!input.Date.HasValue)
            return new PaymentResult(PaymentOutcome.Failed, Error: "Please fill in date received.", Field: nameof(input.Date));

        if (input.Date.Value > today)
            return new PaymentResult(PaymentOutcome.Failed, Error: "The date received can't be in the future.", Field: nameof(input.Date));

        if (!RoomRules.PaymentMethods.Contains(input.Method))
            return new PaymentResult(PaymentOutcome.Failed, Error: "Choose cash, GCash, bank transfer, or other.", Field: nameof(input.Method));

        long amountCentavos = RoomRules.ToCentavos(input.Amount.Value);
        if (amountCentavos <= 0L)
            return new PaymentResult(PaymentOutcome.Failed, Error: "Enter an amount greater than 0.", Field: nameof(input.Amount));

        using var tx = _db.Database.BeginTransaction();

        var room = _db.Rooms
            .Where(r => r.Id == input.RoomId && r.Property.LandlordId == landlordId && !r.IsArchived)
            .Include(r => r.Tenants.Where(t => t.IsActive))
            .Include(r => r.Charges)
                .ThenInclude(c => c.PaymentAllocations)
            .FirstOrDefault();

        var activeTenant = room is not null && room.IsOccupied
            ? room.Tenants.FirstOrDefault(t => t.IsActive)
            : null;

        if (room is null || activeTenant is null)
            return new PaymentResult(PaymentOutcome.Failed, Error: "This room has no tenant.");

        var openCharges = BuildOpenCharges(room.Charges, activeTenant.Id);
        long balanceCentavos = openCharges.Sum(c => c.Remaining);

        if (amountCentavos > balanceCentavos && !input.ExtraAsAdvance)
        {
            return new PaymentResult(
                PaymentOutcome.NeedsAdvanceConfirmation,
                Extra: RoomRules.Peso(amountCentavos - balanceCentavos),
                Balance: RoomRules.Peso(balanceCentavos));
        }

        var allocation = RoomRules.Allocate(openCharges, amountCentavos);

        var payment = new Payment
        {
            RoomId = room.Id,
            TenantId = activeTenant.Id,
            RecordedByUserId = currentUserId,
            AmountCentavos = amountCentavos,
            PaymentDate = input.Date.Value,
            Method = input.Method.Trim(),
            ReferenceNumber = string.IsNullOrWhiteSpace(input.Reference) ? null : input.Reference.Trim()
        };

        foreach (var part in allocation.Parts)
        {
            payment.Allocations.Add(new PaymentAllocation
            {
                Payment = payment,
                ChargeId = part.ChargeId,
                AmountCentavos = part.Amount
            });
        }

        if (allocation.Leftover > 0L)
            activeTenant.AdvanceCentavos = checked(activeTenant.AdvanceCentavos + allocation.Leftover);

        _db.Payments.Add(payment);
        _db.SaveChanges();
        tx.Commit();

        return new PaymentResult(PaymentOutcome.Saved, PaymentId: payment.Id);
    }

    public ReceiptViewModel? GetReceipt(int paymentId)
    {
        var landlordId = GetCurrentLandlordId();

        var payment = _db.Payments
            .AsNoTracking()
            .Where(p => p.Id == paymentId && p.Room.Property.LandlordId == landlordId)
            .Include(p => p.Room)
                .ThenInclude(r => r.Property)
            .Include(p => p.Tenant)
            .Include(p => p.RecordedByUser)
            .Include(p => p.Allocations)
                .ThenInclude(a => a.Charge)
            .FirstOrDefault();

        if (payment is null)
            return null;

        var appliedLines = payment.Allocations
            .OrderBy(a => a.Charge.DueDate)
            .ThenBy(a => a.ChargeId)
            .Select(a => new StatementItem
            {
                Item = a.Charge.ChargeType,
                Detail = $"{a.Charge.BillingPeriod} · due {a.Charge.DueDate.ToString("MMM d", Invariant)}",
                Amount = RoomRules.Peso(a.AmountCentavos)
            })
            .ToList();

        long allocatedCentavos = payment.Allocations.Sum(a => a.AmountCentavos);
        long toAdvanceCentavos = Math.Max(0L, payment.AmountCentavos - allocatedCentavos);
        if (toAdvanceCentavos > 0L)
        {
            appliedLines.Add(new StatementItem
            {
                Item = "Advance",
                Detail = "Paid above the balance, held as advance",
                Amount = RoomRules.Peso(toAdvanceCentavos)
            });
        }

        var dueByThen = _db.Charges
            .AsNoTracking()
            .Where(c =>
                c.TenantId == payment.TenantId &&
                c.Room.Property.LandlordId == landlordId &&
                c.DueDate <= payment.PaymentDate)
            .Select(c => new
            {
                c.AmountCentavos,
                PaidUpToPayment = c.PaymentAllocations
                    .Where(a => a.PaymentId <= payment.Id)
                    .Sum(a => (long?)a.AmountCentavos) ?? 0L
            })
            .ToList();

        long remainingBalanceCentavos = Math.Max(0L, dueByThen.Sum(x => x.AmountCentavos - x.PaidUpToPayment));

        return new ReceiptViewModel
        {
            PaymentId = payment.Id,
            Number = $"OR-{payment.Id:D5}",
            Property = payment.Room.Property.Name,
            Address = payment.Room.Property.Address,
            RoomId = payment.RoomId,
            Room = payment.Room.RoomNumber,
            Tenant = payment.Tenant.FullName,
            Date = payment.PaymentDate.ToString("MMM d, yyyy", Invariant),
            Method = payment.Method,
            Reference = string.IsNullOrWhiteSpace(payment.ReferenceNumber) ? "—" : payment.ReferenceNumber,
            Amount = RoomRules.Peso(payment.AmountCentavos),
            RemainingBalance = RoomRules.Peso(remainingBalanceCentavos),
            RecordedBy = string.IsNullOrWhiteSpace(payment.RecordedByUser?.FullName)
                ? "—"
                : payment.RecordedByUser.FullName,
            AppliedTo = appliedLines
        };
    }

    public MoveOutViewModel? GetMoveOut(int id, decimal deductions = 0)
    {
        var landlordId = GetCurrentLandlordId();
        var today = RoomRules.TodayInManila(TimeProvider.System);

        var room = _db.Rooms
            .AsNoTracking()
            .Where(r => r.Id == id && r.Property.LandlordId == landlordId && !r.IsArchived)
            .Include(r => r.Tenants.Where(t => t.IsActive))
            .Include(r => r.Charges)
                .ThenInclude(c => c.PaymentAllocations)
            .FirstOrDefault();

        var activeTenant = room is not null && room.IsOccupied
            ? room.Tenants.FirstOrDefault(t => t.IsActive)
            : null;

        if (room is null || activeTenant is null)
            return null;

        var unpaidCharges = room.Charges
            .Where(c => c.TenantId == activeTenant.Id && GetRemainingCentavos(c) > 0L)
            .OrderBy(c => c.DueDate)
            .ThenBy(c => c.Id)
            .ToList();

        var openCharges = unpaidCharges
            .Select(c => new OpenCharge(c.Id, c.DueDate, GetRemainingCentavos(c)))
            .ToList();

        long deductionsCentavos = Math.Max(0L, RoomRules.ToCentavos(deductions));
        var settlement = RoomRules.Settle(
            openCharges,
            activeTenant.AdvanceCentavos,
            activeTenant.DepositCentavos,
            deductionsCentavos);

        var lines = new List<SettlementLine>
        {
            new()
            {
                Label = "Unpaid charges",
                Detail = unpaidCharges.Count == 0
                    ? "Nothing unpaid"
                    : $"{unpaidCharges.Count} {(unpaidCharges.Count == 1 ? "charge" : "charges")}, oldest due {unpaidCharges[0].DueDate.ToString("MMM d", Invariant)}",
                Amount = RoomRules.Peso(settlement.UnpaidBalance)
            },
            new()
            {
                Label = "Advance applied",
                Detail = $"Advance held {RoomRules.Peso(activeTenant.AdvanceCentavos)}, used on the oldest charges first",
                Amount = RoomRules.Peso(-settlement.AdvanceApplied)
            },
            new()
            {
                Label = "Deposit held",
                Detail = "Paid at move-in",
                Amount = RoomRules.Peso(activeTenant.DepositCentavos)
            },
            new()
            {
                Label = "Deposit applied to balance",
                Detail = "Remaining unpaid after the advance",
                Amount = RoomRules.Peso(-settlement.DepositApplied)
            }
        };

        if (settlement.UnusedAdvance > 0L)
        {
            lines.Add(new SettlementLine
            {
                Label = "Advance not used",
                Detail = "Returned with the deposit",
                Amount = "+\u2060" + RoomRules.Peso(settlement.UnusedAdvance)
            });
        }

        lines.Add(new SettlementLine
        {
            Label = "Deductions",
            Detail = "Repairs or damage, entered on the right",
            Amount = RoomRules.Peso(-settlement.Deductions)
        });

        var warning = settlement.TenantOwes == 0L
            ? ""
            : settlement.Deductions > settlement.DepositLeftOver
                ? $"The deductions are more than the deposit left over. The tenant owes {RoomRules.Peso(settlement.TenantOwes)}."
                : $"The advance and deposit don't cover the unpaid charges. The tenant owes {RoomRules.Peso(settlement.TenantOwes)}.";

        return new MoveOutViewModel
        {
            RoomId = room.Id,
            Number = room.RoomNumber,
            Tenant = activeTenant.FullName,
            Initials = GetInitials(activeTenant.FullName),
            MoveInDate = activeTenant.MoveInDate.ToString("MMM d, yyyy", Invariant),
            MoveOutDate = today.ToString("yyyy-MM-dd", Invariant),
            BalanceDue = RoomRules.Peso(settlement.UnpaidBalance),
            RefundDue = RoomRules.Peso(settlement.AmountToReturn),
            TenantOwes = settlement.TenantOwes > 0L ? RoomRules.Peso(settlement.TenantOwes) : "",
            Warning = warning,
            Charges = unpaidCharges.Select(c => MapChargeRow(c, today)).ToList(),
            Lines = lines,
            Form = new MoveOutInput
            {
                RoomId = room.Id,
                MoveOutDate = today,
                Deductions = deductions
            }
        };
    }

    public ServiceResult MoveOut(MoveOutInput input)
    {
        var landlordId = GetCurrentLandlordId();
        var currentUserId = GetCurrentUserId();

        if (!input.MoveOutDate.HasValue)
            return ServiceResult.Fail("Please fill in move-out date.", nameof(input.MoveOutDate));

        if (input.Deductions.HasValue && input.Deductions.Value < 0m)
            return ServiceResult.Fail("Deductions can't be negative.", nameof(input.Deductions));

        long deductionsCentavos = RoomRules.ToCentavos(input.Deductions ?? 0m);
        if (deductionsCentavos > 0L && string.IsNullOrWhiteSpace(input.Reason))
            return ServiceResult.Fail("Please fill in reason for deductions.", nameof(input.Reason));

        using var tx = _db.Database.BeginTransaction();

        var room = _db.Rooms
            .Where(r => r.Id == input.RoomId && r.Property.LandlordId == landlordId && !r.IsArchived)
            .Include(r => r.Tenants.Where(t => t.IsActive))
            .Include(r => r.Charges)
                .ThenInclude(c => c.PaymentAllocations)
            .FirstOrDefault();

        var activeTenant = room is not null && room.IsOccupied
            ? room.Tenants.FirstOrDefault(t => t.IsActive)
            : null;

        if (room is null || activeTenant is null)
            return ServiceResult.Fail("This room has no tenant.");

        var moveOutDate = input.MoveOutDate.Value;
        if (moveOutDate < activeTenant.MoveInDate)
            return ServiceResult.Fail("The move-out date can't be before the move-in date.", nameof(input.MoveOutDate));

        var openCharges = BuildOpenCharges(room.Charges, activeTenant.Id);
        var settlement = RoomRules.Settle(
            openCharges,
            activeTenant.AdvanceCentavos,
            activeTenant.DepositCentavos,
            deductionsCentavos);

        if (deductionsCentavos > 0L)
        {
            _db.Charges.Add(new Charge
            {
                RoomId = room.Id,
                TenantId = activeTenant.Id,
                ChargeType = "Deductions",
                BillingPeriod = moveOutDate.ToString("MMM yyyy", Invariant),
                Description = input.Reason!.Trim(),
                AmountCentavos = deductionsCentavos,
                DueDate = moveOutDate,
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        var moveOut = new MoveOut
        {
            TenantId = activeTenant.Id,
            RoomId = room.Id,
            MoveOutDate = moveOutDate,
            UnpaidBalanceCentavos = settlement.UnpaidBalance,
            AdvanceAppliedCentavos = settlement.AdvanceApplied,
            DepositHeldCentavos = activeTenant.DepositCentavos,
            DepositAppliedCentavos = settlement.DepositApplied,
            DeductionsCentavos = deductionsCentavos,
            DeductionReason = string.IsNullOrWhiteSpace(input.Reason) ? null : input.Reason.Trim(),
            RefundAmountCentavos = settlement.AmountToReturn,
            RemainingBalanceCentavos = settlement.TenantOwes,
            RefundMethod = string.IsNullOrWhiteSpace(input.RefundMethod) ? "Cash" : input.RefundMethod.Trim(),
            ProcessedByUserId = currentUserId,
            ProcessedAtUtc = DateTime.UtcNow
        };

        _db.MoveOuts.Add(moveOut);

        activeTenant.IsActive = false;
        activeTenant.MoveOutDate = moveOutDate;
        room.IsOccupied = false;

        _db.SaveChanges();
        tx.Commit();

        return ServiceResult.Success(room.Id);
    }

    private bool IsRoomNumberTaken(int propertyId, string roomNumber, int? exceptRoomId)
    {
        var normalized = roomNumber.ToLowerInvariant();
        return _db.Rooms
            .AsNoTracking()
            .Any(r =>
                r.PropertyId == propertyId &&
                !r.IsArchived &&
                (!exceptRoomId.HasValue || r.Id != exceptRoomId.Value) &&
                r.RoomNumber.ToLower() == normalized);
    }

    private string GetCurrentLandlordId()
    {
        var landlordId = _httpContextAccessor.HttpContext?.User.FindFirstValue(AppClaimTypes.LandlordId);
        if (string.IsNullOrWhiteSpace(landlordId))
            throw new UnauthorizedAccessException("Authenticated user is missing the landlord_id claim.");

        return landlordId;
    }

    private string GetCurrentUserId()
    {
        var userId = _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedAccessException("Authenticated user is missing the user identifier claim.");

        return userId;
    }

    private static long GetPaidCentavos(Charge charge) =>
        charge.PaymentAllocations.Sum(a => a.AmountCentavos);

    private static long GetRemainingCentavos(Charge charge) =>
        Math.Max(0L, charge.AmountCentavos - GetPaidCentavos(charge));

    private static List<OpenCharge> BuildOpenCharges(IEnumerable<Charge> charges, int tenantId) =>
        charges
            .Where(c => c.TenantId == tenantId)
            .Select(c => new OpenCharge(c.Id, c.DueDate, GetRemainingCentavos(c)))
            .Where(c => c.Remaining > 0L)
            .OrderBy(c => c.DueDate)
            .ThenBy(c => c.ChargeId)
            .ToList();

    private static RoomStatusInfo EvaluateRoomStatus(int dueDay, IReadOnlyCollection<Charge> charges, DateOnly today)
    {
        var open = charges
            .Select(c => (Charge: c, State: RoomRules.GetState(c.AmountCentavos, GetPaidCentavos(c), c.DueDate, today)))
            .Where(x => x.State.Status != ChargeStatus.Paid)
            .OrderBy(x => x.Charge.DueDate)
            .ThenBy(x => x.Charge.Id)
            .ToList();

        long balanceCentavos = charges.Sum(GetRemainingCentavos);
        int daysLate = open
            .Where(x => x.State.Status == ChargeStatus.Overdue)
            .Select(x => x.State.DaysLate)
            .DefaultIfEmpty(0)
            .Max();

        if (daysLate > 0)
        {
            return new RoomStatusInfo(
                balanceCentavos,
                daysLate,
                "b-late",
                RoomRules.Label(new ChargeState(ChargeStatus.Overdue, daysLate, 0)));
        }

        if (open.Count > 0)
        {
            return new RoomStatusInfo(
                balanceCentavos,
                0,
                RoomRules.Badge(open[0].State.Status),
                RoomRules.Label(open[0].State));
        }

        int daysToNext = RoomRules.NextDueDate(dueDay, today).DayNumber - today.DayNumber;
        return daysToNext is > 0 and <= 7
            ? new RoomStatusInfo(balanceCentavos, 0, "b-soon", RoomRules.DueIn(daysToNext))
            : new RoomStatusInfo(balanceCentavos, 0, "b-paid", "Paid");
    }

    private static ChargeRow MapChargeRow(Charge charge, DateOnly today)
    {
        long paidCentavos = GetPaidCentavos(charge);
        var state = RoomRules.GetState(charge.AmountCentavos, paidCentavos, charge.DueDate, today);

        return new ChargeRow
        {
            Period = charge.BillingPeriod,
            Type = charge.ChargeType,
            Amount = RoomRules.Peso(charge.AmountCentavos),
            Paid = RoomRules.Peso(paidCentavos),
            Due = charge.DueDate.ToString("MMM d", Invariant),
            Status = RoomRules.Badge(state.Status),
            StatusText = RoomRules.Label(state),
            RowClass = state.Status == ChargeStatus.Overdue ? "hot" : ""
        };
    }

    private static PaymentRow MapPaymentRow(Payment payment, string roomNumber)
    {
        return new PaymentRow
        {
            Id = payment.Id,
            RoomId = payment.RoomId,
            Room = roomNumber,
            Tenant = payment.Tenant?.FullName ?? "—",
            Date = payment.PaymentDate.ToString("MMM d, yyyy", Invariant),
            Amount = RoomRules.Peso(payment.AmountCentavos),
            Method = payment.Method,
            Reference = string.IsNullOrWhiteSpace(payment.ReferenceNumber) ? "—" : payment.ReferenceNumber,
            RecordedBy = string.IsNullOrWhiteSpace(payment.RecordedByUser?.FullName)
                ? "—"
                : payment.RecordedByUser.FullName
        };
    }

    private static string FormatMobile(string raw)
    {
        var digits = new string(raw.Where(char.IsDigit).ToArray());
        return digits.Length == 11 && digits.StartsWith("09", StringComparison.Ordinal)
            ? $"{digits[..4]} {digits[4..7]} {digits[7..]}"
            : raw.Trim();
    }

    private static string GetInitials(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return "—";
        if (parts.Length == 1)
            return parts[0][..1].ToUpperInvariant();

        return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
    }

    private static string GetAvatarClass(int roomId) =>
        AvatarClasses[Math.Abs(roomId - 1) % AvatarClasses.Length];

    private sealed record RoomStatusInfo(long BalanceCentavos, int DaysLate, string Badge, string StatusText);
}
