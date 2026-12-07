using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;

namespace OmniPharmacy.Web.Controllers
{
    [ApiController]
    public class DrugInteractionApiController : ControllerBase
    {
        private const string CART_SESSION_KEY = "OmniPharmacy_Client_Cart";
        private readonly IDrugInteractionService _interactionService;

        public DrugInteractionApiController(IDrugInteractionService interactionService)
        {
            _interactionService = interactionService;
        }

        [HttpPost("api/interactions/check")]
        public async Task<IActionResult> CheckInteractions([FromBody] DrugInteractionCheckRequestDto? request)
        {
            var medIds = request?.MedicineIds ?? new List<Guid>();

            if (medIds.Count == 0)
            {
                medIds = GetMedicineIdsFromSession();
            }

            var result = await _interactionService.CheckInteractionsAsync(medIds);
            return Ok(result);
        }

        [HttpGet("api/interactions/current-cart")]
        public async Task<IActionResult> CheckCurrentCart()
        {
            var medIds = GetMedicineIdsFromSession();
            var result = await _interactionService.CheckInteractionsAsync(medIds);
            return Ok(result);
        }

        private List<Guid> GetMedicineIdsFromSession()
        {
            try
            {
                var json = HttpContext.Session.GetString(CART_SESSION_KEY);
                if (string.IsNullOrEmpty(json)) return new List<Guid>();

                var cart = JsonSerializer.Deserialize<CartSummaryDto>(json);
                return cart?.Items.Select(i => i.MedicineId).Distinct().ToList() ?? new List<Guid>();
            }
            catch
            {
                return new List<Guid>();
            }
        }
    }
}

