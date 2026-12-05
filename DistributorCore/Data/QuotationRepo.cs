using Microsoft.EntityFrameworkCore;
using DistributorCore.Model;
using DistributorCore.DTO;

namespace DistributorCore.Data
{
    public class QuotationRepo
    {
        private readonly DistributorDbContext _context;
        private readonly DistributorSettings _settings;

        public QuotationRepo(DistributorDbContext context, DistributorSettings settings)
        {
            _context = context;
            _settings = settings;
        }

        public Quotation? CreateQuotation(QuotationRequestDTO request)
        {
            try
            {
                var product = _context.Products.FirstOrDefault(p => p.Id == request.ProductId);
                if (product == null || product.Stock < request.Quantity)
                {
                    return null;
                }

                decimal unitPrice = _settings.ApplyDiscount(product.Price, request.Quantity);

                var quotation = new Quotation
                {
                    ProductId = request.ProductId,
                    Quantity = request.Quantity,
                    UnitPrice = unitPrice,
                    AvailableStock = product.Stock,
                    EstimatedDeliveryDays = _settings.CalculateDeliveryDays(request.Quantity),
                    TotalPrice = unitPrice * request.Quantity,
                    Status = "Pending",
                    CreatedDate = DateTime.UtcNow,
                    ExpiryDate = DateTime.UtcNow.AddHours(_settings.QuotationValidityHours),
                    Notes = _settings.QuotationNote
                };

                _context.Quotations.Add(quotation);
                _context.SaveChanges();
                return quotation;
            }
            catch
            {
                return null;
            }
        }

        public List<Quotation> GetQuotations()
        {
            return _context.Quotations.Include(q => q.Product).ToList();
        }

        public Quotation? GetQuotationById(int id)
        {
            return _context.Quotations.Include(q => q.Product).FirstOrDefault(q => q.Id == id);
        }

        public bool UpdateQuotationStatus(int id, string status)
        {
            try
            {
                var quotation = _context.Quotations.FirstOrDefault(q => q.Id == id);
                if (quotation != null)
                {
                    quotation.Status = status;
                    _context.SaveChanges();
                    return true;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }
    }
}
