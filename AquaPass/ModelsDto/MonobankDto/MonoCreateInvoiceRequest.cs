using System.Text.Json.Serialization;

namespace AquaPass.ModelsDto.MonobankDto
{
    public class MonoCreateInvoiceRequest
    {
        [JsonPropertyName("amount")]
        public int Amount { get; set; } // Увага: ЗАВЖДИ в копійках!

        [JsonPropertyName("ccy")]
        public int Ccy { get; set; } = 980; // 980 = UAH

        [JsonPropertyName("merchantPaymInfo")]
        public MonoMerchantPaymInfo? MerchantPaymInfo { get; set; }

        [JsonPropertyName("redirectUrl")]
        public string? RedirectUrl { get; set; }

        [JsonPropertyName("webHookUrl")]
        public string? WebHookUrl { get; set; }

        [JsonPropertyName("validity")]
        public int Validity { get; set; } = 300; // Час життя рахунку в секундах (5 хвилин)
    }
}
