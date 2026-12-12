namespace BusTicket.Data.Entities;

public class BookingSeat
{
    public int Id { get; set; }

    public int TripScheduleId { get; set; }

    public TripSchedule TripSchedule { get; set; } = null!;

    public int BookingId { get; set; }

    public Booking Booking { get; set; } = null!;

    public int SeatNumber { get; set; }
}
