using UpaLog.Web.Models;

namespace UpaLog.Web.Services;

// Sample data for the UI phase. Generated from the same data the previews use. Delete this file when the real services exist.
internal static class FakeData
{
    public static readonly LoginViewModel Login = new LoginViewModel
    {
        Email = "",
        ReturnUrl = "",
        Error = "",
        RememberMe = false
    };

    public static readonly DashboardViewModel Dashboard = new DashboardViewModel
    {
        Greeting = "Good evening, Rosario",
        MonthLabel = "December 2026",
        TotalUnpaid = "₱16,045.75",
        UnpaidNote = "4 rooms have a balance",
        Collected = "₱27,300.00",
        CollectedPct = 63,
        CollectedNote = "63% of ₱43,345.75 expected",
        Occupancy = "7 of 8 rooms",
        OccupancyNote = "1 vacant room",
        PendingBills = "1 bill",
        PendingNote = "December electricity",
        Attention = new List<AttentionRow>
        {
            new AttentionRow
            {
                RoomId = 1,
                Room = "Room 1",
                Tenant = "Maria Santos",
                Initials = "MS",
                AvatarClass = "av1",
                Status = "b-late",
                StatusText = "Overdue · 10 days",
                Balance = "₱5,230.50"
            },
            new AttentionRow
            {
                RoomId = 7,
                Room = "Room 7",
                Tenant = "Paolo Garcia",
                Initials = "PG",
                AvatarClass = "av3",
                Status = "b-late",
                StatusText = "Overdue · 2 days",
                Balance = "₱4,615.25"
            },
            new AttentionRow
            {
                RoomId = 4,
                Room = "Room 4",
                Tenant = "Carlo Mendoza",
                Initials = "CM",
                AvatarClass = "av2",
                Status = "b-soon",
                StatusText = "Due in 3 days",
                Balance = "₱5,000.00"
            },
            new AttentionRow
            {
                RoomId = 3,
                Room = "Room 3",
                Tenant = "Ana Dela Cruz",
                Initials = "AD",
                AvatarClass = "av4",
                Status = "b-part",
                StatusText = "Partial",
                Balance = "₱1,200.00"
            }
        },
        Trend = new List<TrendBar>
        {
            new TrendBar
            {
                Label = "Jul",
                Height = 87,
                Amount = "₱31,500.00",
                Class = ""
            },
            new TrendBar
            {
                Label = "Aug",
                Height = 91,
                Amount = "₱33,000.00",
                Class = ""
            },
            new TrendBar
            {
                Label = "Sep",
                Height = 90,
                Amount = "₱32,400.00",
                Class = ""
            },
            new TrendBar
            {
                Label = "Oct",
                Height = 96,
                Amount = "₱34,800.00",
                Class = ""
            },
            new TrendBar
            {
                Label = "Nov",
                Height = 100,
                Amount = "₱36,200.00",
                Class = ""
            },
            new TrendBar
            {
                Label = "Dec",
                Height = 75,
                Amount = "₱27,300.00",
                Class = "cur"
            }
        },
        RecentPayments = new List<PaymentRow>
        {
            new PaymentRow
            {
                Id = 41,
                RoomId = 6,
                Room = "Room 6",
                Tenant = "Liza Ramos",
                Date = "Dec 14, 2026",
                Amount = "₱4,000.00",
                Method = "GCash",
                Reference = "GC-70215508",
                RecordedBy = "Rosario Aquino"
            },
            new PaymentRow
            {
                Id = 40,
                RoomId = 3,
                Room = "Room 3",
                Tenant = "Ana Dela Cruz",
                Date = "Dec 12, 2026",
                Amount = "₱3,800.00",
                Method = "Cash",
                Reference = "—",
                RecordedBy = "Ramon Cruz"
            },
            new PaymentRow
            {
                Id = 39,
                RoomId = 8,
                Room = "Room 8",
                Tenant = "Grace Villanueva",
                Date = "Dec 10, 2026",
                Amount = "₱5,500.00",
                Method = "Bank transfer",
                Reference = "BDO-3381920",
                RecordedBy = "Rosario Aquino"
            },
            new PaymentRow
            {
                Id = 38,
                RoomId = 2,
                Room = "Room 2",
                Tenant = "Jose Reyes",
                Date = "Dec 7, 2026",
                Amount = "₱4,500.00",
                Method = "Cash",
                Reference = "—",
                RecordedBy = "Ramon Cruz"
            }
        }
    };

    public static readonly RoomsViewModel Rooms = new RoomsViewModel
    {
        Summary = "8 rooms · 7 occupied · 1 vacant",
        Query = "",
        Filters = new List<FilterChip>
        {
            new FilterChip
            {
                Label = "All",
                Count = 8,
                Url = "?filter=all",
                Class = "active"
            },
            new FilterChip
            {
                Label = "Occupied",
                Count = 7,
                Url = "?filter=occupied",
                Class = ""
            },
            new FilterChip
            {
                Label = "Vacant",
                Count = 1,
                Url = "?filter=vacant",
                Class = ""
            },
            new FilterChip
            {
                Label = "Overdue",
                Count = 2,
                Url = "?filter=overdue",
                Class = ""
            }
        },
        Rooms = new List<RoomRow>
        {
            new RoomRow
            {
                Id = 1,
                Number = "Room 1",
                Tenant = "Maria Santos",
                Initials = "MS",
                AvatarClass = "av1",
                Contact = "0917 555 0101",
                Rent = "₱4,500.00",
                DueText = "Every 5th",
                Status = "b-late",
                StatusText = "Overdue · 10 days",
                Balance = "₱5,230.50",
                RowClass = "hot"
            },
            new RoomRow
            {
                Id = 2,
                Number = "Room 2",
                Tenant = "Jose Reyes",
                Initials = "JR",
                AvatarClass = "av2",
                Contact = "0918 555 0102",
                Rent = "₱4,500.00",
                DueText = "Every 5th",
                Status = "b-paid",
                StatusText = "Paid",
                Balance = "₱0.00",
                RowClass = ""
            },
            new RoomRow
            {
                Id = 3,
                Number = "Room 3",
                Tenant = "Ana Dela Cruz",
                Initials = "AD",
                AvatarClass = "av4",
                Contact = "0919 555 0103",
                Rent = "₱5,000.00",
                DueText = "Every 10th",
                Status = "b-part",
                StatusText = "Partial",
                Balance = "₱1,200.00",
                RowClass = ""
            },
            new RoomRow
            {
                Id = 4,
                Number = "Room 4",
                Tenant = "Carlo Mendoza",
                Initials = "CM",
                AvatarClass = "av2",
                Contact = "0920 555 0104",
                Rent = "₱5,000.00",
                DueText = "Every 18th",
                Status = "b-soon",
                StatusText = "Due in 3 days",
                Balance = "₱5,000.00",
                RowClass = ""
            },
            new RoomRow
            {
                Id = 5,
                Number = "Room 5",
                Tenant = "Vacant",
                Initials = "—",
                AvatarClass = "av-vac",
                Contact = "—",
                Rent = "₱4,500.00",
                DueText = "—",
                Status = "b-vac",
                StatusText = "Vacant",
                Balance = "—",
                RowClass = ""
            },
            new RoomRow
            {
                Id = 6,
                Number = "Room 6",
                Tenant = "Liza Ramos",
                Initials = "LR",
                AvatarClass = "av1",
                Contact = "0921 555 0106",
                Rent = "₱4,000.00",
                DueText = "Every 15th",
                Status = "b-paid",
                StatusText = "Paid",
                Balance = "₱0.00",
                RowClass = ""
            },
            new RoomRow
            {
                Id = 7,
                Number = "Room 7",
                Tenant = "Paolo Garcia",
                Initials = "PG",
                AvatarClass = "av3",
                Contact = "0922 555 0107",
                Rent = "₱4,000.00",
                DueText = "Every 13th",
                Status = "b-late",
                StatusText = "Overdue · 2 days",
                Balance = "₱4,615.25",
                RowClass = "hot"
            },
            new RoomRow
            {
                Id = 8,
                Number = "Room 8",
                Tenant = "Grace Villanueva",
                Initials = "GV",
                AvatarClass = "av4",
                Contact = "0923 555 0108",
                Rent = "₱5,500.00",
                DueText = "Every 10th",
                Status = "b-paid",
                StatusText = "Paid",
                Balance = "₱0.00",
                RowClass = ""
            }
        }
    };

    public static readonly RoomDetailViewModel RoomDetail = new RoomDetailViewModel
    {
        Id = 1,
        Number = "Room 1",
        Tenant = "Maria Santos",
        Initials = "MS",
        Contact = "0917 555 0101",
        MoveIn = "Mar 1, 2025",
        Rent = "₱4,500.00",
        DueDay = "Every 5th of the month",
        Advance = "₱4,500.00",
        Deposit = "₱4,500.00",
        Balance = "₱5,230.50",
        Status = "b-late",
        StatusText = "Overdue · 10 days",
        PaymentDate = "2026-12-15",
        ReminderText = "Hi Maria, a friendly reminder that your balance for Room 1 is ₱5,230.50, which includes December rent that was due on Dec 5. Please settle it when you can. Thank you! - Sampaguita Boarding House",
        Charges = new List<ChargeRow>
        {
            new ChargeRow
            {
                Period = "Dec 2026",
                Type = "Rent",
                Amount = "₱4,500.00",
                Paid = "₱0.00",
                Due = "Dec 5",
                Status = "b-late",
                StatusText = "Overdue · 10 days",
                RowClass = "hot"
            },
            new ChargeRow
            {
                Period = "Nov 2026",
                Type = "Electricity",
                Amount = "₱480.50",
                Paid = "₱0.00",
                Due = "Dec 10",
                Status = "b-late",
                StatusText = "Overdue · 5 days",
                RowClass = "hot"
            },
            new ChargeRow
            {
                Period = "Nov 2026",
                Type = "Water",
                Amount = "₱250.00",
                Paid = "₱0.00",
                Due = "Dec 10",
                Status = "b-late",
                StatusText = "Overdue · 5 days",
                RowClass = "hot"
            },
            new ChargeRow
            {
                Period = "Nov 2026",
                Type = "Rent",
                Amount = "₱4,500.00",
                Paid = "₱4,500.00",
                Due = "Nov 5",
                Status = "b-paid",
                StatusText = "Paid",
                RowClass = ""
            }
        },
        Payments = new List<PaymentRow>
        {
            new PaymentRow
            {
                Id = 31,
                RoomId = 1,
                Room = "Room 1",
                Tenant = "Maria Santos",
                Date = "Nov 4, 2026",
                Amount = "₱4,500.00",
                Method = "Cash",
                Reference = "—",
                RecordedBy = "Ramon Cruz"
            },
            new PaymentRow
            {
                Id = 24,
                RoomId = 1,
                Room = "Room 1",
                Tenant = "Maria Santos",
                Date = "Oct 3, 2026",
                Amount = "₱4,500.00",
                Method = "GCash",
                Reference = "GC-48210377",
                RecordedBy = "Rosario Aquino"
            },
            new PaymentRow
            {
                Id = 17,
                RoomId = 1,
                Room = "Room 1",
                Tenant = "Maria Santos",
                Date = "Sep 4, 2026",
                Amount = "₱4,950.00",
                Method = "Cash",
                Reference = "—",
                RecordedBy = "Ramon Cruz"
            }
        }
    };

    public static readonly MoveOutViewModel MoveOut = new MoveOutViewModel
    {
        RoomId = 1,
        Number = "Room 1",
        Tenant = "Maria Santos",
        Initials = "MS",
        MoveInDate = "Mar 1, 2025",
        MoveOutDate = "2026-12-31",
        BalanceDue = "₱5,230.50",
        RefundDue = "₱3,769.50",
        Charges = new List<ChargeRow>
        {
            new ChargeRow
            {
                Period = "Dec 2026",
                Type = "Rent",
                Amount = "₱4,500.00",
                Paid = "₱0.00",
                Due = "Dec 5",
                Status = "b-late",
                StatusText = "Overdue · 10 days",
                RowClass = "hot"
            },
            new ChargeRow
            {
                Period = "Nov 2026",
                Type = "Electricity",
                Amount = "₱480.50",
                Paid = "₱0.00",
                Due = "Dec 10",
                Status = "b-late",
                StatusText = "Overdue · 5 days",
                RowClass = "hot"
            },
            new ChargeRow
            {
                Period = "Nov 2026",
                Type = "Water",
                Amount = "₱250.00",
                Paid = "₱0.00",
                Due = "Dec 10",
                Status = "b-late",
                StatusText = "Overdue · 5 days",
                RowClass = "hot"
            }
        },
        Lines = new List<SettlementLine>
        {
            new SettlementLine
            {
                Label = "Unpaid charges",
                Detail = "3 charges, oldest due Dec 5",
                Amount = "₱5,230.50"
            },
            new SettlementLine
            {
                Label = "Advance applied",
                Detail = "Used on the oldest charges first",
                Amount = "−₱4,500.00"
            },
            new SettlementLine
            {
                Label = "Deposit held",
                Detail = "Paid at move-in",
                Amount = "₱4,500.00"
            },
            new SettlementLine
            {
                Label = "Deposit applied to balance",
                Detail = "Remaining unpaid after the advance",
                Amount = "−₱730.50"
            },
            new SettlementLine
            {
                Label = "Deductions",
                Detail = "Repairs or damage, entered on the right",
                Amount = "₱0.00"
            }
        }
    };

    public static readonly UtilitiesViewModel Utilities = new UtilitiesViewModel
    {
        BillUtility = "Electricity",
        Provider = "Meralco",
        AccountNumber = "3001 2345 67",
        BillNumber = "MR-2612-884421",
        BillPeriod = "Nov 12 – Dec 11, 2026",
        BillTotal = "3,862.40",
        DueDate = "2026-12-22",
        AttachedFile = "Meralco-Dec-2026.pdf",
        AttachedSize = "214 KB",
        UsedUnit = "kWh",
        TotalUsed = "448",
        TotalShare = "₱3,862.40",
        Readings = new List<ReadingRow>
        {
            new ReadingRow
            {
                RoomId = 1,
                Room = "Room 1",
                Tenant = "Maria Santos",
                Previous = "1,204",
                Current = "1262",
                Used = "58",
                Share = "₱500.04"
            },
            new ReadingRow
            {
                RoomId = 2,
                Room = "Room 2",
                Tenant = "Jose Reyes",
                Previous = "980",
                Current = "1051",
                Used = "71",
                Share = "₱612.12"
            },
            new ReadingRow
            {
                RoomId = 3,
                Room = "Room 3",
                Tenant = "Ana Dela Cruz",
                Previous = "1,530",
                Current = "1598",
                Used = "68",
                Share = "₱586.26"
            },
            new ReadingRow
            {
                RoomId = 4,
                Room = "Room 4",
                Tenant = "Carlo Mendoza",
                Previous = "1,102",
                Current = "1171",
                Used = "69",
                Share = "₱594.88"
            },
            new ReadingRow
            {
                RoomId = 6,
                Room = "Room 6",
                Tenant = "Liza Ramos",
                Previous = "760",
                Current = "812",
                Used = "52",
                Share = "₱448.31"
            },
            new ReadingRow
            {
                RoomId = 7,
                Room = "Room 7",
                Tenant = "Paolo Garcia",
                Previous = "1,340",
                Current = "1391",
                Used = "51",
                Share = "₱439.69"
            },
            new ReadingRow
            {
                RoomId = 8,
                Room = "Room 8",
                Tenant = "Grace Villanueva",
                Previous = "905",
                Current = "984",
                Used = "79",
                Share = "₱681.10"
            }
        },
        Recent = new List<BillRow>
        {
            new BillRow
            {
                Utility = "Electricity · Nov 2026",
                Provider = "Meralco",
                Period = "Oct 12 – Nov 11",
                Total = "₱3,540.10",
                Status = "b-paid",
                StatusText = "Split confirmed",
                FileName = "Meralco-Nov-2026.pdf"
            },
            new BillRow
            {
                Utility = "Water · Nov 2026",
                Provider = "Maynilad",
                Period = "Oct 15 – Nov 14",
                Total = "₱1,850.00",
                Status = "b-paid",
                StatusText = "Split confirmed",
                FileName = "Maynilad-Nov-2026.pdf"
            },
            new BillRow
            {
                Utility = "Electricity · Oct 2026",
                Provider = "Meralco",
                Period = "Sep 12 – Oct 11",
                Total = "₱3,712.55",
                Status = "b-paid",
                StatusText = "Split confirmed",
                FileName = "Meralco-Oct-2026.pdf"
            },
            new BillRow
            {
                Utility = "Water · Oct 2026",
                Provider = "Maynilad",
                Period = "Sep 15 – Oct 14",
                Total = "₱1,790.00",
                Status = "b-paid",
                StatusText = "Split confirmed",
                FileName = "Maynilad-Oct-2026.pdf"
            }
        }
    };

    public static readonly StatementsViewModel Statements = new StatementsViewModel
    {
        Tenants = new List<TenantOption>
        {
            new TenantOption
            {
                Value = "1",
                Text = "Room 1 · Maria Santos"
            },
            new TenantOption
            {
                Value = "2",
                Text = "Room 2 · Jose Reyes"
            },
            new TenantOption
            {
                Value = "3",
                Text = "Room 3 · Ana Dela Cruz"
            },
            new TenantOption
            {
                Value = "4",
                Text = "Room 4 · Carlo Mendoza"
            },
            new TenantOption
            {
                Value = "6",
                Text = "Room 6 · Liza Ramos"
            },
            new TenantOption
            {
                Value = "7",
                Text = "Room 7 · Paolo Garcia"
            },
            new TenantOption
            {
                Value = "8",
                Text = "Room 8 · Grace Villanueva"
            }
        },
        DefaultPeriod = "December 2026",
        History = new List<StatementRow>
        {
            new StatementRow
            {
                Id = 1,
                Room = "Room 1",
                Tenant = "Maria Santos",
                Period = "December 2026",
                Total = "₱5,730.54",
                Generated = "Dec 15, 2026"
            },
            new StatementRow
            {
                Id = 2,
                Room = "Room 1",
                Tenant = "Maria Santos",
                Period = "November 2026",
                Total = "₱5,240.60",
                Generated = "Nov 14, 2026"
            },
            new StatementRow
            {
                Id = 3,
                Room = "Room 1",
                Tenant = "Maria Santos",
                Period = "October 2026",
                Total = "₱5,190.30",
                Generated = "Oct 14, 2026"
            },
            new StatementRow
            {
                Id = 4,
                Room = "Room 2",
                Tenant = "Jose Reyes",
                Period = "December 2026",
                Total = "₱5,120.45",
                Generated = "Dec 15, 2026"
            }
        },
        Selected = new StatementDetail
        {
            Number = "UL-2612-R01",
            Property = "Sampaguita Boarding House",
            Address = "123 Mabini Street, Barangay San Roque, Quezon City",
            Room = "Room 1",
            Tenant = "Maria Santos",
            Period = "December 2026",
            DueDate = "Dec 22, 2026",
            Issued = "Dec 15, 2026",
            PreviousBalance = "₱730.50",
            PaymentsReceived = "₱0.00",
            TotalDue = "₱5,730.54",
            Items = new List<StatementItem>
            {
                new StatementItem
                {
                    Item = "Monthly rent",
                    Detail = "December 2026",
                    Amount = "₱4,500.00"
                },
                new StatementItem
                {
                    Item = "Electricity",
                    Detail = "58 kWh of 448 kWh total · ₱3,862.40 bill",
                    Amount = "₱500.04"
                }
            },
            Refs = new List<ProviderRef>
            {
                new ProviderRef
                {
                    Utility = "Electricity",
                    Provider = "Meralco",
                    Account = "3001 2345 67",
                    BillNo = "MR-2612-884421",
                    Period = "Nov 12 – Dec 11, 2026",
                    BillTotal = "₱3,862.40"
                }
            }
        }
    };

}