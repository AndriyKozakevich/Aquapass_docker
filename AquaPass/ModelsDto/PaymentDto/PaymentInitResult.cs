namespace AquaPass.ModelsDto.PaymentDto
{
    public record PaymentInitResult(

        string ExternalPaymentId,
        string PaymentUrl
    );
}