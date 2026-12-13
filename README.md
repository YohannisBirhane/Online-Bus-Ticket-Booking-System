# Online Bus Ticket Booking System

A multi-platform **Online Bus Ticket Booking System** (*Debre Berhan University*) built around a **Three-Tier Architecture** with a shared SQL Server database (**`BusTicketManagementDB`**), serving both **Desktop (Windows Forms)** and **Mobile (Android XML Views)** clients.

---

## Architecture & Repository Structure

```text
OnlineBusTicketSystem/
├── DesktopApp/
│   ├── Bus Ticket mgmt.slnx          # Visual Studio solution
│   ├── Bus Ticket mgmt/              # WinForms Desktop App (.NET 10) - Presentation Layer
│   ├── BusTicketBooking.API/         # ASP.NET Core Web API (.NET 10) - Business & API Layer
│   └── BusTicket.Data/               # EF Core Class Library (.NET 10) - Data Access Layer
├── MobileApp/                        # Android Mobile App (Kotlin + XML Views + ViewBinding)
├── Database/                         # Standalone SQL Server scripts (BusTicketManagementDB)
└── README.md
```

### User Roles
* **Desktop Application (`DesktopApp/Bus Ticket mgmt`):** `Administrator`, `Ticket Officer`
* **Mobile Application (`MobileApp`):** `Passenger`, `Driver`

The desktop application reads and writes users, fleet, routes, trips, bookings, tickets, payments, and helpdesk inquiries through the authenticated API. The API uses the supplied SQL schema through `ScriptDbContext`; helpdesk inquiries use a separate `CustomerInquiries` extension migration because the supplied schema has no inquiry table. Desktop sign-in uses email. The API seeds role and bus-level lookup rows. An Administrator creates a Driver account first, assigns that driver to a bus, then creates routes and schedules trips.

Ticket Officers can register passengers with an initial password, update passenger contact details, reserve seats, record payments against bookings, and issue tickets after full payment. Ticket and payment records are attributed to the authenticated user; officers can view, cancel, refund, and report only their own ticket/payment records, while administrators retain system-wide access.

---

## Tech Stack

| Layer | Technologies |
|---|---|
| **Backend API** | C# / .NET 10, ASP.NET Core Web API, JWT Bearer Auth, ASP.NET Identity `PasswordHasher<ScriptUser>`, Swashbuckle Swagger UI |
| **Data Layer** | Entity Framework Core `10.0.15` (SQL Server), `ScriptDbContext`, scaffolded entities and migrations |
| **Database** | SQL Server / LocalDB (`BusTicketManagementDB`) |
| **Desktop Client** | C# / .NET 10 Windows Forms (`HttpClient` via `ApiClient.cs`, no direct reference to Data or API projects) |
| **Mobile Client** | Kotlin, Android XML Views (Imperative UI) with ViewBinding, Material Components, ViewModel/LiveData, Coroutines, Retrofit + OkHttp + Gson (`minSdk = 24`, `targetSdk = 36`) |

---

## Getting Started

### Prerequisites
* **.NET 10 SDK** & Visual Studio 2022/2026 (with `.NET desktop development` and `ASP.NET and web development`)
* **SQL Server / LocalDB** (`(localdb)\MSSQLLocalDB`)
* **Android Studio** (JDK 17+ / Android SDK 36) for `MobileApp`

---

### 1. Database Configuration
Verify the connection string in `DesktopApp/BusTicketBooking.API/appsettings.json` points to your SQL Server instance and **`BusTicketManagementDB`**:

```json
"ConnectionStrings": {
  "DefaultConnection": "Server=.;Database=BusTicketManagementDB;Trusted_Connection=True;TrustServerCertificate=True;"
}
```

The application migrations are under `DesktopApp/BusTicket.Data/Migrations/ScriptSchema`. For a new empty database, the API applies these migrations at startup. If you have already created the supplied schema manually, baseline it only after confirming that its tables, keys, indexes, and check constraints match the script-schema migration:

```sql
IF OBJECT_ID(N'dbo.__EFMigrationsHistory') IS NULL
BEGIN
    CREATE TABLE dbo.__EFMigrationsHistory (
        MigrationId nvarchar(150) NOT NULL CONSTRAINT PK___EFMigrationsHistory PRIMARY KEY,
        ProductVersion nvarchar(32) NOT NULL
    );
END;

INSERT INTO dbo.__EFMigrationsHistory (MigrationId, ProductVersion)
SELECT N'20261212110806_ScriptSchemaInitial', N'10.0.15'
WHERE NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId = N'20261212110806_ScriptSchemaInitial');

INSERT INTO dbo.__EFMigrationsHistory (MigrationId, ProductVersion)
SELECT N'20261212110914_ScriptSchemaConstraints', N'10.0.15'
WHERE NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId = N'20261212110914_ScriptSchemaConstraints');
```

Do not run the initial migration against tables that already exist. The current development database has been baselined, and the customer-inquiry, driver-management, and ticket-officer-sales extension migrations have been applied.

---

### 2. Build & Run the Backend API (`BusTicketBooking.API`)
The API applies pending EF Core migrations at startup. On a new database, it creates an initial Administrator only when configured with a bootstrap password and no Administrator already exists. The default bootstrap email is `admin@busbook.et`; all logins use email. Set a strong initial password and a private JWT signing key using .NET user-secrets; neither value belongs in source control:

```powershell
dotnet user-secrets set "BootstrapAdmin:Password" "<strong-initial-admin-password>" --project "DesktopApp\BusTicketBooking.API\BusTicketBooking.API.csproj"
dotnet user-secrets set "Jwt:Key" "<random-secret-at-least-32-characters>" --project "DesktopApp\BusTicketBooking.API\BusTicketBooking.API.csproj"
```

The initial Administrator is created only when the database has no Administrator account. The bootstrap password is not reset on later API starts. If an Administrator already exists, these bootstrap credentials do not change it.

From the repository root:

```powershell
dotnet build "DesktopApp\Bus Ticket mgmt.slnx"
dotnet run --project "DesktopApp\BusTicketBooking.API\BusTicketBooking.API.csproj" --launch-profile http
```

Once running, open **Swagger UI** in your browser:
* HTTP profile: `http://localhost:5014/swagger`
* HTTPS profile (`--launch-profile https`): `https://localhost:7119/swagger`

*(You can also test requests directly inside Visual Studio using `DesktopApp/BusTicketBooking.API/BusTicketBooking.API.http`.)*

---

### 3. Run the Desktop Application (`Bus Ticket mgmt`)
1. Open `DesktopApp\Bus Ticket mgmt.slnx` in Visual Studio.
2. Set **`Bus Ticket mgmt`** (or Multiple Startup Projects: `BusTicketBooking.API` + `Bus Ticket mgmt`) as Startup Project.
3. Press **F5** or click **Start**.

---

### 4. Build & Run the Mobile Application (`MobileApp`)
1. Open the `MobileApp/` folder in Android Studio, select an emulator or physical Android device, and click **Run**.
2. Or build and run unit tests from PowerShell:

```powershell
cd MobileApp
./gradlew :app:assembleDebug
./gradlew :app:testDebugUnitTest
```

For mobile-specific device/USB/wireless debugging setup, see [`MobileApp/README.md`](MobileApp/README.md).

---

## Team Git Workflow
* `main` — stable release branch
* `develop` — active integration branch
* `feature/*` — feature branches merged into `develop` via Pull Requests
