using Microsoft.AspNetCore.Mvc;
using AutoMapper;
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
        private readonly IMapper _mapper;
        private readonly CustomerRepo _customerRepo;

        public CustomerController(IMapper mapper, CustomerRepo customerRepo)
        {
            _mapper = mapper;
            _customerRepo = customerRepo;
        }

        [HttpGet]
        public ActionResult<List<CustomerReadDTO>> GetCustomers([FromQuery] int? page, [FromQuery] int? pageSize)
        {
            var customers = _customerRepo.GetCustomers(page, pageSize);
            return Ok(_mapper.Map<List<CustomerReadDTO>>(customers));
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

        [HttpGet("{id}")]
        public ActionResult<CustomerReadDTO> GetCustomer(int id)
        {
            var customer = _customerRepo.GetCustomerById(id);
            if (customer == null)
                return NotFound();

            return Ok(_mapper.Map<CustomerReadDTO>(customer));
        }

        [HttpPost]
        public ActionResult AddCustomer(CustomerWriteDTO customerDto)
        {
            var customer = _mapper.Map<Customer>(customerDto);
            if (_customerRepo.AddCustomer(customer))
                return Ok();
            return BadRequest();
        }

        [HttpPut("{id}")]
        public ActionResult UpdateCustomer(int id, CustomerUpdateDTO customerDto)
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
            customer.IsActive = customerDto.IsActive;

            if (_customerRepo.UpdateCustomer(customer))
                return Ok();
            return StatusCode(500);
        }
    }
}
