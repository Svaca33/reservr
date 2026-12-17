# Reservr

Reservr is a back-office booking system for the staff of a sports venue,
starting with bowling: lanes, reservations, outages and the day schedule. It is
built by a software factory. AI agents write, test and review the code in
GitHub Actions; a human grills each feature into a spec, makes the decisions
the agents stop for, and merges every pull request.

## How a feature ships

```mermaid
flowchart LR
    G["Grilling<br/>human and agent"] --> S["/ship, locally<br/>spec, branch"]
    subgraph CI["GitHub Actions: ship.yml"]
        P["prepare<br/>tickets, holdout tests"] --> B["build<br/>implementers, CI, review"]
    end
    S --> P
    B --> PR["Pull request"]
    PR --> R["/retro<br/>now, later or never"]
    R -. "fix run" .-> B
    R --> M["Merge<br/>by the human"]
```

1. **Grilling** (`grill-me`): the human and an agent question a feature until
   its rules and examples are settled.
2. **/ship, locally**: writes the spec, brings the glossary and ADRs up to it,
   pushes a branch and dispatches `ship.yml`.
3. **prepare**: splits the spec into tickets (GitHub issues) and writes the
   holdout tests of each ticket.
4. **build**: implementers build the tickets test-first in waves, CI runs the
   unit, integration and holdout tests, two reviewers check the diff against
   the spec and the standards, and the job opens one pull request.
5. **/retro**: gathers what went wrong across the runs, proposes changes to
   the factory itself and brings in the open review suggestions of the pull
   request. The human decides each item now, later (an issue) or never
   (`.out-of-scope/`); a review suggestion decided now becomes a fix run.
6. **Merge**: only the human merges.

## Where to look

| Path | What it holds |
| --- | --- |
| [docs/specs](docs/specs) | One spec per feature: rules and examples, the source of the tickets and the holdout tests |
| [docs/adr](docs/adr) | Architecture decisions in force |
| [GLOSSARY.md](GLOSSARY.md) | Domain terms, used the same way in specs, code and tests |
| [.claude/skills](.claude/skills) | The steps the agents follow: `grill-me`, `ship`, `to-tickets`, `tdd`, `code-review`, `retro` and others |
| [.claude/agents](.claude/agents) | The subagents: `implementer`, `holdout-author`, `spec-reviewer`, `standards-reviewer` |
| [.github/workflows](.github/workflows) | `ship.yml` (the prepare and build jobs) and `ci.yml` (the `build-and-unit`, `integration` and `holdout` checks) |
| [.out-of-scope](.out-of-scope) | Ideas the human rejected in a retro, with the reason, so later retros and reviews skip them |
| [holdout-tickets.txt](holdout-tickets.txt) | The tickets whose holdout tests must pass in CI |

The holdout tests live in a private repository so that the agents
implementing a feature never see them and cannot fit the code to them; CI
runs them and reports only the IDs of the failed examples.

## Factory metrics

Nine features and spec revisions have shipped so far, from the first local
runs (PR #14) to the latest CI run (PR #57). Since spec 0004 every one has run
in CI, taking 30 to 151 job minutes and an estimated $1.20 to $14.37 of model
use. Seven of the eight with a recorded holdout result passed it on the first
run; the eighth failed on a defect in a holdout test. Each
`/retro` adds a row; the table and the definitions of its columns are in
[docs/factory-metrics.md](docs/factory-metrics.md).

## Prerequisites

- .NET 10 SDK
- Aspire CLI 17 (`dotnet tool install -g aspire.cli`)
- Docker (runs PostgreSQL; also needed by the integration tests)

## Run

From the repo root:

```sh
aspire run
```

This starts PostgreSQL in a container, the API and the Aspire dashboard. The
CLI prints the dashboard URL; the API URL is listed there under the `api`
resource. On startup in Development the API applies EF Core migrations, so the
database schema is created automatically. The database is not persisted: each
run starts with an empty database.

```sh
curl http://localhost:5147/lanes   # => []
```

If the browser warns about the dashboard's certificate, run `aspire certs trust` once.

## Test

```sh
dotnet test                                  # all tests (Docker required)
dotnet test tests/Reservr.Domain.Tests       # domain unit tests only (no Docker)
dotnet test tests/Reservr.ArchitectureTests  # architecture rules only (no Docker)
```

- `tests/Reservr.Domain.Tests`: xUnit unit tests for the domain. No database.
- `tests/Reservr.ArchitectureTests`: the slice rules below and the domain's
  independence from EF Core and ASP.NET Core. No database.
- `tests/Reservr.IntegrationTests`: start the whole AppHost with Aspire testing
  (PostgreSQL + API) and call the API over HTTP. The acceptance tests in its
  `Acceptance` folder use only the public HTTP API.

## Layout

| Project | What it contains |
| --- | --- |
| `Reservr.AppHost` | Aspire AppHost: PostgreSQL container + API |
| `Reservr.ServiceDefaults` | OpenTelemetry, health checks, resilience, service discovery |
| `Reservr.Api` | Minimal API, vertical slices |
| `Reservr.Domain` | Entities and rules. No EF Core or ASP.NET Core dependency |

The API uses Vertical Slice Architecture:

- `Reservr.Api/Features/<Area>/<UseCase>/<UseCase>.cs`: one use case per
  folder and namespace, holding the endpoint, request/response and handler.
  Example: `Features/Lanes/ListLanes/ListLanes.cs`. A slice implements
  `IEndpoint` and is discovered at startup, so adding one does not touch
  `Program.cs`. Slices do not reference each other.
- `Reservr.Api/Infrastructure`: `ReservrDbContext`, one `IEntityTypeConfiguration`
  per entity, `Migrations/` and the HTTP plumbing the slices share. Handlers use
  the DbContext directly (no repositories, no MediatR).

## Database migrations

```sh
dotnet ef migrations add <Name> --project Reservr.Api --output-dir Infrastructure/Migrations
```

Creating a migration does not need a running database. Migrations are applied
when the API starts in Development.
