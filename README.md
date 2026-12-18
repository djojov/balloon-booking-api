# Balloon Booking API

Backend for a hot-air balloon ride booking platform. Customers browse balloons and their flights, check availability for a date and group size, book a flight and pay for it. No UI: everything runs through the API.

> 🚧 Work in progress. The data model and design decisions are done; implementation is next.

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

_Coming soon:_ `docker compose up` with migrations and seed data applied automatically.

## Documentation

- [`docs/brief.pdf`](docs/brief.pdf): project brief
- [`docs/schema.dbml`](docs/schema.dbml): database schema (created with [dbdiagram.io](https://dbdiagram.io))
- [`docs/er-diagram.png`](docs/er-diagram.png): ER diagram
- [`docs/decisions.md`](docs/decisions.md): design decisions and trade-offs
