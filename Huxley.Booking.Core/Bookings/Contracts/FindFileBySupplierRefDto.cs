namespace Huxley.Booking.Core.Bookings.Contracts;

public class FindFileBySupplierRefDto
{
    public bool Found { get; set; }
    public string FileNumber { get; set; }

    public static FindFileBySupplierRefDto CreateNotFound() =>
        new FindFileBySupplierRefDto()
        {
            Found = false,
            FileNumber = null
        };
    
    public static FindFileBySupplierRefDto CreateFound(string fileNumber) =>
        new FindFileBySupplierRefDto()
        {
            Found = true,
            FileNumber = fileNumber
        };
}