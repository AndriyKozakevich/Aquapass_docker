using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AquaPass.Enums;
using AquaPass.Models;
using AquaPass.ModelsDto.PaymentDto;
using AquaPass.ModelsDto.MonobankDto;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AquaPass.Services.Payments
{
    public class MonobankPaymentProvider : IPaymentProvider
    {
        private readonly HttpClient _httpClient;
        private readonly MonobankSettings _settings;
        private readonly ILogger<MonobankPaymentProvider> _logger;
        private readonly IMemoryCache _cache;
        public string ProviderName => "Monobank";
        private const string PubKeyCacheKey = "Monobank_Public_Key";
        
        public MonobankPaymentProvider(
            HttpClient httpClient,
            IOptions<MonobankSettings> settings,
            IMemoryCache cache,
            ILogger<MonobankPaymentProvider> logger)
        {
            _httpClient = httpClient;
            _settings = settings.Value;
            _cache = cache;
            _logger = logger;

            _httpClient.BaseAddress = new Uri(_settings.BaseUrl);
            _httpClient.DefaultRequestHeaders.Remove("X-Token");
            _httpClient.DefaultRequestHeaders.Add("X-Token", _settings.Token);
        }

        public async Task<PaymentInitResult> CreatePaymentAsync(Order order)
        {
            // Monobank приймає суму ТІЛЬКИ в копійках (integer)
            var amountInKopecks = (int)Math.Round(order.TotalAmount * 100m, MidpointRounding.AwayFromZero);

            var request = new MonoCreateInvoiceRequest
            {
                Amount = amountInKopecks,
                Ccy = 980, // UAH
                RedirectUrl = $"{_settings.RedirectUrl}?orderId={order.Id}",
                WebHookUrl = _settings.WebhookUrl,
                Validity = 300, // 5 хвилин
                MerchantPaymInfo = new MonoMerchantPaymInfo
                {
                    Reference = order.Id.ToString(),
                    Destination = $"Оплата замовлення #{order.OrderNumber} (AquaPass)"
                }
            };

            var response = await _httpClient.PostAsJsonAsync("/api/merchant/invoice/create", request);
            var responseContent = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                _logger.LogError("Monobank CreateInvoice failed ({StatusCode}): {Body}", response.StatusCode, responseContent);
                throw new Exception($"Помилка створення рахунку Monobank: {response.StatusCode} | {errorBody}");
            }

            var data = JsonSerializer.Deserialize<MonoCreateInvoiceResponse>(responseContent)
                ?? throw new Exception("Не вдалося розпарсити відповідь від Monobank.");

            return new PaymentInitResult(data.InvoiceId, data.PageUrl);
        }

        public async Task<PaymentStatusResult> GetPaymentStatusAsync(string externalPaymentId)
        {
            var response = await _httpClient.GetAsync($"/api/merchant/invoice/status?invoiceId={externalPaymentId}");
            var responseContent = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Monobank GetInvoiceStatus failed ({StatusCode}): {Body}", response.StatusCode, responseContent);
                throw new Exception($"Помилка перевірки статусу Monobank: {response.StatusCode}");
            }

            var payload = JsonSerializer.Deserialize<MonoWebhookPayload>(responseContent)
                ?? throw new Exception("Не вдалося розпарсити статус від Monobank.");

            return new PaymentStatusResult(
                payload.InvoiceId,
                MapStatus(payload.Status),
                payload.FailureReason
            );
        }

        public async Task<PaymentStatusResult?> ParseAndVerifyWebhookAsync(byte[] rawBody, IHeaderDictionary headers)
        {
            var xSign = headers["X-Sign"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(xSign))
            {
                _logger.LogWarning("Monobank webhook received without X-Sign header.");
                return null;
            }

            // 1. Перевіряємо підпис закешованим ключем
            var pubKeyBase64 = await GetPublicKeyAsync(forceRefresh: false);
            var isValid = VerifyEcdsa(rawBody, xSign, pubKeyBase64);

            // 2. Якщо не пройшло — ключ на стороні банку міг оновитися. Запитуємо новий і пробуємо ще раз.
            if (!isValid)
            {
                _logger.LogWarning("Monobank webhook signature failed with cached key. Refreshing public key...");
                pubKeyBase64 = await GetPublicKeyAsync(forceRefresh: true);
                isValid = VerifyEcdsa(rawBody, xSign, pubKeyBase64);
            }

            if (!isValid)
            {
                _logger.LogWarning("Monobank webhook signature is INVALID.");
                return null;
            }

            // 3. Підпис вірний — розбираємо JSON
            var payload = JsonSerializer.Deserialize<MonoWebhookPayload>(rawBody);
            if (payload == null)
            {
                _logger.LogError("Failed to deserialize Monobank webhook payload.");
                return null;
            }

            return new PaymentStatusResult(
                payload.InvoiceId,
                MapStatus(payload.Status),
                payload.FailureReason
            );
        }

        private async Task<string> GetPublicKeyAsync(bool forceRefresh)
        {
            if (!forceRefresh && _cache.TryGetValue(PubKeyCacheKey, out string? cachedKey) && !string.IsNullOrEmpty(cachedKey))
            {
                return cachedKey;
            }

            var response = await _httpClient.GetAsync("/api/merchant/pubkey");
            response.EnsureSuccessStatusCode();

            var data = await response.Content.ReadFromJsonAsync<MonoPubKeyResponse>();
            var key = data?.Key ?? throw new Exception("Monobank повернув порожній публічний ключ.");

            _cache.Set(PubKeyCacheKey, key, TimeSpan.FromHours(24));
            return key;
        }

        private bool VerifyEcdsa(byte[] rawBody, string xSignBase64, string pubKeyBase64)
        {
            try
            {
                var pemBytes = Convert.FromBase64String(pubKeyBase64);
                var pemString = Encoding.UTF8.GetString(pemBytes);

                using var ecdsa = ECDsa.Create();
                ecdsa.ImportFromPem(pemString);

                var signatureBytes = Convert.FromBase64String(xSignBase64);
                var hash = SHA256.HashData(rawBody);

                return ecdsa.VerifyHash(hash, signatureBytes, DSASignatureFormat.Rfc3279DerSequence);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Exception during ECDSA signature verification.");
                return false;
            }
        }

        private static PaymentStatus MapStatus(string monoStatus) => monoStatus.ToLowerInvariant() switch
        {
            "success" => PaymentStatus.Success,
            "failure" => PaymentStatus.Failed,
            "expired" => PaymentStatus.Expired,
            "reversed" => PaymentStatus.Reversed,
            _ => PaymentStatus.Pending // created, processing, hold
        };
    }
}