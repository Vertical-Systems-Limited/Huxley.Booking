using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Itinerary.Excursions.Data;
using Huxley.Itinerary.Domain.Extras;
using Huxley.Core;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.Excursions.Queries;

/// <summary>
/// Adds an itinerary's extras to a booking. TARSC files an extra as an excursion, so that is where these
/// go — see <see cref="ExcursionRecordExtensions.MapFromExtras"/>.
/// </summary>
public class InsertExtrasForBooking(
    ILogger<InsertExtrasForBooking> logger,
    IValidator<InsertExtrasForBookingRequest> validator,
    IExcursionRepository repository
    )
    : IRequestHandler<InsertExtrasForBookingRequest, Result<InsertExtrasForBookingResponse>>
{
    public async Task<Result<InsertExtrasForBookingResponse>> Handle(InsertExtrasForBookingRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return InsertExtrasForBookingResponse.CreateFailure(validation.Errors.ToArray());

        try
        {
            await repository.InsertExtras(request.Extras ?? [], request.FileNumber);
            return InsertExtrasForBookingResponse.CreateSuccess();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed inserting extras for booking with file number {FileNo}", request.FileNumber);
            return InsertExtrasForBookingResponse.CreateFailure(
                "We could not add the extras to this booking. Please try again in a moment.");
        }
    }
}

public class InsertExtrasForBookingResponse : IInsertItineraryResponse
{
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; }

    private InsertExtrasForBookingResponse(bool successful, string[] failureReasons)
    {
        Successful = successful;
        FailureReasons = failureReasons;
    }

    public static InsertExtrasForBookingResponse CreateSuccess() =>
        new InsertExtrasForBookingResponse(true, []);

    public static InsertExtrasForBookingResponse CreateFailure(string[] reasons) =>
        new InsertExtrasForBookingResponse(false, reasons);

    public static InsertExtrasForBookingResponse CreateFailure(string reason) =>
        new InsertExtrasForBookingResponse(false, [reason]);

    public static InsertExtrasForBookingResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());
}

public class InsertExtrasForBookingRequest : IRequest<Result<InsertExtrasForBookingResponse>>
{
    public string FileNumber { get; set; }
    public Extra[] Extras { get; set; }
}

public class InsertExtrasForBookingRequestValidator : AbstractValidator<InsertExtrasForBookingRequest>
{
    public InsertExtrasForBookingRequestValidator()
    {
        RuleFor(r => r.FileNumber)
            .NotEmpty()
            .WithMessage("A booking file number is needed before its extras can be added.");
    }
}
