# Spec 0010: Logging

## Problem

Developers of Reservr cannot see what the API did. Apart from one warning in the live query infrastructure and what the framework writes by itself, the API logs nothing: when a staff member reports that a cancellation or a lane outage did not go through, a developer cannot tell which use case ran, how it ended or why a request failed. An unhandled exception returns an HTML page with a stack trace in Development, and nothing in the logs ties it to the use case it broke.

## Solution

The API logs through Serilog, and every message is defined once with the `LoggerMessage` source generator. Every use case logs its start and its outcome (success or refusal with the status code) from one shared place, so a new slice is logged without doing anything. An unhandled exception is logged once as an error with its use case, and the caller gets a `500` problem details response without any detail of the exception.

In Development the logs go to the Aspire dashboard, where they belong to the `api` resource and are linked to its traces. In Production the API writes only to its own console and nothing collects the logs yet. Personal data and the free texts staff members write never reach the log.

This spec adds no examples: logging cannot be observed through the HTTP API, and the user picked review as the check of every rule except those guarded by the build and by existing tests. The behaviour of the API stays unchanged except for the body of a `500` response.

## User stories

1. As a developer, I want to see in the Aspire dashboard which use case ran and how it ended, so that I can follow what happened to a staff member's request. (R1, R2, R6)
2. As a developer, I want an unhandled exception logged once as an error with its use case, and the caller to get no details of it, so that I can find the failure without exposing the internals. (R3)
3. As a venue, I want no personal data and no staff member's free text in the log, so that logs never become a copy of customer data. (R4)
4. As a developer, I want the API's console to keep showing errors on standard error in every environment, so that a refused start stays observable as spec 0001 R9 requires. (R5)
5. As a developer, I want every log message defined with the `LoggerMessage` source generator, so that logging stays cheap and its messages stay structured. (R7)
6. As a developer, I want a fixed now to show up in the log at startup, and the log not to be drowned in SQL, so that I notice what matters. (R8, R9)

## Rules and examples

No rule has examples: none of them can be observed through the HTTP API, and ADR 0003 allows acceptance tests to read the log only for startup behaviour. Every check of kind review was picked explicitly by the user; this spec adds no new tests.

### R1 - Every use case logs at Information its start and its outcome: success (2xx) or refusal (4xx) with the status code, with the use case's name, the values of its route and, for `201 Created`, the `Location` of what it created.

The messages are `{UseCase} started`, `{UseCase} succeeded with {StatusCode}` and `{UseCase} refused with {StatusCode}`. The use case's name is the name of its endpoint (`CancelReservation`). A request that fails parameter binding before its handler runs is not logged as a use case (the framework's default).

| ID | Check | Kind | Guards |
|---|---|---|---|
| R1.C1 | The reviewer reads the diff against the rule: start and outcome are logged by the one shared place for all use cases, never by a slice itself, and a slice adds its own properties only through the shared helper. | review | A slice logs its own start or end, or a use case is left unlogged. |

### R2 - A live query logs its start when its stream opens and its success when the stream closes; the snapshots it sends are not logged.

A client that disconnects ends the stream; that is a success, not an error.

| ID | Check | Kind | Guards |
|---|---|---|---|
| R2.C1 | The reviewer reads the diff against the rule. | review | A stream never logs its end, logs every snapshot, or logs a disconnect as an error. |

### R3 - An unhandled exception is logged exactly once, at Error, as `{UseCase} failed` with the exception, and the caller gets `500` problem details without any detail of the exception, in every environment.

| ID | Check | Kind | Guards |
|---|---|---|---|
| R3.C1 | The reviewer reads the diff against the rule. | review | The exception is logged twice or not at all, without its use case, or the response reveals the exception or its stack trace. |

### R4 - The log contains no personal data and no free text that staff members write, today the reservation contact details and the reservation note, nor request or response bodies, nor the arguments of a handler as a whole.

| ID | Check | Kind | Guards |
|---|---|---|---|
| R4.C1 | The reviewer reads the diff against the rule. | review | The diff writes personal data or a staff member's free text to the log. |

### R5 - The API writes its log to its console in every environment, and entries at Error and above go to standard error.

Spec 0001 R9 observes a refused start in Production through the log, so the console stays even where nothing collects it.

| ID | Check | Kind | Guards |
|---|---|---|---|
| R5.C1 | Spec 0001 R9.E2 and R9.E4 pass: the startup tests in the acceptance tests and in the holdout find the error that names `Clock:FixedNow` in the log. | existing tests unchanged | The error of a refused start no longer reaches standard error or the console. |

### R6 - When an OTLP endpoint is configured, the API also sends its log over OTLP, as the `api` resource and linked to its traces; without one it sends nothing.

Aspire sets the endpoint in Development. Production has none, so nothing collects the logs there.

| ID | Check | Kind | Guards |
|---|---|---|---|
| R6.C1 | The reviewer reads the diff against the rule. | review | The logs do not reach the Aspire dashboard, belong to another resource, lose their link to traces, or are sent without a configured endpoint. |

### R7 - The API logs only through messages defined with the `LoggerMessage` source generator, each with a constant English template.

| ID | Check | Kind | Guards |
|---|---|---|---|
| R7.C1 | The analyzer rules CA1848 (use the LoggerMessage delegates) and CA2254 (the template should be a static expression) are errors in the API and service defaults projects, so the build fails. | build or analyzer | Code calls a logging extension method directly or with a template that is not constant. |

### R8 - When `Clock:FixedNow` is set, the API logs at startup the Warning `Clock:FixedNow fixes now at {FixedNow}`.

| ID | Check | Kind | Guards |
|---|---|---|---|
| R8.C1 | The reviewer reads the diff against the rule. | review | A fixed now leaves no trace in the log, or the warning appears without the setting. |

### R9 - The minimum level is Information, and Warning for the categories `Microsoft.AspNetCore` and `Microsoft.EntityFrameworkCore`, set in configuration.

EF Core logs every SQL command at Information; SQL stays visible in the traces in Aspire.

| ID | Check | Kind | Guards |
|---|---|---|---|
| R9.C1 | The reviewer reads the diff against the rule. | review | SQL commands are logged at Information, or the levels are set in code instead of configuration. |

## Interface

Logging is not part of the HTTP API. The behaviour of the API stays unchanged, except for the response to an unhandled exception in any operation:

### Any operation: unhandled exception

| Outcome | Response |
|---|---|
| Unhandled exception (R3) | `500 Internal Server Error`, `Content-Type: application/problem+json`; the body has `type`, `title` ("An error occurred while processing your request."), `status` (500) and `traceId`, and no `detail` and no text of the exception. |

No spec defines the body of a `500` so far; in Development it used to be an HTML page with the stack trace.

## Decisions

- Serilog is the only logging pipeline of the API; it is set up in the service defaults project in place of the OpenTelemetry logging provider. - The user chose Serilog; the service defaults already own the telemetry setup.
- New packages: `Serilog.AspNetCore` (console sink, reading configuration) and `Serilog.Sinks.OpenTelemetry`. - The console and the OTLP export to Aspire are the two sinks needed.
- Every log message is defined with the `LoggerMessage` source generator, with a constant English template; CA1848 and CA2254 are errors in the API and service defaults projects, set in a new `.editorconfig` at the repository root. - The user chose high-performance logging, and the build keeps it so.
- The console sink runs in every environment with the template `[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}`, and entries at Error and above go to standard error. - Spec 0001 R9 observes a refused start in Production through the log, and its tests read errors from standard error.
- The OTLP sink is on only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set and takes its endpoint, protocol, headers and resource attributes from the `OTEL_*` variables Aspire sets. - The logs then belong to the `api` resource in the dashboard and are linked to its traces; Production has no endpoint, so it sends nothing.
- Production collects no logs; "nowhere" means no collector, not no console. - The user decided not to send production logs anywhere yet.
- The minimum levels move from the `Logging` section to a `Serilog` section of `appsettings.json` and `appsettings.Development.json`: Default Information, `Microsoft.AspNetCore` Warning, and newly `Microsoft.EntityFrameworkCore` Warning. - The levels stay as they were, except that SQL commands no longer drown the use case logs.
- Use cases are logged by one endpoint filter in the API's infrastructure, which the mapping of feature endpoints adds to every feature endpoint; the slices do not change. - Every use case, including future ones, is logged in one place, and one ticket keeps touching one slice.
- The filter logs `UseCase` (the endpoint's name), the route values and, for `201 Created`, the `Location` header; it never logs the handler's arguments or bodies. - Ids and dates in the route are not personal data; the body holds the reservation contact details.
- A helper in the API's infrastructure lets a slice add its own non-personal properties to the success entry, through a logging scope; no slice uses it in this spec. - A slice can add what the filter cannot know (the time range of a lane outage) without breaking the constant template.
- A refusal (4xx) is logged at Information as `{UseCase} refused with {StatusCode}`, without the request's content. - A refusal is a normal outcome, not an error, and a start without an end would read as a hang.
- A live query logs its start when the stream opens and its success with 200 when it closes; snapshots are not logged. - A stream has no other end, and a log line per snapshot would be noise.
- An `IExceptionHandler` in the API's infrastructure, registered with problem details and `UseExceptionHandler` in `Program.cs`, logs an unhandled exception once at Error as `{UseCase} failed` and returns `500` problem details with `traceId` and without the exception, in every environment. - One place logs the error, the framework does not log it a second time, and the stack trace stays in the logs instead of the response.
- The existing warning of the live query infrastructure, about the lost listening connection, is rewritten as a `LoggerMessage` message. - All logging goes through the source generator.
- The clock logs a Warning at startup when `Clock:FixedNow` is set. - A fixed now is worth noticing in any log.
- New ADR 0008: logging through Serilog and `LoggerMessage`. - The choice of the library is hard to reverse.
- Changed `CLAUDE.md`: a new section Logging with the rule that the start and outcome of a use case and unhandled exceptions are logged centrally (an endpoint filter and an exception handler in the API's infrastructure), and a slice logs only what the filter cannot know, through the helper in the infrastructure. - A future slice cannot tell from the code that it must not log its own start and end, and the reviewer reads `CLAUDE.md`.
- What must not be logged (R4) goes into the section Logging of `CLAUDE.md` by kind of data: no personal data, no free text that staff members write and no request bodies. - The reviewer of R4.C1 reads `CLAUDE.md` for every diff, and a rule by kind of data needs no list that grows with every new sensitive field.
- No new tests: every rule is checked by review, which the user picked explicitly, except R7 (the build) and R5 (the existing tests and the holdout). - The user's decision.
- Places outside the slices: the service defaults project and its project file, the API's `Program.cs` and project file, the API's infrastructure (new filter, exception handler and helper; the endpoint mapping, the clock and the live queries changed), `appsettings.json`, `appsettings.Development.json`, `.editorconfig`, the new ADR and `CLAUDE.md`.

## Out of scope

- Collecting or sending logs in Production (no collector, no external sink).
- `UseSerilogRequestLogging` or any other logging of every HTTP request.
- Logging in the domain project.
- Changes to metrics and traces.
- Logging of the AppHost itself.
- Acceptance and holdout tests of the logs (ADR 0003).
- Logging of database migrations and of live query subscribers joining or leaving.
- Requests that fail parameter binding before their handler runs (the framework's default).
- New tests.
- The staff member's id in the log, until staff members log in.
- Slice-specific properties in particular slices; the helper exists, but no slice changes.

## Open questions

None.
