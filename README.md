<div align="center">

# 🚗 SmartPark

### Smart Parking Reservation & Management Platform

**Find a bay. Reserve it. Park smart.**

[![ASP.NET Core](https://img.shields.io/badge/ASP.NET_Core-9.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![SQL Server](https://img.shields.io/badge/SQL_Server-LocalDB-CC2927?logo=microsoftsqlserver&logoColor=white)](https://learn.microsoft.com/sql/)
[![Entity Framework](https://img.shields.io/badge/Entity_Framework-Core-512BD4?logo=dotnet&logoColor=white)](https://learn.microsoft.com/ef/core/)
[![SignalR](https://img.shields.io/badge/SignalR-Realtime-512BD4?logo=dotnet&logoColor=white)](https://learn.microsoft.com/aspnet/core/signalr/)
[![License](https://img.shields.io/badge/license-Academic_Project-blue.svg)](#license)

[Quick Start](#-quick-start) · [Live Demo](#-try-the-demo) · [Features](#-feature-gallery) · [Architecture](#-architecture) · [Roadmap](#-roadmap)

</div>

---

## ✨ What is SmartPark?

**SmartPark** is an end-to-end smart parking system built with **ASP.NET Core MVC** for reservations, parking operations, billing, number-plate recognition, reporting, and live analytics.

It brings customers, operators, managers, and administrators into a single role-based platform—backed by SQL Server, Entity Framework Core, Identity, SignalR, and a responsive web interface.

> 🎓 **Academic project** developed for the Advanced Programming Lab at COMSATS University Islamabad, Abbottabad Campus.

---

## 🎮 Try the Demo

SmartPark includes pre-seeded accounts and parking data, so you can explore every role immediately after startup.

<details open>
<summary><strong>👤 Customer portal</strong></summary>

- Browse the live parking map
- Reserve a bay manually or automatically
- Apply discount codes
- Receive a printable QR parking pass
- Track reservation status

**Sign in:** `customer@smartparking.local`  
**Password:** `Customer@123`

</details>

<details>
<summary><strong>🧑‍💼 Operator portal</strong></summary>

- Process walk-in vehicles
- Verify reservations
- Manage active parking sessions
- Review ANPR low-confidence scans
- Control the simulated entry and exit gates

**Sign in:** `operator@smartparking.local`  
**Password:** `Operator@123`

</details>

<details>
<summary><strong>📊 Manager portal</strong></summary>

- View revenue and occupancy analytics
- Monitor reservation and payment activity
- Export reports to CSV
- Review system and operator audit trails

**Sign in:** `manager@smartparking.local`  
**Password:** `Manager@123`

</details>

<details>
<summary><strong>🛡️ SuperAdmin portal</strong></summary>

- Manage users and role assignments
- Configure parking assets and pricing
- Control discount codes
- Oversee platform-wide operations

**Sign in:** `admin@smartparking.local`  
**Password:** `Admin@123`

</details>

### 🎟️ Demo discount codes

| Code | Benefit |
|---|---|
| `STUDENT15` | 15% discount |
| `FLAT50` | PKR 50 off |

---

## 🧭 Feature Gallery

| Experience | What you can do |
|---|---|
| 🗺️ **Interactive Parking Map** | Explore live bay availability with Leaflet and OpenStreetMap, search locations, filter vehicle types, use geolocation, sort by distance, and open a reservation. |
| 📅 **Smart Reservations** | Choose a bay visually or use automatic allocation. The system validates overlap conflicts and maintenance windows before confirming. |
| 📱 **Digital QR Pass** | Generate, view, and print a reservation pass for faster gate verification. |
| 🤖 **ANPR Studio** | Upload images or videos, scan with your webcam, use browser-side Tesseract OCR, and route uncertain matches for operator review. |
| 🚦 **Gate Operations** | Verify reservations, check in walk-ins, start live sessions, and simulate entry/exit gates. |
| 💳 **Dynamic Billing** | Calculate hourly charges, daily caps, taxes, and discounts with configurable pricing rules and printable invoices. |
| 📈 **Live Analytics** | Monitor revenue, occupancy, reservation status, and trends with Chart.js dashboards. |
| ⚡ **Realtime Updates** | Receive floating notifications and live platform updates through SignalR. |
| 🧾 **Audit & Reports** | Search audit logs and export operational reports as CSV. |
| 🌙 **Personalized UI** | Switch between polished dark and light themes. |

---

## 🏁 Quick Start

### Prerequisites

- Windows with **.NET 9 SDK**
- **SQL Server LocalDB**
- A modern browser

### 1. Clone

```bash
git clone https://github.com/Hoor-Fayaz/SmartPark-Smart-Parking-Reservation-Management-Platform.git
cd SmartPark-Smart-Parking-Reservation-Management-Platform
```

### 2. Run

```powershell
dotnet restore
dotnet run --project SmartParking.Web
```

The application applies migrations and seeds demo users, parking data, and discount codes during startup.

The default database connection uses:

```text
(localdb)\MSSQLLocalDB
Database: SmartParkingDb
```

### 3. Open

When the console prints the application URL, open it in your browser—usually `https://localhost:5001` or `http://localhost:5000`.

---

## 🧪 Run Tests

```bash
dotnet test SmartParking.sln
```

The test project uses xUnit with Entity Framework Core's in-memory provider to keep unit tests isolated.

---

## 🏗️ Architecture

```mermaid
flowchart LR
    Browser[Browser / MVC Views] --> Identity[ASP.NET Core Identity]
    Browser --> Controllers[Controllers]
    Controllers --> Services[Application Services]
    Services --> Strategies[Allocation & Pricing Strategies]
    Services --> Repositories[Generic Repositories]
    Repositories --> EF[Entity Framework Core]
    EF --> SQL[(SQL Server LocalDB)]
    Controllers <--> SignalR[ParkingHub]
    Browser <--> Leaflet[Leaflet / OpenStreetMap]
    Browser <--> ANPR[Tesseract.js OCR]
```

### Core patterns

- **Repository Pattern** for data access abstraction
- **Dependency Injection** throughout the application service layer
- **Strategy Pattern** for manual/automatic allocation and pricing
- **MVC Pattern** for clean request, view, and presentation separation
- **Background Service** for reservation expiry automation
- **SignalR Hub** for realtime notifications
- **Role-Based Authorization** for Customer, Operator, Manager, and SuperAdmin access

### Project map

```text
SmartParking.Web/
├── Controllers/       # MVC request handlers and authorization boundaries
├── Data/              # EF Core context, repositories, migrations, and seeding
├── Hubs/              # SignalR realtime hub
├── Models/            # Entities, DTOs, and view models
├── Services/          # Domain services and allocation/pricing strategies
├── Views/             # Razor user interfaces
└── wwwroot/           # JavaScript, styles, and browser assets

SmartParking.Tests/
└── xUnit test suite
```

---

## 🔐 Roles at a Glance

| Role | Primary responsibilities |
|---|---|
| `Customer` | Discover bays, reserve parking, view passes, and manage bookings |
| `Operator` | Process entries, inspect ANPR results, and manage sessions |
| `Manager` | Monitor operations, analytics, reports, and audit information |
| `SuperAdmin` | Manage users, roles, parking configuration, and system settings |

---

## ⚙️ Configuration

Update `SmartParking.Web/appsettings.json` or use environment variables for local configuration.

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=SmartParkingDb;Trusted_Connection=True;MultipleActiveResultSets=true"
  }
}
```

ASP.NET Core environment variables can override JSON settings, for example:

```powershell
$env:ConnectionStrings__DefaultConnection = "Server=(localdb)\\MSSQLLocalDB;Database=SmartParkingDb;Trusted_Connection=True"
```

> Never commit production credentials or real connection strings to source control.

---

## 🗺️ User Journey

```mermaid
sequenceDiagram
    participant C as Customer
    participant W as SmartPark Web
    participant D as SQL Server
    participant O as Operator

    C->>W: Find a parking bay
    W->>D: Check availability and conflicts
    D-->>W: Available bays
    C->>W: Reserve and apply discount
    W->>D: Save reservation
    W-->>C: QR parking pass
    C->>O: Arrive and present pass
    O->>W: Verify or perform ANPR check-in
    W->>D: Start parking session
    W-->>C: Live session status
```

---

## 🛠️ Technology Stack

| Layer | Technology |
|---|---|
| Framework | ASP.NET Core MVC / .NET 9 |
| Data | SQL Server LocalDB, EF Core 9 |
| Security | ASP.NET Core Identity and role authorization |
| Realtime | SignalR |
| Maps | Leaflet.js, OpenStreetMap |
| Charts | Chart.js |
| OCR | Tesseract.js |
| Testing | xUnit, EF Core InMemory |
| Frontend | Razor, JavaScript, HTML, CSS |

---

## 🗺️ Roadmap

- [ ] Mobile-friendly customer PWA
- [ ] Real ANPR camera and gate hardware integrations
- [ ] Online payment gateways
- [ ] Parking demand forecasting
- [ ] Docker and cloud deployment profile
- [ ] Notification channels for email and SMS
- [ ] Expanded integration test coverage

---

## 🤝 Contributing

Contributions are welcome.

1. Fork the repository
2. Create a feature branch
3. Make a focused, tested change
4. Open a pull request

Please keep UI, service, and repository changes consistent with the existing ASP.NET Core patterns.

---

## 👥 Project Team

| Name | Registration |
|---|---|
| Junaid Ali | FA23-BSE-051 |
| Hoor Fayaz | FA23-BSE-045 |

**Course:** Advanced Programming Lab  
**Institution:** COMSATS University Islamabad, Abbottabad Campus

---

## 📄 License

This repository is an academic project. A license has not yet been specified.

<div align="center">

### Built to make parking less complicated.

**[⬆ Back to top](#-smartpark)**

</div>
