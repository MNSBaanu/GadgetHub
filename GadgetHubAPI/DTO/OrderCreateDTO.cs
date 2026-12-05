using System.ComponentModel.DataAnnotations;

namespace GadgetHubAPI.DTO
{
    public class OrderCreateDTO
    {
        [Required]
        public int CustomerId { get; set; }
        
        [Required]
        public List<OrderItemDTO> OrderItems { get; set; } = new List<OrderItemDTO>();
        
        public string? Notes { get; set; }

        [MaxLength(500)]
        public string? ShippingAddress { get; set; }

        [MaxLength(30)]
        public string? ShippingPhone { get; set; }
    }
    
    
}
