using AquaPass.ModelsDto.PaymentDto;
using AquaPass.Models;


namespace AquaPass.Services.Payments
{
    public interface IPaymentProvider
    {
        string ProviderName { get; }

        // Створити платіж у банку та отримати посилання
        Task<PaymentInitResult> CreatePaymentAsync(Order order);

        // Запитати актуальний статус напряму в банку (fallback)
        Task<PaymentStatusResult> GetPaymentStatusAsync(string externalPaymentId);

        // Перевірити підпис і розпарсити вебхук (повертає null, якщо підпис невалідний)
        Task<PaymentStatusResult?> ParseAndVerifyWebhookAsync(byte[] rawBody, IHeaderDictionary headers);
    }
}
