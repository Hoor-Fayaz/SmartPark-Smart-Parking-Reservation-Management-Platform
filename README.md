# Smart Parking Reservation & Billing System

**COMSATS University Islamabad, Abbottabad Campus — Advanced Programming Lab Project**  
*Group Members: Junaid Ali (FA23-BSE-051), Hoor Fayaz (FA23-BSE-045)*

## Overview
A full-stack **ASP.NET Core MVC (.NET 9.0)** web application backed by **SQL Server LocalDB** and **Entity Framework Core**, designed for multi-role smart parking reservations, live map discovery, AI video/image number-plate recognition (ANPR), simulated gate control, dynamic billing, and real-time analytics.

## Key Features
- **4 Role-Based Portals (ASP.NET Core Identity)**: `Customer`, `Operator`, `Manager`, and `SuperAdmin`.
- **Live Interactive Parking Map (`/Map`)**: Powered by Leaflet.js + OpenStreetMap with live free-bay pins, search, vehicle-type filtering, "Near Me" geolocation distance sorting, and direct booking links.
- **Conflict-Free Time-Slot Reservations**: Half-open interval overlap validation (`existing.StartTime < requestedEnd && existing.EndTime > requestedStart`), turnaround buffers, maintenance window blocking, clickable **Visual Bay Picker** (Manual) & **Automatic Allocation** (Strategy Pattern), and **Printable Digital QR Parking Passes**.
- **AI Video/Image ANPR & Simulated Gate Studio (`/Anpr`)**: Upload vehicle videos (single-frame or Auto-Scan), images, or use a webcam with browser-side **Tesseract.js OCR**, fuzzy plate matching, low-confidence operator review queue, animated software gate controller, 1-click check-in, and manual operator override.
- **Gate Operations & Dynamic Billing**: Reservation verification, 1-click **Walk-In Check-In**, live ticking `HH:MM:SS` active session timers, configurable pricing rules (first hour, additional hours, daily cap, tax, discount codes), simulated payments, and printable invoices.
- **Real-Time SignalR & Background Services**: Live floating toast updates via `ParkingHub`, automated `ReservationExpiryBackgroundService` (`BackgroundService`), **Chart.js** analytics (revenue, occupancy, status breakdown), one-click **CSV report exports**, searchable audit logs, and **Dark / Light Theme** toggle.

## How to Run
```powershell
dotnet run --project SmartParking.Web
```
The database (`SmartParkingDb` on `(localdb)\MSSQLLocalDB`) is migrated and seeded automatically on startup.

## Run Automated Tests (xUnit)
```powershell
dotnet test SmartParking.sln
```

## Pre-Seeded Demo Accounts
| Role | Email | Password |
|---|---|---|
| **Customer** | `customer@smartparking.local` | `Customer@123` |
| **Operator** | `operator@smartparking.local` | `Operator@123` |
| **Manager** | `manager@smartparking.local` | `Manager@123` |
| **SuperAdmin** | `admin@smartparking.local` | `Admin@123` |

Pre-seeded Discount Codes: `STUDENT15` (15% off), `FLAT50` (PKR 50 off).
