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

        public List<Customer> GetCustomers(int? page = null, int? pageSize = null)
        {
            IQueryable<Customer> query = _context.Customers.AsNoTracking().OrderBy(c => c.Id);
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

        public bool DeleteCustomer(Customer customer)
        {
            try
            {
                _context.Customers.Remove(customer);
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
