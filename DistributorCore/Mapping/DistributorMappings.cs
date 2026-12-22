using DistributorCore.DTO;
using DistributorCore.Model;

namespace DistributorCore.Mapping
{
    // Plain mapping methods (these replaced AutoMapper). Fields an incoming DTO does not carry keep the
    // entity's defaults: Id, Status, dates.
    public static class DistributorMappings
    {
        public static ProductReadDTO ToReadDto(this Product product) => new()
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            Stock = product.Stock,
            Category = product.Category,
            CreatedDate = product.CreatedDate,
            UpdatedDate = product.UpdatedDate
        };

        public static Product ToEntity(this ProductWriteDTO dto) => new()
        {
            Name = dto.Name,
            Description = dto.Description,
            Price = dto.Price,
            Stock = dto.Stock,
            Category = dto.Category
        };

        public static QuotationResponseDTO ToResponseDto(this Quotation quotation) => new()
        {
            Id = quotation.Id,
            ProductId = quotation.ProductId,
            ProductName = quotation.Product?.Name ?? string.Empty,
            Quantity = quotation.Quantity,
            UnitPrice = quotation.UnitPrice,
            AvailableStock = quotation.AvailableStock,
            EstimatedDeliveryDays = quotation.EstimatedDeliveryDays,
            TotalPrice = quotation.TotalPrice,
            Status = quotation.Status,
            CreatedDate = quotation.CreatedDate,
            ExpiryDate = quotation.ExpiryDate,
            Notes = quotation.Notes
        };

        public static Order ToEntity(this OrderCreateDTO dto) => new()
        {
            OrderNumber = dto.OrderNumber,
            CustomerName = dto.CustomerName,
            CustomerEmail = dto.CustomerEmail,
            CustomerPhone = dto.CustomerPhone,
            ShippingAddress = dto.ShippingAddress,
            TotalAmount = dto.TotalAmount,
            Notes = dto.Notes,
            OrderItems = (dto.OrderItems ?? new()).Select(item => new OrderItem
            {
                ProductId = item.ProductId,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                TotalPrice = item.TotalPrice
            }).ToList()
        };

        public static OrderResponseDTO ToResponseDto(this Order order) => new()
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            CustomerName = order.CustomerName,
            CustomerEmail = order.CustomerEmail,
            CustomerPhone = order.CustomerPhone,
            ShippingAddress = order.ShippingAddress,
            TotalAmount = order.TotalAmount,
            Status = order.Status,
            OrderDate = order.OrderDate,
            ShippedDate = order.ShippedDate,
            DeliveredDate = order.DeliveredDate,
            Notes = order.Notes,
            OrderItems = (order.OrderItems ?? new()).Select(item => new OrderItemResponseDTO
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
}
