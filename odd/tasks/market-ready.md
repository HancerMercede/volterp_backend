# Market ready — the instance, the secrets, the CI and the gaps of the front

The accounting module is delivered. What is missing to rent this system to a company is not another feature: it is an instance that starts with one command, secrets that are not in the repository, a pipeline that proves every change, and the endpoints the front already calls and the API does not have.

Branch: `feature/accounting-integration` (the accounting is already committed there) · the work of this feature continues on the branch that carries it.
Test runner: `dotnet test Volterp.Tests/Volterp.Tests.csproj` (the suite is 1361 green today) · the front: `npx vitest run --pool=threads` in `D:/source/my_projects/erp-mvp`.
Quality bar: a company that pays gets a URL that answers, a database nobody can read from the repository, and a change that never reaches production without the suite in green.

## Specs

### S1 — "que el sistema se levante con un comando"

> verbatim: *"necesitamos salir al mercado con algo"* · *"ya hay que salir al mercado con algo"*

- A `Dockerfile` that builds the solution and runs the API on the ASP.NET runtime (multi-stage: the SDK builds, the runtime ships). The image does not carry the SDK.
- A `docker-compose.yml` that raises the API and its PostgreSQL with a volume that survives the container, and a health check that uses the `/health` endpoint that already exists.
- The migrations are **not** applied by the container on every start: the schema is applied once, by hand, when the instance is set up (today `Program.cs` applies them at boot, and a container that restarts must not touch the data).
- The DGII simulator (`Volterp.DgiiSimulator`) is a development tool: it does not go into the compose of an instance.

### S2 — "los secretos de la instancia: los locales en el archivo, los de produccion en el entorno"

> verbatim: *"nada se pasa a development sin la debida autorizacion mia entiendes"*

- `Volterp.Api/appsettings.json` carries the **local** values: the JWT key, the database password and the encryption master key of the development instance (the owner's decision, 2026-12-03: *"nosotros no estamos manejando secretos por el momento"*). `appsettings.Production.json` leaves the three empty and names the environment variables that carry them, so a production instance still refuses to start without them.
- `Volterp.Api/appsettings.Production.json` carries the shape of a production instance, with the values that are not secret and the names of the environment variables that carry the rest.
- A `.env.example` says which variables exist. The real `.env` is not in the repository (it is in `.gitignore`).
- The encryption master key of the certificates of the DGII is the one that cannot be rotated without consequences: it is read from the environment and its absence stops the application with a message that says what is missing.

### S3 — "que cada cambio se pruebe solo"

> verbatim: *"que el sistema se pueda levantar en un servidor con un comando"*

- A GitHub Actions workflow that builds the solution and runs the whole suite, with the PostgreSQL service the Postgres tests need (`PostgresFact`).
- The workflow fails the build when the suite fails. It does not deploy: the deployment stays a decision of the owner.

### S4 — "los 7 endpoints que el front llama y el back no tiene"

> verbatim: *"el front llama 7 endpoints que el back NO tiene → 404 en 4 pantallas públicas"*

- `POST /api/auth/forgot-password`, `POST /api/auth/reset-password`, `POST /api/auth/activate-account`, `GET /api/auth/link-status`, `POST /api/users/invite`, `POST /api/users/{id}/invite`, `POST /api/users/{id}/reset-password`.
- The contract is already written in the front's plan (`erp-mvp/odd/tasks/auth-invitation-flow.md`, T8): the modal asks for a password and the role travels in plural.
- The rule: a screen of the product never answers 404 because the API does not have the endpoint. Either the endpoint exists or the screen does not offer the action.

### S5 — "el camino propio del RFCE y el estado del comprobante"

> verbatim: *"falta el camino propio del RFCE (T29c: hoy el E32 < RD$250,000 va por el e-CF y su timbre no resuelve), falta webhooks/polling de estado (T16), y todo el reporting 606/607/608 a la OFV (RD2-RD7, 6 tareas)"*

- The RFCE has its own path: the receipt that today goes through the e-CF and whose stamp does not resolve stops resolving like that.
- The state of a sent document is followed by polling or webhook, not by the user refreshing.
- The reports 606, 607 and 608 reach the OFV in the format the OFV accepts.

### S6 — "nada de temporales tirados"

> verbatim: *"porque veo que se estan creando un monton de archivos temp y se quedan ahi"*

- The working tree of a session that ends is clean: what is not committed is a unit in progress, and it says so.
- The scratch of a worker lives inside the project (in a directory that git ignores) or is deleted when it is done.
- The rule of the house: **nothing is implemented without reading the rules** (`NET-API-SKELETON-TEMPLATE.md`, the plan of the feature and the memories of the topic) — the owner does not repeat it.

## Tasks

| ID | Specs | Route | Description | Status |
|----|-------|-------|-------------|--------|
| T1 | S1, S2 | delegated (`gentle-ai-worker`) | The instance: `Dockerfile` (multi-stage), `docker-compose.yml` (API + PostgreSQL with a volume and a health check), the migrations out of the boot path, `appsettings.Production.json`, the secrets moved to the environment, `.env.example`, and the documentation of how to raise it | done — `55e4aa8` (the image builds without the SDK inside, the compose raises the API and its database healthy, `/health` answers with the check of the API and the check of the database, the instance refuses to start without a secret and says which one is missing, the local development reads the secrets from user secrets, and the schema is applied once when the instance is set up; the suite: 1368 green) |
| T2 | S3 | delegated (`gentle-ai-worker`) | The CI: a GitHub Actions workflow that builds the solution and runs the suite with the PostgreSQL service the Postgres tests need | **dropped (2026-12-03)** — the owner asked what need it covers and why it was included, and the answer was that it came from the interpretation of the previous session (the title of its spec is the agent's wording, not the owner's phrase) and that it solves a narrow need — proving the branch green outside this machine — without touching the product. The workflow that had been written (`.github/workflows/ci.yml`, uncommitted) was deleted. It comes back the day the branch is delivered, if the owner wants it |
| T3 | S4 | delegated (`gentle-ai-worker`) | The seven endpoints the front calls and the API does not have, with the contract of `erp-mvp/odd/tasks/auth-invitation-flow.md` (T8) | **not on this branch (2026-12-03)** — the owner closed the market track on this branch: this one carries the accounting module. The track goes on in its own branch; the worker that was started wrote nothing |
| T4 | S5 | to be decided | The RFCE path (T29c) and the polling of the state (T16): the fiscal core, not the market | **not on this branch (2026-12-03)** — the fiscal core is e-CF work, not accounting; it moves to its own branch |
| T5 | S5 | to be decided | The reports 606/607/608 to the OFV (RD2-RD7): what the client files | **not on this branch (2026-12-03)** — the reports the client files are fiscal work, not accounting; they move to their own branch |

## Open decisions of the owner

- **TLS**: the container answers HTTP and a reverse proxy in front of it terminates TLS (the common shape), or the API terminates TLS itself. The first is the recommendation: the certificate lives in the proxy and the application stays simple.
- **The secrets in development**: **decided (2026-12-03)** — the local values live in `appsettings.json` again, as they were before T1. The framing *"nada de secretos en el repositorio"* was the agent's and the owner reversed it (*"nosotros no estamos manejando secretos por el momento"*): the instance is not handling real secrets yet, and the local development has to start without ceremony. The environment overrides that file, and a production instance still takes the three from the environment.

## Log

L1 (2026-11-29, verbatim): *"necesitamos salir al mercado con algo"* · *"ya hay que salir al mercado con algo"* · *"mira debemos ubicarnos y tomar un punto de partida limpio no podemos enredarnos"* · *"porque veo que se estan creando un monton de archivos temp y se quedan ahi"* · *"Ok pues sino aporta nada para que implementarla"*.

- The accounting module is delivered and the suite is green (1361). What is left for the market is not another feature: it is an instance, secrets that are not in the repository, a pipeline, and the endpoints the front already calls.
- The order is T1 (the instance and the secrets), T2 (the CI), T3 (the seven endpoints) — and the fiscal core (T4, T5) after, because it is the part that needs the DGII itself.

L2 (2026-11-29): T1 closed; the session ends here.

**T1 (the instance and the secrets)** — `55e4aa8`: a multi-stage `Dockerfile` that builds the solution and ships the runtime without the SDK, a `docker-compose.yml` that raises the API and its PostgreSQL with a volume that survives and a health check on the endpoint that already exists, the secrets out of the repository (the JWT key, the password of the database and the encryption master key come from the environment; the instance refuses to start without them and says which one is missing), `appsettings.Production.json`, the local development through user secrets, and the schema applied once when the instance is set up.

**What was measured**: the image builds (258 MB, no SDK inside), the compose raises both containers healthy, `/health` answers with the check of the API and of the database, without the JWT key the container exits with the message that names the secret, the local run still works, and the suite is **1368 green**. The schema was applied to the database of the compose (28 tables) and the development database carries the 32 migrations.

**The name of the example**: the platform blocks every path that starts with `.env`, so the example of the variables is `docker-compose.env.example` and the real `.env` is written by the owner (it carries the secrets and an agent must not write it).

**What is next**: T3 (the seven endpoints the front calls and the API does not have), and after it the fiscal core (T4, T5). The CI (T2) was dropped on 2026-12-03; the track is the product first.

L3 (2026-12-03): **T2 is dropped, verbatim: *"pues elimina T2"*.** The question that produced the decision is in the Log of this document: the owner asked what need the CI covers, why it was decided to include it and what problem it solves — or whether it was only filler the agent had suggested. The honest answer was that it was inherited from the plan of the previous session, that the title of its spec (*"que cada cambio se pruebe solo"*) is the agent's wording and not the owner's phrase (the plan's own verbatim for that spec is *"que el sistema se pueda levantar en un servidor con un comando"*, which belongs to the instance, and the instance shipped in T1), and that the need it covers is narrow: the proof that the branch is green outside this machine, while the product gaps — four public screens in 404 (T3) and the fiscal core the client files (T4, T5) — were ahead of it. The workflow that had been written was deleted; the front has no CI either and none is planned. The delivery of the branch in chained slices stays the owner's decision.

L4 (2026-12-03): **this branch closes the market track**, verbatim: *"tenemos que terminar contabilidad, enfoquémonos en lo de contabilidad netamente, esta rama es de eso"*. T3 (the seven endpoints), T4 (the RFCE path and the polling) and T5 (the reports 606/607/608) leave `feature/accounting-integration`: that branch carries the accounting module and nothing else. The market track goes on in its own branch, with its own plan; the fiscal core (T4, T5) is e-CF work, not accounting, and it needs the DGII itself. The worker that was started for T3 wrote nothing and was closed.

L5 (2026-12-03, verbatim): *"por el momento lo del dockerfile y el compose lo dejamos en stand by"*. **The instance is parked**: the `Dockerfile`, the `docker-compose.yml` and the `docker-compose.env.example` of T1 stay in the repository, but they are not used: the manual test runs the API directly against the local database. It comes back with the delivery of the market track, in its own branch.
