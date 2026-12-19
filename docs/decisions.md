# Decisions & trade-offs

A running log of design decisions. Each entry says what was decided and why.

## Project setup

### One API project with feature folders, plus a test project

`src/BalloonBooking.Api` holds everything, organized by feature folders (`Data/`, later `Features/...`). `tests/BalloonBooking.Api.Tests` is there for unit tests of the tricky rules (availability, season wrap-around, pricing).
The app is small and timeboxed. Separate Domain/Infrastructure projects would add wiring without a real benefit here.

### Minimal APIs instead of controllers

Endpoints are grouped per feature with route groups and typed results. Less ceremony than controllers, and it fits feature folders naturally.

### Config: appsettings for local dev, environment variables in Docker

`appsettings.Development.json` has a localhost connection string, so `dotnet run` works against the Postgres from Docker Compose. In Docker, compose sets `ConnectionStrings__Default`, which overrides it.
Every compose variable has a default (`${VAR:-default}`), so `docker compose up` works on a fresh clone without a `.env` file (the brief asks for no setup friction). `.env.example` lists what can be overridden.

### Migrations applied on startup

The API runs `Database.MigrateAsync()` before it starts listening, so `docker compose up` gives a ready database.
That's fine with a single instance. With several instances, migrations would move to a separate step (migration bundle or a CI job).

### Health check includes the database

`/health` uses the built-in health checks with an EF Core `DbContext` check: `200 Healthy` when the database is reachable, `503 Unhealthy` when it isn't.

## Data model

### Enums instead of lookup tables

Pricing mode, flight type, booking status and payment status are C# enums mapped with EF Core, not separate tables.
The code branches on these values, so adding a new one needs a code change anyway. Lookup tables would only add joins and seed data that must stay in sync with the code.

### Bookings are per day (`flight_date`), not time ranges

Every availability rule (pilot days off, one booking per balloon per day, seasons) works per day. Flight duration is a property of the flight, not of the booking. Time ranges would add overlap checks and timezone handling the requirements don't need.

### One booking per balloon per day, enforced by the database

`bookings` holds a denormalized `balloon_id` and has a **partial unique index** on `(balloon_id, flight_date) WHERE status IN (pending, confirmed)`.
A unique constraint can't reach through `flight_id → flights.balloon_id`, so without the copied column two concurrent requests for different flights of the same balloon could both succeed. The partial filter makes sure cancelled and expired bookings don't block the day.

### Seasonal flights repeat every year

Season start/end are stored on the flight as month + day (no year). If start is after end, the season wraps over New Year (e.g. Dec 1 → Feb 28).
Seasons live on the flight, not on the flight type, so different seasonal flights can have different seasons.

### Leap years and impossible season dates

A season boundary only has to exist in *some* year, so Feb 29 is valid. The season check compares `(month, day)` pairs, which handles leap years without special cases: a season ending Feb 29 ends on Feb 28 in a non-leap year, and one starting Feb 29 starts on Mar 1.
The database check only limits months to 1–12 and days to 1–31, so an impossible date like Feb 30 is left to app validation (the brief doesn't ask for more). A possible extra safety net is extending `ck_flights_season_range` with per-month limits (`day <= CASE month WHEN 2 THEN 29 WHEN 4, 6, 9, 11 THEN 30 ELSE 31 END`). `make_date(2000, month, day)` in a check would also work, but fails with a generic date error instead of a named constraint violation, and storing the boundaries as `date` with a dummy year would make every query ignore the year.

### Pilot day off blocks all of that pilot's balloons

`pilot_days_off` has a unique `(pilot_id, day_off)` and an optional reason. The availability query treats a pilot's day off as blocking every balloon they own.

### Passenger limits live on the flight

`min_passengers` and `max_passengers` are a business rule of each flight (e.g. a couples flight needs at least 2). A check constraint enforces `1 <= min <= max`. A basket capacity on the balloon was left out as unnecessary.

### Photos as a separate table

`balloon_photos` (url + sort order) instead of a blob column, because a balloon has a list of photos.

### Review profiles, not stored reviews

A balloon can optionally link to a `review_profiles` row (source, profile name, profile URL). The reviews themselves are fetched from the mocked third-party provider (TrustPilot) when a balloon is shown, not stored locally.

## EF Core mapping

### Table names come from DbSet names, with an explicit name where the plural is irregular

With the snake_case naming convention, a table is named after its `DbSet` property (`Pilots` → `pilots`), and only falls back to the class name when there is no `DbSet`.
`PilotDayOff` is the one exception: the class name would give `pilot_day_off`, while the intended name `pilot_days_off` only comes from the `PilotDaysOff` DbSet. Its configuration sets `ToTable("pilot_days_off")` explicitly, so renaming or removing the DbSet can never silently rename the table.

## Booking & payment

### Pending bookings hold the day, with an expiry

Creating a booking puts it in `pending` with an `expires_at` deadline. While pending and not expired it blocks the day (like a temporary seat hold). A successful payment moves it to `confirmed`. When the deadline passes it becomes `expired` and the day is free again.
Stale pending bookings are expired before a new booking is created (in the same transaction), so an expired hold never blocks a new customer.

### A booking can have many payments

`payments.booking_id` (one-to-many) instead of a join table, so a declined payment can be retried on the same booking.

### Money as `decimal`

Prices and amounts are `decimal(10,2)` everywhere (C# `decimal`, Postgres `numeric`), never floating point. Single currency for this project.

### Price snapshot on the booking

`bookings.total_price` is calculated when the booking is created (per passenger × passengers, or flat per flight), so later price changes don't change past bookings.

### Idempotent payments

Each payment request carries a client-generated UUID in an `Idempotency-Key` header, stored uniquely on `payments`. A repeated request (double click, client retry) returns the existing payment and doesn't charge twice.

## Customers

### Customers are matched by email

There is no authentication, so a customer is identified by email (unique). Booking again with the same email reuses the existing customer.
With real authentication this would be replaced by the authenticated user's identity.
