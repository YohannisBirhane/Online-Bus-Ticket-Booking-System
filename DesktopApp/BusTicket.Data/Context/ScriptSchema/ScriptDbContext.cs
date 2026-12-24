using System;
using System.Collections.Generic;
using BusTicket.Data.Entities.ScriptSchema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Context.ScriptSchema;

public partial class ScriptDbContext : DbContext
{
    public ScriptDbContext(DbContextOptions<ScriptDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Booking> Bookings { get; set; }

    public virtual DbSet<BookingSeat> BookingSeats { get; set; }

    public virtual DbSet<Bus> Buses { get; set; }

    public virtual DbSet<BusLevel> BusLevels { get; set; }

    public virtual DbSet<CustomerInquiry> CustomerInquiries { get; set; }

    public virtual DbSet<Driver> Drivers { get; set; }

    public virtual DbSet<DriverAssignment> DriverAssignments { get; set; }

    public virtual DbSet<DriverLineup> DriverLineups { get; set; }

    public virtual DbSet<Feedback> Feedbacks { get; set; }

    public virtual DbSet<Notification> Notifications { get; set; }

    public virtual DbSet<PasswordResetToken> PasswordResetTokens { get; set; }

    public virtual DbSet<Payment> Payments { get; set; }

    public virtual DbSet<Role> Roles { get; set; }

    public virtual DbSet<Route> Routes { get; set; }

    public virtual DbSet<SystemSetting> SystemSettings { get; set; }

    public virtual DbSet<Ticket> Tickets { get; set; }

    public virtual DbSet<TicketScan> TicketScans { get; set; }

    public virtual DbSet<Trip> Trips { get; set; }

    public virtual DbSet<TripSeat> TripSeats { get; set; }

    public virtual DbSet<User> Users { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CustomerInquiry>(entity =>
        {
            entity.Property(inquiry => inquiry.RecordedAt).HasDefaultValueSql("(sysutcdatetime())");
        });

        modelBuilder.Entity<Booking>(entity =>
        {
            entity.ToTable("Bookings", table =>
            {
                table.HasCheckConstraint("CK_Bookings_Amount", "[total_amount] >= 0");
                table.HasCheckConstraint(
                    "CK_Bookings_Status",
                    "[booking_status] IN ('Pending', 'AwaitingPayment', 'Confirmed', 'Cancelled', 'Expired')");
            });
            entity.Property(e => e.BookedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.BookingStatus).HasDefaultValue("Pending");

            entity.HasOne(d => d.Passenger).WithMany(p => p.Bookings)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Bookings_Passengers");

            entity.HasOne(d => d.Trip).WithMany(p => p.Bookings)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Bookings_Trips");
        });

        modelBuilder.Entity<BookingSeat>(entity =>
        {
            entity.ToTable("BookingSeats", table =>
            {
                table.HasCheckConstraint("CK_BookingSeats_Price", "[seat_price] >= 0");
                table.HasCheckConstraint(
                    "CK_BookingSeats_Status",
                    "[booking_seat_status] IN ('Reserved', 'Confirmed', 'Cancelled', 'Expired')");
            });
            entity.HasIndex(e => e.TripSeatId, "UX_BookingSeats_Active_TripSeat")
                .IsUnique()
                .HasFilter("([booking_seat_status] IN ('Reserved', 'Confirmed'))");

            entity.Property(e => e.BookingSeatStatus).HasDefaultValue("Reserved");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.Booking).WithMany(p => p.BookingSeats)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookingSeats_Bookings");

            entity.HasOne(d => d.TripSeat).WithOne(p => p.BookingSeat)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookingSeats_TripSeats");
        });

        modelBuilder.Entity<Bus>(entity =>
        {
            entity.ToTable("Buses", table =>
            {
                table.HasCheckConstraint("CK_Buses_SeatCapacity", "[seat_capacity] >= 1 AND [seat_capacity] <= 200");
                table.HasCheckConstraint(
                    "CK_Buses_Status",
                    "[status] IN ('Available', 'Maintenance', 'Inactive')");
                table.HasCheckConstraint(
                    "CK_Buses_Year",
                    "[manufacturer_year] IS NULL OR ([manufacturer_year] >= 1900 AND [manufacturer_year] <= 2100)");
            });
            entity.HasIndex(e => e.DriverId, "UX_Buses_Driver")
                .IsUnique()
                .HasFilter("([driver_id] IS NOT NULL)");

            entity.HasIndex(e => e.LicenseNumber, "UX_Buses_License")
                .IsUnique()
                .HasFilter("([license_number] IS NOT NULL)");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.SeatCapacity).HasDefaultValue(1, "DF_Buses_SeatCapacity");
            entity.Property(e => e.Status).HasDefaultValue("Available");

            entity.HasOne(d => d.BusLevel).WithMany(p => p.Buses)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Buses_BusLevels");

            entity.HasOne(d => d.Driver).WithOne(p => p.Bus).HasConstraintName("FK_Buses_Drivers");
        });

        modelBuilder.Entity<Driver>(entity =>
        {
            entity.ToTable("Drivers", table =>
                table.HasCheckConstraint(
                    "CK_Drivers_Status",
                    "[driver_status] IN ('Active', 'Inactive', 'Suspended')"));
            entity.HasIndex(e => e.LicenseNumber, "UQ_Drivers_LicenseNumber")
                .IsUnique()
                .HasFilter("[license_number] IS NOT NULL");
            entity.Property(e => e.DriverId).HasDefaultValueSql("(newsequentialid())");
            entity.Property(e => e.DriverStatus).HasDefaultValue("Active");

            entity.HasOne(d => d.User).WithOne(p => p.Driver)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Drivers_Users");
        });

        modelBuilder.Entity<DriverAssignment>(entity =>
        {
            entity.ToTable("DriverAssignments", table =>
                table.HasCheckConstraint("CK_DriverAssignments_Price", "[price_per_seat] > 0"));
            entity.Property(e => e.AssignedAt).HasDefaultValueSql("(sysutcdatetime())", "DF_DriverAssignments_AssignedAt");

            entity.HasOne(d => d.Bus).WithOne(p => p.DriverAssignmentBus)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DriverAssignments_Buses");

            entity.HasOne(d => d.Driver).WithOne(p => p.DriverAssignment)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DriverAssignments_Drivers");

            entity.HasOne(d => d.Route).WithMany(p => p.DriverAssignments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DriverAssignments_Routes");

            entity.HasOne(d => d.BusNavigation).WithMany(p => p.DriverAssignmentBusNavigations)
                .HasPrincipalKey(p => new { p.DriverId, p.BusId })
                .HasForeignKey(d => new { d.DriverId, d.BusId })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DriverAssignments_BusDriver");
        });

        modelBuilder.Entity<DriverLineup>(entity =>
        {
            entity.ToTable("DriverLineups");
            entity.Property(e => e.Status).HasDefaultValue("Waiting", "DF_DriverLineups_Status");
            entity.Property(e => e.EnteredAt).HasDefaultValueSql("(sysutcdatetime())", "DF_DriverLineups_EnteredAt");

            entity.HasOne(d => d.Driver).WithMany(p => p.DriverLineups)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DriverLineups_Drivers");

            entity.HasOne(d => d.Route).WithMany(p => p.DriverLineups)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DriverLineups_Routes");
        });

        modelBuilder.Entity<Feedback>(entity =>
        {
            entity.ToTable("Feedback", table =>
                table.HasCheckConstraint("CK_Feedback_Rating", "[rating] >= 1 AND [rating] <= 5"));
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.RecipientUser).WithMany(p => p.ReceivedFeedbacks)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Feedback_RecipientUsers");

            entity.HasOne(d => d.Trip).WithMany(p => p.Feedbacks)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Feedback_Trips");

            entity.HasOne(d => d.User).WithMany(p => p.Feedbacks)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Feedback_Users");
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.User).WithMany(p => p.Notifications)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Notifications_Users");
        });

        modelBuilder.Entity<PasswordResetToken>(entity =>
        {
            entity.ToTable("PasswordResetTokens");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.User).WithMany(p => p.PasswordResetTokens)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_PasswordResetTokens_Users");
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.ToTable("Payments", table =>
            {
                table.HasCheckConstraint("CK_Payments_Amount", "[amount] > 0");
                table.HasCheckConstraint(
                    "CK_Payments_Status",
                    "[payment_status] IN ('Initiated', 'Pending', 'Successful', 'Failed', 'Cancelled', 'Refunded')");
            });
            entity.HasIndex(e => e.TransactionReference, "UX_Payments_TransactionReference")
                .IsUnique()
                .HasFilter("([transaction_reference] IS NOT NULL)");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Currency).HasDefaultValue("ETB");
            entity.Property(e => e.PaymentStatus).HasDefaultValue("Pending");

            entity.HasOne(d => d.Booking).WithMany(p => p.Payments)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Payments_Bookings");

            entity.HasOne(d => d.RecordedByUser).WithMany(p => p.RecordedPayments)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK_Payments_RecordedByUsers");
        });

        modelBuilder.Entity<Route>(entity =>
        {
            entity.ToTable("Routes", table =>
            {
                table.HasCheckConstraint("CK_Routes_Distance", "[distance_km] IS NULL OR [distance_km] > 0");
                table.HasCheckConstraint(
                    "CK_Routes_Duration",
                    "[estimated_duration_minutes] IS NULL OR [estimated_duration_minutes] > 0");
                table.HasCheckConstraint("CK_Routes_Locations", "[origin] <> [destination]");
            });
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
        });

        modelBuilder.Entity<SystemSetting>(entity =>
        {
            entity.ToTable("SystemSettings", table =>
            {
                table.HasCheckConstraint("CK_SystemSettings_Hold", "[seat_hold_minutes] BETWEEN 5 AND 60");
                table.HasCheckConstraint("CK_SystemSettings_MaxSeats", "[max_seats_per_booking] BETWEEN 1 AND 10");
                table.HasCheckConstraint("CK_SystemSettings_CancelHours", "[cancellation_notice_hours] BETWEEN 0 AND 72");
                table.HasCheckConstraint("CK_SystemSettings_RefundFee", "[refund_fee_percent] >= 0 AND [refund_fee_percent] <= 50");
                table.HasCheckConstraint("CK_SystemSettings_PayTimeout", "[payment_timeout_minutes] BETWEEN 5 AND 60");
                table.HasCheckConstraint("CK_SystemSettings_PageSize", "[default_page_size] BETWEEN 10 AND 100");
            });
            entity.Property(e => e.SettingId).ValueGeneratedNever();
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("(sysutcdatetime())");
        });

        modelBuilder.Entity<Ticket>(entity =>
        {
            entity.ToTable("Tickets", table =>
                table.HasCheckConstraint(
                    "CK_Tickets_Status",
                    "[ticket_status] IN ('Issued', 'Used', 'Scanned', 'Cancelled', 'Expired')"));
            entity.Property(e => e.IssuedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.QrCodeToken).HasDefaultValueSql("(newid())");
            entity.Property(e => e.TicketStatus).HasDefaultValue("Issued");

            entity.HasOne(d => d.BookingSeat).WithOne(p => p.Ticket)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Tickets_BookingSeats");

            entity.HasOne(d => d.IssuedByUser).WithMany(p => p.IssuedTickets)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK_Tickets_IssuedByUsers");
        });

        modelBuilder.Entity<TicketScan>(entity =>
        {
            entity.ToTable("TicketScans", table =>
                table.HasCheckConstraint(
                    "CK_TicketScans_Result",
                    "[scan_result] IN ('Valid', 'Invalid', 'AlreadyUsed', 'Cancelled', 'Unpaid', 'WrongTrip')"));
            entity.HasIndex(e => e.TicketId, "UX_TicketScans_OneValidScan")
                .IsUnique()
                .HasFilter("([scan_result]='Valid')");

            entity.Property(e => e.ScannedAt).HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.ScannedByNavigation).WithMany(p => p.TicketScans)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_TicketScans_Users");

            entity.HasOne(d => d.Ticket).WithOne(p => p.TicketScan)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_TicketScans_Tickets");
        });

        modelBuilder.Entity<Trip>(entity =>
        {
            entity.ToTable("Trips", table =>
            {
                table.HasCheckConstraint(
                    "CK_Trips_Status",
                    "[trip_status] IN ('Scheduled', 'Boarding', 'Started', 'Delayed', 'Completed', 'Cancelled', 'Archived')");
                table.HasCheckConstraint("CK_Trips_Time", "[departure_time] < [expected_arrival]");
            });
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.TripStatus).HasDefaultValue("Scheduled");

            entity.HasOne(d => d.Bus).WithMany(p => p.Trips)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Trips_Buses");

            entity.HasOne(d => d.CreatedByNavigation).WithMany(p => p.Trips)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Trips_Users");

            entity.HasOne(d => d.Driver).WithMany(p => p.Trips)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Trips_Drivers");

            entity.HasOne(d => d.Route).WithMany(p => p.Trips)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Trips_Routes");

            entity.HasOne(d => d.DriverAssignment).WithMany(p => p.Trips)
                .HasPrincipalKey(p => new { p.DriverId, p.BusId, p.RouteId })
                .HasForeignKey(d => new { d.DriverId, d.BusId, d.RouteId })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Trips_DriverAssignment");
        });

        modelBuilder.Entity<TripSeat>(entity =>
        {
            entity.ToTable("TripSeats", table =>
                table.HasCheckConstraint(
                    "CK_TripSeats_Status",
                    "[seat_status] IN ('Available', 'Held', 'Booked', 'Blocked')"));
            entity.Property(e => e.SeatStatus).HasDefaultValue("Available");

            entity.HasOne(d => d.Trip).WithMany(p => p.TripSeats)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_TripSeats_Trips");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users", table =>
                table.HasCheckConstraint(
                    "CK_Users_Status",
                    "[account_status] IN ('Active', 'Inactive', 'Suspended', 'Pending')"));
            entity.HasIndex(e => e.Username, "UQ_Users_Username").IsUnique();
            entity.Property(e => e.UserId).HasDefaultValueSql("(newsequentialid())");
            entity.Property(e => e.AccountStatus).HasDefaultValue("Active");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.Role).WithMany(p => p.Users)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Users_Roles");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
