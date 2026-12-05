using Microsoft.EntityFrameworkCore;
using GadgetHubAPI.Model;

namespace GadgetHubAPI.Data
{
    public class ProductRepo
    {
        private readonly GadgetHubDBContext _context;

        public ProductRepo(GadgetHubDBContext context)
        {
            _context = context;
        }

        public List<Product> GetProducts(int? page = null, int? pageSize = null)
        {
            IQueryable<Product> query = _context.Products.AsNoTracking().OrderBy(p => p.Id);
            if (page.HasValue && pageSize.HasValue)
                query = query.Skip((Math.Max(page.Value, 1) - 1) * pageSize.Value).Take(pageSize.Value);
            return query.ToList();
        }

        public Product? GetProductById(int id)
        {
            return _context.Products.FirstOrDefault(p => p.Id == id);
        }

        public bool AddProduct(Product product)
        {
            try
            {
                _context.Products.Add(product);
                _context.SaveChanges();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public bool UpdateProduct(Product product)
        {
            try
            {
                _context.Products.Update(product);
                _context.SaveChanges();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public bool DeleteProduct(Product product)
        {
            try
            {
                _context.Products.Remove(product);
                _context.SaveChanges();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public List<Product> GetProductsByCategory(string category)
        {
            return _context.Products.AsNoTracking().Where(p => p.Category == category).ToList();
        }

        public List<Product> SearchProducts(string searchTerm)
        {
            return _context.Products.AsNoTracking().Where(p => 
                p.Name.Contains(searchTerm) || 
                p.Description.Contains(searchTerm) || 
                p.Category.Contains(searchTerm)).ToList();
        }
    }
}
