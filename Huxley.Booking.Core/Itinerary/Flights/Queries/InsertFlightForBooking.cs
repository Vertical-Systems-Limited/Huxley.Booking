using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Itinerary.Flights.Data;
using Huxley.Itinerary.Domain.Flights;
using Huxley.Core;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.Flights.Queries;

public class InsertFlightForBooking(
    ILogger<InsertFlightForBooking> logger,
    IValidator<InsertFlightForBookingRequest> validator,
    IFlightRepository repository
    )
    : IRequestHandler<InsertFlightForBookingRequest, Result<InsertFlightForBookingResponse>>
{
    public async Task<Result<InsertFlightForBookingResponse>> Handle(InsertFlightForBookingRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return InsertFlightForBookingResponse.CreateFailure(validation.Errors.ToArray());

        try
        {
            await repository.InsertFlights(request.Flights ?? [], request.FileNumber);
            return InsertFlightForBookingResponse.CreateSuccess();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed inserting flights for booking with file number {FileNo}", request.FileNumber);
            return InsertFlightForBookingResponse.CreateFailure(
                "We could not add the flights to this booking. Please try again in a moment.");
        }
    }
}

public class InsertFlightForBookingResponse : IInsertItineraryResponse
{
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; }

    private InsertFlightForBookingResponse(bool successful, string[] failureReasons)
    {
        Successful = successful;
        FailureReasons = failureReasons;
    }

    public static InsertFlightForBookingResponse CreateSuccess() =>
        new InsertFlightForBookingResponse(true, []);

    public static InsertFlightForBookingResponse CreateFailure(string[] reasons) =>
        new InsertFlightForBookingResponse(false, reasons);

    public static InsertFlightForBookingResponse CreateFailure(string reason) =>
        new InsertFlightForBookingResponse(false, [reason]);

    public static InsertFlightForBookingResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());
}

public class InsertFlightForBookingRequest : IRequest<Result<InsertFlightForBookingResponse>>
{
    public string FileNumber { get; set; }
    public Flight[] Flights { get; set; }
}

public class InsertFlightForBookingRequestValidator : AbstractValidator<InsertFlightForBookingRequest>
{
    public InsertFlightForBookingRequestValidator()
    {
        RuleFor(r => r.FileNumber)
            .NotEmpty()
            .WithMessage("A booking file number is needed before its flights can be added.");
    }
}
