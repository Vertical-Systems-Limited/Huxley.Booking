using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Itinerary.Accommodations.Data;
using Huxley.Core;
using Huxley.Itinerary.Domain.Accommodations;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.Accommodations.Queries;

public class InsertAccommodationForBooking(
    ILogger<InsertAccommodationForBooking> logger,
    IValidator<InsertAccommodationForBookingRequest> validator,
    IAccommodationRepository repository
    )
    : IRequestHandler<InsertAccommodationForBookingRequest, Result<InsertAccommodationForBookingResponse>>
{
    public async Task<Result<InsertAccommodationForBookingResponse>> Handle(InsertAccommodationForBookingRequest request, CancellationToken cancellationToken)
    {
        // validate - validator
        //
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return InsertAccommodationForBookingResponse.CreateFailure(validation.Errors.ToArray());

        try
        {
            // write the itinerary lines
            await repository.InsertAccommodations(request.Accommodations ?? [], request.FileNumber);
            // return
            return InsertAccommodationForBookingResponse.CreateSuccess();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed inserting accommodation for booking with file number {FileNo}", request.FileNumber);
            return InsertAccommodationForBookingResponse.CreateFailure(
                "We could not add the accommodation to this booking. Please try again in a moment.");
        }
    }
}

public class InsertAccommodationForBookingResponse : IInsertItineraryResponse
{
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; }

    private InsertAccommodationForBookingResponse(bool successful, string[] failureReasons)
    {
        Successful = successful;
        FailureReasons = failureReasons;
    }

    public static InsertAccommodationForBookingResponse CreateSuccess() =>
        new InsertAccommodationForBookingResponse(true, []);

    public static InsertAccommodationForBookingResponse CreateFailure(string[] reasons) =>
        new InsertAccommodationForBookingResponse(false, reasons);

    public static InsertAccommodationForBookingResponse CreateFailure(string reason) =>
        new InsertAccommodationForBookingResponse(false, [reason]);

    public static InsertAccommodationForBookingResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());
}

public class InsertAccommodationForBookingRequest : IRequest<Result<InsertAccommodationForBookingResponse>>
{
    public string FileNumber { get; set; }
    public Accommodation[] Accommodations { get; set; }
}

public class InsertAccommodationForBookingRequestValidator : AbstractValidator<InsertAccommodationForBookingRequest>
{
    public InsertAccommodationForBookingRequestValidator()
    {
        RuleFor(r => r.FileNumber)
            .NotEmpty()
            .WithMessage("A booking file number is needed before its accommodation can be added.");
    }
}
