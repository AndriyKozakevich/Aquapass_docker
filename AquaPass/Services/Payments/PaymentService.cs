using AquaPass.Enums;
using AquaPass.Models;
using AquaPass.ModelsDto.PaymentDto;
using Microsoft.EntityFrameworkCore;

namespace AquaPass.Services.Payments
{
    public class PaymentService : IPaymentService
    {
        private readonly AppDbContext _context;
        private readonly IEnumerable<IPaymentProvider> _providers;
        private readonly ITicketPdfGenerator _pdfGenerator;
        private readonly IEmailService _emailService;
        private readonly ILogger<PaymentService> _logger;

        public PaymentService(
            AppDbContext context,
            IEnumerable<IPaymentProvider> providers,
            ITicketPdfGenerator pdfGenerator,
            IEmailService emailService,
            ILogger<PaymentService> logger)
        {
            _context = context;
            _providers = providers;
            _pdfGenerator = pdfGenerator;
            _emailService = emailService;
            _logger = logger;
        }

        public async Task<PaymentInitResult> InitiatePaymentAsync(Guid orderId, string providerName = "Monobank")
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId)
                ?? throw new Exception($"Замовлення {orderId} не знайдено.");

            if (order.Status == OrderStatus.Confirmed.ToString())
                throw new Exception("Це замовлення вже оплачене.");

            if (order.Status == OrderStatus.Cancelled.ToString())
                throw new Exception("Неможливо оплатити скасоване замовлення.");

            // Якщо рахунок уже створювався раніше — повертаємо існуюче посилання, щоб не плодити дублі
            if (!string.IsNullOrEmpty(order.PaymentUrl) && !string.IsNullOrEmpty(order.ExternalPaymentId))
            {
                return new PaymentInitResult(order.ExternalPaymentId, order.PaymentUrl);
            }

            var provider = GetProvider(providerName);
            var initResult = await provider.CreatePaymentAsync(order);

            order.PaymentProvider = provider.ProviderName;
            order.ExternalPaymentId = initResult.ExternalPaymentId;
            order.PaymentUrl = initResult.PaymentUrl;

            await _context.SaveChangesAsync();

            _logger.LogInformation("Payment initiated for order {OrderNumber} via {Provider}. ExternalId: {ExternalId}",
                order.OrderNumber, provider.ProviderName, initResult.ExternalPaymentId);

            return initResult;
        }

        public async Task<bool> HandleWebhookAsync(string providerName, byte[] rawBody, IHeaderDictionary headers)
        {
            var provider = GetProvider(providerName);

            // 1. Криптографічна перевірка підпису та парсинг
            var statusResult = await provider.ParseAndVerifyWebhookAsync(rawBody, headers);
            if (statusResult == null)
            {
                return false; // Підпис невалідний або тіло бите
            }

            // 2. Застосовуємо новий статус до замовлення
            await ApplyPaymentStatusAsync(statusResult);
            return true;
        }

        public async Task<string> SyncPaymentStatusAsync(Guid orderId)
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId)
                ?? throw new Exception($"Замовлення {orderId} не знайдено.");

            if (string.IsNullOrEmpty(order.ExternalPaymentId) || string.IsNullOrEmpty(order.PaymentProvider))
            {
                return order.Status;
            }

            var provider = GetProvider(order.PaymentProvider);
            var statusResult = await provider.GetPaymentStatusAsync(order.ExternalPaymentId);

            await ApplyPaymentStatusAsync(statusResult);

            // Перечитуємо актуальний статус
            return (await _context.Orders.AsNoTracking().FirstAsync(o => o.Id == orderId)).Status;
        }

        private async Task ApplyPaymentStatusAsync(PaymentStatusResult result)
        {
            // ВАЖЛИВО: підвантажуємо Tickets, EntranceTariff та Sunbed, бо вони потрібні для генерації PDF!
            var order = await _context.Orders
                .Include(o => o.Tickets)
                    .ThenInclude(t => t.EntranceTariff)
                .Include(o => o.Tickets)
                    .ThenInclude(t => t.Sunbed)
                .FirstOrDefaultAsync(o => o.ExternalPaymentId == result.ExternalPaymentId);

            if (order == null)
            {
                _logger.LogWarning("Order with ExternalPaymentId {ExternalId} not found.", result.ExternalPaymentId);
                return;
            }

            // ІДЕМПОТЕНТНІСТЬ: якщо замовлення вже оплачене — ігноруємо повторний вебхук
            if (order.Status == OrderStatus.Confirmed.ToString() && result.Status == PaymentStatus.Success)
            {
                _logger.LogInformation("Order {OrderNumber} is already Confirmed. Skipping duplicate webhook.", order.OrderNumber);
                return;
            }

            switch (result.Status)
            {
                case PaymentStatus.Success:
                    order.Status = OrderStatus.Confirmed.ToString();
                    order.PaidAt = DateTime.UtcNow;
                    order.PaymentFailureReason = null;

                    // Активуємо всі квитки замовлення
                    foreach (var ticket in order.Tickets)
                    {
                        ticket.Status = "Active";
                    }

                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Order {OrderNumber} marked as Paid.", order.OrderNumber);

                    // Генеруємо PDF із QR-кодами та відправляємо на пошту
                    await SendTicketsEmailSafeAsync(order);
                    break;

                case PaymentStatus.Failed:
                case PaymentStatus.Expired:
                case PaymentStatus.Reversed:
                    order.Status = OrderStatus.Cancelled.ToString();
                    order.PaymentFailureReason = result.FailureReason ?? result.Status.ToString();

                    foreach (var ticket in order.Tickets)
                    {
                        ticket.Status = "Cancelled";
                    }

                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Order {OrderNumber} cancelled due to payment status: {Status}",
                        order.OrderNumber, result.Status);
                    break;

                case PaymentStatus.Pending:
                default:
                    // created / processing — нічого не змінюємо, чекаємо фінального статусу
                    break;
            }
        }

        private async Task SendTicketsEmailSafeAsync(Order order)
        {
            try
            {
                var pdfBytes = _pdfGenerator.GenerateOrderTicketsPdf(order);
                var customerName = $"{order.CustomerFirstName} {order.CustomerLastName}".Trim();
                if (string.IsNullOrWhiteSpace(customerName)) customerName = "Гість";

                await _emailService.SendOrderConfirmationAsync(
                    order.CustomerEmail,
                    customerName,
                    order.OrderNumber,
                    pdfBytes
                );
            }
            catch (Exception ex)
            {
                // Не кидаємо помилку нагору, щоб Monobank отримав 200 OK і не слав вебхук повторно,
                // адже оплата вже успішно збережена в БД.
                _logger.LogError(ex, "Order {OrderNumber} is Paid, but failed to send tickets email to {Email}.",
                    order.OrderNumber, order.CustomerEmail);
            }
        }

        private IPaymentProvider GetProvider(string providerName)
        {
            return _providers.FirstOrDefault(p =>
                p.ProviderName.Equals(providerName, StringComparison.OrdinalIgnoreCase))
                ?? throw new Exception($"Платіжний провайдер '{providerName}' не підтримується.");
        }
    }
}