using Microsoft.AspNetCore.Mvc;
using Payment.Application.Services;
using Payment.Domain.DTOs;

namespace Payment.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class PaymentController : ControllerBase
    {
        private readonly PaymentApplicationService _service;

        public PaymentController(PaymentApplicationService service)
        {
            _service = service;
        }

        [HttpPost("payment")]
        public async Task<IActionResult> PaymentAsync([FromBody] PaymentRequestDto request)
        {
            //ödeme iş akışını başlat
            var res = await _service.StartPaymentAsync(request);
            if (res.Success) return Ok(res);
            return BadRequest(res);
        }

        [HttpGet("cardlist")]
        public async Task<IActionResult> CardList([FromQuery] Guid userId)
        {
            if (userId == Guid.Empty)
                return BadRequest("UserId geçerli değil.");

            // Repository'den kaydedilmiş kartları çek
            var savedCards = await _service.GetUserSavedCardsAsync(userId);

            if (savedCards == null || !savedCards.Any())
                return Ok(new { Message = "Kayıtlı kart bulunamadı", Cards = Array.Empty<object>() });

            var result = savedCards.Select(c => new
            {
                c.Id,
                c.UserId,
                MaskedPan = MaskPan(c.Token), 
                c.ProviderName,
                c.CreatedAt
            });

            return Ok(result);
        }

        [HttpPost("result")]
        public async Task<IActionResult> Result([FromForm] ThreeDCallbackDto callback)
        {
            // 3D data doğrulama 
            var result = await _service.HandleThreeDCallbackAsync(callback);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        // Pan numarasını maskeler. Örneğin **** **** **** 1234
        private string MaskPan(string pan)
        {
            if (string.IsNullOrEmpty(pan) || pan.Length < 4)
                return pan;

            return new string('*', pan.Length - 4) + pan[^4..];
        }
    }
}
