# wonrich-qms backend

The Wonrich Dairy Milk Quality Monitoring and Traceability System API: one ASP.NET Core host,
`src/Wonrich.Api`, running five modules over one PostgreSQL database.

| Module | Project | Schema | Swagger document |
| --- | --- | --- | --- |
| Auth | `src/Modules/Wonrich.AuthService` | `accounts` | `auth` |
| MCC & Intake | `src/Modules/MccIntakeService` | `intake` | `mcc-intake` |
| Processing | `src/Modules/ProcessingService` | `processing` | `processing` |
| Quality Lab | `src/Modules/QualityLab.Api` | `lab` | `quality-lab` |
| Traceability | `src/Modules/TraceabilityService` | `trace` | `traceability` |

Each module is a class library with an `Add…Module` and a `Map…Module` method; the host owns
authentication, deny-by-default authorization, correlation IDs, Swagger, `/health`, `/version`
and `/`. Package versions are set once, in `Directory.Packages.props`.

## Run locally

Needs the .NET 10 SDK and PostgreSQL 17 (a local container is fine).

```sh
cp src/Wonrich.Api/appsettings.Development.template.json src/Wonrich.Api/appsettings.Development.json
# edit the connection string and signing key (appsettings.Development.json is git-ignored),
# or keep them out of files with dotnet user-secrets --project src/Wonrich.Api
dotnet run --project src/Wonrich.Api
```

In Development the modules apply their migrations on startup. The API listens on
`http://localhost:5080`, with Swagger UI at `/swagger` (one document per module).
Starter accounts are created in an empty user table only when `Seed:Password` is set.

`Modules:Enabled` (comma-separated module names) starts the host with only those modules; each
module's tests use it. Leave it unset everywhere else.

## Tests

```sh
dotnet test WonrichQms.slnx
```

Docker must be running: the integration tests start PostgreSQL 17 (and Kafka, for Traceability)
in containers.

## Migrations

Each module keeps its own migrations and history table in its schema. The host is the startup
project:

```sh
dotnet ef migrations add <Name> --project src/Modules/QualityLab.Api --startup-project src/Wonrich.Api
dotnet ef database update --project src/Modules/QualityLab.Api --startup-project src/Wonrich.Api
```
