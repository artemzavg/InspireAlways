# Source layout

Each directory under `Services` is an independently deployable bounded context.

- `Domain` contains the domain model and has no project references.
- `Application` contains use cases and depends only on Domain.
- `Infrastructure` contains persistence and integration adapters.
- `Api` is the ASP.NET Core HTTP host.
- `Worker` is the asynchronous/background processing host.

Services must not reference projects owned by another bounded context.
