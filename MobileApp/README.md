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

### Run on an Android phone with wireless debugging

The API is in `..\BusBooking.Api`, outside this Android project. It runs on
the PC and is the only component that connects to SQL Server LocalDB. Keep the
phone and PC on the same Wi-Fi network and enable **Wireless debugging** on the
phone (Android 11 or later).

1. From the repository root, start the API in PowerShell and leave it running.
   The script prompts for the shared development password, seeds any missing
   demo accounts, and does not save the password in the repository:

   ```powershell
   .\BusBooking.Api\start-demo-api.ps1
   ```

   The API listens on the PC's loopback address, `127.0.0.1:5000`. Its startup
   checks the database and ensures the Passenger role exists. Verify API and
   database connectivity from another PowerShell window:

   ```powershell
   Invoke-RestMethod http://127.0.0.1:5000/health
   ```

   Continue only when the response reports `status: ok` and
   `database: connected`.

2. In Android Studio, pair the phone using **Pair Devices Using Wi-Fi** and
   confirm it is connected in the device selector. Then forward the API port
   through the wireless ADB connection:

   ```powershell
   & 'C:\Android\Sdk\platform-tools\adb.exe' reverse tcp:5000 tcp:5000
   & 'C:\Android\Sdk\platform-tools\adb.exe' reverse --list
   ```

   The SDK path above matches this PC's `sdk.dir` in
   `MobileApp\local.properties`; use the Android SDK location configured in
   Android Studio if it differs. Re-run the reverse command after reconnecting
   the phone or restarting wireless debugging.

3. Open `MobileApp` in Android Studio, select the connected phone, and run the
<<<<<<< Updated upstream
   app. Sign in with an existing account or create a Passenger account. Signup
   requests go to `/api/auth/signup`; login requests go to `/api/auth/login`.
   Accounts are saved in `BusTicketManagementDB.dbo.Users`.
=======
   app. Sign in with one of these seeded accounts and the shared development
   password you entered when starting the API:
>>>>>>> Stashed changes

   - Drivers: `driver1@example.test`, `driver2@example.test`,
     `driver3@example.test`
   - Passengers: `passenger1@example.test`, `passenger2@example.test`,
     `passenger3@example.test`
   - Admin (account only; no mobile admin dashboard): `admin@example.test`

   ADB reverse forwards the app's `http://127.0.0.1:5000` API calls to the PC.
   Drivers can manage trips for their assigned route and bus and view passenger
   manifests. Passengers can view active trips, hold a seat, and complete the
   simulated payment flow. New passenger accounts can also be created from the
   signup form.

4. To confirm the saved row in SQL Server Management Studio, connect to
   `(localdb)\MSSQLLocalDB`, select `BusTicketManagementDB`, and run:

   ```sql
   SELECT user_id, full_name, email, phone_number, account_status
   FROM dbo.Users
   WHERE email = 'the-test-email-you-entered';
   ```

If the health check fails, resolve the API/LocalDB issue before testing the
phone. If the health check succeeds but signup cannot reach the API, confirm
wireless debugging is connected and `adb reverse --list` shows port `5000`.
This development HTTP endpoint is not exposed to the network; do not use it
for production.
