IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE role_name = 'Administrator')
BEGIN
    INSERT INTO dbo.Roles (role_name, description)
    VALUES ('Administrator', N'Administrator account for system management.');
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE role_name = 'Passenger')
BEGIN
    INSERT INTO dbo.Roles (role_name, description)
    VALUES ('Passenger', N'Passenger account for mobile ticket booking.');
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE role_name = 'Driver')
BEGIN
    INSERT INTO dbo.Roles (role_name, description)
    VALUES ('Driver', N'Driver account for assigned bus and route operations.');
END;

IF OBJECT_ID('dbo.Buses', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Buses (
        bus_id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Buses PRIMARY KEY,
        bus_name nvarchar(100) NOT NULL,
        model nvarchar(100) NOT NULL,
        bus_level nvarchar(30) NOT NULL,
        seat_capacity int NOT NULL,
        status varchar(20) NOT NULL CONSTRAINT DF_Buses_Status DEFAULT 'Active',
        CONSTRAINT CK_Buses_SeatCapacity CHECK (seat_capacity BETWEEN 1 AND 100)
    );
END;

IF OBJECT_ID('dbo.Routes', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Routes (
        route_id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Routes PRIMARY KEY,
        origin nvarchar(100) NOT NULL,
        destination nvarchar(100) NOT NULL,
        distance_km decimal(8,2) NOT NULL,
        estimated_duration_minutes int NOT NULL,
        base_price decimal(10,2) NOT NULL,
        CONSTRAINT CK_Routes_Distance CHECK (distance_km > 0),
        CONSTRAINT CK_Routes_Duration CHECK (estimated_duration_minutes > 0),
        CONSTRAINT CK_Routes_BasePrice CHECK (base_price >= 0),
        CONSTRAINT CK_Routes_DifferentEndpoints CHECK (origin <> destination),
        CONSTRAINT UQ_Routes_OriginDestination UNIQUE (origin, destination)
    );
END;

IF OBJECT_ID('dbo.DriverAssignments', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.DriverAssignments (
        driver_id uniqueidentifier NOT NULL CONSTRAINT PK_DriverAssignments PRIMARY KEY,
        bus_id int NOT NULL CONSTRAINT UQ_DriverAssignments_Bus UNIQUE,
        route_id int NOT NULL CONSTRAINT UQ_DriverAssignments_Route UNIQUE,
        assigned_at datetime2(0) NOT NULL CONSTRAINT DF_DriverAssignments_AssignedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_DriverAssignments_Users FOREIGN KEY (driver_id) REFERENCES dbo.Users(user_id),
        CONSTRAINT FK_DriverAssignments_Buses FOREIGN KEY (bus_id) REFERENCES dbo.Buses(bus_id),
        CONSTRAINT FK_DriverAssignments_Routes FOREIGN KEY (route_id) REFERENCES dbo.Routes(route_id)
    );
END;

IF OBJECT_ID('dbo.Trips', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Trips (
        trip_id uniqueidentifier NOT NULL CONSTRAINT PK_Trips PRIMARY KEY,
        driver_id uniqueidentifier NOT NULL,
        bus_id int NOT NULL,
        route_id int NOT NULL,
        departure_time datetime2(0) NOT NULL,
        fare decimal(10,2) NOT NULL,
        status varchar(20) NOT NULL CONSTRAINT DF_Trips_Status DEFAULT 'Scheduled',
        created_at datetime2(0) NOT NULL CONSTRAINT DF_Trips_CreatedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_Trips_Fare CHECK (fare >= 0),
        CONSTRAINT CK_Trips_Status CHECK (status IN ('Scheduled', 'Cancelled', 'Completed')),
        CONSTRAINT FK_Trips_DriverAssignments FOREIGN KEY (driver_id) REFERENCES dbo.DriverAssignments(driver_id),
        CONSTRAINT FK_Trips_Buses FOREIGN KEY (bus_id) REFERENCES dbo.Buses(bus_id),
        CONSTRAINT FK_Trips_Routes FOREIGN KEY (route_id) REFERENCES dbo.Routes(route_id)
    );
END;

IF OBJECT_ID('dbo.SeatReservations', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SeatReservations (
        reservation_id uniqueidentifier NOT NULL CONSTRAINT PK_SeatReservations PRIMARY KEY,
        trip_id uniqueidentifier NOT NULL,
        passenger_id uniqueidentifier NOT NULL,
        seat_number int NOT NULL,
        status varchar(20) NOT NULL,
        reserved_until datetime2(0) NULL,
        created_at datetime2(0) NOT NULL CONSTRAINT DF_SeatReservations_CreatedAt DEFAULT SYSUTCDATETIME(),
        updated_at datetime2(0) NOT NULL CONSTRAINT DF_SeatReservations_UpdatedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_SeatReservations_Seat CHECK (seat_number > 0),
        CONSTRAINT CK_SeatReservations_Status CHECK (status IN ('PendingPayment', 'Paid', 'Cancelled', 'Expired')),
        CONSTRAINT FK_SeatReservations_Trips FOREIGN KEY (trip_id) REFERENCES dbo.Trips(trip_id),
        CONSTRAINT FK_SeatReservations_Passengers FOREIGN KEY (passenger_id) REFERENCES dbo.Users(user_id)
    );
END;

IF OBJECT_ID('dbo.SeatOccupancies', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SeatOccupancies (
        trip_id uniqueidentifier NOT NULL,
        seat_number int NOT NULL,
        reservation_id uniqueidentifier NOT NULL CONSTRAINT UQ_SeatOccupancies_Reservation UNIQUE,
        occupancy_status varchar(10) NOT NULL,
        reserved_until datetime2(0) NULL,
        CONSTRAINT PK_SeatOccupancies PRIMARY KEY (trip_id, seat_number),
        CONSTRAINT CK_SeatOccupancies_Status CHECK (occupancy_status IN ('Held', 'Sold')),
        CONSTRAINT FK_SeatOccupancies_Trips FOREIGN KEY (trip_id) REFERENCES dbo.Trips(trip_id),
        CONSTRAINT FK_SeatOccupancies_Reservations FOREIGN KEY (reservation_id) REFERENCES dbo.SeatReservations(reservation_id)
    );
END;

IF OBJECT_ID('dbo.Tickets', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Tickets (
        ticket_id uniqueidentifier NOT NULL CONSTRAINT PK_Tickets PRIMARY KEY,
        reservation_id uniqueidentifier NOT NULL CONSTRAINT UQ_Tickets_Reservation UNIQUE,
        ticket_number varchar(40) NOT NULL CONSTRAINT UQ_Tickets_Number UNIQUE,
        issued_at datetime2(0) NOT NULL CONSTRAINT DF_Tickets_IssuedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_Tickets_Reservations FOREIGN KEY (reservation_id) REFERENCES dbo.SeatReservations(reservation_id)
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Trips') AND name = 'IX_Trips_ActiveDeparture')
BEGIN
    CREATE INDEX IX_Trips_ActiveDeparture
        ON dbo.Trips (status, departure_time)
        INCLUDE (driver_id, bus_id, route_id, fare);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.SeatReservations') AND name = 'IX_SeatReservations_TripStatus')
BEGIN
    CREATE INDEX IX_SeatReservations_TripStatus
        ON dbo.SeatReservations (trip_id, status, reserved_until)
        INCLUDE (passenger_id, seat_number);
END;
