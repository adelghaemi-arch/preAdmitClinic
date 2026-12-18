# Pre Admit engineering instructions

`docs/MASTER-DESIGN-v2.md` is the only active product and engineering specification. This file derives enforcement from it; it does not introduce alternative product requirements.

- Develop and test incremental, independently reviewable vertical slices. No changes to the specification without owner approval.
- Initial deployment uses an explicitly supplied empty database; do not execute migration chains, create production sample patients, copy legacy records, or drop an existing database. Schema provisioning is a separate operator action, never an API startup side effect.
- Keep EF, DbContext, provider exceptions, and query materialization in the SQL layer. API and jobs call use-case services. Transactions must protect cross-entity invariants, not just individual saves.
- Require resource-level authorization, clinical provenance, immutable issued reports and versioned observations. Never treat a GUID, mobile number, role, UI filter or cached copy as authorization.
- Use explicit command IDs and version checks, server-side bounded paging, non-sensitive structured telemetry, durable separate audit and outbox.
- Files added or changed use File, English Description, and Parent Dependencies headers where the format supports comments. Persian inline comments explain consequential decisions.
- Run architecture, domain, SQL integration (only disposable explicitly provisioned test DB), UI and failure-mode tests before release. Do not mark an untested feature complete.
