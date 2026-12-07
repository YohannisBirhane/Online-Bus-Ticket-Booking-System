# Debre Berhan Bus Service 

## Introduction

The Debre Berhan Bus Service Mobile Application is part of the Online Bus Ticket Booking System. Its passenger-related scope covers user information, trip schedules, seat reservations, bookings, tickets, payments, notifications, and feedback.

## User Information

The users table stores a role ID, full name, email, password hash, phone number, optional profile image, account status, and creation and update timestamps. It has no gender column.

## Bus and Trip Information

The buses table contains bus details such as plate number, bus name, model, manufacturer, manufacturing year, capacity, bus type, and status.

The bus_seats table stores seat numbers, seat types, and active status.

The routes table contains route names, origins, destinations, distances, base prices, and estimated durations.

The trips table stores route, bus, and driver references, departure time, expected arrival time, actual departure time, actual arrival time, and ticket price.

## Booking and Seat Reservation

The bookings table stores booking references, passenger IDs, trip IDs, booking dates, number of seats, total amounts, and booking statuses.

The booking_seats table records the seats associated with each booking and their respective prices.

Seat reservation takes place immediately, and the system prevents double booking of the same seat for a particular trip.

## Tickets

The tickets table stores booking IDs, ticket numbers, QR code tokens, issue dates, and ticket statuses.

Each booking is associated with one ticket.

## Payments

The payments table stores booking IDs, transaction references, payment methods, amounts, payment statuses, and payment dates.

The system supports online payments only. Booking confirmation takes place after successful payment.

## Notifications and Feedback

The notifications table stores user IDs, notification titles, messages, notification types, read status, and creation dates.

The feedback table stores user IDs, ratings, comments, and creation dates. One feedback entry per user per trip is an optional constraint.

## Booking Rules

Booking cancellation is handled by passengers and supervisors. Every route starts from Debre Berhan, and each booking has one associated ticket.



**Debre Berhan Bus Service**

## Mobile login and passenger signup

The Android client is written in Kotlin and its screens are XML layouts in
`app/src/main/res/layout`. The signup form follows the SQL Server `dbo.Users`
schema: full name, email, Ethiopian phone number, and password. Phone numbers
must be `+251` followed by exactly nine digits. The schema has no gender
column, so the form does not ask for or send gender. Public signup always
assigns the Passenger role; users cannot select a privileged role.

The small .NET API in `..\BusBooking.Api` is the only component that connects
to SQL Server. It uses the current Windows user's integrated authentication to
connect to `(localdb)\MSSQLLocalDB`, stores PBKDF2 password hashes, and ensures
the Passenger, Driver, and Admin rows exist in `dbo.Roles`. Login verifies the
password on the API and returns the account name and role for the role-specific
welcome dashboard.

The app opens on the login screen. Passengers without accounts can open the
signup form; a successful login opens the Passenger, Driver, or Admin welcome
dashboard with the user's name.

### Create the initial Driver and Admin accounts

Run this once from the repository root in an interactive PowerShell terminal:

```powershell
dotnet run --project .\BusBooking.Api\BusBooking.Api.csproj -- --seed-staff
```

The local prompt asks for the Admin and Driver names, emails, Ethiopian phone
numbers, and passwords. Password input is hidden and only PBKDF2 hashes are
stored. It also asks for the Driver's license number and future expiry date
because `dbo.Drivers` requires that profile. Do not put these passwords in
source code or share them in chat. The command creates the Admin and Driver
rows in `dbo.Users` and the Driver profile in `dbo.Drivers`. It exits when
finished; start the API normally afterward.

### Run on a USB-connected Android phone

1. Start the API from the repository root in PowerShell:

   ```powershell
   dotnet run --project .\BusBooking.Api\BusBooking.Api.csproj
   ```

   The API listens only on `127.0.0.1:5000`. Check that it can reach LocalDB
   by opening `http://127.0.0.1:5000/health` on the PC.

2. Enable USB debugging, connect and authorize the phone, then forward the
   phone's local port to the PC using Android SDK Platform Tools:

   ```powershell
   & 'C:\Androisstudio\platform-tools\adb.exe' reverse tcp:5000 tcp:5000
   ```

   This path matches this PC's Android SDK (`sdk.dir` in
   `MobileApp\local.properties`); adjust it if your SDK is installed elsewhere.
   Re-run this command after reconnecting the phone. `adb reverse --list` shows
   active forwards.

3. Open `MobileApp` in Android Studio, select the connected phone, and run the
   app. Sign in with an existing account or create a Passenger account. Signup
   requests go to `/api/auth/signup`; login requests go to `/api/auth/login`.
   Accounts are saved in `BusTicketManagementDB.dbo.Users`.

The HTTP endpoint is intended for local USB testing only. Do not expose it to
the network or use this development connection for production.
