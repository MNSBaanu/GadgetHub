using Microsoft.EntityFrameworkCore;
using DistributorCore.Model;

namespace DistributorCore.Data
{
    public class ProductRepo
    {
        private readonly DistributorDbContext _context;

        public ProductRepo(DistributorDbContext context)
        {
            _context = context;
        }

        public List<Product> GetProducts()
        {
            return _context.Products.ToList();
        }

        public Product? GetProductById(int id)
        {
            return _context.Products.FirstOrDefault(p => p.Id == id);
        }

        public bool UpsertProduct(int id, Product values)
        {
            try
            {
                var now = DateTime.UtcNow;
                var existing = _context.Products.FirstOrDefault(p => p.Id == id);
                if (existing != null)
                {
                    existing.Name = values.Name;
                    existing.Description = values.Description;
                    existing.Price = values.Price;
                    existing.Stock = values.Stock;
                    existing.Category = values.Category;
                    existing.UpdatedDate = now;
                    _context.SaveChanges();
                    return true;
                }

                values.Id = id;
                values.CreatedDate = now;
                values.UpdatedDate = now;

                if (!_context.Database.IsRelational())
                {
                    _context.Products.Add(values);
                    _context.SaveChanges();
                    return true;
                }

                using var transaction = _context.Database.BeginTransaction();
                _context.Database.ExecuteSqlRaw("SET IDENTITY_INSERT [Products] ON");
                _context.Products.Add(values);
                _context.SaveChanges();
                _context.Database.ExecuteSqlRaw("SET IDENTITY_INSERT [Products] OFF");
                transaction.Commit();
                return true;
            }
            catch
            {
                return false;
            }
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
            return _context.Products.Where(p => p.Category == category).ToList();
        }

        public List<Product> SearchProducts(string searchTerm)
        {
            return _context.Products.Where(p => 
                p.Name.Contains(searchTerm) || 
                p.Description.Contains(searchTerm) || 
                p.Category.Contains(searchTerm)).ToList();
        }
    }
}
