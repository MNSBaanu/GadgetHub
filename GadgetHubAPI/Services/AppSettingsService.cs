using GadgetHubAPI.Data;
using GadgetHubAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace GadgetHubAPI.Services
{
    public class AppSettingsService
    {
        public const string ManualSelectionKey = "ManualDistributorSelection";

        private readonly GadgetHubDBContext _context;

        public AppSettingsService(GadgetHubDBContext context) => _context = context;

        public async Task<bool> GetBoolAsync(string key)
        {
            var setting = await _context.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key);
            return setting != null && bool.TryParse(setting.Value, out var value) && value;
        }

        public async Task SetBoolAsync(string key, bool value)
        {
            var setting = await _context.AppSettings.FindAsync(key);
            if (setting == null)
            {
                _context.AppSettings.Add(new AppSetting { Key = key, Value = value.ToString() });
            }
            else
            {
                setting.Value = value.ToString();
            }
            await _context.SaveChangesAsync();
        }
    }
}
