# Smooches Inc

**Before doing any work, read [docs/PLAN.md](docs/PLAN.md).** It is the binding plan: the order of
work, what's done, who does each step, and the rules for changing it.

- Decisions are recorded in [docs/decisions/ADR.md](docs/decisions/ADR.md), and problems in
  [docs/FINDINGS.md](docs/FINDINGS.md). Both are append-only: never edit an entry; supersede it with
  a new one.
- Don't change the plan without first appending an ADR that justifies the change.
- Every new design decision gets a Claude Doc page, created automatically before its ADR entry, with the link recorded in the entry (ADR-0015, PLAN §1 rule 9).
- Feature designs are in [NotificationsPlan/](NotificationsPlan/README.md); deploy runbooks are in
  [AzureDeploy/](AzureDeploy/README.md).
- Steps marked 🤖✋ in the plan need the operator's OK each time: Azure resources, real databases,
  GitHub secrets, CI, pushing. Merging to `main` deploys and is always the operator's.

## Commands
- API: `dotnet run --project SmoochesApp` (http://localhost:5221); tests: `dotnet test`
- Web: `cd Smooches.UI && npm run dev` (http://localhost:3000); `npm run test:run`, `npx tsc --noEmit`, `npm run build`
- Schema: hand-written numbered scripts in `Smooches.UI/sql/` (no EF migrations).
- Never run tests against the operator's local `Smooches` database. Use a scratch database and drop it.
