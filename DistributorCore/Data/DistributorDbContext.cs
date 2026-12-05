using Microsoft.EntityFrameworkCore;
using DistributorCore.Model;

namespace DistributorCore.Data
{
    public abstract class DistributorDbContext : DbContext
    {
        protected DistributorDbContext(DbContextOptions options) : base(options)
        {
        }

        public DbSet<Product> Products { get; set; }
        public DbSet<Quotation> Quotations { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
    }
}
