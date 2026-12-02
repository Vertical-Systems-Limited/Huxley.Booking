using Huxley.Booking.Core.AnalysisCodes.Queries;
using Huxley.Booking.Core.Bookings.Commands;
using Huxley.Booking.Core.Bookings.Queries;
using Huxley.Booking.Core.Costs.Queries;
using Huxley.Booking.Core.Documents.Queries;
using Huxley.Booking.Core.Itinerary.BookingItineraries.Queries;
using Huxley.Booking.Core.Passengers.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Huxley.Booking.WebApi.Controllers;

[ApiController]
[Route("api/bookings")]
public class BookingController(
    IMediator mediator

)
{
    [HttpPost]
    [Route("CreateBooking")]
    public async Task<ActionResult<CreateBookingResponse>> CreateBooking(
        [FromBody] CreateBookingRequest request,
        CancellationToken cancellationToken)
    {        
        var response = await mediator.Send(request, cancellationToken);
        return response.ToActionResult();
    }
    
    /// <summary>
    /// Adds itinerary lines to a booking that already exists — the same operation a new booking uses once
    /// its file has been created, because adding is adding.
    ///
    /// It adds to whatever the file already holds and clears nothing. A caller replacing an itinerary
    /// deletes first, with <see cref="DeleteItineraryByFileNo"/>.
    /// </summary>
    [HttpPost]
    [Route("AddItinerary")]
    public async Task<ActionResult<AddItineraryToBookingResponse>> AddItinerary(
        [FromBody] AddItineraryToBookingRequest request,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(request, cancellationToken);
        return response.ToActionResult();
    }

    /// <summary>
    /// Takes a booking's itinerary lines off its file, leaving the booking, its passengers and its costs
    /// alone. Deletes only the types that can be added back, so nothing goes that could not be restored.
    /// </summary>
    [HttpPost]
    [Route("DeleteItineraryByFileNo")]
    public async Task<ActionResult<DeleteItineraryFromBookingResponse>> DeleteItineraryByFileNo(
        [FromBody] DeleteItineraryFromBookingRequest request,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(request, cancellationToken);
        return response.ToActionResult();
    }

    [HttpGet]
    [Route("GetBookingByFileNo")]
    public async Task<ActionResult<GetBookingByFileNoResponse>> GetBookingByFileNo(
        [FromQuery] GetBookingByFileNoRequest request,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(request, cancellationToken);
        return response.ToActionResult();
    }

    [HttpGet]
    [Route("GetItineraryByFileNo")]
    public async Task<ActionResult<GetItineraryForBookingResponse>> GetItineraryByFileNo(
        [FromQuery] GetItineraryForBookingRequest request,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(request, cancellationToken);
        return response.ToActionResult();
    }

    [HttpGet]
    [Route("GetPassengersByFileNo")]
    public async Task<ActionResult<GetPassengersForBookingResponse>> GetPassengersByFileNo(
        [FromQuery] GetPassengersForBookingRequest request,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(request, cancellationToken);
        return response.ToActionResult();
    }
    
    [HttpGet]
    [Route("GetDocumentsByFileNo")]
    public async Task<ActionResult<GetDocumentsForBookingResponse>> GetDocumentsByFileNo(
        [FromQuery] GetDocumentsForBookingRequest request,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(request, cancellationToken);
        return response.ToActionResult();
    }
    
    [HttpGet]
    [Route("GetDocumentByLocation")]
    public async Task<ActionResult<GetDocumentByLocationResponse>> GetDocumentByLocation(
        [FromQuery] GetDocumentByLocationRequest request,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(request, cancellationToken);
        return response.ToActionResult();
    }
    
    [HttpGet]
    [Route("GetCostsByFileNo")]
    public async Task<ActionResult<GetCostsForBookingResponse>> GetCostsByFileNo(
        [FromQuery] GetCostsForBookingRequest request,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(request, cancellationToken);
        return response.ToActionResult();
    }

    /// <summary>
    /// The primary, secondary and tertiary analysis codes, in one call. The primary codes are also the
    /// cost codes — a cost line is coded against one, as BookingCosts.aspx in Vertical.Tarsc.Web shows.
    /// Cached upstream, so this is cheap to call on every page load.
    /// </summary>
    [HttpGet]
    [Route("GetAnalysisCodes")]
    public async Task<ActionResult<GetAnalysisCodesResponse>> GetAnalysisCodes(
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetAnalysisCodesRequest(), cancellationToken);
        return response.ToActionResult();
    }

    /// <summary>The sub-tertiary codes under one tertiary code.</summary>
    [HttpGet]
    [Route("GetSubTertiaryCodes")]
    public async Task<ActionResult<GetSubTertiaryCodesResponse>> GetSubTertiaryCodes(
        [FromQuery] GetSubTertiaryCodesRequest request,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(request, cancellationToken);
        return response.ToActionResult();
    }
    
    [HttpPost]
    [Route("ConfirmBooking")]
    public async Task<ActionResult<ConfirmBookingResponse>> ConfirmBooking(
        [FromBody] ConfirmBookingRequest request,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(request, cancellationToken);
        return response.ToActionResult();
    }

    [HttpGet]
    [Route("GetBookingBySupplierRef")]
    public async Task<ActionResult<GetBookingBySupplierRefResponse>> GetBookingBySupplierRef(
        [FromQuery] GetBookingBySupplierRefRequest request,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(request, cancellationToken);
        return response.ToActionResult();
    }

}