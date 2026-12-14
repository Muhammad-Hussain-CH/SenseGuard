# SenseGuard

![CI](https://github.com/Muhammad-Hussain-CH/SenseGuard/actions/workflows/ci.yml/badge.svg)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![WPF](https://img.shields.io/badge/UI-WPF-0D9488)
![MQTT](https://img.shields.io/badge/protocol-MQTT-660066)

**An IoT environmental monitoring and alert system for places where temperature and humidity are critical:** pharmacy and vaccine fridges, server rooms, cold storage.

Sensors report readings over MQTT. A C# background service stores every reading, checks it against configurable rules, and alerts the owner on their phone the moment something goes wrong. A WPF dashboard shows everything live, and exports compliance reports for inspections.

![Dashboard overview](docs/screenshots/overview-dark.png)

---

## The problem

A medicine fridge fails at 2 AM. Nobody notices until morning, and thousands of rupees of vaccines and insulin are spoiled, or worse, silently stop being effective. Commercial monitoring systems exist, but they are expensive and complex for small pharmacies, clinics and shops.

SenseGuard watches continuously, ignores harmless spikes (a door opened for a few seconds), and raises one clear alert when a value stays out of its safe range.

## Features

- **Live dashboard:** device cards with current values, trend sparklines and Normal / Critical / Offline states
- **Smart alerting:** threshold rules with a delay, one alert per incident (no spam), and a "back to normal" message when it ends
- **Offline detection:** alerts when a device stops sending data (power cut, Wi-Fi down)
- **Phone notifications** via [ntfy](https://ntfy.sh), plus toast pop-ups and a persistent alert history
- **Device detail page:** interactive history chart with the safe range shaded, min / average / max, and time in safe range
- **Rules editor with live reload:** change a threshold in the dashboard and the running service applies it instantly, without a restart
- **PDF compliance report:** time in range, incidents and longest excursion per device, ready for an inspector
- **Resilience:** automatic MQTT reconnect, incidents restored after a service restart, malformed messages rejected safely
- **Light and dark themes** that follow the Windows setting
- **Device simulator** with failure and offline scenarios, for development and demos without hardware

| Device detail | Rules editor | Compliance report |
|---|---|---|
| ![Device detail](docs/screenshots/device-detail.png) | ![Rules](docs/screenshots/rules.png) | ![Report](docs/screenshots/report.png) |

## Architecture

```mermaid
flowchart LR
    D["Devices<br/>(ESP32 or Simulator)"] -- "senseguard/{device}/{sensor}" --> B[("MQTT broker<br/>Mosquitto")]
    B --> S["SenseGuard.Service<br/>.NET Worker"]
    S --> DB[("SQLite<br/>EF Core")]
    S -- alerts --> B
    S -- push --> P["Phone<br/>(ntfy)"]
    B -- "live readings + alerts" --> W["SenseGuard.Dashboard<br/>WPF, MVVM"]
    DB -- "history, rules, reports" --> W
    W -- "rules changed" --> B
```

**How a reading flows:** a device publishes `{"value": 8.6}` to `senseguard/fridge1/temperature` → the service validates it, runs it through the alert engine, and saves it → if a rule is breached long enough, the alert is queued and delivered through every channel (database, dashboard, phone) → the dashboard's card turns red at the same moment the phone buzzes.

### Design decisions

| Decision | Why |
|---|---|
| MQTT publish/subscribe | Devices and apps never need to know about each other; adding a device or a second dashboard needs no code change |
| Alerts are checked **before** saving | A database problem must never delay a safety warning |
| Producer/consumer queue (`System.Threading.Channels`) | Slow or failing notification delivery never blocks incoming readings |
| `IAlertChannel` (Strategy pattern) | New delivery channels plug in without touching the alert engine |
| Database is the single source of truth for rules | The service and the dashboard can never disagree; MQTT only says "reload" |
| Statistics computed inside SQLite | Reports over millions of readings never load them into memory |

## Tech stack

| Layer | Technology |
|---|---|
| Language / runtime | C# 14, .NET 10 |
| Backend | .NET Worker Service, dependency injection, Options pattern, User Secrets |
| Messaging | MQTT (Eclipse Mosquitto broker, MQTTnet client) |
| Data | SQLite, Entity Framework Core 10 (migrations, WAL mode) |
| Desktop UI | WPF, MVVM (CommunityToolkit.Mvvm), LiveCharts2 |
| Reports | QuestPDF |
| Notifications | ntfy |
| Testing / CI | xUnit, in-memory SQLite, GitHub Actions |

## Project structure

```
SenseGuard/
├── src/
│   ├── SenseGuard.Core/        Shared models, interfaces, MQTT parsing
│   ├── SenseGuard.Data/        EF Core context, repositories, report builder
│   ├── SenseGuard.Service/     Background service: MQTT, alert engine, notifications
│   └── SenseGuard.Dashboard/   WPF desktop app (MVVM)
├── tools/
│   └── SenseGuard.Simulator/   Simulates four devices with failure scenarios
├── tests/
│   └── SenseGuard.Tests/       Unit and database tests
└── docs/                       Proposal, diagrams, screenshots
```

## Getting started

### Requirements

- Windows 10 or 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (or Visual Studio 2026)
- [Eclipse Mosquitto](https://mosquitto.org/download/) running on port 1883

### Run it

```bash
git clone https://github.com/Muhammad-Hussain-CH/SenseGuard.git
cd SenseGuard

# Optional: phone notifications. Install the ntfy app and subscribe to a private topic name.
dotnet user-secrets set "Ntfy:Topic" "your-private-topic" --project src/SenseGuard.Service

dotnet run --project src/SenseGuard.Service
dotnet run --project tools/SenseGuard.Simulator
dotnet run --project src/SenseGuard.Dashboard
```

The database is created automatically at `%LOCALAPPDATA%\SenseGuard\senseguard.db` on first start.

### Try a failure

In the simulator window, press **1**. The vaccine fridge starts warming up; about 25 seconds later its card turns red, a toast appears, and your phone receives an alert. Press **1** again to recover, or **A** to take the device offline.

### Run the tests

```bash
dotnet test tests/SenseGuard.Tests
```

## Team

| Name | Enrollment |
|---|---|
| Muhammad Hussain | 09-131242-107 |
| Abdullah Usman | 09-131242-048 |

Visual Programming Lab, BS Software Engineering (5th semester), Bahria University H-11 Campus, Islamabad.
Instructor: Raheela Ambrin.
