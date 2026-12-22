using System.ComponentModel.DataAnnotations;

namespace GadgetHubAPI.Model
{
    // An extra admin added by the main admin. The main admin itself is configured in the web app, not stored here.
    public class AdminAccount
    {
        public int Id { get; set; }

        [Required, MaxLength(200)]
        public string Email { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required, MaxLength(500)]
        public string PasswordHash { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
    }

    public class AdminSession
    {
        [Key, MaxLength(100)]
        public string SessionId { get; set; } = string.Empty;

        public int AdminAccountId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }

        public AdminAccount? AdminAccount { get; set; }
    }
}
