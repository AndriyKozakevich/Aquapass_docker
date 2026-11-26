namespace AquaPass.Enums
{
    public enum PaymentStatus
    {
        Pending,    // created, processing
        Success,    // оплата пройшла
        Failed,     // помилка оплати
        Expired,    // час дії рахунку вийшов
        Reversed    // повернення коштів
    }
}