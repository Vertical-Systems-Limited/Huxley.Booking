using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Itinerary.ExtraNotes.Data;
using Huxley.Itinerary.Domain.ExtraNotes;
using Huxley.Core;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.ExtraNotes.Queries;

public class InsertExtraNoteForBooking(
    ILogger<InsertExtraNoteForBooking> logger,
    IValidator<InsertExtraNoteForBookingRequest> validator,
    IExtraNoteRepository repository
    )
    : IRequestHandler<InsertExtraNoteForBookingRequest, Result<InsertExtraNoteForBookingResponse>>
{
    public async Task<Result<InsertExtraNoteForBookingResponse>> Handle(InsertExtraNoteForBookingRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return InsertExtraNoteForBookingResponse.CreateFailure(validation.Errors.ToArray());

        try
        {
            await repository.InsertExtraNotes(request.ExtraNotes ?? [], request.FileNumber);
            return InsertExtraNoteForBookingResponse.CreateSuccess();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed inserting extra notes for booking with file number {FileNo}", request.FileNumber);
            return InsertExtraNoteForBookingResponse.CreateFailure(
                "We could not add the extra notes to this booking. Please try again in a moment.");
        }
    }
}

public class InsertExtraNoteForBookingResponse : IInsertItineraryResponse
{
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; }

    private InsertExtraNoteForBookingResponse(bool successful, string[] failureReasons)
    {
        Successful = successful;
        FailureReasons = failureReasons;
    }

    public static InsertExtraNoteForBookingResponse CreateSuccess() =>
        new InsertExtraNoteForBookingResponse(true, []);

    public static InsertExtraNoteForBookingResponse CreateFailure(string[] reasons) =>
        new InsertExtraNoteForBookingResponse(false, reasons);

    public static InsertExtraNoteForBookingResponse CreateFailure(string reason) =>
        new InsertExtraNoteForBookingResponse(false, [reason]);

    public static InsertExtraNoteForBookingResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());
}

public class InsertExtraNoteForBookingRequest : IRequest<Result<InsertExtraNoteForBookingResponse>>
{
    public string FileNumber { get; set; }
    public ExtraNote[] ExtraNotes { get; set; }
}

public class InsertExtraNoteForBookingRequestValidator : AbstractValidator<InsertExtraNoteForBookingRequest>
{
    public InsertExtraNoteForBookingRequestValidator()
    {
        RuleFor(r => r.FileNumber)
            .NotEmpty()
            .WithMessage("A booking file number is needed before its extra notes can be added.");
    }
}
