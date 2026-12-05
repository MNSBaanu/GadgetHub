using GadgetHubAPI.Data;
using GadgetHubAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace GadgetHubAPI.Services
{
    public class CatalogSelectionService
    {
        private readonly GadgetHubDBContext _context;

        public CatalogSelectionService(GadgetHubDBContext context) => _context = context;

        public async Task<Dictionary<int, ProductSelection>> GetAllAsync() =>
            await _context.ProductSelections.AsNoTracking().ToDictionaryAsync(s => s.ProductId);

        public async Task SetAsync(int productId, string? pinnedDistributor, bool isHidden)
        {
            var selection = await _context.ProductSelections.FindAsync(productId);
            if (selection == null)
            {
                selection = new ProductSelection { ProductId = productId };
                _context.ProductSelections.Add(selection);
            }
            selection.PinnedDistributor = string.IsNullOrWhiteSpace(pinnedDistributor) ? null : pinnedDistributor;
            selection.IsHidden = isHidden;
            selection.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }
    }
}
