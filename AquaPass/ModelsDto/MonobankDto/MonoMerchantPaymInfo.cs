using System.Text.Json.Serialization;

namespace AquaPass.ModelsDto.MonobankDto
{
    public class MonoMerchantPaymInfo
    {
        [JsonPropertyName("reference")]
        public string Reference { get; set; } = string.Empty; // Тут передамо наш Order.Id або OrderNumber

        [JsonPropertyName("destination")]
        public string Destination { get; set; } = string.Empty; // Опис, який бачить клієнт на сторінці оплати
    }
}
