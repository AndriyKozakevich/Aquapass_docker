using System.Text.Json.Serialization;

namespace AquaPass.ModelsDto.MonobankDto
{
    public class MonoWebhookPayload
    {
        [JsonPropertyName("invoiceId")]
        public string InvoiceId { get; set; } = string.Empty;

        [JsonPropertyName("status")]
        public string Status { get; set; } = string.Empty; // created, processing, success, failure, reversed, expired

        [JsonPropertyName("failureReason")]
        public string? FailureReason { get; set; }

        [JsonPropertyName("amount")]
        public int Amount { get; set; }

        [JsonPropertyName("ccy")]
        public int Ccy { get; set; }

        [JsonPropertyName("reference")]
        public string? Reference { get; set; }
    }
}
