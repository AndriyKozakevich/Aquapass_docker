using System.Text.Json.Serialization;

namespace AquaPass.ModelsDto.MonobankDto
{
    public class MonoPubKeyResponse
    {
        [JsonPropertyName("key")]
        public string Key { get; set; } = string.Empty;
    }
}