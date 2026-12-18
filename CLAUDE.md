# Balloon Booking API

Backend for a hot-air balloon booking platform. Read these before any work:

- docs/brief.pdf: requirements
- docs/schema.dbml: agreed data model
- docs/decisions.md: design decisions and their reasons

## How we work

- I'm building this step by step to learn and to refresh my .NET backend skills. Work on one step at a time; never jump ahead to features we haven't discussed.
- Before any non-trivial choice (structure, libraries, patterns, API shape), explain the options and trade-offs briefly and let me decide.
- Explain what you did and why after each step, concisely.
- When we make a new design decision, add it to docs/decisions.md in the same style.
- Keep it simple: no over-engineering (no MediatR, no full Clean Architecture, no repository pattern over EF Core unless we decide otherwise).

## Stack

.NET 10 (ASP.NET Core Web API), PostgreSQL, EF Core (Npgsql), Docker Compose. Money is `decimal`. Enums are C# enums mapped by EF Core.
