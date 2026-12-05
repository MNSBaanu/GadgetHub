using System.ComponentModel.DataAnnotations;

namespace GadgetHubAPI.Model
{
    public class AppSetting
    {
        [Key, MaxLength(100)]
        public string Key { get; set; } = string.Empty;

        [Required, MaxLength(500)]
        public string Value { get; set; } = string.Empty;
    }
}
