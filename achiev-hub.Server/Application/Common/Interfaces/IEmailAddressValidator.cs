namespace achiev_hub.Server.Application.Common.Interfaces;

public interface IEmailAddressValidator
{
    /// <summary>
    /// Returns true when the address is acceptable for registration OTP delivery.
    /// </summary>
    Task<bool> IsValidForDeliveryAsync(string email, CancellationToken cancellationToken = default);
}
