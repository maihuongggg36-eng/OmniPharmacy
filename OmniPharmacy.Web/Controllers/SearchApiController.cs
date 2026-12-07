using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.Interfaces;

namespace OmniPharmacy.Web.Controllers
{
    [ApiController]
    [AllowAnonymous]
    [Route("api/search")]
    public class SearchApiController : ControllerBase
    {
        private readonly ISmartSearchService _smartSearchService;

        public SearchApiController(ISmartSearchService smartSearchService)
        {
            _smartSearchService = smartSearchService;
        }

        /// <summary>
        /// Endpoint API tìm kiếm thông minh đa chiều: Biệt dược, Hoạt chất, Triệu chứng bệnh lý
        /// Trả về 3 phân vùng: Thuốc gợi ý (Top 6), Hoạt chất liên quan, Danh mục bệnh lý liên quan
        /// </summary>
        [HttpGet("suggest")]
        public async Task<IActionResult> Suggest([FromQuery] string? keyword, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(keyword) || keyword.Trim().Length < 2)
            {
                return Ok(new Application.DTOs.SmartSearchSuggestResponseDto
                {
                    Keyword = keyword ?? string.Empty
                });
            }

            var result = await _smartSearchService.GetSuggestionsAsync(keyword, cancellationToken);
            return Ok(result);
        }
    }
}

