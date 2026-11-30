using DataAccess.DAO;
using DataAccess.Interfaces;
using DataAccess.Model;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [ApiController]
    [Route("api/v1/[controller]")]
    public class CustomersController : ControllerBase
    {
        private readonly IFCustomerDao _customerDao;
        public CustomersController(IFCustomerDao customerDao)
        {
            _customerDao = customerDao;
        }

        // Henter en kunde ud fra ID
        [HttpGet("{customerId}")]
        public IActionResult GetCustomerById(int customerId)
        {
            Customer? customer = _customerDao.GetCustomerById(customerId);

            if (customer == null)
            {
                return NotFound();
            }

            return Ok(customer);
        }

        // Henter et postnummer ud fra kundens indtastning
        [HttpGet("postalcode/{postalCode}")]
        public IActionResult GetPostalCodeByCode(string postalCode)
        {
            PostalCode? result =
                _customerDao.GetPostalCodeByCode(postalCode);

            if (result == null)
            {
                return NotFound();
            }

            return Ok(result);
        }
    }
}