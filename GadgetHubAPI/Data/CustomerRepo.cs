using Microsoft.EntityFrameworkCore;
using GadgetHubAPI.Model;

namespace GadgetHubAPI.Data
{
    public class CustomerRepo
    {
        private readonly GadgetHubDBContext _context;

        public CustomerRepo(GadgetHubDBContext context)
        {
            _context = context;
        }

        public const string DeletedEmailDomain = "@deleted.gadgethub";

        public async Task AnonymizeAsync(Customer customer)
        {
            customer.IsActive = false;
            customer.Password = null;
            customer.FirstName = "Deleted";
            customer.LastName = "User";
            customer.Email = $"deleted-{customer.Id}{DeletedEmailDomain}";
            customer.Phone = string.Empty;
            customer.Address = string.Empty;
            customer.City = string.Empty;
            customer.Country = string.Empty;
            _context.UserSessions.RemoveRange(_context.UserSessions.Where(s => s.CustomerId == customer.Id));
            await _context.SaveChangesAsync();
        }

        // Turns a customer's account on or off. Turning it off also signs them out everywhere.
        public async Task SetActiveAsync(Customer customer, bool isActive)
        {
            customer.IsActive = isActive;
            if (!isActive)
            {
                _context.UserSessions.RemoveRange(_context.UserSessions.Where(s => s.CustomerId == customer.Id));
            }
            await _context.SaveChangesAsync();
        }

        public List<Customer> GetCustomers(int? page = null, int? pageSize = null)
        {
            IQueryable<Customer> query = _context.Customers.AsNoTracking().Where(c => !c.Email.EndsWith(DeletedEmailDomain)).OrderBy(c => c.Id);
            if (page.HasValue && pageSize.HasValue)
                query = query.Skip((Math.Max(page.Value, 1) - 1) * pageSize.Value).Take(pageSize.Value);
            return query.ToList();
        }

        public Customer? GetCustomerById(int id)
        {
            return _context.Customers.FirstOrDefault(c => c.Id == id);
        }

        public bool EmailInUse(string email, int excludeId)
        {
            return _context.Customers.Any(c => c.Email == email.Trim() && c.Id != excludeId);
        }

        public bool AddCustomer(Customer customer)
        {
            try
            {
                _context.Customers.Add(customer);
                _context.SaveChanges();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public bool UpdateCustomer(Customer customer)
        {
            try
            {
                _context.Customers.Update(customer);
                _context.SaveChanges();
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
