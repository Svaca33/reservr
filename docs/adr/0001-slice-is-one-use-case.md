# A slice is one use case, with no sub-namespaces

Reservr uses Vertical Slice Architecture, because tickets are vertical slices: one ticket should touch one slice, so parallel agents rarely edit the same file. A slice is one use case, either one command or one query (CQRS), in exactly one namespace `Reservr.Api.Features.<Area>.<UseCase>`. Commands and queries are separate because reads and writes change for different reasons, and a query can return data shaped for its screen without going through the domain. Nothing lives directly in an area namespace, and a use case has no sub-namespaces, because ArchUnitNET, which enforces that slices never reference each other, would treat each sub-namespace as a separate slice.

## Consequences

- Use cases do not reference each other, even within one area. Rules they share belong in `Reservr.Domain`.
- CQRS divides use cases only. Commands and queries share one database and one model, and use `ReservrDbContext` directly, with no repository layer and no MediatR.
- A command may return what it created: `POST /lanes` returns the lane's id and number.
