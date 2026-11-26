using AquaPass.ModelsDto.PaymentDto;

namespace AquaPass.Services.Payments
{
     public interface IPaymentService
        {
            // Ініціювати оплату ордера через обраного провайдера (за замовчуванням Monobank)
            Task<PaymentInitResult> InitiatePaymentAsync(Guid orderId, string providerName = "Monobank");

            // Обробити вебхук від конкретного провайдера
            Task<bool> HandleWebhookAsync(string providerName, byte[] rawBody, IHeaderDictionary headers);

            // Примусово перевірити статус ордера в банку
            Task<string> SyncPaymentStatusAsync(Guid orderId);
        }
    
}