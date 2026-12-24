using System.ComponentModel.DataAnnotations;

namespace BalloonBooking.Api.Features.Payments;

/// <summary>Token comes from the payment provider; card details never reach this API.</summary>
public record CreatePaymentRequest([Required, StringLength(200)] string Token);
