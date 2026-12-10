using System.Globalization;
using System.Net;
using HMS.Modules.Notification_Objects.DTOs;
using Microsoft.Extensions.Options;

namespace HMS.Services.Notifications
{
    // Event names (stored on each notification)
    public static class NotificationEvents
    {
        public const string BookingConfirmed = "BookingConfirmed";
        public const string BookingCancelled = "BookingCancelled";
        public const string CheckedOut = "CheckedOut";
        public const string PaymentReceived = "PaymentReceived";
        public const string RefundIssued = "RefundIssued";
        public const string RoomNeedsCleaning = "RoomNeedsCleaning";
        public const string SupplierPaymentDue = "SupplierPaymentDue";
        public const string Test = "Test";
    }

    // The wording of every notification, in one place
    public class NotificationTemplates
    {
        private static readonly CultureInfo India = CultureInfo.GetCultureInfo("en-IN");
        private readonly string _hotel;

        public NotificationTemplates(IOptions<InvoiceSettings> hotel)
        {
            _hotel = string.IsNullOrWhiteSpace(hotel.Value.HotelName) ? "our hotel" : hotel.Value.HotelName;
        }

        private static string Rs(decimal v) => "Rs " + v.ToString("N2", India);
        private static string D(DateOnly d) => d.ToString("ddd, dd MMM yyyy", India);
        private static string E(string s) => WebUtility.HtmlEncode(s);

        private string Html(string greeting, IEnumerable<string> lines) =>
            $"<div style=\"font-family:Arial,sans-serif;font-size:14px;color:#222\"><p>{E(greeting)}</p>" +
            string.Concat(lines.Select(l => $"<p>{E(l)}</p>")) +
            $"<p style=\"color:#777;font-size:12px\">{E(_hotel)}</p></div>";

        private NotificationMessage Guest(string subject, string name, string sms, params string[] lines) =>
            new(subject, $"Dear {name},\n\n{string.Join("\n", lines)}\n\n{_hotel}", Html($"Dear {name},", lines), sms);

        public NotificationMessage BookingConfirmed(string name, int bookingId, string room, DateOnly checkIn, DateOnly checkOut, int nights, decimal total) =>
            Guest($"Booking #{bookingId} confirmed - {_hotel}", name,
                $"{_hotel}: booking #{bookingId} confirmed, room {room}, {checkIn:dd-MMM} to {checkOut:dd-MMM}, {Rs(total)}.",
                $"Your booking #{bookingId} is confirmed.",
                $"Room {room}: {D(checkIn)} to {D(checkOut)} ({nights} night(s)).",
                $"Total including GST: {Rs(total)}.",
                "We look forward to welcoming you.");

        public NotificationMessage BookingCancelled(string name, int bookingId, DateOnly checkIn, decimal refundDue) =>
            Guest($"Booking #{bookingId} cancelled - {_hotel}", name,
                $"{_hotel}: booking #{bookingId} for {checkIn:dd-MMM} is cancelled." + (refundDue > 0 ? $" Refund due {Rs(refundDue)}." : ""),
                $"Your booking #{bookingId} for {D(checkIn)} has been cancelled.",
                refundDue > 0 ? $"A refund of {Rs(refundDue)} is due to you and will be processed shortly." : "No payment was taken for this booking.");

        public NotificationMessage CheckedOut(string name, int bookingId, IReadOnlyList<string> invoiceNumbers, decimal totalBilled, decimal balance) =>
            Guest($"Thank you for staying with us - {_hotel}", name,
                $"{_hotel}: thank you for staying with us. Invoice(s) {string.Join(", ", invoiceNumbers)}.",
                $"Thank you for staying with us (booking #{bookingId}).",
                invoiceNumbers.Count > 0 ? $"Your tax invoice(s): {string.Join(", ", invoiceNumbers)}. You can view and print them in your account." : "Your invoice will follow shortly.",
                $"Total billed: {Rs(totalBilled)}." + (balance < 0 ? $" A refund of {Rs(-balance)} is due to you." : ""));

        public NotificationMessage PaymentReceived(string name, int bookingId, decimal amount, string method, decimal balance) =>
            Guest($"Payment received - booking #{bookingId}", name,
                $"{_hotel}: received {Rs(amount)} ({method}) for booking #{bookingId}." + (balance > 0 ? $" Balance {Rs(balance)}." : ""),
                $"We have received {Rs(amount)} by {method} for booking #{bookingId}.",
                balance > 0 ? $"Balance remaining: {Rs(balance)}." : "Your booking is fully paid.");

        public NotificationMessage RefundIssued(string name, int bookingId, decimal amount, string method) =>
            Guest($"Refund issued - booking #{bookingId}", name,
                $"{_hotel}: refund of {Rs(amount)} ({method}) issued for booking #{bookingId}.",
                $"A refund of {Rs(amount)} has been issued by {method} for booking #{bookingId}.",
                "Depending on your bank it may take a few days to appear.");

        // ---------- Staff ----------

        public NotificationMessage RoomNeedsCleaning(string room, int bookingId) =>
            new($"Room {room} needs cleaning",
                $"Room {room} was checked out (booking #{bookingId}) and is marked not ready. Clean it and set IsReady when done.");

        public NotificationMessage SupplierPaymentDue(string supplier, string billNumber, DateOnly deadline, decimal amount) =>
            new($"Pay {supplier} by {deadline:dd-MMM-yyyy} to keep ITC",
                $"Bill {billNumber} from {supplier} ({Rs(amount)}) is unpaid. If it isn't paid by {D(deadline)} (180 days), " +
                "its input tax credit must be reversed until it's paid.");

        public NotificationMessage Test() =>
            new($"Test email from {_hotel}", "If you can read this, email notifications are working.",
                Html("Hello,", new[] { "If you can read this, email notifications are working." }));
    }
}
