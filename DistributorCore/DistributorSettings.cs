namespace DistributorCore
{
    public class DistributorSettings
    {
        public string Name { get; set; } = string.Empty;
        public int OrderDeliveryDays { get; set; }
        public int QuotationValidityHours { get; set; }
        public string QuotationNote { get; set; } = string.Empty;

        // Ordered from the largest minimum quantity down; the first match applies.
        public List<(int MinQuantity, decimal PriceMultiplier)> Discounts { get; set; } = new();

        // Ordered from the smallest maximum quantity up; the first match applies, otherwise DefaultDeliveryDays.
        public List<(int MaxQuantity, int Days)> DeliveryTiers { get; set; } = new();
        public int DefaultDeliveryDays { get; set; }

        public decimal ApplyDiscount(decimal price, int quantity)
        {
            foreach (var (minQuantity, multiplier) in Discounts)
            {
                if (quantity >= minQuantity)
                    return price * multiplier;
            }
            return price;
        }

        public int CalculateDeliveryDays(int quantity)
        {
            foreach (var (maxQuantity, days) in DeliveryTiers)
            {
                if (quantity <= maxQuantity)
                    return days;
            }
            return DefaultDeliveryDays;
        }
    }
}
