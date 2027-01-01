<p align="center"><img src="src/MoneyTracker.Frontend/public/logo.svg" alt="Money Tracker" width="340" /></p>

# Money Tracker

A modular personal finance application built on .NET 11 to track money flows, keep domain logic clean, and evolve safely through tests.

> Built with care, tested with discipline, and yes—complex enough to prove that geeks just wanna have fun.

## Features

- **Transactions:** payments and incomes, with tabs for importing history from Excel and reconciling Amazon charges (see below). Deletions can be undone from the toast.
- **Forecasts:** recurring expected expenses and incomes, plus monthly budgets that reduce the cash projection as they are spent.
- **Net worth:** accounts and balances with cash projections over several horizons and year targets.
- **Receivables:** money owed to you.
- **Investments:** placeholder for now; track investments as "Investments" accounts in the net worth page.
- **Categories:** expense categories used across transactions, imports and reconciliation.
- **Sign-in:** optional "remember me"; without it the session ends sooner.
- **Languages:** English and Italian, switchable in the UI.

## Why this project

Money Tracker is designed to:
- Keep API endpoints thin and push behavior into Business Logic slices.
- Separate domain/data concerns for maintainability and testability.
- Support local development with a dedicated migration service and worker processes.

## Tech stack

- **Backend:** .NET 11, ASP.NET Core API
- **Architecture style:** Vertical Slice Architecture (VSA)
- **Data access:** Entity Framework Core on SQL Server (separate data and EF projects)
- **Frontend:** Angular 22 (`MoneyTracker.Frontend`)
- **Orchestration/dev host:** Aspire 17 (`MoneyTracker.AppHost`)
- **Background services:**
  - `MoneyTracker.ReconciliationWorker`
  - `MoneyTracker.Data.MigrationService`
- **Tests:** xUnit v3 on Microsoft Testing Platform (.NET), Vitest and Playwright (frontend)

## Solution layout

All projects live under `src/`:

- `MoneyTracker.Api` — HTTP API surface
- `MoneyTracker.BusinessLogic` — application use cases and slice logic
- `MoneyTracker.Data` — data abstractions/contracts
- `MoneyTracker.Data.EntityFramework` — EF Core persistence implementation and migrations
- `MoneyTracker.Data.MigrationService` — applies migrations and seed data, then exits
- `MoneyTracker.ReconciliationWorker` — background reconciliation of forecast occurrences (every 12 hours)
- `MoneyTracker.ServiceDefaults` — shared service configuration defaults (OpenTelemetry, health checks, resilience)
- `MoneyTracker.Frontend` — Angular app
- `MoneyTracker.AppHost` — Aspire app host that wires everything together
- `*.Tests` / `*.UnitTests` projects — unit/integration test coverage per layer

## Prerequisites

- .NET 11 SDK (pinned by `global.json`, later feature bands allowed)
- Node.js and npm, for the frontend
- Docker (or Podman): the app host runs SQL Server in a container
- Visual Studio 2026+ (recommended) or a CLI workflow

## Quickstart

From the `src` folder:

1. Install the frontend dependencies (once, and after dependency changes)
   - `cd MoneyTracker.Frontend && npm install && cd ..`
2. Restore and build
   - `dotnet build MoneyTracker.slnx`
3. Run the app host
   - `dotnet run --project MoneyTracker.AppHost`
4. Open the Aspire dashboard link printed in the console, wait for the resources to become healthy, then open the frontend at `http://localhost:58100`.

## Aspire orchestration

`MoneyTracker.AppHost/AppHost.cs` starts, in order:

1. **SQL Server** in a container, with the data kept in the `moneyTrackerSqlDataVolume` volume, and the `moneytacker-db` database.
2. **Migration service**, once the database is up.
3. **API** (health check on `/health`) and **reconciliation worker**, once migrations have run.
4. **Frontend** (`node start.mjs`, which runs `ng serve`) once the API is up. It gets the API address in `MONEYTRACKER_API_URL`.

The frontend uses a fixed port, **58100**: the browser keeps language, theme and sign-in per origin, so a random port on each run would reset them.

The Aspire dashboard shows logs, traces and metrics of all resources. To debug one service, you can still start it on its own, but it then needs a reachable database and connection string.

## Configuration

Configuration comes from the standard .NET sources:
- `appsettings.json`
- `appsettings.Development.json`
- user secrets and environment variables

Under the app host, connection strings are injected by Aspire, so no local configuration is needed. `KeyVault:VaultUri` is empty by default; set it only to load secrets from Azure Key Vault. Keep secrets in user secrets or environment variables, never in committed files.

## Database migrations and seed data

EF Core migrations live in `MoneyTracker.Data.EntityFramework/Migrations`. The migration service applies them and the seed data on every start of the app host, before the API and the worker start, so there is no manual step.

When running services individually, run `MoneyTracker.Data.MigrationService` first, then the API and the worker.

## Importing history from Excel

The **Import** tab of **Transactions** brings past payments and incomes in from an `.xlsx` file (up to 5 MB and 10,000 rows).

1. Download the template from the tab. It is in the UI language, has drop-downs for type, category and one-off, and an instructions sheet.
2. Fill the first sheet, one transaction per row:

   | Column (EN / IT) | Required | Values |
   | --- | --- | --- |
   | Date / Data | yes | Excel date, or text `dd/mm/yyyy` / `yyyy-mm-dd` |
   | Type / Tipo | yes | `Expense`/`Spesa` or `Income`/`Entrata` |
   | Description / Descrizione | yes | up to 100 characters |
   | Amount / Importo | yes | positive, at most 2 decimals (`1234.56`, `1.234,56` also accepted as text) |
   | Category / Categoria | expenses only | name or code of an existing category; unknown names can be mapped in the preview or are created |
   | One-off / Una tantum | no | `Yes`/`Sì` or `No` (empty = No) |

   Headers are matched in either language and in any order; extra columns are ignored. The header may sit below a title row.

   A hand-kept **monthly ledger** is accepted too, with headers like `Luglio | Causale | Categoria | Entrata | Uscita | Metodo pagamento | Mensile/extra`:
   - the first column holds the **day of the month**; its header may be any month name (even a stale one) or `Giorno`/`Day`, and month and year are taken from the **sheet name** (`Luglio 2026`, `Jul 2026`, `2026-07`...);
   - `Causale` is the description; the type follows from which of `Entrata` (income) or `Uscita` (expense) is filled (`0`, `-` or empty count as not filled);
   - an asterisk in `Mensile/extra` marks a one-off expense; unknown columns such as `Metodo pagamento` are ignored;
   - rows with only the day, and `Totale` rows without a day, are skipped.

   Instead of a single sheet you can use **one sheet per month** (e.g. `Settembre 2026`, `Ottobre 2026`, ...), each with the same header. After the upload the preview lists **every sheet with a checkbox**: sheets with transaction columns start ticked, and you can untick summaries, statistics or projections that share the same columns; only the ticked sheets are checked and imported (API: repeatable `sheets` query parameter on the preview and import endpoints). Sheets without a recognised header are shown as ignored, and sheets that look like transactions but cannot be read (missing columns, no month in the name of a day-of-month sheet) are shown with the reason.
3. Upload the file: the preview shows totals, rows with errors, possible duplicates and the categories that will be created. Nothing is saved yet.

   Categories that match an existing one perfectly (same name or code, ignoring case, accents, spaces and punctuation, e.g. `spesa-alimentare` = `Spesa alimentare`) are used directly, without asking. The other expense categories are listed under **Categories to match**. For each one you can keep the default (a new category with the same name), create a new category with another name, or map it to an existing category; a similar existing category is suggested and can be applied with one click (or all suggestions at once). Tick several names to map them **in bulk** to one existing category or to one new category. The preview refreshes and the table shows the original name next to the mapped one (API: `categoryMappings`, an array of `{ "source", "categoryId" }` or `{ "source", "newCategoryName" }`).

   Rows **without a description** or **without an amount** (empty, `0` or `-`) are skipped automatically, with the reason shown; they do not block the import and can still be fixed. Rows with errors can be **fixed in the app**: *Fix* opens the row's values (type, date, description, amount, category, one-off), which are checked again with the same rules as the file; *Skip row* leaves a row out, and *Undo fix* / *Restore* go back to the file. Fixes are kept while you change sheets or mappings and are applied by the import too, so there is no need to edit the workbook and upload it again. Mappings do not change the idempotency key, so remapping and re-importing the same rows still skips them.
4. Confirm. All rows are stored in a single transaction, and only if no row has errors (skipped rows aside).

The preview and import endpoints take a `multipart/form-data` request with a `file` part and an optional `options` JSON part: `{ "sheets": [...], "categoryMappings": [...], "rowCorrections": [{ "sheet", "rowNumber", "skip" } or { "sheet", "rowNumber", "type", "date", "description", "amount", "category", "isOneShot" }], "includePossibleDuplicates": false }`. The raw file as request body with `sheets` / `categoryMappings` / `includePossibleDuplicates` query parameters still works.

Every imported row gets an idempotency key derived from its content, so importing the same (or a longer) file again skips the rows already imported, even if they were deleted afterwards. Rows matching an existing transaction with the same type, date, amount and description are flagged as possible duplicates and skipped unless you include them.

## Reconciling Amazon charges

Card statements only say "Amazon". In **Transactions → Payments**, the **Reconcile Amazon** button above the list (with the number of charges still to reconcile) opens a wizard in place of the list that links those payments to the real Amazon charges and their products, so that each one gets the right category.

1. **Install the button once**: drag *Export Amazon* from the wizard to the bookmarks bar. It is a bookmarklet whose source is in `MoneyTracker.Frontend/src/app/features/amazon/amazon-bookmarklet.ts` (also shown in the wizard). It runs only when clicked and only on amazon.it, loads no external code and sends nothing anywhere: its only requests are GETs of your own order pages, and the result goes to the clipboard or to a downloaded file.
2. **Export**: on amazon.it open *Your payments → Transactions*, click the bookmark and choose the first date. It reads the charges page by page (date, amount, payment method, order number), then opens each order to read its products, and offers *Copy* / *Download file*. If a page change reloads the page, click the bookmark again to continue.
3. **Import**: paste (or upload) the export in the wizard. Charges are recognised by order number, date, amount and position among identical charges, so exports can overlap: what was already imported is skipped. Refunds are not imported.
4. **Pair**: the card payments with "Amazon" or "AMZN" in the description, not yet linked, around the dates of the pending charges, are listed with the proposed charge (same amount, payment dated from 3 days before to 7 days after the charge; ambiguous pairs are flagged). Change a pair from the drop-down (● marks the same amount), leave a payment without a charge, pair a leftover charge with a payment, or ignore it (e.g. paid with a gift card). Charges left unpaired stay for the next run.
5. **Categories**: confirm the category of each payment. Categories chosen before for the same or similar products are suggested; the first option keeps the current one. Optionally the description of paired payments becomes `Amazon - product (+N)`. Saving is a single transaction and can be undone from the toast.

Deleting a linked payment puts its charge back among those to reconcile.

## Testing

### Backend

From the `src` folder, run all tests:
- `dotnet test --solution MoneyTracker.slnx`

Or run per project, for example:
- `dotnet test --project MoneyTracker.BusinessLogic.Tests`
- `dotnet test --project MoneyTracker.Data.MigrationService.UnitTests`

Tests run on xUnit (`xunit.v3` 4.x) with Microsoft Testing Platform (opted in by `global.json`). Code coverage comes from coverlet.MTP:
- `dotnet test --project MoneyTracker.BusinessLogic.Tests --coverlet --coverlet-output-format cobertura`

### Frontend

From `src/MoneyTracker.Frontend`:
- `npm test` — unit tests (Vitest)
- `npm run e2e` — end-to-end tests (Playwright, against a mocked API); `npm run e2e:ui` opens the Playwright UI
- `npm run format:check` — Prettier check (`npm run format` to fix)

## Contributing

- Keep changes focused and small.
- Follow existing slice and project boundaries.
- Add/update tests for behavior changes.
- Prefer clear DTO naming (use `Dto` suffix for transfer models).

## Troubleshooting

- **Build fails after pulling changes:** run `dotnet restore` then rebuild.
- **SQL Server does not start:** make sure Docker (or Podman) is running.
- **Database errors on startup:** check the migration service logs in the Aspire dashboard; the API waits for it to finish.
- **Frontend does not start:** run `npm install` in `MoneyTracker.Frontend`.
- **Port 58100 already in use:** stop the other process; the port is fixed on purpose (see Aspire orchestration).
- **Worker not processing expected data:** ensure dependent services and migration state are healthy.

---

If you are new to the repo, start with `src/MoneyTracker.AppHost` for local orchestration, then inspect `MoneyTracker.BusinessLogic` to understand feature slices.