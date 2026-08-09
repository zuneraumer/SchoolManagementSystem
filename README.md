# School Management System

ASP.NET Core MVC (.NET 10) school administration app with Identity authentication for **Admin** and **Student** roles, EF Core + SQL Server, centralized email (templates, SMTP, queue, schedules), and automatic migrations/seeding on startup.

## Features

- Admin and student login (hashed passwords via ASP.NET Identity)
- Admin-managed student credentials and student dashboard
- Centralized email templates, SMTP configuration, queue, and schedules
- Secure forgot/reset password with emailed single-use tokens
- Background email worker with retries and exponential backoff

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- SQL Server or SQL Server Express
- SMTP provider (for outbound email)

## Configuration

Copy values from `.env.example`:

```text
ConnectionStrings__DefaultConnection=Server=...;Database=SchoolManagmentDb;...
ADMIN_EMAIL=admin@example.com
ADMIN_PASSWORD=ChangeThisPassword1!

SMTP_HOST=smtp.example.com
SMTP_PORT=587
SMTP_USERNAME=school@example.com
SMTP_PASSWORD=secure-password
SMTP_FROM_EMAIL=school@example.com
SMTP_FROM_NAME=School Management System
SMTP_ENABLE_SSL=true
PasswordReset__ExpirationMinutes=45
```

**SMTP priority:** when all required `SMTP_*` environment variables are set, they override the active database `EmailConfigurations` row. Otherwise the active DB configuration is used. SMTP passwords in the database are encrypted with ASP.NET Data Protection and never displayed.

Default email templates are seeded only when missing and are never overwritten on restart.

## Admin email UI

- `/EmailSettings` — overview
- `/EmailSettings/Configuration` — SMTP settings + test email
- `/EmailSettings/Schedules` — scheduled jobs
- `/EmailSettings/Queue` — pending/sent/failed + retry
- `/EmailTemplates` — create/edit/preview/activate templates

## Password reset

- `/Account/ForgotPassword` (admin or student account type)
- `/Account/StudentForgotPassword`
- `/Account/ResetPassword?token=...`

Students need a real contact email on their profile to receive reset links (Identity uses a synthetic `@students.local` address for login identity only).

## Run

```bash
dotnet restore SchoolManagment.csproj
dotnet run --project SchoolManagment.csproj --launch-profile https
```

## Tests

```bash
dotnet test SchoolManagment.Tests/SchoolManagment.Tests.csproj
```
