namespace Huxley.Booking.Core.Itinerary;

/// <summary>
/// Every itinerary insert reports the same thing, so the booking create can treat them uniformly and
/// name the ones that did not make it onto the file.
/// </summary>
public interface IInsertItineraryResponse
{
    bool Successful { get; }
    string[] FailureReasons { get; }
}
