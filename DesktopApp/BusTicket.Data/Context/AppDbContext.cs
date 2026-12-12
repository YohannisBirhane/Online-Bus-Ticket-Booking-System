using BusTicket.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Context;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Bus> Buses => Set<Bus>();
    public DbSet<Route> Routes => Set<Route>();
    public DbSet<TripSchedule> TripSchedules => Set<TripSchedule>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<PaymentRecord> Payments => Set<PaymentRecord>();
    public DbSet<CustomerInquiry> CustomerInquiries => Set<CustomerInquiry>();
    public DbSet<BookingSeat> BookingSeats => Set<BookingSeat>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.HasIndex(u => u.UserCode).IsUnique();
            entity.HasIndex(u => u.Username).IsUnique();
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        });

        modelBuilder.Entity<Bus>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.HasIndex(b => b.BusCode).IsUnique();
            entity.HasIndex(b => b.PlateNumber).IsUnique();
            entity.Property(b => b.RegistrationDate).HasDefaultValueSql("GETUTCDATE()");
            entity.Property(b => b.RegistrationInfo).HasDefaultValue(string.Empty);
        });

        modelBuilder.Entity<Route>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.HasIndex(r => r.RouteCode).IsUnique();
            entity.Property(r => r.BaseFare).HasColumnType("decimal(18,2)");
            entity.Property(r => r.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.Property(r => r.Description).HasDefaultValue(string.Empty);
        });

        modelBuilder.Entity<TripSchedule>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.HasIndex(t => t.TripCode).IsUnique();
            entity.Property(t => t.Fare).HasColumnType("decimal(18,2)");

            entity.HasOne(t => t.Route)
                .WithMany(r => r.TripSchedules)
                .HasForeignKey(t => t.RouteId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.Bus)
                .WithMany(b => b.TripSchedules)
                .HasForeignKey(t => t.BusId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.Driver)
                .WithMany(u => u.DrivenTrips)
                .HasForeignKey(t => t.DriverId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Booking>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.HasIndex(b => b.BookingCode).IsUnique();
            entity.Property(b => b.FarePerSeat).HasColumnType("decimal(18,2)");
            entity.Property(b => b.TotalAmount).HasColumnType("decimal(18,2)");
            entity.Property(b => b.AmountPaid).HasColumnType("decimal(18,2)");
            entity.Property(b => b.BookingDate).HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(b => b.TripSchedule)
                .WithMany(t => t.Bookings)
                .HasForeignKey(b => b.TripScheduleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.PassengerUser)
                .WithMany(u => u.Bookings)
                .HasForeignKey(b => b.PassengerUserId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasMany(b => b.Seats)
                .WithOne(seat => seat.Booking)
                .HasForeignKey(seat => seat.BookingId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BookingSeat>(entity =>
        {
            entity.HasKey(seat => seat.Id);
            entity.HasIndex(seat => new { seat.TripScheduleId, seat.SeatNumber }).IsUnique();
            entity.HasOne(seat => seat.TripSchedule)
                .WithMany(trip => trip.BookingSeats)
                .HasForeignKey(seat => seat.TripScheduleId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(seat => seat.Booking)
                .WithMany(booking => booking.Seats)
                .HasForeignKey(seat => seat.BookingId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Ticket>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.HasIndex(t => t.TicketCode).IsUnique();
            entity.HasIndex(t => t.SecurityVerificationCode).IsUnique();
            entity.Property(t => t.FareAmount).HasColumnType("decimal(18,2)");
            entity.Property(t => t.IssuedDate).HasDefaultValueSql("GETUTCDATE()");
            entity.Property(t => t.Notes).HasDefaultValue(string.Empty);

            entity.HasOne(t => t.Booking)
                .WithMany(b => b.Tickets)
                .HasForeignKey(t => t.BookingId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PaymentRecord>(entity =>
        {
            entity.HasKey(payment => payment.Id);
            entity.HasIndex(payment => payment.ReceiptNumber).IsUnique();
            entity.Property(payment => payment.Amount).HasColumnType("decimal(18,2)");
            entity.Property(payment => payment.TransactionDate).HasDefaultValueSql("GETUTCDATE()");
        });

        modelBuilder.Entity<CustomerInquiry>(entity =>
        {
            entity.HasKey(inquiry => inquiry.Id);
            entity.HasIndex(inquiry => inquiry.InquiryCode).IsUnique();
            entity.Property(inquiry => inquiry.RecordedDate).HasDefaultValueSql("GETUTCDATE()");
        });
    }
}
