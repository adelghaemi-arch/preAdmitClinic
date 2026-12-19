# Master Design v2 implementation tracker

Normative requirements remain exclusively in [MASTER-DESIGN-v2.md](MASTER-DESIGN-v2.md). This tracker describes implementation and evidence; it does not replace the source of truth.

Branch: `feature/master-design-v2-rebuild-verified`, based on `0ab8f02` (recovered original commits and continued in GitHub). Initial deployment: **fresh empty SQL Server database only**. No legacy migrations, data conversion, automatic seeding, database dropping or existing DB access. Legacy source remains for audit/reuse and the legacy host is disabled by default.

## Implemented increment and release gates

| Stage | Scope | Status / remaining acceptance gate |
|---|---|---|
| M0-A | Architecture and test gate | Local validation script and GitHub Actions branch CI; security/deployment acceptance pending |
| M0-B | New fresh schema | SQL generation validated offline, 66 tables; a CI-only disposable SQL Server integration gate now provisions fresh DDL, exercises uniqueness, concurrent start, consent and logout. The first SQL run reproduced a real contention defect: the provider deadlock was nested inside an EF InvalidOperationException. The follow-up fix maps the specific SQL error chain to a transaction conflict and is under rerun; target hospital SQL Server installation remains untested. Fresh-only initializer implemented with explicit connection and DB-name confirmation, metadata visibility and emptiness checks, transaction and no seed. Schema not approved for production. |
| M1-A | Identity and scoped access | Person/Account/HealthRecord, membership, episode, import per row, scoped session checks, fallback physician implemented in initial services. Account provisioning for existing identities, owner-approved companion scope replacement/revocation, active clinical responsibility check, server-side logout and related UI/unit coverage added. Secure bootstrap, normal OTP/session issuance, role/work allocation, identity review/merge, SQL and HTTP integration and publication-level authorization remain. Account provisioning alone is not authentication. |
| M1-B | Clinical forms and observations | Observation create/correction append versions; concept and form version data model present. Full form draft/sync, clinical compatibility and review, publication, read history and report management remain. |
| M2-A | Attendance, appointment, workflow | Active process start, atomic active-slot constraints, attempt state domain rules. Appointment and attendance services, queue/station routing, workflow transitions, dependency handling, atomic destination transfer, service additions and notifications remain. |
| M2-B/C | External integrations, results, reporting | Structural tables only. Connectors, namespace/link validation, raw retention, mapping, reconciliation, expected result and immutable issue/publication/late-result use cases remain. |
| M3 | Follow-up, projections, worker, monitoring | Audit, receipt and outbox written transactionally for implemented commands; persistent follow-up schema. Independent worker/retries/dead letter, read DB, Redis, dashboards, notifications, control plane, observability and follow-up services remain. |
| M4 | Deployment, restoration, rollout | Not implemented. No DB has been provisioned and no production acceptance claimed. |
| UI | Separate RTL pilot | Actual V2 session check, record lookup, Excel membership import using typed API. Main legacy UI remains archival and should not be deployed against V2. Account administration and companion consent controls and real server session revocation added; all clinical/operational role workspaces and normal login require completion. |

## Offline evidence

- `backend/Nabz.slnx`: compiled. Unchanged legacy test source may emit warnings.
- V2 xUnit assertion suite: 10 offline facts pass using executable fallback runner; standard VSTest could not connect to testhost in this environment. No SQL or HTTP integration test executed.
- `backend/schema/v2-initial.sql`: generated from EF model using the offline generator. No database connection opened.
- V2 isolated frontend TypeScript check passed; full legacy frontend TypeScript check has existing errors. V2 standalone production build passed using Vite runner config loader; output utility styles checked. No browser end-to-end validation.
- Actual authentication, clinical security, SQL race conditions, UI end-to-end, latency and external adapters are not certified by these tests.

## Remote continuation evidence

The three initial commits are verified on the GitHub branch; `main` remains unchanged. This increment adds account/consent/logout service and repository implementations and unit tests without changing the existing schema. GitHub CI is configured; results must be checked before release. Local managed execution is currently unavailable. No SQL or SMS connection is opened in this increment.

## SQL integration gate

`backend/tests/Nabz.V2.SqlIntegrationTests` only runs with the explicit GitHub Actions disposable-container marker, localhost:1433, and a per-run new database name. It never uses the hospital connection, refuses existing databases, and does not execute migrations or drop a database. The test container is discarded by CI. The synthetic identities in that test are not startup seed data. The SQL Server 2022 container verifies portable relational behavior; target SQL Server 2025 and deployment acceptance remain separate.

## Handoff

- Build the backend with `dotnet build backend/Nabz.slnx`. To run only offline foundation facts `dotnet run --project backend/tests/Nabz.V2.Tests`. Use standard `dotnet test backend/tests/Nabz.V2.Tests` in CI where testhost is available.
- Generate initial DDL offline: `dotnet run --project backend/src/Nabz.V2.Schema --no-build`. The output is a create-only script, not a migration. Compare against checked-in snapshot.
- Before any future SQL installation, operator must verify the explicitly supplied database is empty, test DDL on a disposable empty DB, verify constraints, configure an application principal without schema-modification permission and separately establish required reference data. Do not execute SQL against legacy DB. The raw SQL file does not check the target DB by itself. Prefer the explicit initializer: set the separate environment variable `PREADMIT_V2_INITIALIZATION_CONNECTION` securely and run `dotnet run --project backend/src/Nabz.V2.Schema -- --initialize-empty --confirm-database <exact_database_name>`. It rejects missing configuration and known system/legacy names before opening a connection, and checks complete metadata visibility and emptiness before creating objects. Actual database execution was not tested.
- V2 host requires an explicitly set `ConnectionStrings__PreAdmitV2`; no connection fallback and no startup DB operations. It is not ready to serve real patients: bootstrap and token issuance are incomplete.
- Frontend pilot: from `frontend/my`, `npm run typecheck:v2` and `npm run build:v2`; deploy only isolated output `dist-v2` behind same-origin API routing to V2. Pilot uses manually supplied **valid V2 session token** in memory, never test bypass or persistent browser storage. No claim that normal login or deployment works yet.

## Next dependency order

1. SQL integration harness with disposable blank database; resolve data integrity and race-condition tests.
2. Secure identity bootstrap, OTP/session lifecycle, scoped assignments, consent, duplicates admin and member/episode selection.
3. Full form/observation histories, draft-safe synchronization; role-specific clinical UI.
4. Appointments, internal admission, station/attempt workflow and handoffs; integration adapters and mapping.
5. Result reconciliation, review, immutable report issue/publication, late results and follow-up.
6. Projection Worker, read DB, Redis, dashboards, notifications, backup/restore and controlled release acceptance against every requirement ID in the design.

Do not mark a decision complete based on a table, DTO, prototype, or offline assertion alone.
