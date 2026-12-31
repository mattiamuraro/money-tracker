using Microsoft.AspNetCore.Mvc;
using MoneyTracker.Api.Endpoints.Accounts.Contracts;
using MoneyTracker.Api.ExtensionMethods;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Time;
using MoneyTracker.BusinessLogic.Features.Accounts.CreateAccount;
using MoneyTracker.BusinessLogic.Features.Accounts.DeleteAccount;
using MoneyTracker.BusinessLogic.Features.Accounts.DeleteProjectionBenchmark;
using MoneyTracker.BusinessLogic.Features.Accounts.GetAccounts;
using MoneyTracker.BusinessLogic.Features.Accounts.GetAccountTypes;
using MoneyTracker.BusinessLogic.Features.Accounts.GetBalanceProjection;
using MoneyTracker.BusinessLogic.Features.Accounts.GetProjectionBenchmarks;
using MoneyTracker.BusinessLogic.Features.Accounts.RestoreAccount;
using MoneyTracker.BusinessLogic.Features.Accounts.SaveProjectionBenchmark;
using MoneyTracker.BusinessLogic.Features.Accounts.UpdateAccount;

namespace MoneyTracker.Api.Endpoints.Accounts;

public static class AccountEndpoints
{
    internal static WebApplication AddAccountApis(this WebApplication app)
    {
        var types = app.MapApiGroup(ApiRoutes.AccountTypes, "Accounts")
            .RequireReadAccess();

        types.MapGet("/", static async ([FromServices] IHandler<GetAccountTypesQuery, List<AccountTypeDto>> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetAccountTypesQuery(), cancellationToken);
                return Results.Ok(result.Select(static t => new AccountTypeResponse
                {
                    Id = t.Id,
                    Name = t.Name,
                    Code = t.Code,
                    IsLiability = t.IsLiability,
                    AllowsNegativeBalance = t.AllowsNegativeBalance,
                    IsInvestment = t.IsInvestment
                }));
            })
            .WithName("GetAccountTypes")
            .WithDescription("Retrieves the account types (checking account, credit card, cash, investments)")
            .Produces<IEnumerable<AccountTypeResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        var group = app.MapApiGroup(ApiRoutes.Accounts, "Accounts")
            .RequireReadAccess();

        group.MapGet("/", static async ([FromServices] IHandler<GetAccountsQuery, List<AccountDto>> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetAccountsQuery(), cancellationToken);
                return Results.Ok(result.Select(static a => new AccountResponse
                {
                    Id = a.Id,
                    Name = a.Name,
                    AccountTypeId = a.AccountTypeId,
                    AccountTypeCode = a.AccountTypeCode,
                    Balance = a.Balance,
                    InvestedAmount = a.InvestedAmount,
                    BalanceDate = a.BalanceDate,
                    IsLiability = a.IsLiability,
                    ModifiedAt = a.ModifiedAt
                }));
            })
            .WithName("GetAccounts")
            .WithDescription("Retrieves all accounts with their latest balance")
            .Produces<IEnumerable<AccountResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapGet("/projection", static async ([FromServices] IHandler<GetBalanceProjectionQuery, BalanceProjectionDto> handler, [FromServices] TimeProvider timeProvider, [AsParameters] BalanceProjectionQuery query, CancellationToken cancellationToken) =>
            {
                var p = await handler.Handle(new GetBalanceProjectionQuery(query.GetEndDate(timeProvider.GetLocalToday()), query.UsesInvestedAmount()), cancellationToken);
                return Results.Ok(new BalanceProjectionResponse
                {
                    EndDate = p.EndDate,
                    ReferenceDate = p.ReferenceDate,
                    OldestBalanceDate = p.OldestBalanceDate,
                    AccountCount = p.AccountCount,
                    StartingBalance = p.StartingBalance,
                    RecordedIncome = p.RecordedIncome,
                    RecordedExpenses = p.RecordedExpenses,
                    PendingIncome = p.PendingIncome,
                    PendingExpenses = p.PendingExpenses,
                    OpenReceivables = p.OpenReceivables,
                    Investments = p.Investments,
                    InvestmentValuation = p.InvestmentsAtInvestedAmount ? InvestmentValuationQuery.InvestedValuation : InvestmentValuationQuery.MarketValuation,
                    BudgetReserve = p.BudgetReserve,
                    Budgets = p.Budgets.Select(static b => new BudgetProjectionLineResponse
                    {
                        BudgetId = b.BudgetId,
                        Name = b.Name,
                        Budgeted = b.Budgeted,
                        Consumed = b.Consumed,
                        Reserve = b.Reserve
                    }).ToList(),
                    ProjectedBalance = p.ProjectedBalance,
                    EndsBeforeReference = p.EndsBeforeReference,
                    ExceedsForecastWindow = p.ExceedsForecastWindow
                });
            })
            .WithName("GetBalanceProjection")
            .WithDescription("Projects the liquid balance at a date (date=yyyy-MM-dd) or at the end of a month (month=yyyy-MM)")
            .Produces<BalanceProjectionResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapGet("/projection/benchmarks", static async ([FromServices] IHandler<GetProjectionBenchmarksQuery, List<ProjectionBenchmarkDto>> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetProjectionBenchmarksQuery(), cancellationToken);
                return Results.Ok(result.Select(ToBenchmarkResponse));
            })
            .WithName("GetProjectionBenchmarks")
            .WithDescription("Retrieves the saved year targets, most recent year first")
            .Produces<IEnumerable<ProjectionBenchmarkResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPost("/projection/benchmarks", static async ([FromServices] IHandler<SaveProjectionBenchmarkCommand, ProjectionBenchmarkDto> handler, [AsParameters] ProjectionBenchmarkQuery query, CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new SaveProjectionBenchmarkCommand(query.UsesInvestedAmount()), cancellationToken);
                return Results.Ok(ToBenchmarkResponse(result));
            })
            .RequireWriteAccess()
            .WithName("SaveProjectionBenchmark")
            .WithDescription("Freezes the year-end projection as the target of the current year (of the next one in December), replacing the previous one")
            .Produces<ProjectionBenchmarkResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapDelete("/projection/benchmarks/{year:int}", static async ([FromServices] IHandler<DeleteProjectionBenchmarkCommand> handler, int year, CancellationToken cancellationToken) =>
            {
                await handler.Handle(new DeleteProjectionBenchmarkCommand(year), cancellationToken);
                return Results.NoContent();
            })
            .RequireWriteAccess()
            .WithName("DeleteProjectionBenchmark")
            .WithDescription("Deletes the target of a year")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPost("/", static async ([FromServices] IHandler<CreateAccountCommand, Guid> handler, AccountRequest request, CancellationToken cancellationToken) =>
            {
                var command = new CreateAccountCommand
                {
                    Name = request.Name,
                    AccountTypeId = request.AccountTypeId,
                    Balance = request.Balance,
                    InvestedAmount = request.InvestedAmount,
                    BalanceDate = request.BalanceDate
                };

                var id = await handler.Handle(command, cancellationToken);
                return ApiEndpointConventions.CreatedResource(ApiRoutes.Accounts, id);
            })
            .RequireWriteAccess()
            .WithName("CreateAccount")
            .WithDescription("Creates an account")
            .Accepts<AccountRequest>("application/json")
            .Produces<Guid>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPut("/{id:guid}", static async ([FromServices] IHandler<UpdateAccountCommand> handler, Guid id, AccountRequest request, CancellationToken cancellationToken) =>
            {
                var command = new UpdateAccountCommand
                {
                    Id = id,
                    Name = request.Name,
                    AccountTypeId = request.AccountTypeId,
                    Balance = request.Balance,
                    InvestedAmount = request.InvestedAmount,
                    BalanceDate = request.BalanceDate
                };

                await handler.Handle(command, cancellationToken);
                return Results.NoContent();
            })
            .RequireWriteAccess()
            .WithName("UpdateAccount")
            .WithDescription("Updates an account (e.g. a new balance)")
            .Accepts<AccountRequest>("application/json")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapDelete("/{id:guid}", static async ([FromServices] IHandler<DeleteAccountCommand> handler, Guid id, CancellationToken cancellationToken) =>
            {
                await handler.Handle(new DeleteAccountCommand(id), cancellationToken);
                return Results.NoContent();
            })
            .RequireWriteAccess()
            .WithName("DeleteAccount")
            .WithDescription("Deletes an account")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPost("/{id:guid}/restore", static async ([FromServices] IHandler<RestoreAccountCommand> handler, Guid id, CancellationToken cancellationToken) =>
            {
                await handler.Handle(new RestoreAccountCommand(id), cancellationToken);
                return Results.NoContent();
            })
            .RequireWriteAccess()
            .WithName("RestoreAccount")
            .WithDescription("Restores a deleted account (undo)")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        return app;
    }

    private static ProjectionBenchmarkResponse ToBenchmarkResponse(ProjectionBenchmarkDto b) => new()
    {
        Year = b.Year,
        TargetDate = b.TargetDate,
        SavedOn = b.SavedOn,
        ReferenceDate = b.ReferenceDate,
        StartingBalance = b.StartingBalance,
        OpenReceivables = b.OpenReceivables,
        Investments = b.Investments,
        InvestmentValuation = b.InvestmentsAtInvestedAmount ? InvestmentValuationQuery.InvestedValuation : InvestmentValuationQuery.MarketValuation,
        RecordedIncome = b.RecordedIncome,
        RecordedExpenses = b.RecordedExpenses,
        PendingIncome = b.PendingIncome,
        PendingExpenses = b.PendingExpenses,
        BudgetReserve = b.BudgetReserve,
        ProjectedBalance = b.ProjectedBalance
    };
}
