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

### Scalar for browsable API docs, Development only

The built-in OpenAPI document (`/openapi/v1.json`) is shown with Scalar (`Scalar.AspNetCore`) at `/scalar`. Since .NET 9 the template no longer ships Swagger UI, and Scalar is a common replacement: one package, two lines, useful while building and for a reviewer who wants to see the contract without importing anything.
It's mapped only in Development, next to `MapOpenApi()`. The Postman collection stays the deliverable for walking through the full flow; Scalar is a reference view, not a replacement for it.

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

### Review profiles store the provider's id (`external_id`)

`review_profiles.external_id` holds the id the provider uses for the business (TrustPilot's business unit id), unique per source. The client asks the provider by that id.
Rejected: deriving the id from `profile_url`. It needs no migration, but ties our calls to the format of a URL that is meant for people, and hides the dependency. An explicit column makes it clear what the integration depends on and can be validated on its own. It was added in a separate migration, after the initial schema.
The generated migration was edited by hand. As generated, it gave existing rows an empty default, so every existing profile would have collided on the unique `(source, external_id)` index. The migration instead adds the column as nullable, fills existing rows with a unique placeholder (`unresolved-<id>`; a migration can't ask the provider for real ids, and the provider answers an unknown id as "not found", so those reviews show as `unavailable` until fixed), then makes it `NOT NULL`. A fresh database is seeded with real ids.

## EF Core mapping

### Entities in `Data/Entities`, configuration in `Data/Configurations`

Entities are plain classes without business logic, so they live next to the `DbContext`. Each entity has its own `IEntityTypeConfiguration<T>` (lengths, relationships, indexes, check constraints), picked up with `ApplyConfigurationsFromAssembly`. That keeps `AppDbContext` small and each table's rules in one file.

### Shared `Entity` base with automatic timestamps

Every table has `id`, `created_at` and `updated_at`, so they live on an abstract `Entity` base class (not mapped as an entity itself, so no table inheritance). `AppDbContext` sets the timestamps in `SaveChanges`/`SaveChangesAsync`, so no endpoint touches them, and an update can't overwrite `created_at`.
The clock is an injected `TimeProvider`, so tests can use `FakeTimeProvider` (booking expiry depends on "now").
`ExecuteUpdate`/`ExecuteDelete` bypass `SaveChanges` and must set `updated_at` themselves.

### snake_case names via `EFCore.NamingConventions`

`UseSnakeCaseNamingConvention()` turns `FlightDate` into `flight_date` for tables, columns, keys and indexes. Postgres folds unquoted names to lowercase, so PascalCase names would need quotes in every raw query. The package replaces mapping each name by hand.

### Native Postgres enums

The four enums are Postgres enum types (`CREATE TYPE booking_status AS ENUM ...`), mapped with Npgsql's `MapEnum`. The database rejects unknown values and SQL stays readable (`status IN ('pending', 'confirmed')`), unlike int-mapped enums that silently break when the C# enum is reordered.
Adding a value needs a migration, which is a plus: changes show up in the migration history. Postgres can't easily remove or rename an enum value (the type has to be recreated).

### Table names come from DbSet names, with an explicit name where the plural is irregular

With the snake_case naming convention, a table is named after its `DbSet` property (`Pilots` → `pilots`), and only falls back to the class name when there is no `DbSet`.
`PilotDayOff` is the one exception: the class name would give `pilot_day_off`, while the intended name `pilot_days_off` only comes from the `PilotDaysOff` DbSet. Its configuration sets `ToTable("pilot_days_off")` explicitly, so renaming or removing the DbSet can never silently rename the table.

### Money precision set once by convention

`ConfigureConventions` maps every `decimal` to `numeric(10,2)`, so a new money column can't forget its precision.

### String lengths

Short text has a max length (names 100, email 254 (the maximum length of an email address), phone 32, titles 200, URLs 2048, review source 50, provider reference 100). Descriptions and the day-off reason are unbounded `text`. Limits keep garbage out of the database; the exact numbers aren't critical.

### Composite foreign key keeps the copied `balloon_id` honest

`bookings (flight_id, balloon_id)` references `flights (id, balloon_id)`, backed by an extra unique key on `flights`. The database guarantees a booking's copied `balloon_id` is its flight's real balloon, so the one-booking-per-balloon-per-day index can't be bypassed by a bug.
Side effect: EF Core treats key columns as read-only, so a flight can't be moved to another balloon. That's intended, since a flight belongs to its balloon.

### Emails are lowercased, and the database checks it

Customers are matched by email, so the app lowercases emails before saving. A check constraint (`email = lower(email)`) makes the database refuse anything else, so the unique index can't be bypassed by different casing (`Ana@x.com` vs `ana@x.com`). Chosen over `citext` or a `lower(email)` index, which would hide the problem instead of keeping the data clean.

### Delete behaviour: cascade only for children that can't exist alone

Photos and pilot days off cascade with their parent. A balloon's review profile link is set to null when the profile is deleted. Everything else (balloons, flights, bookings, payments, customers) is `RESTRICT`, so a delete can never silently wipe out bookings or payment history.

### Soft delete considered, deferred

Nothing in the brief deletes data (catalogue data comes from seeding), so there's no soft delete for now. If management endpoints are added later: a `deleted_at` column on the catalogue tables only (pilots, balloons, flights, photos, review profiles, days off), a named EF Core query filter, and unique indexes made partial (`WHERE deleted_at IS NULL`). Never on bookings and payments, which have their own lifecycle through status, and not on customers, where a real "delete me" request (GDPR) means actually deleting or anonymizing.
`RESTRICT` on foreign keys stays the safety net against accidental hard deletes.

### Extra check constraints

Besides the rules from the data model (passenger range, season fields), the database checks `flights.price > 0`, `bookings.passengers >= 1`, `bookings.total_price >= 0` and `payments.amount > 0`. They're cheap and catch bugs that slip past validation.

## Seed data

### Seeding with `UseAsyncSeeding`, Development only

Demo data is added with EF Core's `UseSeeding`/`UseAsyncSeeding` (the standard since EF Core 9), which runs right after migrations. It's plain C# with navigations, so ids, foreign keys and timestamps are filled in automatically. `HasData` was rejected: it hardcodes ids and timestamps into migrations and is meant for static reference data.
It seeds only when the database has no pilots, so a restart doesn't duplicate anything; `docker compose down -v` resets and reseeds. Both the sync (used by `dotnet ef database update`) and async (used on startup) callbacks call one shared method.
Seeding is configured only when the environment is Development. A production database would never get demo data.

### Relative dates in the seed

Days off and bookings are relative to the day of seeding (today + 7, today + 10, …), so the demo scenarios stay in the future whenever the project is run. Dates are fixed once the database is created, so a long-lived volume slowly drifts into the past; `down -v` refreshes it.

### The seed covers every availability case

Pricing per passenger and per flight; a couples flight with min 2; a summer seasonal flight and one wrapping New Year; a pilot with two balloons and a day off (blocks both); a confirmed booking (blocks its balloon for every flight that day) and a cancelled one (doesn't block); a balloon with a review profile and one without. Review profile URLs look real but point to made-up businesses, so the mocked reviews are never attached to a real company.

### Npgsql type reload before seeding

On a fresh database Npgsql loads the database's types when it first connects, before the migration creates the enum types. Seeding runs inside the same `Migrate` call, so it reloads the types first, otherwise inserting an enum value fails.

### Mocks and demo data are for development only

The seed data, the mocked payment provider and the mocked review provider exist because the brief asks for a self-contained demo. A production app would have neither: catalogue data comes from real management flows, and the mocks would be replaced by real integrations behind the same interfaces.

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

Each payment request carries a client-generated UUID in an `Idempotency-Key` header, stored uniquely on `payments`. A repeated request (double click, client retry) returns the existing payment and doesn't charge twice. If that payment is still `pending`, its result was never learned, so the provider is asked again with the same key.

### Flights can't be free

`flights.price` must be greater than 0 (it was `>= 0`). A payment must be more than 0, so a free booking could never be paid and would always expire. Rejected: confirming free bookings immediately, an extra path the brief doesn't ask for.

### A `BookingService` for the logic, the endpoint only does HTTP

Creating a booking checks the rules, expires old holds, finds the customer, sets the price and handles a race, so it lives in `BookingService` instead of the handler. The service returns a `CreateBookingResult` (created, flight not found, unavailable with reasons) and knows nothing about status codes; the endpoint maps each result to a response. These outcomes are expected, so they are return values, not exceptions.
It uses `AppDbContext` directly and has no interface, since there is only one implementation. Plain queries stay in the handlers. Pricing is a small static class (`BookingPrice`), like `FlightAvailability`.

### The hold is 15 minutes, set in configuration

`Bookings:HoldMinutes`, validated on startup like the review settings.

### Reading a booking works out `expired`

A hold that ran out keeps the stored status `pending` until someone else books that day. `GET /bookings/{bookingId}` compares the deadline and shows `expired`, without saving it, so a `GET` never changes data.
Rejected: returning the stored status (every client would have to compare `expiresAt` itself) and a background job that updates old holds (another moving part, and still a little late).

### The index decides who gets the day

The availability check runs first and gives complete reasons, but two requests can both pass it. The partial unique index then refuses the second insert, and the service turns that one constraint violation into `already_booked`. Any other database error stays an error.
The index can't look at the clock, so an expired hold for that balloon and day is marked `expired` in the same transaction, before the insert.

### The customer is inserted with `ON CONFLICT DO NOTHING`

Two simultaneous first bookings with the same email would both find no customer, and the second insert would fail on the unique email. `INSERT ... ON CONFLICT (email) DO NOTHING`, followed by a select, handles that without a retry. EF Core has no equivalent, so it's the one raw SQL statement here; the values are sent as parameters.

### Card details go to the provider, we only get a token

The customer sends the card to the provider, gets a token and sends us only the token, as with Stripe. Our API never sees a card number, so it can't leak or log one, and stays out of most of the card security rules (PCI DSS). It costs one more call in the Postman walkthrough. Rejected: raw card details to our API, which is fewer calls but something a real system avoids.

### The payment provider mock

Real HTTP endpoints in the same app, like the review mock: `POST /mock/payments/v1/tokens` and `POST /mock/payments/v1/charges`. A declined charge is a `402` with a decline code. The test card decides the outcome, so every case can be shown on demand; any other number is rejected.
A real integration would test against the provider's own test mode (Stripe has one). It needs an account and network access, while the brief asks for a mock and a project that runs with one command.

### A timeout means "unknown", not "failed"

The timeout card is charged before the mock starts its slow answer. The caller gives up without knowing the result, which is the hard case in real payments. Repeating the request with the same idempotency key returns the original charge at once. A mock that times out without charging would hide the problem idempotency keys exist for.
The key also covers declined charges (paying again needs a new key), and reusing a key for another card or amount is refused.

### The payment client has four results

`PaymentClient` returns `Succeeded`, `Declined`, `Failed` (the provider refused the request, nothing was charged) or `Unknown`. `ReviewsClient` returns `null` for every problem, but here the difference decides whether the customer may pay again.
Everything that doesn't clearly say what happened is `Unknown`: a timeout, a connection error, a `5xx`, unreadable JSON, or a status code and body that disagree. Our mock never charges on a `500`, but a real provider doesn't promise that, and treating it as failed could charge the customer twice. The cost is that the customer has to repeat the same payment before trying another card.
A `4xx` is `Failed`, except `408`, `409` and the error `idempotency_key_reused`: there, an earlier request with the same key may have charged the card. For the same reason the mock checks the key before the token.

### No automatic retry of payments

The client reports `Unknown` and the caller repeats the payment with the same key. Retrying inside the client would hide short outages, but makes the customer wait longer and needs a library or our own loop. Same choice as for reviews.

### The payment client is also tested against the mock

Besides the fake `HttpMessageHandler` tests, a few tests run the client against the mock over real HTTP. They have separate records for the same JSON, so only running them together shows that they match.

### Paying happens in three parts

`PaymentService` saves the payment as `pending`, charges the card, then saves the result and confirms the booking. The charge runs outside any database transaction, so a slow provider never keeps rows locked. If the app stops in between, the payment stays `pending` and a repeated request picks it up.
Once the charge starts, the customer closing the page no longer cancels anything: the card may be charged, so the result has to be saved.
Requests for the same booking take turns with a row lock (`SELECT ... FOR UPDATE`, raw SQL because EF Core has no equivalent).

### One active payment per booking

An idempotency key only stops repeats of the same request. Two payments with different keys could both charge one booking, so a partial unique index allows one `pending` or `succeeded` payment per booking. The service checks this first and answers `payment_in_progress` or `already_paid`; the index is the guarantee behind it.

### Starting a payment extends the hold

At least 5 minutes (`Bookings:PaymentHoldMinutes`) are left when a payment starts, so nobody can take the day during the charge or the first retries. Repeating a payment doesn't extend it again.

### A payment that succeeds after the hold ended

If nobody else booked the day, the booking is still `pending` in the database and gets confirmed. If someone did, it was marked `expired`: the payment is saved as `succeeded`, an error is logged for a manual refund, and the customer gets `409` with `day_lost`. It stays that way even if the other booking expires later, which keeps the rule simple. Automatic refunds are out of scope.
A customer who never repeats a payment with an unknown result may have been charged without us knowing. A real integration would close that gap with the provider's webhooks or a job that checks old pending payments.

### Status codes for payments

`201`: paid and confirmed. `202`: the result is unknown, repeat with the same key. `402`: declined. `422`: the provider refused the request, or the key belongs to another booking. `409`: the booking is expired, cancelled or already paid, or another payment is in progress. Every error has a `code`, because one status can have several causes. Rejected: always `201` with a status in the body, where a client could mistake a decline for a success.
A repeated request is answered from what is stored, so it gets the same answer. The provider's decline code (e.g. `insufficient_funds`) isn't stored, so it isn't returned.

### The mock remembers charges in memory

They are lost when the app restarts. Keeping them in our database would mix the provider's data with ours; a real provider has its own storage.

## Customers

### Customers are matched by email

There is no authentication, so a customer is identified by email (unique). Booking again with the same email reuses the existing customer, whose details are never updated by a booking (see below).
With real authentication this would be replaced by the authenticated user's identity.

### Contact details are stored on each booking

`bookings` has its own `contact_first_name`, `contact_last_name` and `contact_phone_number`: what the customer entered for that booking, like the price snapshot. Someone can book again with the same email but another phone number, and the pilot needs the number given for that flight. The customer row keeps the details from the first booking. The email isn't copied, because it's how the customer is found, so it's always the same.
Rejected: keeping only the customer's details (the new phone number would be silently lost) and overwriting them (it would change the contact on earlier bookings, and without authentication anyone who knows an email could change that customer's details).
The generated migration was edited by hand: it adds the columns as nullable, copies the details of existing bookings from `customers`, then makes them `NOT NULL`. As generated, existing bookings would have got empty strings.

## API endpoints

### Response DTOs per feature, never entities

Each feature folder has its own response records (e.g. `Features/Balloons/BalloonResponses.cs`). Endpoints never return EF entities: an entity carries every column and navigation (a pilot's email and phone would leak into a public list), navigations form cycles the JSON serializer can't handle (`Balloon → Flights → Balloon`), and the API contract would change silently with the schema.
Records hold plain values shaped for the response (`PilotName`, `CoverPhotoUrl`), not nested entities.

### Queries in named static handlers, projected with `Select`

Each endpoint is a named static method in the feature's `*Endpoints` class, with `AppDbContext` and `CancellationToken` injected as parameters. The route list stays easy to scan, and there is no service or repository layer for what is a single query.
Queries project straight into the response record with `Select`, so only the needed columns are loaded, without `Include`, and results aren't tracked. Logic that is real or reused (availability) will get its own class instead.

### Typed results

Handlers return `TypedResults` (`Ok<T>`, later `Results<Ok<T>, NotFound>`) instead of `IResult`. The OpenAPI document reads the responses from the method signature, so it can't drift from the code and no `.Produces<>()` is needed.

### Stable ordering

Lists always have an explicit `OrderBy` (balloons by id), because SQL doesn't guarantee row order otherwise. The balloon's cover photo is the one with the lowest `sort_order`, with the photo id as a tiebreaker, since `sort_order` is nullable and not unique.

### Shallow nesting for flights

A balloon's flights are listed at `GET /balloons/{balloonId}/flights`, a single flight lives at `GET /flights/{flightId}`. The balloon scopes the list, so it belongs in that URL; a flight id is already unique, so the detail URL doesn't need the balloon (no extra case for a flight requested under the wrong balloon, and the booking step only carries a `flightId`). The detail response includes `balloonId` to link back.
Both routes return flights, so both live in `Features/Flights`, even though one starts with `/balloons`.
An unknown balloon returns `404`, a balloon without flights returns `[]`. Route ids use `:int` constraints, so `/flights/abc` is a `404` instead of a binding error.

### Enums as snake_case strings in JSON

`JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)` is registered once with `ConfigureHttpJsonOptions`, so enums appear as `"per_passenger"`, the same labels as the Postgres enums. Strings are readable and don't break when the C# enum is reordered (same reason as the database mapping). The OpenAPI document uses the same options, so its enum schemas list the string values.

### Seasons as month/day objects

A flight's season is `{ "start": { "month": 6, "day": 1 }, "end": { "month": 7, "day": 31 } }`, and `null` for regular flights. It mirrors the stored month + day pairs without inventing a year, and keeps the fields typed instead of a string like `"06-01"` that clients would have to parse. Start after end means the season wraps over New Year, as in the data model.

### No pagination for now

The brief doesn't ask for it and the catalogue is small, so list endpoints return everything. If the catalogue grows, `page`/`pageSize` query parameters (or keyset pagination on the id) can be added; the list would then be wrapped in a paged response (items + total or next cursor), which is a breaking change for clients, acceptable while there are none.

### Balloon detail: pilot name only, no flights

`GET /balloons/{balloonId}` returns the title, description, pilot name, all photos and the reviews section; an unknown balloon returns `404`.
The pilot's email and phone stay out: customers book through the platform, not by contacting the pilot. Flights aren't repeated in the detail, because `GET /balloons/{balloonId}/flights` already lists them, and two shapes of the same list would have to be kept in sync.
Photos are a plain list of URLs (`photoUrls`), ordered like the cover photo (`sort_order`, then id). The schema has nothing else per photo; if a caption or alt text is ever added, they'd become objects.

### Project into an anonymous type when the response isn't only database data

When a response needs values that don't come from the database (the balloon's reviews), the query projects into an anonymous type with everything it needs, including fields that aren't in the response (the review profile URL), and the response record is built afterwards. The query still loads only the needed columns and stays untracked.

### Response-only enums live with their feature

Enums in `Data/Entities` are stored data: database columns mapped to Postgres enum types. An enum that only exists in the API, like `ReviewsStatus`, is worked out per request and never stored, so it lives in the feature's response file. Putting it next to the entities would suggest a column that doesn't exist and invite tying the database to an API detail, the same separation as DTOs vs entities.

### Every error response has a problem details body

`AddProblemDetails()` with `UseStatusCodePages()` gives error responses that would otherwise be empty (a `404`, an unparseable `date=abc`) the standard problem details JSON, so clients can read them the same way. `UseExceptionHandler()` does the same for unhandled exceptions: a generic `500` without internals, while the exception itself is logged. It is skipped in Development, where the developer exception page shows the stack trace instead.
ASP.NET Core rejects an unparseable parameter before the handler runs, so that `400` has no `errors` list naming the parameter, unlike our own validation. In Development its body also contains exception details; in Production it's just the title and status. Rejected: reading `date` as a string and parsing it by hand, which gives the exact format but loses the date type in the OpenAPI document.

### Request bodies use the built-in validation

`AddValidation()` checks the attributes on the request record before the handler runs and returns every failed field in one `400`. "Not in the past" is a custom attribute (`NotInPastAttribute`), which gets the clock from the validation context.
Required numbers and dates are nullable (`[Required] DateOnly?`). As a plain `DateOnly`, a missing date would become `0001-01-01` and be reported as "in the past" instead of "required".
Field names in `errors` are camelCase (`DictionaryKeyPolicy`), matching what the client sent. The flight list keeps its handwritten checks, because "both or neither" involves two parameters.

### Status codes for a booking that can't be made

`400`: the input is invalid by itself. `404`: the flight doesn't exist. `422`: valid input that breaks the flight's rules (`group_too_small`, `group_too_large`, `out_of_season`). `409`: conflicts with the current state of that day (`already_booked`, `pilot_day_off`).
With mixed reasons `422` wins, because the request would fail even if the day became free. `409` and `422` have the same body: problem details with a `reasons` list of the codes used by the flight list. Rejected: `409` for everything, which is simpler but hides what kind of problem it is.

### Bookings have integer ids and show no personal data

Ids are sequential and there is no authentication, so anyone can try them. The booking response leaves out the name, email and phone; the flight, date, price and status stay visible. Rejected: a random public reference, which can't be guessed but needs another column. Real authentication would solve it properly.

## Reviews

### Reviews are part of the balloon detail response

The brief shows reviews as part of a balloon's details, and a customer should see everything at a glance in one call. A separate `GET /balloons/{balloonId}/reviews` would keep the detail fast and database-only, but cost the client a second request.
The price is that the detail call now depends on an external service, so a provider failure must never fail the detail (see below).

### The reviews section always has an explicit status

`reviews` is never null. Its `status` is `available`, `not_linked` (the balloon has no review profile, no call is made) or `unavailable` (the provider failed or timed out). A `null` couldn't tell "no profile" apart from "provider down". On failure the detail still returns `200`, and the failure is logged, so an outage isn't hidden from us.
The section carries the profile URL (also when the provider is down, so the customer can still open the profile), the average rating, the total count and the latest few reviews, like a review widget. The rating is a `decimal`, so a value like 4.6 shows exactly.
The review records live in `Features/Balloons`, not a `Features/Reviews` folder: a feature folder owns its endpoints and their responses, and reviews have no endpoint of their own.

### The review provider mock is real HTTP

The mocked review provider is a set of HTTP endpoints in the same app, shaped like the real provider's API and left out of the API docs. Our code calls it through a typed `HttpClient` (`IHttpClientFactory`), so timeouts, error status codes and JSON parsing are real, not simulated, and swapping in the real provider means changing the base URL.
Rejected: an in-process fake class (simplest, but nothing about HTTP is exercised) and a separate mock container such as WireMock (most realistic, but another service, config and stub files to maintain). The mock runs inside the API, so `docker compose up` stays a single command.
It has one endpoint, `GET /mock/trustpilot/v1/business-units/{id}/reviews?perPage=`, returning the business unit summary (trust score, review count) and the latest reviews together. The real TrustPilot API splits these into two calls; one call means one point of failure per balloon detail and less code, for little loss in realism. It validates `perPage` (1–100) like a real API would.
The mock has its own records for the JSON it sends, and our client will have its own for what it reads, even though they look alike: in a real integration the provider owns its format, and the client only depends on the fields it uses.

### Mock failures are deterministic, and the seed covers every case

The mock decides its answer by the profile's `external_id`: known ids return reviews, one returns `404` (profile not found), one returns `500` (provider error), and one answers slower than our timeout. An unknown id is a `404`, as with a real provider.
The reviews themselves are fixed, hand-written data in `TrustpilotMockData`, not generated, so every run shows the same reviews and the mock stays easy to read.
Random failures were rejected: they would make the Postman walkthrough flaky. The seed has a balloon for each case, plus balloons without a profile (`not_linked`), so every status can be shown on demand.

### Plain timeout and try/catch, no resilience pipeline (yet)

The typed client has a short `HttpClient.Timeout`, and the client catches connection errors, timeouts, error status codes and invalid JSON, and turns them into `unavailable`. A cancellation by the caller is not caught: it means the request was aborted, not that the provider failed.
The client returns the provider's data or `null`, and logs the reason itself, since it's the only place that knows it (status code, timeout, invalid JSON). JSON is read strictly (`RespectNullableAnnotations`), so a response missing a required field counts as invalid instead of showing up later as a null.
The provider's data is mapped to our response in `Features/Balloons` (`BalloonReviewsResponse.Available`), not in the client: features depend on integrations, never the other way around.
`ReviewsOptions` (base URL, timeout) is validated on startup (`ValidateOnStart`), so a missing or malformed URL stops the app immediately instead of failing on the first balloon detail. In Development the URL points at the mock in the same app (`localhost:5099` with `dotnet run`, `localhost:8080` inside the container); outside Development it has to be configured, or the app won't start.
`Microsoft.Extensions.Http.Resilience` (retry, circuit breaker, timeouts) was considered and deferred: the explicit version keeps the error handling visible, and the handler can be added later without changing the client's callers. Caching the reviews is deferred for the same reason.

### The client is tested with a fake `HttpMessageHandler`

`HttpClient` itself isn't mocked: the tests replace only the handler underneath it (the part that does the network call), so the real timeout, URL building and JSON parsing run. It's one small class, so no mocking library is needed. The tests cover the cases the mock provider can't trigger (connection failure, invalid JSON, a caller cancelling) without a server or a 10-second wait.

### Integrations and mocks have their own folders

`Integrations/Reviews` holds the code that talks to the provider (typed client, options, the provider's JSON records). `Mocks/Trustpilot` holds the fake provider endpoints. Neither is a feature of our API: integrations are used by features, and mocks stand in for the outside world, so they stay out of `Features/`. A real provider would replace `Mocks/` without touching `Integrations/`.

## Availability

### The rules run in C#, not in SQL

`FlightAvailability` is a static class without database access: the caller looks up the facts (pilot day off, active booking) and the class returns every reason that applies. An empty list means the flight is available.
It can be unit tested without a database and reused when a booking is created. A balloon has only a few flights, so checking them in memory costs nothing. Rejected: one SQL query, where the season wrap-around and several reasons per flight would be hard to read and test.
This check informs the customer, it doesn't reserve anything. The partial unique index on `bookings` stays the guarantee against double booking.

### Availability extends the existing flight list

`GET /balloons/{balloonId}/flights` takes optional `date` and `passengers` query parameters instead of having a separate availability endpoint. It's the same list with more information, and a second endpoint would mean keeping two shapes of it in sync.
The parameters go together: both or neither, one alone is a `400`. No flight is ever filtered out; unavailable ones are returned with their reasons, as the brief asks.

### Availability is a nested object, `null` when not checked

Each flight in the list has `"availability": { "reasons": [...], "isAvailable": false }`, or `"availability": null` when the request had no date and passengers. One `null` clearly means "not checked"; flat fields would each need their own `null`.
`isAvailable` is computed from the reasons, so the two can't contradict each other.

### Reasons are enum codes

`pilot_day_off`, `already_booked`, `out_of_season`, `group_too_small`, `group_too_large`, without a message text. Clients can branch on them and word (or translate) them as they like. All reasons that apply are returned, not just the first.
The pilot's own note on a day off (`pilot_days_off.reason`) is private and never returned.

### Past dates are a `400`

A past date is bad input, not an unavailable flight. A UI would prevent picking one, but the backend has to validate it anyway. "Today" is the current UTC date, the same as in the seed.

### Invalid parameters return a validation problem

A failed check on `date` or `passengers` returns `400` with the standard validation problem body (`TypedResults.ValidationProblem`), which names each bad parameter: `"errors": { "passengers": ["..."] }`. The parameters are checked before the balloon is looked up, so bad input never reaches the database.
The checks are written by hand: "both or neither" and "not in the past" depend on each other and on the clock, and the built-in .NET 10 validation skips nullable value types like `DateOnly?` and `int?`.

### Expired holds don't block a day

An active booking is `confirmed`, or `pending` with `expires_at` in the future. The query compares the deadline itself, because an expired hold keeps the status `pending` until something updates it.

## Testing

### Booking tests run against a real Postgres (Testcontainers)

Expired holds and two customers racing for one day depend on a Postgres partial index, so an in-memory database would prove nothing. `Testcontainers.PostgreSql` starts a temporary Postgres, applies the real migrations and removes it afterwards. The cost is that `dotnet test` needs Docker running, which the project needs anyway.
The race test holds a rival's insert uncommitted until ours is waiting on it, so it hits the index every time instead of depending on luck. The Postgres setup is shared with the app (`UseAppDatabase`), so the tests can't use a different mapping.

### The Postman collection shows every case, not only successes

One folder per topic, with the happy path first, so the main journey can be followed without the error cases in between. Failures are included because the brief asks for mocks with realistic success and failure cases.
Three payment errors are only described: `booking_expired` and `day_lost` need a 15-minute hold to run out, and `booking_cancelled` needs a cancel endpoint. Rejected: test-only endpoints or a shorter hold just for the demo.

### The collection is a single exported JSON file

`postman/balloon-booking-api.postman_collection.json` (format v2.1) is one file to import, and Newman can run it from the command line. Rejected: Postman's folder format, which gives nicer git diffs but depends more on the Postman version.

### The collection finds its dates at run time

A script looks for the first free day, starting 30 days ahead, so the collection can be run repeatedly on the same database. Rejected: the seed's fixed offsets (today + 7, …). They drift once the database is a day old, and a second run would find its own booking on that day.
The search runs in the pre-request script of the availability request, so it also works when requests are sent one by one, not only in a full run.

### Newman runs through Docker

Docker is needed anyway, so the collection can be run from the command line without installing Node. A GitHub Actions run was left out, because the brief doesn't ask for it.
