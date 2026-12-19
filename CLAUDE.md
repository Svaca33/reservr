# CLAUDE.md

Reservr is a back-office booking system for the staff of a sports venue (lanes, reservations, outages, day schedule), built by the agents of the line in `.claude/` and `.github/workflows/`. Its stack is .NET 10, Aspire 17, PostgreSQL and Minimal API; the reasons behind the original skeleton's decisions are in [docs/skeleton.md](docs/skeleton.md).

## Product

Reservr is a back-office tool for the staff of a sports venue (bowling first). Domain terms are defined in GLOSSARY.md; architecture decisions are in docs/adr

## Commands

```sh
aspire run                                   # PostgreSQL container + API + dashboard (Docker required)
dotnet build
dotnet test                                  # all tests; integration tests need Docker
dotnet test tests/Reservr.Domain.Tests       # domain unit tests, no Docker
dotnet test --filter "FullyQualifiedName~LaneTests.Lane_with_non_positive_number_throws"   # one test
dotnet ef migrations add <Name> --project Reservr.Api --output-dir Infrastructure/Migrations
```

`dotnet ef migrations add` does not connect to a database (`DesignTimeDbContextFactory` supplies a dummy connection). Migrations are applied when the API starts in Development; the database is not persisted, so every `aspire run` starts empty.

Hooks in `.claude/settings.json` gate your work: `git commit` is blocked unless the domain tests pass, and finishing a turn is blocked unless `dotnet build` succeeds.

## Architecture

Vertical Slice Architecture. One ticket should touch one slice, so parallel agents rarely edit the same file.

- **Slice**: `Reservr.Api/Features/<Area>/<UseCase>/<UseCase>.cs` holds the endpoint, request/response records and handler for one use case (model: `Features/Lanes/ListLanes/ListLanes.cs`). A slice implements `IEndpoint` and is discovered by reflection in `Infrastructure/Endpoints.cs`, so adding one leaves `Program.cs` untouched. Slices never reference each other; shared rules belong in `Reservr.Domain`, shared HTTP plumbing (request time parsing, validation error collection) in `Reservr.Api/Infrastructure`.
- **Slice = one use case** (one command or one query) in exactly one namespace `Reservr.Api.Features.<Area>.<UseCase>`; nothing lives directly in an area namespace or in a sub-namespace of a use case, and `tests/Reservr.ArchitectureTests` (no Docker) fails on a type outside a use-case namespace, on any reference between use cases (even within one area), and on Domain depending on EF Core or ASP.NET Core.
- **Data access**: handlers inject `ReservrDbContext` directly. There is no repository layer and no MediatR.
- **Domain**: `Reservr.Domain` has no EF Core or ASP.NET Core dependency so it stays testable without a database. Entities enforce invariants in the constructor (throwing `ArgumentOutOfRangeException` etc.), generate their own `Guid.CreateVersion7()` ids, and expose private setters for EF.
- **Persistence**: one `IEntityTypeConfiguration<T>` per entity in `Reservr.Api/Infrastructure`, picked up by `ApplyConfigurationsFromAssembly`, so adding an entity leaves `ReservrDbContext.OnModelCreating` untouched (add only the `DbSet`). Tables and columns are mapped explicitly to snake_case, ids use `ValueGeneratedNever()`, and domain invariants are mirrored as database check constraints (e.g. `ck_lanes_number_positive`).
- **Hosting**: `Reservr.AppHost` wires the `postgres` container, the `reservr` database and the `api` project (run with the `http` launch profile to avoid a dev-certificate dependency; health check at `/health`). The API reads the `reservr` connection string from Aspire.

## Logging

The start and outcome of a use case and unhandled exceptions are logged centrally (an endpoint filter and an exception handler in `Reservr.Api/Infrastructure`); a slice logs only what the filter cannot know, through the helper in `Reservr.Api/Infrastructure`. The log never holds personal data, free text that staff members write, or request bodies. Why Serilog and `LoggerMessage`: ADR 0008.

## Integration tests

`tests/Reservr.IntegrationTests` starts the whole AppHost once per test collection (`ReservrAppFixture`) and calls the API over HTTP. The integration tests outside `Acceptance` share one database, so each one that writes data seeds it with raw SQL through `fixture.DatabaseConnectionString` (snake_case table names) and deletes it in a `finally`, leaving the database empty for the others.

## Acceptance tests

Acceptance tests live in `tests/Reservr.IntegrationTests/Acceptance`, in their own collection with its own app and database, and use only the public HTTP API, as holdout tests do (ADR 0003). Tests in this project never run in parallel (`CollectionBehavior`): two apps starting at once build the API concurrently and fail.
