using System.ComponentModel.DataAnnotations;

namespace BalloonBooking.Api.Validation;

/// <summary>Today (UTC) or later. A missing value passes: that's what [Required] is for.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public class NotInPastAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        // Attributes can't have constructor injection, but the context can resolve services.
        var timeProvider = validationContext.GetRequiredService<TimeProvider>();
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        return value is DateOnly date && date < today
            ? new ValidationResult("Date can't be in the past.")
            : ValidationResult.Success;
    }
}
