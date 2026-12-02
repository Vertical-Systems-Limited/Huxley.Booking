using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Itinerary.ResortTaxes.Data;
using Huxley.Core;
using Huxley.Itinerary.Domain.Taxes;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.ResortTaxes.Queries;

/// <summary>
/// Puts the itinerary's resort taxes on the booking.
///
/// Shaped like the itinerary inserts and sent alongside them, because that is where the values come from
/// — but TARSC files them under Add &gt; Resort Tax on the booking rather than among the itinerary lines.
/// </summary>
public class InsertResortTaxForBooking(
    ILogger<InsertResortTaxForBooking> logger,
    IValidator<InsertResortTaxForBookingRequest> validator,
    IResortTaxRepository repository
    )
    : IRequestHandler<InsertResortTaxForBookingRequest, Result<InsertResortTaxForBookingResponse>>
{
    public async Task<Result<InsertResortTaxForBookingResponse>> Handle(InsertResortTaxForBookingRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return InsertResortTaxForBookingResponse.CreateFailure(validation.Errors.ToArray());

        try
        {
            await repository.InsertResortTaxes(request.Taxes ?? [], request.FileNumber, request.Initials ?? "");
            return InsertResortTaxForBookingResponse.CreateSuccess();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed inserting resort tax for booking with file number {FileNo}", request.FileNumber);
            return InsertResortTaxForBookingResponse.CreateFailure(
                "We could not add the resort tax to this booking. Please try again in a moment.");
        }
    }
}

public class InsertResortTaxForBookingResponse : IInsertItineraryResponse
{
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; }

    private InsertResortTaxForBookingResponse(bool successful, string[] failureReasons)
    {
        Successful = successful;
        FailureReasons = failureReasons;
    }

    public static InsertResortTaxForBookingResponse CreateSuccess() =>
        new InsertResortTaxForBookingResponse(true, []);

    public static InsertResortTaxForBookingResponse CreateFailure(string[] reasons) =>
        new InsertResortTaxForBookingResponse(false, reasons);

    public static InsertResortTaxForBookingResponse CreateFailure(string reason) =>
        new InsertResortTaxForBookingResponse(false, [reason]);

    public static InsertResortTaxForBookingResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());
}

public class InsertResortTaxForBookingRequest : IRequest<Result<InsertResortTaxForBookingResponse>>
{
    public string FileNumber { get; set; }
    public Tax[] Taxes { get; set; }

    /// <summary>The agent the booking is made under, recorded against each tax as the cost lines do.</summary>
    public string Initials { get; set; }
}

public class InsertResortTaxForBookingRequestValidator : AbstractValidator<InsertResortTaxForBookingRequest>
{
    public InsertResortTaxForBookingRequestValidator()
    {
        RuleFor(r => r.FileNumber)
            .NotEmpty()
            .WithMessage("A booking file number is needed before its resort tax can be added.");
    }
}
