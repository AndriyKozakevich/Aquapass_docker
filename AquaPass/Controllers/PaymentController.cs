using AquaPass.Services.Payments;
using Microsoft.AspNetCore.Mvc;

namespace AquaPass.Controllers
{
    [ApiController]
    [Route("api/payment")]
    public class PaymentController : ControllerBase
    {
        private readonly IPaymentService _paymentService;

        public PaymentController(IPaymentService paymentService)
        {
            _paymentService = paymentService;
        }

        // 1. Створити платіж для ордера та отримати посилання на оплату
        [HttpPost("create/{orderId:guid}")]
        public async Task<IActionResult> CreatePayment(Guid orderId, [FromQuery] string provider = "Monobank")
        {
            try
            {
                var result = await _paymentService.InitiatePaymentAsync(orderId, provider);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        // 2. Прийняти вебхук від Monobank (або іншого банку)
        [HttpPost("webhook/{provider}")]
        public async Task<IActionResult> Webhook(string provider)
        {
            // Читаємо СИРІ байти тіла запиту (критично для перевірки ECDSA-підпису!)
            using var memoryStream = new MemoryStream();
            await Request.Body.CopyToAsync(memoryStream);
            var rawBody = memoryStream.ToArray();
            Console.WriteLine($"[MONO WEBHOOK] Body: {System.Text.Encoding.UTF8.GetString(rawBody)}");

            var isValid = await _paymentService.HandleWebhookAsync(provider, rawBody, Request.Headers);

            if (!isValid)
            {
                return BadRequest("Invalid webhook signature");
            }

            // Monobank чекає саме 200 OK, інакше повторить запит до 3 разів
            return Ok();
        }

        // 3. Резервна перевірка статусу (fallback, якщо вебхук не дійшов)
        [HttpGet("status/{orderId:guid}")]
        public async Task<IActionResult> SyncStatus(Guid orderId)
        {
            try
            {
                var status = await _paymentService.SyncPaymentStatusAsync(orderId);
                return Ok(new { orderId, status });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }
    }
}