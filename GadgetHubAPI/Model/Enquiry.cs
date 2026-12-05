using System.ComponentModel.DataAnnotations;

namespace GadgetHubAPI.Model
{
    public class Enquiry
    {
        public int Id { get; set; }

        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        public string Email { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        public string Subject { get; set; } = string.Empty;

        [Required, MaxLength(2000)]
        public string Message { get; set; } = string.Empty;

        [Required, MaxLength(30)]
        public string Status { get; set; } = "New";

        [MaxLength(2000)]
        public string? AdminReply { get; set; }

        public int? CustomerId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? RepliedAt { get; set; }
    }
}
