using FluentValidation;
using FluentValidation.Results;
using Huxley.Itinerary.Domain.Cruises;
using Huxley.Core;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.Cruises.Queries;

public class InsertCruiseForBooking(
    ILogger<InsertCruiseForBooking> logger,
    IValidator<InsertCruiseForBookingRequest> validator,
    ICruiseService cruiseService
    )
    : IRequestHandler<InsertCruiseForBookingRequest, Result<InsertCruiseForBookingResponse>>
{
    public async Task<Result<InsertCruiseForBookingResponse>> Handle(InsertCruiseForBookingRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return InsertCruiseForBookingResponse.CreateFailure(validation.Errors.ToArray());

        try
        {
            await cruiseService.InsertCruises(request.Cruises ?? [], request.FileNumber);
            return InsertCruiseForBookingResponse.CreateSuccess();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed inserting cruises for booking with file number {FileNo}", request.FileNumber);
            return InsertCruiseForBookingResponse.CreateFailure(
                "We could not add the cruise to this booking. Please try again in a moment.");
        }
    }
}

public class InsertCruiseForBookingResponse : IInsertItineraryResponse
{
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; }

    private InsertCruiseForBookingResponse(bool successful, string[] failureReasons)
    {
        Successful = successful;
        FailureReasons = failureReasons;
    }

    public static InsertCruiseForBookingResponse CreateSuccess() =>
        new InsertCruiseForBookingResponse(true, []);

    public static InsertCruiseForBookingResponse CreateFailure(string[] reasons) =>
        new InsertCruiseForBookingResponse(false, reasons);

    public static InsertCruiseForBookingResponse CreateFailure(string reason) =>
        new InsertCruiseForBookingResponse(false, [reason]);

    public static InsertCruiseForBookingResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());
}

public class InsertCruiseForBookingRequest : IRequest<Result<InsertCruiseForBookingResponse>>
{
    public string FileNumber { get; set; }
    public Cruise[] Cruises { get; set; }
}

public class InsertCruiseForBookingRequestValidator : AbstractValidator<InsertCruiseForBookingRequest>
{
    public InsertCruiseForBookingRequestValidator()
    {
        RuleFor(r => r.FileNumber)
            .NotEmpty()
            .WithMessage("A booking file number is needed before its cruise can be added.");
    }
}
