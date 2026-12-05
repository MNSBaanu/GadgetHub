using System.ComponentModel.DataAnnotations;

namespace GadgetHubAPI.DTO
{
    public class DistributorOfferDTO
    {
        public string Distributor { get; set; } = string.Empty;
        public bool Stocked { get; set; }
        public bool Reachable { get; set; } = true;
        public decimal Price { get; set; }
        public int Stock { get; set; }
    }

    public class AdminProductDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string? Specifications { get; set; }
        public string? PinnedDistributor { get; set; }
        public bool IsHidden { get; set; }
        public List<DistributorOfferDTO> Offers { get; set; } = new();
    }

    public class ProductSelectionRequest
    {
        public string? PinnedDistributor { get; set; }
        public bool IsHidden { get; set; }
    }

    public class AdminProductWriteDTO
    {
        [Required]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [MaxLength(1000)]
        public string Description { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string Category { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string? Specifications { get; set; }

        public List<DistributorOfferDTO> Offers { get; set; } = new();
    }

    public class DistributorSyncResultDTO
    {
        public string Distributor { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
