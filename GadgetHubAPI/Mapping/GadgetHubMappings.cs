using GadgetHubAPI.DTO;
using GadgetHubAPI.Model;

namespace GadgetHubAPI.Mapping
{
    // Plain mapping methods (these replaced AutoMapper). Fields an incoming DTO does not carry keep the
    // entity's defaults: Id, Status "Pending", dates.
    public static class GadgetHubMappings
    {
        public static CustomerReadDTO ToReadDto(this Customer customer) => new()
        {
            Id = customer.Id,
            FirstName = customer.FirstName,
            LastName = customer.LastName,
            Email = customer.Email,
            Phone = customer.Phone,
            Address = customer.Address,
            City = customer.City,
            Country = customer.Country,
            CreatedDate = customer.CreatedDate,
            IsActive = customer.IsActive
        };

        public static Customer ToEntity(this CustomerWriteDTO dto) => new()
        {
            FirstName = dto.FirstName,
            LastName = dto.LastName,
            Email = dto.Email,
            Phone = dto.Phone,
            Address = dto.Address,
            City = dto.City,
            Country = dto.Country
        };

        // Prices start at zero; the order controller and quotations fill them in.
        public static Order ToEntity(this OrderCreateDTO dto) => new()
        {
            CustomerId = dto.CustomerId,
            Notes = dto.Notes,
            ShippingAddress = dto.ShippingAddress,
            ShippingPhone = dto.ShippingPhone,
            OrderItems = (dto.OrderItems ?? new()).Select(item => new OrderItem
            {
                ProductId = item.ProductId,
                Quantity = item.Quantity,
                UnitPrice = 0.0m,
                TotalPrice = 0.0m
            }).ToList()
        };

        public static OrderReadDTO ToReadDto(this Order order)
        {
            var customer = order.Customer;
            return new OrderReadDTO
            {
                Id = order.Id,
                CustomerId = order.CustomerId,
                CustomerName = customer != null ? $"{customer.FirstName} {customer.LastName}" : string.Empty,
                CustomerEmail = customer?.Email ?? string.Empty,
                OrderNumber = order.OrderNumber,
                TotalAmount = order.TotalAmount,
                Status = order.Status,
                OrderDate = order.OrderDate,
                ShippedDate = order.ShippedDate,
                DeliveredDate = order.DeliveredDate,
                Notes = order.Notes,
                // The address and phone given at checkout, falling back to the customer's profile.
                ShippingAddress = order.ShippingAddress ?? (customer != null
                    ? string.Join(", ", new[] { customer.Address, customer.City, customer.Country }.Where(p => !string.IsNullOrWhiteSpace(p)))
                    : null),
                ShippingPhone = order.ShippingPhone ?? customer?.Phone,
                OrderItems = (order.OrderItems ?? new()).Select(item => new OrderItemReadDTO
                {
                    Id = item.Id,
                    ProductId = item.ProductId,
                    ProductName = item.Product?.Name ?? string.Empty,
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice,
                    TotalPrice = item.TotalPrice
                }).ToList()
            };
        }

        public static QuotationComparisonDTO ToDto(this QuotationComparison comparison) => new()
        {
            Id = comparison.Id,
            OrderId = comparison.OrderId,
            ProductId = comparison.ProductId,
            ProductName = comparison.Product?.Name ?? string.Empty,
            DistributorName = comparison.DistributorName,
            UnitPrice = comparison.UnitPrice,
            AvailableStock = comparison.AvailableStock,
            EstimatedDeliveryDays = comparison.EstimatedDeliveryDays,
            TotalPrice = comparison.TotalPrice,
            Status = comparison.Status,
            CreatedDate = comparison.CreatedDate,
            Notes = comparison.Notes
        };
    }
}
