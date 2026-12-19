# Logging goes through Serilog, with every message defined by LoggerMessage

The API logs through Serilog as its only logging pipeline, set up in the service defaults, and every message is defined with the `LoggerMessage` source generator and a constant English template, so logging stays cheap and structured. Serilog writes to the console in every environment, with entries at Error and above on standard error, because spec 0001 R9 observes a refused start, also in Production, through the log. It also sends the log over OTLP when `OTEL_EXPORTER_OTLP_ENDPOINT` is set, as Aspire does in Development, so the logs belong to the `api` resource in the dashboard and are linked to its traces. Production has no endpoint and no collector yet, so its logs stay on the console of the process.

## Considered Options

- **Microsoft.Extensions.Logging with the OpenTelemetry provider only** (the Aspire template's default): rejected, because the user chose Serilog for its sinks and enrichment, which later production sinks will need.
- **Serilog that forwards to the other providers (`writeToProviders`)**: rejected, because two pipelines would format and filter the same entries twice, and the console would keep two formats.

## Consequences

- CA1848 and CA2254 are build errors in the API and service defaults projects, so a direct call of a logging extension method does not build.
- The domain logs nothing and stays free of logging dependencies.
- The start and outcome of a use case and unhandled exceptions are logged centrally (spec 0010), so a slice logs only what the shared place cannot know.
- Sending production logs anywhere is a later decision: it adds a sink, not a new pipeline.
