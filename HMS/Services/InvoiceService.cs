using HMS.Models.AccomodationModule;
using HMS.Modules.Transaction_Objects;
using HMS.Modules.Transaction_Objects.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HMS.Services
{
    public class InvoiceService : IInvoiceService
    {
        private readonly IDbContextService _db;
        private readonly InvoiceSettings _hotel;
        private readonly GstSettings _gst;
        private readonly TimeProvider _time;
        private readonly ILoggerService<InvoiceService> _logger;
        private readonly ChargeSettings _charges;

        public InvoiceService(IDbContextService db, IOptions<InvoiceSettings> hotel, IOptions<GstSettings> gst,
                              IOptions<ChargeSettings> charges, TimeProvider time, ILoggerService<InvoiceService> logger)
        {
            _db = db;
            _hotel = hotel.Value;
            _gst = gst.Value;
            _charges = charges.Value;
            _time = time;
            _logger = logger;
        }

        public bool IsConfigured => ConfigProblem() is null;

        // ---------- Issue ----------

        public async Task<InvoiceResponseDto?> GenerateAsync(int bookingId, CancellationToken ct = default)
        {
            var existing = await _db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.BookingId == bookingId && i.Kind == InvoiceKind.Room, ct);
            if (existing is not null) return existing.ToResponse();

            var booking = await _db.Bookings.Include(b => b.Customer).Include(b => b.Room)
                .FirstOrDefaultAsync(b => b.Id == bookingId, ct);
            if (booking is null) return null;

            if (booking.Status != BookingStatus.CheckedOut)
                throw new InvalidOperationException("An invoice is issued after check-out. Use the bill (GET api/bookings/{id}/payments) until then.");
            if (ConfigProblem() is string problem)
                throw new InvalidOperationException(problem);

            // Join the caller's transaction (check-out) or start our own
            var ownTx = _db.Database.CurrentTransaction is null ? await _db.Database.BeginTransactionAsync(ct) : null;
            try
            {
                var invoice = await NewInvoiceAsync(PartyOf(booking), InvoiceKind.Room, _hotel.NumberPrefix, ct);
                var c = booking.Customer;

                invoice.Description = $"Room {booking.Room.RoomNumber} ({booking.Room.Category}) stay {booking.CheckIn:dd-MMM-yyyy} to {booking.CheckOut:dd-MMM-yyyy}"
                                      + (invoice.IsB2B && !string.IsNullOrEmpty(c.CompanyName) ? $", guest {c.Name}" : "");
                invoice.SacCode = booking.Room.Category == RoomCategory.Bedroom ? _hotel.SacBedroom : _hotel.SacOther;
                invoice.Nights = booking.Nights;
                invoice.RatePerNight = booking.RatePerNight;
                invoice.Subtotal = booking.Subtotal;
                invoice.DiscountAmount = booking.DiscountAmount;
                invoice.DiscountReason = booking.DiscountReason;
                invoice.TaxableAmount = booking.TaxableAmount;
                invoice.GstRatePercent = booking.GstRatePercent;
                invoice.CgstAmount = booking.CgstAmount;
                invoice.SgstAmount = booking.SgstAmount;
                invoice.TotalAmount = booking.TotalAmount;
                invoice.AmountPaid = booking.AmountPaid;

                _db.Invoices.Add(invoice);
                await _db.SaveChangesAsync(ct);
                if (ownTx is not null) await ownTx.CommitAsync(ct);

                _logger.LogInformation($"Invoice {invoice.InvoiceNumber} issued for booking {bookingId}: total {invoice.TotalAmount:0.00}");
                return invoice.ToResponse();
            }
            finally
            {
                if (ownTx is not null) await ownTx.DisposeAsync();
            }
        }

        public async Task<List<InvoiceResponseDto>?> GenerateChargeInvoicesAsync(int bookingId, CancellationToken ct = default)
        {
            var booking = await _db.Bookings.Include(b => b.Customer).FirstOrDefaultAsync(b => b.Id == bookingId, ct);
            if (booking is null) return null;

            if (booking.Status is not (BookingStatus.CheckedIn or BookingStatus.CheckedOut))
                throw new InvalidOperationException($"Charges are invoiced for checked-in or checked-out stays (booking is {booking.Status}).");
            if (ConfigProblem() is string problem)
                throw new InvalidOperationException(problem);

            var ownTx = _db.Database.CurrentTransaction is null ? await _db.Database.BeginTransactionAsync(ct) : null;
            try
            {
                // Same lock as posting/removing charges, so nothing changes while it's being billed
                await _db.Bookings.FromSqlInterpolated($"SELECT * FROM Bookings WITH (UPDLOCK, ROWLOCK) WHERE Id = {bookingId}").FirstAsync(ct);

                var pending = await _db.Charges.Where(c => c.BookingId == bookingId && c.InvoiceId == null)
                                               .OrderBy(c => c.ChargeDate).ThenBy(c => c.Id).ToListAsync(ct);

                // One invoice per charge type (and rate/SAC, in case the settings changed during the stay)
                var issued = new List<InvoiceModel>();
                foreach (var group in pending.GroupBy(c => new { c.TypeCode, c.SacCode, c.GstRatePercent }))
                    issued.Add(await IssueChargeInvoiceAsync(PartyOf(booking), group.ToList(), $"booking {bookingId}", ct));

                if (ownTx is not null) await ownTx.CommitAsync(ct);

                var result = new List<InvoiceResponseDto>();
                foreach (var invoice in issued)
                    result.Add((await WithNotesAndLinesAsync(invoice, ct))!);
                return result;
            }
            finally
            {
                if (ownTx is not null) await ownTx.DisposeAsync();
            }
        }

        // Restaurant bill paid on the spot by a walk-in (no booking): one Charges invoice for the given lines.
        // The lines must be saved already; runs inside the caller's transaction.
        public async Task<InvoiceResponseDto> IssueWalkInChargeInvoiceAsync(InvoiceParty party, List<ChargeModel> lines, string context, CancellationToken ct = default)
        {
            if (ConfigProblem() is string problem)
                throw new InvalidOperationException(problem);
            if (lines.Count == 0 || lines.Select(l => (l.TypeCode, l.SacCode, l.GstRatePercent)).Distinct().Count() != 1)
                throw new ArgumentException("A walk-in invoice needs one or more lines of the same charge type and rate.");

            var invoice = await IssueChargeInvoiceAsync(party, lines, context, ct);
            return (await WithNotesAndLinesAsync(invoice, ct))!;
        }

        // One Charges invoice (single charge type, SAC and rate) for the given lines
        private async Task<InvoiceModel> IssueChargeInvoiceAsync(InvoiceParty party, List<ChargeModel> lines, string context, CancellationToken ct)
        {
            var first = lines[0];
            var prefix = _charges.Find(first.TypeCode)?.InvoicePrefix;
            if (string.IsNullOrWhiteSpace(prefix))
                prefix = first.TypeCode.Length > 3 ? first.TypeCode[..3].ToUpperInvariant() : first.TypeCode.ToUpperInvariant();

            var invoice = await NewInvoiceAsync(party, InvoiceKind.Charges, prefix, ct);
            invoice.ChargeTypeCode = first.TypeCode;
            invoice.Description = $"{first.TypeName}: {lines.Count} item(s), {lines.Min(l => l.ChargeDate):dd-MMM-yyyy} to {lines.Max(l => l.ChargeDate):dd-MMM-yyyy}";
            invoice.SacCode = first.SacCode;
            invoice.Subtotal = lines.Sum(l => l.TaxableAmount);
            invoice.TaxableAmount = invoice.Subtotal;
            invoice.GstRatePercent = first.GstRatePercent;
            invoice.CgstAmount = lines.Sum(l => l.CgstAmount);
            invoice.SgstAmount = lines.Sum(l => l.SgstAmount);
            invoice.TotalAmount = lines.Sum(l => l.TotalAmount);

            _db.Invoices.Add(invoice);
            await _db.SaveChangesAsync(ct);         // get the invoice id
            foreach (var line in lines) line.InvoiceId = invoice.Id;
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation($"Invoice {invoice.InvoiceNumber} issued for {lines.Count} {first.TypeCode} charge(s) on {context}: total {invoice.TotalAmount:0.00}");
            return invoice;
        }

        private static InvoiceParty PartyOf(BookingModel b) =>
            new(b.Id, b.Customer.Id, b.Customer.Name, b.Customer.CompanyName, b.Customer.Address, b.Customer.PhoneNumber, b.Customer.Gstin);

        // Number, date and the frozen supplier/recipient details shared by every invoice
        private async Task<InvoiceModel> NewInvoiceAsync(InvoiceParty party, InvoiceKind kind, string series, CancellationToken ct)
        {
            var date = Today;
            var fy = FinancialYear(date);
            var sequence = await NextSequenceAsync(series, fy, ct);
            var number = $"{series}/{fy[2..4]}-{fy[5..]}/{sequence:D5}";  // INV/26-27/00001
            if (number.Length > 16)
                throw new InvalidOperationException($"Invoice number '{number}' is longer than GST's 16 characters. Shorten the prefix '{series}'.");

            var isB2B = !string.IsNullOrEmpty(party.Gstin);

            return new InvoiceModel
            {
                Kind = kind,
                Series = series,
                InvoiceNumber = number,
                FinancialYear = fy,
                Sequence = sequence,
                InvoiceDate = date,
                BookingId = party.BookingId,

                HotelName = _hotel.HotelName.Trim(),
                HotelAddress = _hotel.Address,
                HotelGstin = _gst.Gstin!.Trim(),
                HotelStateName = _hotel.StateName.Trim(),
                HotelStateCode = _hotel.StateCode.Trim(),

                CustomerId = party.CustomerId,
                BillToName = isB2B && !string.IsNullOrEmpty(party.CompanyName) ? party.CompanyName : party.Name,
                BillToAddress = party.Address,
                BillToPhone = party.Phone,
                BillToGstin = isB2B ? party.Gstin : null,
                PlaceOfSupply = $"{_hotel.StateName.Trim()} ({_hotel.StateCode.Trim()})"
            };
        }

        // Next number in this series and financial year. UPDLOCK + HOLDLOCK keep the range locked until the
        // transaction ends, so two check-outs at the same moment can't get the same number,
        // and a rolled-back transaction leaves no gap.
        private async Task<int> NextSequenceAsync(string series, string fy, CancellationToken ct)
        {
            var rows = await _db.Database
                .SqlQuery<int>($"SELECT ISNULL(MAX(Sequence), 0) + 1 AS [Value] FROM Invoices WITH (UPDLOCK, HOLDLOCK) WHERE Series = {series} AND FinancialYear = {fy}")
                .ToListAsync(ct);
            return rows[0];
        }

        // ---------- Read ----------

        public async Task<InvoiceResponseDto?> GetByIdAsync(int id, int? customerId = null, CancellationToken ct = default) =>
            await WithNotesAndLinesAsync(await _db.Invoices.AsNoTracking()
                .FirstOrDefaultAsync(i => i.Id == id && (customerId == null || i.CustomerId == customerId), ct), ct);

        // The ROOM invoice of a booking
        public async Task<InvoiceResponseDto?> GetByBookingAsync(int bookingId, int? customerId = null, CancellationToken ct = default) =>
            await WithNotesAndLinesAsync(await _db.Invoices.AsNoTracking()
                .FirstOrDefaultAsync(i => i.BookingId == bookingId && i.Kind == InvoiceKind.Room && (customerId == null || i.CustomerId == customerId), ct), ct);

        // Every invoice of a booking: room + charges
        public async Task<List<InvoiceResponseDto>> GetAllForBookingAsync(int bookingId, int? customerId = null, CancellationToken ct = default)
        {
            var invoices = await _db.Invoices.AsNoTracking()
                .Where(i => i.BookingId == bookingId && (customerId == null || i.CustomerId == customerId))
                .OrderBy(i => i.Id).ToListAsync(ct);
            var result = new List<InvoiceResponseDto>();
            foreach (var invoice in invoices)
                result.Add((await WithNotesAndLinesAsync(invoice, ct))!);
            return result;
        }

        private async Task<InvoiceResponseDto?> WithNotesAndLinesAsync(InvoiceModel? invoice, CancellationToken ct)
        {
            if (invoice is null) return null;
            var dto = invoice.ToResponse();
            if (invoice.Kind == InvoiceKind.Charges)
                dto.Lines = (await _db.Charges.AsNoTracking().Where(c => c.InvoiceId == invoice.Id).OrderBy(c => c.ChargeDate).ThenBy(c => c.Id).ToListAsync(ct))
                            .Select(c => c.ToResponse()).ToList();
            dto.CreditNotes = (await _db.CreditNotes.AsNoTracking().Where(c => c.InvoiceId == invoice.Id).OrderBy(c => c.Id).ToListAsync(ct))
                              .Select(c => c.ToSummary()).ToList();
            dto.DebitNotes = (await _db.DebitNotes.AsNoTracking().Where(d => d.InvoiceId == invoice.Id).OrderBy(d => d.Id).ToListAsync(ct))
                             .Select(d => d.ToSummary()).ToList();
            return dto;
        }

        public async Task<InvoiceReportDto> GetReportAsync(InvoiceQuery q, CancellationToken ct = default)
        {
            var query = _db.Invoices.AsNoTracking().AsQueryable();
            if (q.From is not null) query = query.Where(i => i.InvoiceDate >= q.From);
            if (q.To is not null) query = query.Where(i => i.InvoiceDate <= q.To);
            if (q.B2B is true) query = query.Where(i => i.BillToGstin != null);
            if (q.B2B is false) query = query.Where(i => i.BillToGstin == null);

            var list = await query.OrderBy(i => i.InvoiceDate).ThenBy(i => i.Series).ThenBy(i => i.Sequence).ToListAsync(ct);

            // Credit notes are reported in the period they're dated, not the invoice's period
            var notesQuery = _db.CreditNotes.AsNoTracking().Include(c => c.Invoice).Include(c => c.CreatedBy).AsQueryable();
            if (q.From is not null) notesQuery = notesQuery.Where(c => c.CreditNoteDate >= q.From);
            if (q.To is not null) notesQuery = notesQuery.Where(c => c.CreditNoteDate <= q.To);
            if (q.B2B is true) notesQuery = notesQuery.Where(c => c.Invoice.BillToGstin != null);
            if (q.B2B is false) notesQuery = notesQuery.Where(c => c.Invoice.BillToGstin == null);
            var notes = await notesQuery.OrderBy(c => c.FinancialYear).ThenBy(c => c.Sequence).ToListAsync(ct);

            var debitQuery = _db.DebitNotes.AsNoTracking().Include(d => d.Invoice).Include(d => d.CreatedBy).AsQueryable();
            if (q.From is not null) debitQuery = debitQuery.Where(d => d.DebitNoteDate >= q.From);
            if (q.To is not null) debitQuery = debitQuery.Where(d => d.DebitNoteDate <= q.To);
            if (q.B2B is true) debitQuery = debitQuery.Where(d => d.Invoice.BillToGstin != null);
            if (q.B2B is false) debitQuery = debitQuery.Where(d => d.Invoice.BillToGstin == null);
            var debits = await debitQuery.OrderBy(d => d.FinancialYear).ThenBy(d => d.Sequence).ToListAsync(ct);

            static InvoiceTotalsDto Totals(IEnumerable<InvoiceModel> xs) => new()
            {
                Count = xs.Count(),
                TaxableAmount = xs.Sum(x => x.TaxableAmount),
                GstAmount = xs.Sum(x => x.CgstAmount + x.SgstAmount)
            };

            return new InvoiceReportDto
            {
                Count = list.Count,
                TaxableAmount = list.Sum(i => i.TaxableAmount),
                CgstAmount = list.Sum(i => i.CgstAmount),
                SgstAmount = list.Sum(i => i.SgstAmount),
                TotalAmount = list.Sum(i => i.TotalAmount),
                CreditNotes = new CreditNoteTotalsDto
                {
                    Count = notes.Count,
                    TaxableAmount = notes.Sum(c => c.TaxableAmount),
                    CgstAmount = notes.Sum(c => c.CgstAmount),
                    SgstAmount = notes.Sum(c => c.SgstAmount),
                    TotalAmount = notes.Sum(c => c.TotalAmount),
                    Notes = notes.Select(c => c.ToResponse()).ToList()
                },
                DebitNotes = new DebitNoteTotalsDto
                {
                    Count = debits.Count,
                    TaxableAmount = debits.Sum(d => d.TaxableAmount),
                    CgstAmount = debits.Sum(d => d.CgstAmount),
                    SgstAmount = debits.Sum(d => d.SgstAmount),
                    TotalAmount = debits.Sum(d => d.TotalAmount),
                    Notes = debits.Select(d => d.ToResponse()).ToList()
                },
                B2B = Totals(list.Where(i => i.IsB2B)),
                B2C = Totals(list.Where(i => !i.IsB2B)),
                ByRate = list.GroupBy(i => new { i.GstRatePercent, i.SacCode })
                             .OrderBy(g => g.Key.GstRatePercent).ThenBy(g => g.Key.SacCode)
                             .Select(g => new InvoiceTotalsByRateDto
                             {
                                 GstRatePercent = g.Key.GstRatePercent,
                                 SacCode = g.Key.SacCode,
                                 TaxableAmount = g.Sum(i => i.TaxableAmount),
                                 CgstAmount = g.Sum(i => i.CgstAmount),
                                 SgstAmount = g.Sum(i => i.SgstAmount)
                             }).ToList(),
                Invoices = list.Select(i => i.ToResponse()).ToList()
            };
        }

        // ---------- Helpers ----------

        private DateOnly Today => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

        // Indian financial year runs April to March: 15-Dec-2026 -> "2026-27", 10-Feb-2027 -> "2026-27"
        public static string FinancialYear(DateOnly d)
        {
            var start = d.Month >= 4 ? d.Year : d.Year - 1;
            return $"{start}-{(start + 1) % 100:D2}";
        }

        private string? ConfigProblem()
        {
            if (string.IsNullOrWhiteSpace(_hotel.HotelName)) return "Set Invoice:HotelName in appsettings before issuing invoices.";
            if (string.IsNullOrWhiteSpace(_hotel.StateName)) return "Set Invoice:StateName in appsettings before issuing invoices.";
            if (string.IsNullOrWhiteSpace(_gst.Gstin)) return "Set Gst:Gstin in appsettings before issuing invoices.";
            if (_hotel.StateCode.Trim().Length != 2 || !_gst.Gstin.Trim().StartsWith(_hotel.StateCode.Trim()))
                return "Invoice:StateCode must be the 2-digit state code that starts your GSTIN.";
            return null;
        }
    }
}
