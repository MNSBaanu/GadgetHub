using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GadgetHubAPI.Model
{
    public class CustomerCart
    {
        [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int CustomerId { get; set; }

        [Required]
        public string ItemsJson { get; set; } = "[]";

        public DateTime UpdatedAt { get; set; }
    }
}
