using GadgetHubAPI.Mapping;
using Microsoft.AspNetCore.Mvc;
using GadgetHubAPI.Model;
using GadgetHubAPI.DTO;
using GadgetHubAPI.Data;
using GadgetHubAPI.Security;

namespace GadgetHubAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [RequireAdmin]
    public class CustomerController : ControllerBase
    {
        private readonly CustomerRepo _customerRepo;

        public CustomerController(CustomerRepo customerRepo)
        {
            _customerRepo = customerRepo;
        }

        [HttpGet]
        public ActionResult<List<CustomerReadDTO>> GetCustomers([FromQuery] int? page, [FromQuery] int? pageSize)
        {
            var customers = _customerRepo.GetCustomers(page, pageSize);
            return Ok(customers.Select(c => c.ToReadDto()).ToList());
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteCustomer(int id)
        {
            var customer = _customerRepo.GetCustomerById(id);
            if (customer == null || customer.Email.EndsWith(CustomerRepo.DeletedEmailDomain))
                return NotFound();
            await _customerRepo.AnonymizeAsync(customer);
            return NoContent();
        }

        [HttpPut("{id:int}/status")]
        public async Task<IActionResult> SetStatus(int id, [FromBody] CustomerStatusDTO dto)
        {
            var customer = _customerRepo.GetCustomerById(id);
            if (customer == null || customer.Email.EndsWith(CustomerRepo.DeletedEmailDomain))
                return NotFound();
            await _customerRepo.SetActiveAsync(customer, dto.IsActive);
            return Ok(new { id = customer.Id, isActive = customer.IsActive });
        }

        [HttpGet("{id}")]
        public ActionResult<CustomerReadDTO> GetCustomer(int id)
        {
            var customer = _customerRepo.GetCustomerById(id);
            if (customer == null)
                return NotFound();

            return Ok(customer.ToReadDto());
        }

        [HttpPost]
        public ActionResult AddCustomer(CustomerWriteDTO customerDto)
        {
            var customer = customerDto.ToEntity();
            if (_customerRepo.AddCustomer(customer))
                return Ok();
            return BadRequest();
        }

        [HttpPut("{id}")]
        public async Task<ActionResult> UpdateCustomer(int id, CustomerUpdateDTO customerDto)
        {
            var customer = _customerRepo.GetCustomerById(id);
            if (customer == null)
                return NotFound();
            if (_customerRepo.EmailInUse(customerDto.Email, id))
                return Conflict(new { message = "Email is already used by another customer" });

            customer.FirstName = customerDto.FirstName.Trim();
            customer.LastName = customerDto.LastName.Trim();
            customer.Email = customerDto.Email.Trim();
            customer.Phone = customerDto.Phone.Trim();
            customer.Address = customerDto.Address.Trim();
            customer.City = customerDto.City.Trim();
            customer.Country = customerDto.Country.Trim();
            var deactivating = customer.IsActive && !customerDto.IsActive;
            customer.IsActive = customerDto.IsActive;

            if (!_customerRepo.UpdateCustomer(customer))
                return StatusCode(500);
            if (deactivating)
                await _customerRepo.SetActiveAsync(customer, false);
            return Ok();
        }
    }
}
