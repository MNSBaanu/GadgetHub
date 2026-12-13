using System.Globalization;
using System.Text.RegularExpressions;
using GadgetHubAPI.Model;

namespace GadgetHubAPI.Services
{
    // Builds the public order-tracking response (anyone with the order number can see it, so no personal details).
    public static class PublicOrderTracking
    {
        public record DeliveryLine(
            string Distributor,
            string DistributorOrderId,
            string ProductName,
            int Quantity,
            decimal UnitPrice,
            decimal TotalPrice,
            string DeliveryDate,
            int DeliveryDays,
            string Status);

        public record Result(
            string OrderNumber,
            string OrderDate,
            string Status,
            decimal TotalAmount,
            string? EstimatedDeliveryDate,
            int? EstimatedDeliveryDays,
            List<string> ConfirmedDistributors,
            List<string> CancelledDistributors,
            List<DeliveryLine> DeliveryInfo,
            string Message);

        private static readonly Regex DeliveryPattern = new(@"Delivery: (\d{4}-\d{2}-\d{2})", RegexOptions.Compiled);
        private static readonly Regex DistributorOrderPattern = new(@"Order ID: (\d+)", RegexOptions.Compiled);

        public static Result Build(Order order, IReadOnlyCollection<QuotationComparison> quotations, DateTime utcNow)
        {
            var today = utcNow.Date;
            var confirmed = quotations.Where(q => q.Status == "Confirmed").ToList();
            var cancelled = quotations.Where(q => q.Status == "Cancelled").ToList();

            // Distributors write their order ID and delivery date into the quotation notes when they accept.
            var lines = new List<DeliveryLine>();
            foreach (var quotation in confirmed)
            {
                var notes = quotation.Notes ?? string.Empty;
                var deliveryMatch = DeliveryPattern.Match(notes);
                var orderIdMatch = DistributorOrderPattern.Match(notes);
                if (!deliveryMatch.Success || !orderIdMatch.Success ||
                    !DateTime.TryParseExact(deliveryMatch.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var deliveryDate))
                    continue;

                var orderItem = order.OrderItems?.FirstOrDefault(oi => oi.ProductId == quotation.ProductId);
                lines.Add(new DeliveryLine(
                    quotation.DistributorName,
                    orderIdMatch.Groups[1].Value,
                    quotation.Product?.Name ?? orderItem?.Product?.Name ?? "Unknown Product",
                    orderItem?.Quantity ?? 1,
                    quotation.UnitPrice,
                    quotation.TotalPrice,
                    deliveryMatch.Groups[1].Value,
                    Math.Max(0, (deliveryDate.Date - today).Days),
                    quotation.Status));
            }

            DateTime? estimate;
            string message;
            if (order.Status == "Delivered")
            {
                estimate = order.DeliveredDate?.Date;
                message = estimate.HasValue
                    ? $"Order {order.OrderNumber} was delivered on {estimate:yyyy-MM-dd}."
                    : $"Order {order.OrderNumber} has been delivered.";
            }
            else if (order.Status == "Cancelled")
            {
                estimate = null;
                message = $"Order {order.OrderNumber} was cancelled.";
            }
            else
            {
                // The latest distributor delivery date once confirmed; before that, the order's own estimate.
                estimate = lines.Count > 0
                    ? lines.Max(l => DateTime.ParseExact(l.DeliveryDate, "yyyy-MM-dd", CultureInfo.InvariantCulture))
                    : order.DeliveredDate?.Date;
                if (estimate < today) estimate = null;
                message = estimate.HasValue
                    ? $"Order {order.OrderNumber} is {order.Status.ToLowerInvariant()}. Estimated delivery: {estimate:yyyy-MM-dd} ({(estimate.Value - today).Days} days)."
                    : $"Order {order.OrderNumber} is {order.Status.ToLowerInvariant()}. The delivery date will be confirmed once distributors accept the order.";
            }

            return new Result(
                order.OrderNumber,
                order.OrderDate.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                order.Status,
                order.TotalAmount,
                estimate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                estimate.HasValue && order.Status != "Delivered" ? Math.Max(0, (estimate.Value - today).Days) : null,
                confirmed.Select(q => q.DistributorName).Distinct().ToList(),
                cancelled.Select(q => q.DistributorName).Distinct().ToList(),
                lines,
                message);
        }
    }
}
