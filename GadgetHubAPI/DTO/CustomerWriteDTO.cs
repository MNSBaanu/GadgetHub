using System.ComponentModel.DataAnnotations;

namespace GadgetHubAPI.DTO
{
    public class CustomerWriteDTO
    {
        [Required]
        public string FirstName { get; set; } = string.Empty;
        
        [Required]
        public string LastName { get; set; } = string.Empty;
        
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;
        
        [Required]
        public string Phone { get; set; } = string.Empty;
        
        [Required]
        public string Address { get; set; } = string.Empty;
        
        [Required]
        public string City { get; set; } = string.Empty;
        
        [Required]
        public string Country { get; set; } = string.Empty;
    }

    public class CustomerUpdateDTO : CustomerWriteDTO
    {
        public bool IsActive { get; set; } = true;
    }

    public class CustomerStatusDTO
    {
        public bool IsActive { get; set; }
    }
}
