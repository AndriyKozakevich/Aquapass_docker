using AquaPass.Enums;

namespace AquaPass.ModelsDto.PaymentDto
{
    public record PaymentStatusResult(
        string ExternalPaymentId,
        PaymentStatus Status,
        string? FailureReason = null
    );
}
