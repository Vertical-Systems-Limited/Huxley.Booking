using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Itinerary.Rails.Data;
using Huxley.Itinerary.Domain.Rails;
using Huxley.Core;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.Rails.Queries;

public class InsertRailForBooking(
    ILogger<InsertRailForBooking> logger,
    IValidator<InsertRailForBookingRequest> validator,
    IRailRepository repository
    )
    : IRequestHandler<InsertRailForBookingRequest, Result<InsertRailForBookingResponse>>
{
    public async Task<Result<InsertRailForBookingResponse>> Handle(InsertRailForBookingRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return InsertRailForBookingResponse.CreateFailure(validation.Errors.ToArray());

        try
        {
            await repository.InsertRails(request.Rails ?? [], request.FileNumber);
            return InsertRailForBookingResponse.CreateSuccess();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed inserting rail journeys for booking with file number {FileNo}", request.FileNumber);
            return InsertRailForBookingResponse.CreateFailure(
                "We could not add the rail journeys to this booking. Please try again in a moment.");
        }
    }
}

public class InsertRailForBookingResponse : IInsertItineraryResponse
{
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; }

    private InsertRailForBookingResponse(bool successful, string[] failureReasons)
    {
        Successful = successful;
        FailureReasons = failureReasons;
    }

    public static InsertRailForBookingResponse CreateSuccess() =>
        new InsertRailForBookingResponse(true, []);

    public static InsertRailForBookingResponse CreateFailure(string[] reasons) =>
        new InsertRailForBookingResponse(false, reasons);

    public static InsertRailForBookingResponse CreateFailure(string reason) =>
        new InsertRailForBookingResponse(false, [reason]);

    public static InsertRailForBookingResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());
}

public class InsertRailForBookingRequest : IRequest<Result<InsertRailForBookingResponse>>
{
    public string FileNumber { get; set; }
    public Rail[] Rails { get; set; }
}

public class InsertRailForBookingRequestValidator : AbstractValidator<InsertRailForBookingRequest>
{
    public InsertRailForBookingRequestValidator()
    {
        RuleFor(r => r.FileNumber)
            .NotEmpty()
            .WithMessage("A booking file number is needed before its rail journeys can be added.");
    }
}
