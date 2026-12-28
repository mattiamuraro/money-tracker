# Money Tracker

A modular personal finance application built on .NET 10 to track money flows, keep domain logic clean, and evolve safely through tests.

> Built with care, tested with discipline, and yes—complex enough to prove that geeks just wanna have fun.

## Why this project

Money Tracker is designed to:
- Keep API endpoints thin and push behavior into Business Logic slices.
- Separate domain/data concerns for maintainability and testability.
- Support local development with a dedicated migration service and worker processes.

## Tech stack

- **Backend:** .NET 10
- **Architecture style:** Vertical Slice Architecture (VSA)
- **Data access:** Entity Framework (separate data and EF projects)
- **Frontend:** Dedicated frontend project (`MoneyTracker.Frontend`)
- **Orchestration/dev host:** `MoneyTracker.AppHost`
- **Workers:**
  - `MoneyTracker.ReconciliationWorker`
  - `MoneyTracker.Data.MigrationService`

## Solution layout

- `MoneyTracker.Api` — HTTP API surface
- `MoneyTracker.BusinessLogic` — application use cases and slice logic
- `MoneyTracker.Data` — data abstractions/contracts
- `MoneyTracker.Data.EntityFramework` — EF Core persistence implementation
- `MoneyTracker.Data.MigrationService` — migration/seeding execution service
- `MoneyTracker.ReconciliationWorker` — background reconciliation processing
- `MoneyTracker.ServiceDefaults` — shared service configuration defaults
- `*.Tests` projects — unit/integration test coverage per layer

## Prerequisites

- .NET 10 SDK
- A local database instance compatible with the configured EF provider
- Visual Studio 2026+ (recommended) or compatible CLI workflow

## Quickstart

From the `src` folder:

1. Restore packages
   - `dotnet restore MoneyTracker.slnx`
2. Build solution
   - `dotnet build MoneyTracker.slnx`
3. Run the app host (recommended local entry point)
   - `dotnet run --project MoneyTracker.AppHost`

If your workflow runs services individually, start API and required worker/migration projects separately.

## .NET Aspire orchestration

This solution uses an Aspire-style local orchestration entry point via `MoneyTracker.AppHost`.

What this gives you:
- Central startup of app components for local development.
- Consistent service wiring through shared defaults (`MoneyTracker.ServiceDefaults`).
- Easier diagnostics when running API, workers, and infrastructure together.

Recommended local flow with Aspire:
1. Run `dotnet run --project MoneyTracker.AppHost`.
2. Verify all required services become healthy.
3. Use the exposed endpoints/UI from the orchestrated environment.

If you need to debug a single service deeply, you can still run projects individually.

## Configuration

Configuration is loaded from standard .NET configuration sources, such as:
- `appsettings.json`
- `appsettings.Development.json`
- Environment variables

Set connection strings and secrets using local user secrets or environment variables (do not commit secrets).

## Database migrations and seed data

Use the migration service to apply migrations and initialize required reference/context data for local environments.

Typical flow:
1. Ensure database connection settings are valid.
2. Run the migration service project.
3. Start API and workers.

## Importing history from Excel

The **Import** page brings past payments and incomes in from an `.xlsx` file (up to 5 MB and 10,000 rows).

1. Download the template from the page. It is in the UI language, has drop-downs for type, category and one-off, and an instructions sheet.
2. Fill the first sheet, one transaction per row:

   | Column (EN / IT) | Required | Values |
   | --- | --- | --- |
   | Date / Data | yes | Excel date, or text `dd/mm/yyyy` / `yyyy-mm-dd` |
   | Type / Tipo | yes | `Expense`/`Spesa` or `Income`/`Entrata` |
   | Description / Descrizione | yes | up to 100 characters |
   | Amount / Importo | yes | positive, at most 2 decimals (`1234.56`, `1.234,56` also accepted as text) |
   | Category / Categoria | expenses only | name or code of an existing category; unknown names are created |
   | One-off / Una tantum | no | `Yes`/`Sì` or `No` (empty = No) |

   Headers are matched in either language and in any order; extra columns are ignored. The header may sit below a title row.

   A hand-kept **monthly ledger** is accepted too, with headers like `Luglio | Causale | Categoria | Entrata | Uscita | Metodo pagamento | Mensile/extra`:
   - the first column holds the **day of the month**; its header may be any month name (even a stale one) or `Giorno`/`Day`, and month and year are taken from the **sheet name** (`Luglio 2026`, `Jul 2026`, `2026-07`...);
   - `Causale` is the description; the type follows from which of `Entrata` (income) or `Uscita` (expense) is filled (`0`, `-` or empty count as not filled);
   - an asterisk in `Mensile/extra` marks a one-off expense; unknown columns such as `Metodo pagamento` are ignored;
   - rows with only the day, and `Totale` rows without a day, are skipped.

   Instead of a single sheet you can use **one sheet per month** (e.g. `Settembre 2026`, `Ottobre 2026`, ...), each with the same header: every visible sheet is read and the preview shows the sheet of each row. Sheets without any recognised header (notes, summaries) are ignored and listed in the preview; a sheet with only some of the required columns blocks the import, so a typo in one month's header cannot silently drop that month.
3. Upload the file: the preview shows totals, rows with errors, possible duplicates and the categories that will be created. Nothing is saved yet.
4. Confirm. All rows are stored in a single transaction, and only if no row has errors.

Every imported row gets an idempotency key derived from its content, so importing the same (or a longer) file again skips the rows already imported, even if they were deleted afterwards. Rows matching an existing transaction with the same type, date, amount and description are flagged as possible duplicates and skipped unless you include them.

## Testing

Run all tests:
- `dotnet test MoneyTracker.slnx`

Or run per project, for example:
- `dotnet test MoneyTracker.BusinessLogic.Tests`
- `dotnet test MoneyTracker.Data.MigrationService.UnitTests`

## Contributing

- Keep changes focused and small.
- Follow existing slice and project boundaries.
- Add/update tests for behavior changes.
- Prefer clear DTO naming (use `Dto` suffix for transfer models).

## Troubleshooting

- **Build fails after pulling changes:** run `dotnet restore` then rebuild.
- **Database errors on startup:** verify connection strings and run migration service first.
- **Worker not processing expected data:** ensure dependent services and migration state are healthy.

---

If you are new to the repo, start with `MoneyTracker.AppHost` for local orchestration, then inspect `MoneyTracker.BusinessLogic` to understand feature slices.