# Balloon Booking API

Backend for a hot-air balloon ride booking platform. Customers browse balloons and their flights, check availability for a date and group size, book a flight and pay for it. No UI: everything runs through the API.

> 🚧 Work in progress. Browsing, availability, booking and payment work; the Postman collection comes next.

## Features

- List balloons and view balloon details, including reviews from an external provider (mocked TrustPilot)
- List a balloon's flights and view a single flight
- Availability for a given **date** and **number of passengers**. Unavailable flights are still listed, with the reasons:
  - pilot day off
  - balloon already booked that day
  - outside the flight's season
  - group too small or too large
- Booking with a temporary hold, then payment through a mocked payment provider

## Tech stack

- .NET (ASP.NET Core Web API)
- PostgreSQL + EF Core
- Docker / Docker Compose
- Postman collection for testing the full flow

## Running

You need Docker. From the project root:

```
docker compose up --build
```

This starts PostgreSQL and the API, applies the migrations and adds demo data.

- API: http://localhost:8080
- API docs (Scalar): http://localhost:8080/scalar
- Health check: http://localhost:8080/health

If a port is already in use, copy `.env.example` to `.env` and change it there.

Demo bookings and days off are relative to the day the database was created. To start fresh, run `docker compose down -v` (this deletes the database) and then start again.

## Endpoints

| Endpoint | Returns |
|---|---|
| `GET /balloons` | all balloons |
| `GET /balloons/{balloonId}` | one balloon, with its reviews |
| `GET /balloons/{balloonId}/flights` | the balloon's flights |
| `GET /balloons/{balloonId}/flights?date=2027-06-15&passengers=2` | the same list, with availability for that date and group size |
| `GET /flights/{flightId}` | one flight |
| `POST /bookings` | a new pending booking, which holds the day for 15 minutes |
| `GET /bookings/{bookingId}` | one booking, with its status and hold deadline |
| `POST /bookings/{bookingId}/payments` | the payment; the booking is confirmed when it succeeds |

`date` (`yyyy-MM-dd`, today or later) and `passengers` go together. An unavailable flight looks like this:

```json
"availability": { "reasons": ["out_of_season", "group_too_large"], "isAvailable": false }
```

To book a flight:

```json
{
  "flightId": 1,
  "flightDate": "2027-06-15",
  "passengers": 2,
  "firstName": "Ana",
  "lastName": "Anić",
  "email": "ana@example.com",
  "phoneNumber": "+381 64 111 2222"
}
```

If the flight can't be booked, the response is `409` (the day is taken or the pilot is off) or `422` (group size or season), with the same `reasons` as above.

### Paying

1. Get a token for a card from the payment provider (see the test cards below).
2. Send it to `POST /bookings/{bookingId}/payments` with a new UUID in the `Idempotency-Key` header:

```json
{ "token": "tok_success" }
```

| Response | Meaning |
|---|---|
| `201` | paid, the booking is confirmed |
| `202` | the result is unknown: send the same request again, with the same key |
| `402` | declined: try again with a new key |
| `409` | the booking is expired, cancelled or already paid, or another payment is in progress |
| `422` | the token was refused, or the key belongs to another booking |

Error responses have a `code` with the exact reason.

### Test cards

The payment provider is mocked. Send a card to `POST /mock/payments/v1/tokens` to get a token (any future expiry date and any 3-digit `cvc`):

```json
{ "cardNumber": "4242424242424242", "expiryMonth": 12, "expiryYear": 2030, "cvc": "123" }
```

| Card number | What happens when it's charged |
|---|---|
| `4242424242424242` | succeeds |
| `4000000000000002` | declined |
| `4000000000009995` | declined, insufficient funds |
| `4000000000000500` | provider error, nothing is charged |
| `4000000000000408` | charged, but the provider answers too late |

## Tests

You need the .NET 10 SDK, and Docker running (the booking tests start a temporary PostgreSQL):

```
dotnet test
```

## Documentation

- [`docs/brief.pdf`](docs/brief.pdf): project brief
- [`docs/schema.dbml`](docs/schema.dbml): database schema (created with [dbdiagram.io](https://dbdiagram.io))
- [`docs/ER_Diagram.png`](docs/ER_Diagram.png): ER diagram
- [`docs/decisions.md`](docs/decisions.md): design decisions and trade-offs
