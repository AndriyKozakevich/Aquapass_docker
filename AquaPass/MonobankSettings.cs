namespace AquaPass
{
    public class MonobankSettings
    {
        public const string SectionName = "Monobank";

        public string Token { get; set; } = string.Empty;
        public string BaseUrl { get; set; } = "https://api.monobank.ua";
        public string RedirectUrl { get; set; } = string.Empty;
        public string WebhookUrl { get; set; } = string.Empty;
    }
}