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
* **Desktop Application (`DesktopApp/Bus Ticket mgmt`):** `Administrator`, `Ticket Officer`, `Bus Manager`
* **Mobile Application (`MobileApp`):** `Passenger`, `Driver`

---

## Tech Stack

| Layer | Technologies |
|---|---|
| **Backend API** | C# / .NET 10, ASP.NET Core Web API, JWT Bearer Auth, ASP.NET Identity `PasswordHasher<User>`, Swashbuckle Swagger UI |
| **Data Layer** | Entity Framework Core `10.0.15` (SQL Server), `AppDbContext`, Code-First Entities & Migrations |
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
  "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=BusTicketManagementDB;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True;"
}
```

SQL schema and role scripts are located in:
* `DesktopApp/BusTicketBooking.API/Database/schema.sql`
* `Database/add_passenger_role.sql`

---

### 2. Build & Run the Backend API (`BusTicketBooking.API`)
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
