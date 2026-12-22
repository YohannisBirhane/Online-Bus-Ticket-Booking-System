IF OBJECT_ID('dbo.Roles', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Roles (
        role_id smallint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
        role_name varchar(30) NOT NULL CONSTRAINT UQ_Roles_Name UNIQUE,
        description nvarchar(250) NULL
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE role_name = 'Administrator')
    INSERT INTO dbo.Roles (role_name, description) VALUES ('Administrator', N'System Administrator');
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE role_name = 'Passenger')
    INSERT INTO dbo.Roles (role_name, description) VALUES ('Passenger', N'Passenger user for booking tickets');
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE role_name = 'Driver')
    INSERT INTO dbo.Roles (role_name, description) VALUES ('Driver', N'Bus Driver account');
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE role_name = 'LineupManager')
    INSERT INTO dbo.Roles (role_name, description) VALUES ('LineupManager', N'Driver Lineup Manager for station arrivals and route queue');
GO

IF OBJECT_ID('dbo.Users', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users (
        user_id uniqueidentifier NOT NULL CONSTRAINT PK_Users PRIMARY KEY DEFAULT (newsequentialid()),
        role_id smallint NOT NULL CONSTRAINT FK_Users_Roles FOREIGN KEY REFERENCES dbo.Roles(role_id),
        full_name nvarchar(100) NOT NULL,
        email varchar(254) NOT NULL CONSTRAINT UQ_Users_Email UNIQUE,
        password_hash nvarchar(255) NOT NULL,
        phone_number varchar(20) NOT NULL,
        profile_image nvarchar(500) NULL,
        account_status varchar(20) NOT NULL CONSTRAINT DF_Users_AccountStatus DEFAULT 'Active',
        created_at datetime2(0) NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (sysutcdatetime()),
        updated_at datetime2(0) NULL
    );
END;
GO

IF OBJECT_ID('dbo.Drivers', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Drivers (
        driver_id uniqueidentifier NOT NULL CONSTRAINT PK_Drivers PRIMARY KEY DEFAULT (newsequentialid()),
        user_id uniqueidentifier NOT NULL CONSTRAINT UQ_Drivers_User UNIQUE CONSTRAINT FK_Drivers_Users FOREIGN KEY REFERENCES dbo.Users(user_id),
        driver_status varchar(20) NOT NULL CONSTRAINT DF_Drivers_DriverStatus DEFAULT 'Active',
        assigned_at datetime2(0) NULL
    );
END;
GO

IF OBJECT_ID('dbo.BusLevels', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.BusLevels (
        bus_level_id smallint IDENTITY(1,1) NOT NULL CONSTRAINT PK_BusLevels PRIMARY KEY,
        level_name varchar(30) NOT NULL CONSTRAINT UQ_BusLevels_Name UNIQUE,
        description nvarchar(500) NULL
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.BusLevels WHERE level_name = 'Economy')
    INSERT INTO dbo.BusLevels (level_name, description) VALUES ('Economy', N'Standard economy bus seating');
IF NOT EXISTS (SELECT 1 FROM dbo.BusLevels WHERE level_name = 'Standard')
    INSERT INTO dbo.BusLevels (level_name, description) VALUES ('Standard', N'Comfortable standard bus seating');
IF NOT EXISTS (SELECT 1 FROM dbo.BusLevels WHERE level_name = 'Premium')
    INSERT INTO dbo.BusLevels (level_name, description) VALUES ('Premium', N'Luxury premium bus seating with AC');
GO

IF OBJECT_ID('dbo.Buses', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Buses (
        bus_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Buses PRIMARY KEY,
        bus_level_id smallint NOT NULL CONSTRAINT FK_Buses_BusLevels FOREIGN KEY REFERENCES dbo.BusLevels(bus_level_id),
        plate_number varchar(20) NOT NULL CONSTRAINT UQ_Buses_Plate UNIQUE,
        bus_name nvarchar(100) NULL,
        bus_model varchar(50) NULL,
        manufacturer varchar(50) NULL,
        manufacturer_year smallint NULL,
        bus_type varchar(50) NULL,
        status varchar(20) NOT NULL CONSTRAINT DF_Buses_Status DEFAULT 'Available',
        created_at datetime2(0) NOT NULL CONSTRAINT DF_Buses_CreatedAt DEFAULT (sysutcdatetime()),
        seat_capacity int NOT NULL CONSTRAINT DF_Buses_SeatCapacity DEFAULT (1),
        license_number varchar(50) NULL,
        license_expiry date NULL,
        driver_id uniqueidentifier NULL CONSTRAINT FK_Buses_Drivers FOREIGN KEY REFERENCES dbo.Drivers(driver_id)
    );
END;
GO

IF OBJECT_ID('dbo.Routes', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Routes (
        route_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Routes PRIMARY KEY,
        route_name nvarchar(100) NOT NULL,
        origin nvarchar(100) NOT NULL,
        destination nvarchar(100) NOT NULL,
        distance_km decimal(10,2) NULL,
        estimated_duration_minutes int NULL,
        description nvarchar(max) NULL,
        created_at datetime2(0) NOT NULL CONSTRAINT DF_Routes_CreatedAt DEFAULT (sysutcdatetime())
    );
END;
GO

IF OBJECT_ID('dbo.DriverAssignments', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.DriverAssignments (
        assignment_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_DriverAssignments PRIMARY KEY,
        driver_id uniqueidentifier NOT NULL CONSTRAINT UQ_DriverAssignments_Driver UNIQUE CONSTRAINT FK_DriverAssignments_Drivers FOREIGN KEY REFERENCES dbo.Drivers(driver_id),
        bus_id bigint NOT NULL CONSTRAINT UQ_DriverAssignments_Bus UNIQUE CONSTRAINT FK_DriverAssignments_Buses FOREIGN KEY REFERENCES dbo.Buses(bus_id),
        route_id bigint NOT NULL CONSTRAINT FK_DriverAssignments_Routes FOREIGN KEY REFERENCES dbo.Routes(route_id),
        price_per_seat decimal(10,2) NOT NULL CONSTRAINT CK_DriverAssignments_Price CHECK (price_per_seat > 0),
        assigned_at datetime2(0) NOT NULL CONSTRAINT DF_DriverAssignments_AssignedAt DEFAULT (sysutcdatetime()),
        CONSTRAINT UQ_DriverAssignments_DriverBusRoute UNIQUE (driver_id, bus_id, route_id)
    );
END;
GO

IF OBJECT_ID('dbo.Trips', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Trips (
        trip_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Trips PRIMARY KEY,
        route_id bigint NOT NULL CONSTRAINT FK_Trips_Routes FOREIGN KEY REFERENCES dbo.Routes(route_id),
        bus_id bigint NOT NULL CONSTRAINT FK_Trips_Buses FOREIGN KEY REFERENCES dbo.Buses(bus_id),
        driver_id uniqueidentifier NOT NULL CONSTRAINT FK_Trips_Drivers FOREIGN KEY REFERENCES dbo.Drivers(driver_id),
        created_by uniqueidentifier NOT NULL CONSTRAINT FK_Trips_Users FOREIGN KEY REFERENCES dbo.Users(user_id),
        departure_time datetime2(0) NOT NULL,
        expected_arrival datetime2(0) NOT NULL,
        actual_departure datetime2(0) NULL,
        actual_arrival datetime2(0) NULL,
        trip_status varchar(20) NOT NULL CONSTRAINT DF_Trips_Status DEFAULT 'Scheduled',
        created_at datetime2(0) NOT NULL CONSTRAINT DF_Trips_CreatedAt DEFAULT (sysutcdatetime()),
        updated_at datetime2(0) NULL,
        CONSTRAINT UQ_Trips_Trip_Bus UNIQUE (trip_id, bus_id)
    );
END;
GO

IF OBJECT_ID('dbo.TripSeats', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.TripSeats (
        trip_seat_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_TripSeats PRIMARY KEY,
        trip_id bigint NOT NULL CONSTRAINT FK_TripSeats_Trips FOREIGN KEY REFERENCES dbo.Trips(trip_id),
        seat_status varchar(20) NOT NULL CONSTRAINT DF_TripSeats_Status DEFAULT 'Available',
        hold_expires_at datetime2(0) NULL,
        seat_number varchar(10) NOT NULL,
        CONSTRAINT UQ_TripSeats_Trip_SeatNumber UNIQUE (trip_id, seat_number)
    );
END;
GO

IF OBJECT_ID('dbo.Bookings', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Bookings (
        booking_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Bookings PRIMARY KEY,
        booking_reference varchar(30) NOT NULL CONSTRAINT UQ_Bookings_Reference UNIQUE,
        passenger_id uniqueidentifier NOT NULL CONSTRAINT FK_Bookings_Passengers FOREIGN KEY REFERENCES dbo.Users(user_id),
        trip_id bigint NOT NULL CONSTRAINT FK_Bookings_Trips FOREIGN KEY REFERENCES dbo.Trips(trip_id),
        booking_status varchar(20) NOT NULL CONSTRAINT DF_Bookings_Status DEFAULT 'Pending',
        total_amount decimal(10,2) NOT NULL,
        booked_at datetime2(0) NOT NULL CONSTRAINT DF_Bookings_BookedAt DEFAULT (sysutcdatetime()),
        updated_at datetime2(0) NULL
    );
END;
GO

IF OBJECT_ID('dbo.BookingSeats', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.BookingSeats (
        booking_seat_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_BookingSeats PRIMARY KEY,
        booking_id bigint NOT NULL CONSTRAINT FK_BookingSeats_Bookings FOREIGN KEY REFERENCES dbo.Bookings(booking_id),
        trip_seat_id bigint NOT NULL CONSTRAINT FK_BookingSeats_TripSeats FOREIGN KEY REFERENCES dbo.TripSeats(trip_seat_id),
        seat_price decimal(10,2) NOT NULL,
        booking_seat_status varchar(20) NOT NULL CONSTRAINT DF_BookingSeats_Status DEFAULT 'Reserved',
        created_at datetime2(0) NOT NULL CONSTRAINT DF_BookingSeats_CreatedAt DEFAULT (sysutcdatetime())
    );
END;
GO

IF OBJECT_ID('dbo.Payments', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Payments (
        payment_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Payments PRIMARY KEY,
        booking_id bigint NOT NULL CONSTRAINT FK_Payments_Bookings FOREIGN KEY REFERENCES dbo.Bookings(booking_id),
        payment_provider varchar(30) NOT NULL,
        transaction_reference varchar(100) NULL,
        amount decimal(10,2) NOT NULL,
        currency varchar(10) NOT NULL CONSTRAINT DF_Payments_Currency DEFAULT 'ETB',
        payment_status varchar(20) NOT NULL CONSTRAINT DF_Payments_Status DEFAULT 'Pending',
        paid_at datetime2(0) NULL,
        created_at datetime2(0) NOT NULL CONSTRAINT DF_Payments_CreatedAt DEFAULT (sysutcdatetime())
    );
END;
GO

IF OBJECT_ID('dbo.Tickets', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Tickets (
        ticket_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Tickets PRIMARY KEY,
        booking_seat_id bigint NOT NULL CONSTRAINT UQ_Tickets_BookingSeat UNIQUE CONSTRAINT FK_Tickets_BookingSeats FOREIGN KEY REFERENCES dbo.BookingSeats(booking_seat_id),
        ticket_number varchar(30) NOT NULL CONSTRAINT UQ_Tickets_Number UNIQUE,
        qr_code_token uniqueidentifier NOT NULL CONSTRAINT UQ_Tickets_QRToken UNIQUE CONSTRAINT DF_Tickets_QRToken DEFAULT (newid()),
        ticket_status varchar(20) NOT NULL CONSTRAINT DF_Tickets_Status DEFAULT 'Issued',
        issued_at datetime2(0) NOT NULL CONSTRAINT DF_Tickets_IssuedAt DEFAULT (sysutcdatetime()),
        used_at datetime2(0) NULL,
        issued_by_user_id uniqueidentifier NULL CONSTRAINT FK_Tickets_IssuedBy FOREIGN KEY REFERENCES dbo.Users(user_id)
    );
END;
GO

IF OBJECT_ID('dbo.DriverLineups', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.DriverLineups (
        lineup_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_DriverLineups PRIMARY KEY,
        route_id bigint NOT NULL CONSTRAINT FK_DriverLineups_Routes FOREIGN KEY REFERENCES dbo.Routes(route_id),
        driver_id uniqueidentifier NOT NULL CONSTRAINT FK_DriverLineups_Drivers FOREIGN KEY REFERENCES dbo.Drivers(driver_id),
        queue_position int NOT NULL,
        status varchar(20) NOT NULL CONSTRAINT DF_DriverLineups_Status DEFAULT 'Waiting',
        entered_at datetime2(0) NOT NULL CONSTRAINT DF_DriverLineups_EnteredAt DEFAULT (sysutcdatetime()),
        promoted_at datetime2(0) NULL,
        completed_at datetime2(0) NULL
    );
END;
GO

IF OBJECT_ID('dbo.Notifications', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Notifications (
        notification_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Notifications PRIMARY KEY,
        user_id uniqueidentifier NOT NULL CONSTRAINT FK_Notifications_Users FOREIGN KEY REFERENCES dbo.Users(user_id),
        title nvarchar(100) NOT NULL,
        message nvarchar(max) NOT NULL,
        notification_type varchar(30) NOT NULL,
        is_read bit NOT NULL CONSTRAINT DF_Notifications_IsRead DEFAULT (0),
        related_trip_id bigint NULL,
        created_at datetime2(0) NOT NULL CONSTRAINT DF_Notifications_CreatedAt DEFAULT (sysutcdatetime())
    );
END;
GO

IF OBJECT_ID('dbo.Feedback', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Feedback (
        feedback_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Feedback PRIMARY KEY,
        user_id uniqueidentifier NOT NULL CONSTRAINT FK_Feedback_Users FOREIGN KEY REFERENCES dbo.Users(user_id),
        trip_id bigint NULL CONSTRAINT FK_Feedback_Trips FOREIGN KEY REFERENCES dbo.Trips(trip_id),
        recipient_user_id uniqueidentifier NULL CONSTRAINT FK_Feedback_RecipientUsers FOREIGN KEY REFERENCES dbo.Users(user_id),
        recipient_role varchar(30) NULL,
        sender_role varchar(30) NULL,
        subject nvarchar(120) NULL,
        rating smallint NOT NULL CONSTRAINT CK_Feedback_Rating CHECK (rating >= 1 AND rating <= 5),
        comment nvarchar(max) NULL,
        created_at datetime2(0) NOT NULL CONSTRAINT DF_Feedback_CreatedAt DEFAULT (sysutcdatetime())
    );
END;
GO
