USE [BusTicketManagementDB];
GO

IF NOT EXISTS (
    SELECT 1
    FROM dbo.Roles
    WHERE role_name = 'Passenger'
)
BEGIN
    INSERT INTO dbo.Roles (role_name, description)
    VALUES ('Passenger', N'Passenger account for mobile ticket booking.');
END;
GO
