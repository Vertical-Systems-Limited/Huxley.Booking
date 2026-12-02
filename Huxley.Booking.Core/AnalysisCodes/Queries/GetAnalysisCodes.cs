using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.AnalysisCodes.Contracts;
using Huxley.Booking.Core.AnalysisCodes.Data;
using Huxley.Core;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.AnalysisCodes.Queries;

/// <summary>
/// The analysis codes a booking is coded against. All four lists in one call, because the handoff card
/// needs every one of them to draw its dropdowns and asking four times would be four runfile round trips.
///
/// Sub-tertiary codes hang off a chosen tertiary code, so they are not included here — see
/// <see cref="GetSubTertiaryCodes"/>.
/// </summary>
public class GetAnalysisCodes(
    ILogger<GetAnalysisCodes> logger,
    IValidator<GetAnalysisCodesRequest> validator,
    IAnalysisCodeRepository analysisCodeRepository
    )
    : IRequestHandler<GetAnalysisCodesRequest, Result<GetAnalysisCodesResponse>>
{
    public async Task<Result<GetAnalysisCodesResponse>> Handle(GetAnalysisCodesRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return GetAnalysisCodesResponse.CreateFailure(validation.Errors.ToArray());

        try
        {
            // In parallel: each is its own runfile call, and they do not depend on one another.
            var primary = analysisCodeRepository.GetPrimaryCodes();
            var secondary = analysisCodeRepository.GetSecondaryCodes();
            var tertiary = analysisCodeRepository.GetTertiaryCodes();

            await Task.WhenAll(primary, secondary, tertiary);

            return GetAnalysisCodesResponse.CreateSuccess(
                primary.Result.ToArray(), secondary.Result.ToArray(), tertiary.Result.ToArray());
        }
        catch (Exception e)
        {
            logger.LogError(e, "GetAnalysisCodes failed");
            return GetAnalysisCodesResponse.CreateFailure(
                "The TARSC codes could not be loaded. Please try again in a moment.");
        }
    }
}

public class GetAnalysisCodesResponse
{
    /// <summary>Also the cost codes: a cost line is coded against a primary code.</summary>
    public AnalysisCodeViewDto[] PrimaryCodes { get; set; } = [];

    public AnalysisCodeViewDto[] SecondaryCodes { get; set; } = [];
    public AnalysisCodeViewDto[] TertiaryCodes { get; set; } = [];

    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; } = [];

    public static GetAnalysisCodesResponse CreateSuccess(
        AnalysisCodeViewDto[] primary, AnalysisCodeViewDto[] secondary, AnalysisCodeViewDto[] tertiary) =>
        new()
        {
            PrimaryCodes = primary,
            SecondaryCodes = secondary,
            TertiaryCodes = tertiary,
            Successful = true
        };

    public static GetAnalysisCodesResponse CreateFailure(params string[] reasons) =>
        new() { Successful = false, FailureReasons = reasons };

    public static GetAnalysisCodesResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());
}

public class GetAnalysisCodesRequest : IRequest<Result<GetAnalysisCodesResponse>>;

public class GetAnalysisCodesRequestValidator : AbstractValidator<GetAnalysisCodesRequest>;
