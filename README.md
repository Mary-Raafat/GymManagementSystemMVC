# 🏋️‍♂️ Gym Management System (MVC)

[![.NET Core](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Entity Framework Core](https://img.shields.io/badge/EF%20Core-8.0.26-6DB33F?style=for-the-badge&logo=dotnet&logoColor=white)](https://learn.microsoft.com/en-us/ef/core/)
[![SQL Server](https://img.shields.io/badge/Database-SQL%20Server-CC292B?style=for-the-badge&logo=microsoftsqlserver&logoColor=white)](https://www.microsoft.com/sql-server)
[![Architecture](https://img.shields.io/badge/Architecture-3--Tier%20%2F%20Layered-blue?style=for-the-badge)](https://learn.microsoft.com/en-us/dotnet/architecture/)
[![Language](https://img.shields.io/badge/Language-C%23%2012-239120?style=for-the-badge&logo=c-sharp&logoColor=white)](https://learn.microsoft.com/en-us/dotnet/csharp/)
[![Tests](https://img.shields.io/badge/Tests-xUnit%20%2B%20EF%20InMemory-brightgreen?style=for-the-badge)](GymManagementSystem.Tests)

---

## 📖 Table of Contents

- [Overview](#-overview)
- [Key Features](#-key-features)
- [Architecture & Design Patterns](#-architecture--design-patterns)
- [Domain Models](#-domain-models)
- [Authentication & Roles](#-authentication--roles)
- [Membership Date Rules](#-membership-date-rules)
- [Tech Stack](#-tech-stack)
- [Getting Started](#-getting-started)
- [Default Seeded Accounts](#-default-seeded-accounts)
- [Testing](#-testing)
- [Project Structure](#-project-structure)
- [Known Limitations](#-known-limitations)

---

## 📋 Overview

**Gym Management System** is an ASP.NET Core MVC application built with **.NET 8.0**, **Entity Framework Core**, and **ASP.NET Core Identity**. It manages full-scale gym operations: member subscriptions, trainer schedules, workout session bookings, membership plans, health tracking records, and the business rules that connect them.

The app is role-aware: **Admins** manage all gym data, while **Members** can self-register and get an account with the `Member` role. Booking and attendance are currently performed from the admin area; member- and trainer-facing areas are not implemented yet.

---

## ✨ Key Features

- 🏗️ **Clean N-Tier Architecture**: Strict separation between Data Access (`DAL`), Business Logic (`BLL`), Presentation (`PL`), and shared infrastructure (`Infrastructure`).
- 🔄 **Unit of Work & Repository Pattern**: Centralized persistence with generic repositories plus domain-specific ones (`MemberRepository`, `MembershipRepo`, `SessionRepo`, `BookingRepo`, `TrainerRepo`, `PlanRepository`).
- 🔐 **Identity, Roles & Anti-Forgery**: Cookie authentication with `Admin` / `Member` / `Trainer` roles, admin-only management controllers, lockout on failed logins, inactive-account blocking, and `[ValidateAntiForgeryToken]` on every POST action.
- 🧾 **Atomic Account Creation**: Registration and admin-side member/trainer creation run inside a single transaction, so an `AppUser` is never left behind without its profile (and vice versa).
- ⚡ **Dynamic Cascading Dropdowns**: AJAX/Fetch-driven dropdowns (e.g., trainers filtered by the selected session category).
- 🛡️ **Result Pattern Validation**: Business-flow failures are returned as structured `Result` objects with error messages and property names instead of thrown exceptions, then surfaced through `ModelState`.
- 🕒 **EF Core Interceptors (Soft Delete & Auditing)**: A custom `AuditColumnsInterceptor` maintains `CreatedAt` / `UpdatedAt` and performs soft deletion (`IsDeleted`, `DeletedAt`).
- 👥 **Member & Trainer Management**: Full CRUD, photo upload, health records, and specialization tracking.
- 💳 **Membership Lifecycle**: Plan assignment with overlap prevention (a member cannot hold two memberships covering the same period) and exclusive end-date semantics.
- 📅 **Session Scheduling & Bookings**: Capacity enforcement under a row lock, duplicate-booking prevention, schedule-conflict detection, completed-session rejection, and membership coverage checked **on the session's day** (not on the booking day).
- 🌱 **Automated Migrations & Idempotent Seeding**: Migrations are applied and roles/plans/categories/demo users/health records are seeded on startup, without duplicating data on restarts.
- 🖼️ **Hardened Image Storage**: `ImageService` validates category whitelist, size limit, allowed extensions **and the real file signature (magic bytes)**, writes to a temp file then atomically moves it, rejects path traversal in storage keys, and serves files through `/images/{category}/{fileName}` with the correct content type.
- 📝 **Structured Logging**: Serilog to console and rolling daily files under `logs/`.

---

## 🏛️ Architecture & Design Patterns

The project follows the **3-Tier / Layered Architecture** to keep concerns separated, scalable, and testable:

```mermaid
graph TD
    subgraph Presentation Layer [GymManagementSystem.PL]
        PL_Controllers[Controllers & Razor Views]
        PL_Partials[Shared Scripts & Partial Views]
    end

    subgraph Business Logic Layer [GymManagementSystem.BLL]
        BLL_Services[Application Services]
        BLL_ViewModels[ViewModels & DTOs]
        BLL_Mapping[Mapping Extensions]
        BLL_Common[Result Pattern & Enums]
    end

    subgraph Data Access Layer [GymManagementSystem.DAL]
        DAL_UOW[Unit of Work]
        DAL_Repos[Generic & Specific Repositories]
        DAL_Interceptors[Audit & Soft-Delete Interceptors]
        DAL_Context[GymContext & EF Core Migrations]
        DAL_Models[Domain Entities & Configurations]
        DAL_Identity[AppUser, AppRole & Seeders]
    end

    subgraph Infrastructure
        INF_Images[Image Storage Service]
    end

    subgraph Database
        DB[(SQL Server Database)]
    end

    PL_Controllers --> BLL_Services
    PL_Controllers --> INF_Images
    BLL_Services --> DAL_UOW
    DAL_UOW --> DAL_Repos
    DAL_Repos --> DAL_Context
    DAL_Context --> DAL_Interceptors
    DAL_Context --> DB
```

### Patterns & Concepts Implemented

1. **Repository & Unit of Work**: Business services never touch `GymContext` directly; they go through `IUnitOfWork`, which also exposes `BeginTransactionAsync`, `Detach`, and `CompleteAsync`.
2. **Result Pattern**: Every business method returns `Result` / `Result<T>` with `IsSuccess`, `ErrorMessage`, and `PropertyName`, which controllers map to `ModelState`.
3. **Transactions with Compensation Fallback**: `AccountService.CreateWithAccountAsync` wraps account + profile creation in one transaction. When the provider cannot open one (non-relational, e.g. the in-memory test provider), it detaches the pending profile and deletes the account manually so no orphan rows remain.
4. **EF Core Interceptors**: `AuditColumnsInterceptor` stamps audit columns and converts deletes into soft deletes on save.
5. **Manual Mapping Extensions**: Explicit entity → ViewModel mapping in `BLL/Mapping` (no reflection-based mapper).
6. **Modular Razor Partials & Scripts**: Shared UI pieces such as `_SessionScriptsPartial.cshtml` and `_ValidationScriptsPartial.cshtml`.

---

## 🗂️ Domain Models

| Entity | Description |
| :--- | :--- |
| **`User`** | Abstract base for gym profiles; carries `Name`, `Email`, `Phone`, `Gender`, `Address`, `Photo`, and `AppUserId`. |
| **`Member`** | Member profile with `JoinDate` and related health records and memberships. |
| **`Trainer`** | Trainer profile with `HireDate` and `Speciality`. |
| **`Plan`** | Membership package: `DurationDays`, price, and active flag. |
| **`Membership`** | Links a member to a plan with `StartDate` and an **exclusive** `EndDate`. |
| **`Session`** | A scheduled training session with `Capacity`, `StartDate`/`EndDate`, category, and trainer. |
| **`Category`** | Session types (e.g., Strength, Cardio, Yoga, CrossFit, Bodybuilding). |
| **`Booking`** | Reservation of a member in a session, with attendance tracking and soft delete on cancellation. |
| **`HealthRecord`** | Fitness metrics for a member: height, weight, blood type, medical conditions, goals. |
| **`AppUser` / `AppRole`** | ASP.NET Core Identity account (`IsActive`) and role entities. |
| **`BaseEntity`** | `ID`, `CreatedAt`, `UpdatedAt`, `IsDeleted`, `DeletedAt` for every aggregate root. |

---

## 🔐 Authentication & Roles

| Role | Access |
| :--- | :--- |
| **Admin** | Full management: members, trainers, plans, sessions, session schedules, memberships, bookings and attendance. |
| **Member** | Self-registration (`/Account/Register`) creates the profile with this role; the role is seeded and enforced but no member-only area exists yet. |
| **Trainer** | Seeded on trainer accounts and assigned by `AccountService`; no trainer-only area exists yet. |

All management controllers (`Member`, `Trainer`, `Session`, `Membership`, `Plans`, `SessionSchedule`) are decorated with `[Authorize(Roles = AppRoles.Admin)]`; `Home` and the `Account` sign-in pages are the only anonymous entry points.

Details worth knowing:

- Cookie paths are configured in `Program.cs` (`/Account/Login`, `/Account/Logout`, `/Account/AccessDenied`).
- `AccountController.Login` blocks **inactive** accounts (`AppUser.IsActive == false`) and uses lockout on repeated failures.
- Post-login redirects go through `Url.IsLocalUrl` to prevent open redirects.
- `Logout` is a POST action with `[Authorize]` + `[ValidateAntiForgeryToken]`; `Login`/`Register` are explicitly `[AllowAnonymous]`.

---

## 📅 Membership Date Rules

`Membership.EndDate` is **exclusive** — it represents the first instant at which the membership is no longer valid:

```text
active?   StartDate <= moment < EndDate
overlap?  existing.StartDate < new.EndDate && existing.EndDate > new.StartDate
```

Consequences that are enforced in code and covered by tests:

- For bookings, coverage is compared **per calendar day**, not per instant: a session at 18:00 on the membership's last day is allowed even if `EndDate` is 08:00 that same day.
- A membership whose `EndDate` is midnight at the start of the session's day does **not** cover that day.
- Creating a membership is rejected when the new period overlaps any existing one (including a future membership), not only when the member is currently active.

---

## 💻 Tech Stack

- **Framework**: [.NET 8.0](https://dotnet.microsoft.com/) (C# 12)
- **Web App**: ASP.NET Core MVC (Razor Views, Bootstrap 5, Bootstrap Icons)
- **Auth**: ASP.NET Core Identity (EF Core stores, roles, lockout)
- **ORM**: Entity Framework Core 8.0 (interceptors, migrations, configurations)
- **Database**: Microsoft SQL Server
- **Logging**: Serilog (console + rolling file sink)
- **Client Scripting**: Vanilla JavaScript (async/await, Fetch API) & jQuery Validation
- **Tests**: xUnit, EF Core InMemory provider
- **Architecture**: N-Tier (PL, BLL, DAL, Infrastructure) with Unit of Work and Repository patterns

---

## 🚀 Getting Started

### 1️⃣ Prerequisites

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [SQL Server / LocalDB](https://www.microsoft.com/sql-server/) running locally
- [Visual Studio 2022](https://visualstudio.microsoft.com/) or [VS Code](https://code.visualstudio.com/)

### 2️⃣ Clone the Repository

```bash
git clone https://github.com/Mary-Raafat/GymManagementSystemMVC.git
cd GymManagementSystemMVC
```

### 3️⃣ Configure the Database Connection

`GymManagementSystem/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.;Database=GymCore;Trusted_Connection=True;TrustServerCertificate=True;"
  },
  "ImageStorage": {
    "Path": "D:\\GymUploads"
  }
}
```

> ⚠️ Change `ImageStorage:Path` to an existing writable folder on your machine (or create `D:\GymUploads`). Image uploads fail if the directory does not exist.

### 4️⃣ Build, Run & Test

```bash
# Restore dependencies
dotnet restore

# Build the solution
dotnet build GymManagementSystemMVC.sln

# Run the MVC project — migrations and seed data apply automatically on startup
dotnet run --project GymManagementSystem/GymManagementSystem.PL.csproj

# Run the test suite
dotnet test GymManagementSystem.Tests/GymManagementSystem.Tests.csproj
```

On startup `Program.cs` applies pending migrations and then runs `DataSeeder`, which seeds roles, plans (from `plan.json`), categories, demo users, and health records — every seeder is idempotent, so restarting the app will not duplicate data.

---

## 👤 Default Seeded Accounts

All seeded accounts share the password **`P@ssw0rd123`**.

| Role | Email |
| :--- | :--- |
| Admin | `admin@gym.com` |
| Member | `ahmed@gmail.com`, `sara@gmail.com`, `omar@gmail.com` |
| Trainer | `trainer1@gmail.com`, `trainer2@gmail.com` |

The admin account is seeded independently of the demo profiles: it is created (and given the `Admin` role) even if the gym tables already contain data, and it is never duplicated on subsequent runs.

> 🔐 These credentials and the shared password are hard-coded in the seeders for course/demo purposes. Replace them with configuration or user secrets before deploying anywhere real.

---

## 🧪 Testing

Tests live in **`GymManagementSystem.Tests`** and run against EF Core's **InMemory provider** through `TestHost`, which builds its own DI container (a fresh database per test instance).

| File | What it covers |
| :--- | :--- |
| `TestHost.cs` | Shared test harness: InMemory `GymContext`, `IdentityCore` + roles, `IUnitOfWork`, `IAccountService`, `ISessionScheduleService`. |
| `RegistrationTests.cs` | Registration creates login + member + role; duplicate email/phone rejected; weak password rolls back **everything** (asserts row counts, not just the result flag). |
| `BookingRulesTests.cs` | Booking rules: no membership, expired membership, future membership, completed session, full capacity, double booking, happy path. |
| `AuthorizationTests.cs` | Reflection checks that management controllers require the `Admin` role, every POST action carries `[ValidateAntiForgeryToken]`, and login/register remain anonymous. |
| `CriticalFixesTests.cs` | Regression locks: admin seeding with pre-existing data + idempotency, and the exclusive `EndDate` behaviour on the last membership day. |

```bash
dotnet test GymManagementSystem.Tests/GymManagementSystem.Tests.csproj --nologo
```

**Scope of what these tests prove:** business rules in the BLL. They run in-memory, so they do **not** validate transactions, foreign keys, unique indexes, or concurrency — see [Known Limitations](#-known-limitations).

---

## 📁 Project Structure

```text
GymManagementSystem/
├── 📄 README.md                              # Project documentation
├── 📄 GymManagementSystemMVC.sln             # Solution file
├── 📄 global.json                            # SDK pinning
│
├── 📂 GymManagementSystem/                   # Presentation Layer (PL - ASP.NET Core MVC)
│   ├── 📂 Controllers/                       # Account, Home, Image, Member, Membership, Plans, Session, SessionSchedule, Trainer
│   ├── 📂 Views/                             # Razor views & partials
│   ├── 📂 wwwroot/                           # Static assets (CSS, JS, vendor libraries)
│   └── 📄 Program.cs                         # Entry point, Serilog, Identity cookie paths, migrate + seed
│
├── 📂 GymManagementSystem.BLL/               # Business Logic Layer
│   ├── 📂 Services/                          # Account, Member, Membership, Plan, Session, SessionSchedule, Trainer (+ interfaces)
│   ├── 📂 ViewModels/                        # Form and display models
│   ├── 📂 Mapping/                           # Entity → ViewModel extensions
│   ├── 📂 Common/                            # Result pattern, enums, helpers
│   └── 📄 ServiceCollectionExtensionsBLL.cs  # BLL DI registration
│
├── 📂 GymManagementSystem.DAL/               # Data Access Layer
│   ├── 📂 Dbcontexts/                        # GymContext
│   ├── 📂 Configurations/                    # EF Core entity configurations
│   ├── 📂 Models/                            # Entities + value objects (Address)
│   ├── 📂 Identity/                          # AppUser, AppRole, AppRoles
│   ├── 📂 Interfaces/                        # Repository + Unit of Work contracts
│   ├── 📂 Repositories/                      # Generic and specific repositories, UnitOfWork
│   ├── 📂 Interceptors/                      # Audit & soft-delete interceptor
│   ├── 📂 Migrations/                        # EF Core migrations
│   ├── 📂 Enums/                             # Gender, Speciality, BloodType, AccountKind
│   ├── 📂 DataSeeding/                       # Role, Plan, Category, User, HealthRecord seeders + plan.json
│   └── 📄 ServiceCollectionExtensionsDAL.cs  # DAL DI registration
│
├── 📂 Infrastructure/                        # Cross-cutting infrastructure
│   ├── 📄 ImageService.cs                    # Validated file storage for profile images
│   └── 📄 ServiceCollectionExtensionInfrastructure.cs
│
└── 📂 GymManagementSystem.Tests/             # xUnit test project
    ├── TestHost.cs
    ├── RegistrationTests.cs
    ├── BookingRulesTests.cs
    ├── AuthorizationTests.cs
    └── CriticalFixesTests.cs
```

---

## ⚠️ Known Limitations

- **Tests use the InMemory provider**: no real transactions, foreign keys, unique indexes, or row locks. The SQL Server transaction/lock paths in `AccountService` and `SessionScheduleService` still need integration tests against a real database.
- **No HTTP-level tests yet**: controllers, routing, model binding, and actual authorization/anti-forgery enforcement are not exercised by the current suite (`AuthorizationTests` inspects attributes only).
- **Demo credentials**: the shared seed password `P@ssw0rd123` is hard-coded.
- **Hard-coded image path**: `ImageStorage:Path` ships as `D:\GymUploads` and must be adjusted per machine.
- **UTC vs local time**: memberships are compared with `DateTime.UtcNow` while some seeded dates use `DateTime.Now`; unify the convention before relying on exact midnight boundaries in production.
- **Seed assumptions**: `HealthRecordSeeder` indexes the three demo members directly, so it expects the demo member profiles to exist (a database whose members were removed while health records were empty would fail on startup).

---

<p align="center">
  Crafted with ❤️ for <b>MVC Course</b>
</p>
