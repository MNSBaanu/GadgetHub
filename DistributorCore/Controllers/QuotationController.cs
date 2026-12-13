using DistributorCore.Mapping;
using Microsoft.AspNetCore.Mvc;
using DistributorCore.Model;
using DistributorCore.DTO;
using DistributorCore.Data;

namespace DistributorCore.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class QuotationController : ControllerBase
    {
        private readonly QuotationRepo _quotationRepo;

        public QuotationController(QuotationRepo quotationRepo)
        {
            _quotationRepo = quotationRepo;
        }

        [HttpPost("request")]
        public ActionResult<QuotationResponseDTO> RequestQuotation(QuotationRequestDTO request)
        {
            var quotation = _quotationRepo.CreateQuotation(request);
            if (quotation == null)
                return BadRequest("Unable to create quotation. Product not found or insufficient stock.");

            return Ok(quotation.ToResponseDto());
        }

        [HttpGet]
        public ActionResult<List<QuotationResponseDTO>> GetQuotations()
        {
            var quotations = _quotationRepo.GetQuotations();
            return Ok(quotations.Select(q => q.ToResponseDto()).ToList());
        }

        [HttpGet("{id}")]
        public ActionResult<QuotationResponseDTO> GetQuotation(int id)
        {
            var quotation = _quotationRepo.GetQuotationById(id);
            if (quotation == null)
                return NotFound();

            return Ok(quotation.ToResponseDto());
        }

        [HttpPut("{id}/status")]
        public ActionResult UpdateQuotationStatus(int id, [FromBody] string status)
        {
            if (_quotationRepo.UpdateQuotationStatus(id, status))
                return Ok();
            return NotFound();
        }

        [HttpPut("update-status")]
        public ActionResult UpdateQuotationStatusById([FromBody] QuotationStatusUpdateDTO updateRequest)
        {
            if (_quotationRepo.UpdateQuotationStatus(updateRequest.QuotationId, updateRequest.Status))
                return Ok(new { message = "Quotation status updated successfully", quotationId = updateRequest.QuotationId, status = updateRequest.Status });
            return NotFound(new { message = "Quotation not found", quotationId = updateRequest.QuotationId });
        }
    }
}
