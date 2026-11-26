using System.Text.Json.Serialization;

namespace AquaPass.ModelsDto.MonobankDto
{
    public class MonoCreateInvoiceResponse
    {
        [JsonPropertyName("invoiceId")]
        public string InvoiceId { get; set; } = string.Empty;

        [JsonPropertyName("pageUrl")]
        public string PageUrl { get; set; } = string.Empty;
    }
}