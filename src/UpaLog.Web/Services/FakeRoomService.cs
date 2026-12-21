using System.Globalization;
using UpaLog.Web.Models;

namespace UpaLog.Web.Services;

/// <summary>
/// In-memory IRoomService for the UI phase. Unlike the other Fake* classes it really saves:
/// adding rooms, payments and move-outs changes what the pages show until the app restarts.
/// "Today" is fixed at Dec 15, 2026 so the Rooms pages agree with the rest of FakeData.
/// Room 1 is the move-out acceptance case (₱5,230.50 balance, ₱4,500 advance and deposit → ₱3,769.50).
/// Replace with the EF Core version by changing one line in Program.cs.
/// </summary>
public class FakeRoomService : IRoomService
{
    private static readonly DateOnly Today = new(2026, 12, 15);
    private const string Property = "Sampaguita Boarding House";
    private const string Address = "123 Mabini Street, Barangay San Roque, Quezon City";

    private readonly object _gate = new();
    private readonly List<Room> _rooms = new();
    private readonly List<Tenant> _tenants = new();
    private readonly List<Charge> _charges = new();
    private readonly List<Payment> _payments = new();
    private readonly List<Alloc> _allocs = new();
    private readonly List<MoveOutRecord> _moveOuts = new();
    private int _nextRoom = 1, _nextTenant = 101, _nextCharge = 1001, _nextPayment = 1;

    public FakeRoomService() => Seed();

    // =====================================================================
    // Rooms list (FR-14)
    // =====================================================================

    public RoomsViewModel List(string? query, string? filter)
    {
        lock (_gate)
        {
            var all = _rooms.Where(r => !r.Archived).OrderBy(r => r.Id).Select(r => (Room: r, Info: Info(r))).ToList();
            var key = (filter ?? "all").Trim().ToLowerInvariant();
            if (key is not ("all" or "occupied" or "vacant" or "overdue")) key = "all";
            var q = (query ?? "").Trim();

            bool Matches(string f, RoomInfo i) => f switch
            {
                "occupied" => i.Tenant is not null,
                "vacant" => i.Tenant is null,
                "overdue" => i.DaysLate > 0,
                _ => true
            };

            var shown = all.Where(x => Matches(key, x.Info))
                .Where(x => q.Length == 0
                         || x.Room.Number.Contains(q, StringComparison.OrdinalIgnoreCase)
                         || (x.Info.Tenant?.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))
                .Select(x => ToRow(x.Room, x.Info)).ToList();

            var occupied = all.Count(x => x.Info.Tenant is not null);
            return new RoomsViewModel
            {
                Summary = $"{all.Count} rooms · {occupied} occupied · {all.Count - occupied} vacant",
                Query = q,
                Filters = new[] { ("All", "all"), ("Occupied", "occupied"), ("Vacant", "vacant"), ("Overdue", "overdue") }
                    .Select(f => new FilterChip
                    {
                        Label = f.Item1,
                        Count = all.Count(x => Matches(f.Item2, x.Info)),
                        Url = "?filter=" + f.Item2 + (q.Length > 0 ? "&q=" + Uri.EscapeDataString(q) : ""),
                        Class = f.Item2 == key ? "active" : ""
                    }).ToList(),
                Rooms = shown
            };
        }
    }

    private RoomRow ToRow(Room room, RoomInfo i) => new()
    {
        Id = room.Id,
        Number = room.Number,
        Tenant = i.Tenant?.Name ?? "Vacant",
        Initials = i.Tenant is null ? "—" : Initials(i.Tenant.Name),
        AvatarClass = i.Tenant is null ? "av-vac" : Avatar(room.Id),
        Contact = i.Tenant?.Contact ?? "—",
        Rent = RoomRules.Peso(room.Rent),
        DueText = i.Tenant is null ? "—" : "Every " + RoomRules.Ordinal(room.DueDay),
        Status = i.Badge,
        StatusText = i.StatusText,
        Balance = i.Tenant is null ? "—" : RoomRules.Peso(i.Balance),
        RowClass = i.DaysLate > 0 ? "hot" : ""
    };

    /// <summary>Room status: Vacant, Overdue (worst charge), Partial or Due (oldest open charge), Due soon, or Paid.</summary>
    private RoomInfo Info(Room room)
    {
        var tenant = ActiveTenant(room.Id);
        if (tenant is null) return new RoomInfo(null, 0, 0, "b-vac", "Vacant");

        var open = ChargesOf(tenant.Id).Select(c => (Charge: c, State: State(c)))
            .Where(x => x.State.Status != ChargeStatus.Paid).OrderBy(x => x.Charge.DueDate).ToList();
        var balance = Balance(tenant.Id);
        var daysLate = open.Where(x => x.State.Status == ChargeStatus.Overdue).Select(x => x.State.DaysLate).DefaultIfEmpty(0).Max();

        if (daysLate > 0)
            return new RoomInfo(tenant, balance, daysLate, "b-late", RoomRules.Label(new ChargeState(ChargeStatus.Overdue, daysLate, 0)));
        if (open.Count > 0)
            return new RoomInfo(tenant, balance, 0, RoomRules.Badge(open[0].State.Status), RoomRules.Label(open[0].State));

        var daysToNext = RoomRules.NextDueDate(room.DueDay, Today).DayNumber - Today.DayNumber;
        return daysToNext is > 0 and <= 7
            ? new RoomInfo(tenant, balance, 0, "b-soon", RoomRules.DueIn(daysToNext))
            : new RoomInfo(tenant, balance, 0, "b-paid", "Paid");
    }

    private record RoomInfo(Tenant? Tenant, long Balance, int DaysLate, string Badge, string StatusText);

    // =====================================================================
    // Room detail (FR-05, FR-11)
    // =====================================================================

    public RoomDetailViewModel? Get(int id)
    {
        lock (_gate)
        {
            var room = FindRoom(id);
            if (room is null) return null;
            var info = Info(room);
            var t = info.Tenant;

            var vm = new RoomDetailViewModel
            {
                Id = room.Id,
                Number = room.Number,
                Rent = RoomRules.Peso(room.Rent),
                DueDay = $"Every {RoomRules.Ordinal(room.DueDay)} of the month",
                Status = info.Badge,
                StatusText = info.StatusText,
                PaymentDate = Today.ToString("yyyy-MM-dd"),
                IsVacant = t is null,
                Payment = new PaymentInput { RoomId = room.Id, Date = Today },
                EditRoom = new EditRoomInput { RoomId = room.Id, RoomNumber = room.Number, MonthlyRent = RoomRules.ToPesos(room.Rent), DueDay = room.DueDay },
                NewTenant = new NewTenantInput { RoomId = room.Id, MoveInDate = Today, Advance = RoomRules.ToPesos(room.Rent), Deposit = RoomRules.ToPesos(room.Rent) }
            };
            if (t is null)
            {
                vm.Tenant = "Vacant";
                vm.Initials = "—";
                return vm;
            }

            var charges = ChargesOf(t.Id).OrderByDescending(c => c.DueDate).ThenBy(c => c.Id).ToList();
            var overdue = charges.Where(c => State(c).Status == ChargeStatus.Overdue).ToList();
            var overdueAmount = overdue.Sum(c => c.Amount - Paid(c.Id));

            vm.Tenant = t.Name;
            vm.Initials = Initials(t.Name);
            vm.Contact = t.Contact;
            vm.MoveIn = t.MoveIn.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
            vm.Advance = RoomRules.Peso(t.Advance);
            vm.Deposit = RoomRules.Peso(t.Deposit);
            vm.Balance = RoomRules.Peso(info.Balance);
            vm.OverdueAmount = RoomRules.Peso(overdueAmount);
            vm.Charges = charges.Select(ToChargeRow).ToList();
            vm.Payments = _payments.Where(p => p.TenantId == t.Id).OrderByDescending(p => p.Date).ThenByDescending(p => p.Id)
                .Select(p => ToPaymentRow(p, room, t)).ToList();
            vm.ReminderText = overdue.Count == 0 ? "" :
                RoomRules.ReminderText(t.Name, room.Number, Property, overdueAmount, overdue.Min(c => c.DueDate));
            return vm;
        }
    }

    // =====================================================================
    // Add / edit / archive room (FR-01)
    // =====================================================================

    public ServiceResult Create(NewRoomInput input)
    {
        lock (_gate)
        {
            var number = input.RoomNumber.Trim();
            if (NumberTaken(number, null))
                return ServiceResult.Fail("There's already a room with this number.", nameof(input.RoomNumber));
            var room = new Room(_nextRoom++, number, RoomRules.ToCentavos(input.MonthlyRent!.Value), input.DueDay!.Value);
            _rooms.Add(room);
            return ServiceResult.Success(room.Id);
        }
    }

    public ServiceResult Update(EditRoomInput input)
    {
        lock (_gate)
        {
            var room = FindRoom(input.RoomId);
            if (room is null) return ServiceResult.Fail("Room not found.");
            var number = input.RoomNumber.Trim();
            if (NumberTaken(number, room.Id))
                return ServiceResult.Fail("There's already a room with this number.", nameof(input.RoomNumber));
            // A new rent applies to charges created from now on (FR-03); existing charges keep their amount.
            room.Number = number;
            room.Rent = RoomRules.ToCentavos(input.MonthlyRent!.Value);
            room.DueDay = input.DueDay!.Value;
            return ServiceResult.Success(room.Id);
        }
    }

    public ServiceResult Archive(int id)
    {
        lock (_gate)
        {
            var room = FindRoom(id);
            if (room is null) return ServiceResult.Fail("Room not found.");
            if (ActiveTenant(id) is not null) return ServiceResult.Fail("Move the tenant out before archiving this room.");
            room.Archived = true;
            return ServiceResult.Success(id);
        }
    }

    private bool NumberTaken(string number, int? exceptId) =>
        _rooms.Any(r => !r.Archived && r.Id != exceptId && string.Equals(r.Number, number, StringComparison.OrdinalIgnoreCase));

    // =====================================================================
    // Tenant (FR-02)
    // =====================================================================

    public ServiceResult AddTenant(NewTenantInput input)
    {
        lock (_gate)
        {
            var room = FindRoom(input.RoomId);
            if (room is null) return ServiceResult.Fail("Room not found.");
            if (ActiveTenant(room.Id) is not null)
                return ServiceResult.Fail("This room already has a tenant. Move them out first.");
            _tenants.Add(new Tenant(_nextTenant++, room.Id, input.Name.Trim(), FormatMobile(input.Contact), input.MoveInDate!.Value,
                RoomRules.ToCentavos(input.Advance!.Value), RoomRules.ToCentavos(input.Deposit!.Value)));
            // The daily background service creates the first rent charge on the room's due day (FR-03).
            return ServiceResult.Success(room.Id);
        }
    }

    // =====================================================================
    // Payments (FR-04) and receipts (FR-10)
    // =====================================================================

    public PaymentResult RecordPayment(PaymentInput input, string recordedBy)
    {
        lock (_gate)
        {
            var tenant = ActiveTenant(input.RoomId);
            if (tenant is null) return new PaymentResult(PaymentOutcome.Failed, Error: "This room has no tenant.");
            if (input.Date > Today)
                return new PaymentResult(PaymentOutcome.Failed, Error: "The date received can't be in the future.", Field: nameof(input.Date));
            if (!RoomRules.PaymentMethods.Contains(input.Method))
                return new PaymentResult(PaymentOutcome.Failed, Error: "Choose cash, GCash, bank transfer, or other.", Field: nameof(input.Method));

            var amount = RoomRules.ToCentavos(input.Amount!.Value);
            var balance = Balance(tenant.Id);
            if (amount > balance && !input.ExtraAsAdvance)
                return new PaymentResult(PaymentOutcome.NeedsAdvanceConfirmation,
                    Extra: RoomRules.Peso(amount - balance), Balance: RoomRules.Peso(balance));

            // One save: the EF Core version wraps these steps in a transaction.
            var result = RoomRules.Allocate(OpenCharges(tenant.Id), amount);
            var p = new Payment(_nextPayment++, tenant.Id, amount, input.Date!.Value, input.Method,
                string.IsNullOrWhiteSpace(input.Reference) ? null : input.Reference.Trim(), recordedBy, result.Leftover);
            _payments.Add(p);
            _allocs.AddRange(result.Parts.Select(a => new Alloc(p.Id, a.ChargeId, a.Amount)));
            tenant.Advance += result.Leftover;
            return new PaymentResult(PaymentOutcome.Saved, p.Id);
        }
    }

    public ReceiptViewModel? GetReceipt(int paymentId)
    {
        lock (_gate)
        {
            var p = _payments.FirstOrDefault(x => x.Id == paymentId);
            if (p is null) return null;
            var tenant = _tenants.First(t => t.Id == p.TenantId);
            var room = _rooms.First(r => r.Id == tenant.RoomId);

            // Balance right after this payment: charges due by that date, minus what this payment and earlier ones paid on them.
            var dueByThen = ChargesOf(tenant.Id).Where(c => c.DueDate <= p.Date).ToList();
            var ids = dueByThen.Select(c => c.Id).ToHashSet();
            var paidByThen = _allocs.Where(a => ids.Contains(a.ChargeId) && a.PaymentId is int pid && pid <= p.Id).Sum(a => a.Amount);

            var lines = _allocs.Where(a => a.PaymentId == p.Id)
                .Select(a => (Charge: _charges.First(c => c.Id == a.ChargeId), a.Amount))
                .OrderBy(x => x.Charge.DueDate)
                .Select(x => new StatementItem { Item = x.Charge.Type, Detail = $"{x.Charge.Period} · due {x.Charge.DueDate:MMM d}", Amount = RoomRules.Peso(x.Amount) })
                .ToList();
            if (p.ToAdvance > 0)
                lines.Add(new StatementItem { Item = "Advance", Detail = "Paid above the balance, held as advance", Amount = RoomRules.Peso(p.ToAdvance) });

            return new ReceiptViewModel
            {
                PaymentId = p.Id,
                Number = $"OR-{p.Id:D5}",
                Property = Property,
                Address = Address,
                RoomId = room.Id,
                Room = room.Number,
                Tenant = tenant.Name,
                Date = p.Date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
                Method = p.Method,
                Reference = p.Reference ?? "—",
                Amount = RoomRules.Peso(p.Amount),
                RemainingBalance = RoomRules.Peso(Math.Max(0, dueByThen.Sum(c => c.Amount) - paidByThen)),
                RecordedBy = p.RecordedBy,
                AppliedTo = lines
            };
        }
    }

    // =====================================================================
    // Move-out (FR-13)
    // =====================================================================

    public MoveOutViewModel? GetMoveOut(int id, decimal deductions = 0)
    {
        lock (_gate)
        {
            var room = FindRoom(id);
            var t = room is null ? null : ActiveTenant(room.Id);
            if (room is null || t is null) return null;

            var unpaid = ChargesOf(t.Id).Where(c => Paid(c.Id) < c.Amount).OrderBy(c => c.DueDate).ThenBy(c => c.Id).ToList();
            var s = RoomRules.Settle(OpenCharges(t.Id), t.Advance, t.Deposit, Math.Max(0, RoomRules.ToCentavos(deductions)));

            var lines = new List<SettlementLine>
            {
                new() { Label = "Unpaid charges",
                        Detail = unpaid.Count == 0 ? "Nothing unpaid" : $"{unpaid.Count} {(unpaid.Count == 1 ? "charge" : "charges")}, oldest due {unpaid[0].DueDate:MMM d}",
                        Amount = RoomRules.Peso(s.UnpaidBalance) },
                new() { Label = "Advance applied", Detail = $"Advance held {RoomRules.Peso(t.Advance)}, used on the oldest charges first",
                        Amount = RoomRules.Peso(-s.AdvanceApplied) },
                new() { Label = "Deposit held", Detail = "Paid at move-in", Amount = RoomRules.Peso(t.Deposit) },
                new() { Label = "Deposit applied to balance", Detail = "Remaining unpaid after the advance", Amount = RoomRules.Peso(-s.DepositApplied) },
            };
            if (s.UnusedAdvance > 0)
                lines.Add(new() { Label = "Advance not used", Detail = "Returned with the deposit", Amount = "+\u2060" + RoomRules.Peso(s.UnusedAdvance) });
            lines.Add(new() { Label = "Deductions", Detail = "Repairs or damage, entered on the right", Amount = RoomRules.Peso(-s.Deductions) });

            var warning = s.TenantOwes == 0 ? ""
                : s.Deductions > s.DepositLeftOver
                    ? $"The deductions are more than the deposit left over. The tenant owes {RoomRules.Peso(s.TenantOwes)}."
                    : $"The advance and deposit don't cover the unpaid charges. The tenant owes {RoomRules.Peso(s.TenantOwes)}.";

            return new MoveOutViewModel
            {
                RoomId = room.Id,
                Number = room.Number,
                Tenant = t.Name,
                Initials = Initials(t.Name),
                MoveInDate = t.MoveIn.ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
                MoveOutDate = Today.ToString("yyyy-MM-dd"),
                BalanceDue = RoomRules.Peso(s.UnpaidBalance),
                RefundDue = RoomRules.Peso(s.AmountToReturn),
                TenantOwes = s.TenantOwes > 0 ? RoomRules.Peso(s.TenantOwes) : "",
                Warning = warning,
                Charges = unpaid.Select(ToChargeRow).ToList(),
                Lines = lines,
                Form = new MoveOutInput { RoomId = room.Id, MoveOutDate = Today, Deductions = deductions }
            };
        }
    }

    public ServiceResult MoveOut(MoveOutInput input)
    {
        lock (_gate)
        {
            var t = ActiveTenant(input.RoomId);
            if (t is null) return ServiceResult.Fail("This room has no tenant.");
            if (input.MoveOutDate < t.MoveIn)
                return ServiceResult.Fail("The move-out date can't be before the move-in date.", nameof(input.MoveOutDate));
            var deductions = RoomRules.ToCentavos(input.Deductions ?? 0);
            if (deductions > 0 && string.IsNullOrWhiteSpace(input.Reason))
                return ServiceResult.Fail("Please fill in reason for deductions.", nameof(input.Reason));

            // One save: the EF Core version wraps these steps in a transaction.
            var s = RoomRules.Settle(OpenCharges(t.Id), t.Advance, t.Deposit, deductions);
            _allocs.AddRange(s.AdvanceParts.Concat(s.DepositParts).Select(a => new Alloc(null, a.ChargeId, a.Amount)));
            if (deductions > 0)
            {
                // Deductions become a charge paid from what is left of the advance and deposit;
                // anything not covered stays on the tenant's balance as what they owe.
                var c = new Charge(_nextCharge++, t.Id, "Deductions", input.MoveOutDate!.Value.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                    deductions, input.MoveOutDate!.Value);
                _charges.Add(c);
                var covered = Math.Min(s.DepositLeftOver, deductions);
                if (covered > 0) _allocs.Add(new Alloc(null, c.Id, covered));
            }
            t.MoveOut = input.MoveOutDate;
            _moveOuts.Add(new MoveOutRecord(t.Id, input.MoveOutDate!.Value, s.UnpaidBalance, s.AdvanceApplied, s.DepositApplied,
                deductions, input.Reason, s.AmountToReturn, input.RefundMethod));
            return ServiceResult.Success(input.RoomId);
        }
    }

    // =====================================================================
    // Helpers
    // =====================================================================

    private Room? FindRoom(int id) => _rooms.FirstOrDefault(r => r.Id == id && !r.Archived);
    private Tenant? ActiveTenant(int roomId) => _tenants.FirstOrDefault(t => t.RoomId == roomId && t.MoveOut is null);
    private IEnumerable<Charge> ChargesOf(int tenantId) => _charges.Where(c => c.TenantId == tenantId);
    private long Paid(int chargeId) => _allocs.Where(a => a.ChargeId == chargeId).Sum(a => a.Amount);
    private long Balance(int tenantId) => ChargesOf(tenantId).Sum(c => c.Amount - Paid(c.Id));
    private ChargeState State(Charge c) => RoomRules.GetState(c.Amount, Paid(c.Id), c.DueDate, Today);

    private List<OpenCharge> OpenCharges(int tenantId) =>
        ChargesOf(tenantId).Select(c => new OpenCharge(c.Id, c.DueDate, c.Amount - Paid(c.Id))).Where(c => c.Remaining > 0).ToList();

    private ChargeRow ToChargeRow(Charge c)
    {
        var st = State(c);
        return new ChargeRow
        {
            Period = c.Period,
            Type = c.Type,
            Amount = RoomRules.Peso(c.Amount),
            Paid = RoomRules.Peso(Paid(c.Id)),
            Due = c.DueDate.ToString("MMM d", CultureInfo.InvariantCulture),
            Status = RoomRules.Badge(st.Status),
            StatusText = RoomRules.Label(st),
            RowClass = st.Status == ChargeStatus.Overdue ? "hot" : ""
        };
    }

    private static PaymentRow ToPaymentRow(Payment p, Room room, Tenant t) => new()
    {
        Id = p.Id,
        RoomId = room.Id,
        Room = room.Number,
        Tenant = t.Name,
        Date = p.Date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
        Amount = RoomRules.Peso(p.Amount),
        Method = p.Method,
        Reference = p.Reference ?? "—",
        RecordedBy = p.RecordedBy
    };

    private static string Initials(string name) =>
        string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => char.IsLetter(w[0])).Take(2)
            .Select(w => char.ToUpperInvariant(w[0])));

    private static string Avatar(int roomId) => "av" + ((roomId - 1) % 4 + 1);

    /// <summary>"09175550101" → "0917 555 0101"; "+639175550101" stays as typed.</summary>
    private static string FormatMobile(string raw)
    {
        var d = new string(raw.Where(char.IsDigit).ToArray());
        return d.Length == 11 && d.StartsWith("09") ? $"{d[..4]} {d[4..7]} {d[7..]}" : raw.Trim();
    }

    // =====================================================================
    // Sample data: same rooms and tenants as FakeData, as of Dec 15, 2026
    // =====================================================================

    private void Seed()
    {
        const string landlord = "Rosario Aquino", caretaker = "Ramon Cruz";

        var r1 = AddRoom("Room 1", 4_500_00, 5);
        var r2 = AddRoom("Room 2", 4_500_00, 5);
        var r3 = AddRoom("Room 3", 5_000_00, 15);
        var r4 = AddRoom("Room 4", 5_000_00, 18);
        AddRoom("Room 5", 4_500_00, 5);                    // vacant
        var r6 = AddRoom("Room 6", 4_000_00, 15);
        var r7 = AddRoom("Room 7", 4_000_00, 13);
        var r8 = AddRoom("Room 8", 5_500_00, 10);

        var maria = AddTenant(r1, "Maria Santos", "0917 555 0101", new(2025, 3, 1), 4_500_00, 4_500_00);
        var jose = AddTenant(r2, "Jose Reyes", "0918 555 0102", new(2024, 8, 1), 4_500_00, 4_500_00);
        var ana = AddTenant(r3, "Ana Dela Cruz", "0919 555 0103", new(2025, 6, 15), 5_000_00, 5_000_00);
        var carlo = AddTenant(r4, "Carlo Mendoza", "0920 555 0104", new(2026, 2, 18), 5_000_00, 5_000_00);
        var liza = AddTenant(r6, "Liza Ramos", "0921 555 0106", new(2025, 11, 15), 4_000_00, 4_000_00);
        var paolo = AddTenant(r7, "Paolo Garcia", "0922 555 0107", new(2026, 1, 13), 4_000_00, 4_000_00);
        var grace = AddTenant(r8, "Grace Villanueva", "0923 555 0108", new(2025, 9, 10), 5_500_00, 5_500_00);

        // Rent for Oct, Nov, Dec (only months whose due day has come by Dec 15).
        foreach (var (t, r) in new[] { (maria, r1), (jose, r2), (ana, r3), (carlo, r4), (liza, r6), (paolo, r7), (grace, r8) })
            foreach (var m in new[] { 10, 11, 12 })
            {
                var due = new DateOnly(2026, m, r.DueDay);
                if (due <= Today) AddCharge(t, "Rent", due.ToString("MMM yyyy", CultureInfo.InvariantCulture), r.Rent, due);
            }

        // November electricity and water shares, due Dec 10 (one bill for the whole property).
        var billDue = new DateOnly(2026, 12, 10);
        foreach (var (t, elec) in new[] { (maria, 480_50L), (jose, 520_75L), (ana, 610_00L), (carlo, 700_50L), (liza, 410_00L), (paolo, 365_25L), (grace, 880_00L) })
        {
            AddCharge(t, "Electricity", "Nov 2026", elec, billDue);
            AddCharge(t, "Water", "Nov 2026", 250_00, billDue);
        }

        // Payments, applied oldest charge first, one payment per charge.
        PayAllBut(maria, 4_500_00 + 480_50 + 250_00, landlord, caretaker);   // ₱5,230.50 left: overdue since Dec 5
        PayAllBut(jose, 0, caretaker, landlord);
        PayAllBut(ana, 1_200_00, landlord, caretaker);                     // Dec 15 rent partly paid today: Partial
        PayAllBut(carlo, 0, caretaker, landlord);                          // next rent Dec 18: Due in 3 days
        PayAllBut(liza, 0, landlord, caretaker);
        PayAllBut(paolo, 4_000_00 + 365_25 + 250_00, caretaker, landlord); // ₱4,615.25 left: overdue
        PayAllBut(grace, 0, landlord, caretaker);

        var mariaOct = _payments.First(p => p.TenantId == maria.Id && p.Date.Month == 10);
        _payments[_payments.IndexOf(mariaOct)] = mariaOct with { Method = "GCash", Reference = "GC-48210377" };
    }

    private Room AddRoom(string number, long rent, int dueDay)
    {
        var r = new Room(_nextRoom++, number, rent, dueDay);
        _rooms.Add(r);
        return r;
    }

    private Tenant AddTenant(Room room, string name, string contact, DateOnly moveIn, long advance, long deposit)
    {
        var t = new Tenant(_nextTenant++, room.Id, name, contact, moveIn, advance, deposit);
        _tenants.Add(t);
        return t;
    }

    private void AddCharge(Tenant t, string type, string period, long amount, DateOnly due) =>
        _charges.Add(new Charge(_nextCharge++, t.Id, type, period, amount, due));

    /// <summary>Pays every charge, oldest first, leaving <paramref name="leave"/> unpaid. Each payment is dated a day before its due date (or on it).</summary>
    private void PayAllBut(Tenant t, long leave, params string[] recorders)
    {
        var toPay = Balance(t.Id) - leave;
        var i = 0;
        foreach (var c in ChargesOf(t.Id).OrderBy(c => c.DueDate).ThenBy(c => c.Id).ToList())
        {
            if (toPay <= 0) break;
            var amount = Math.Min(toPay, c.Amount);
            var date = c.DueDate.AddDays(c.DueDate > Today.AddDays(-1) ? 0 : -1);
            var p = new Payment(_nextPayment++, t.Id, amount, date, i % 3 == 1 ? "GCash" : "Cash", null, recorders[i % recorders.Length], 0);
            _payments.Add(p);
            _allocs.Add(new Alloc(p.Id, c.Id, amount));
            toPay -= amount;
            i++;
        }
    }

    // ---------- in-memory records (mirror the tables in spec section 7) ----------

    private class Room(int id, string number, long rent, int dueDay)
    {
        public int Id { get; } = id;
        public string Number { get; set; } = number;
        public long Rent { get; set; } = rent;
        public int DueDay { get; set; } = dueDay;
        public bool Archived { get; set; }
    }

    private class Tenant(int id, int roomId, string name, string contact, DateOnly moveIn, long advance, long deposit)
    {
        public int Id { get; } = id;
        public int RoomId { get; } = roomId;
        public string Name { get; } = name;
        public string Contact { get; } = contact;
        public DateOnly MoveIn { get; } = moveIn;
        public DateOnly? MoveOut { get; set; }
        public long Advance { get; set; } = advance;
        public long Deposit { get; } = deposit;
    }

    private record Charge(int Id, int TenantId, string Type, string Period, long Amount, DateOnly DueDate);

    private record Payment(int Id, int TenantId, long Amount, DateOnly Date, string Method, string? Reference,
                           string RecordedBy, long ToAdvance);

    /// <summary>PaymentId is null when the advance or deposit paid the charge at move-out.</summary>
    private record Alloc(int? PaymentId, int ChargeId, long Amount);

    private record MoveOutRecord(int TenantId, DateOnly Date, long UnpaidBalance, long AdvanceApplied, long DepositApplied,
                                 long Deductions, string? Reason, long Refund, string RefundMethod);
}
