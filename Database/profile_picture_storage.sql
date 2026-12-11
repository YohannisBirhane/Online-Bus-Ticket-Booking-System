USE [BusTicketManagementDB];
GO

IF EXISTS
(
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.Users')
      AND name = N'profile_image'
      AND max_length <> -1
)
BEGIN
    ALTER TABLE dbo.Users
    ALTER COLUMN profile_image nvarchar(max) NULL;
END;
GO
