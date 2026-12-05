using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GadgetHubAPI.Model
{
    public class ProductSelection
    {
        [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int ProductId { get; set; }

        [MaxLength(50)]
        public string? PinnedDistributor { get; set; }

        public bool IsHidden { get; set; }

        public DateTime UpdatedAt { get; set; }
    }
}
