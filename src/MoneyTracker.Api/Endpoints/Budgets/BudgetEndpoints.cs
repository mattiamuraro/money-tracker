using Microsoft.AspNetCore.Mvc;
using MoneyTracker.Api.Endpoints.Budgets.Contracts;
using MoneyTracker.Api.ExtensionMethods;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Features.Budgets.CreateBudget;
using MoneyTracker.BusinessLogic.Features.Budgets.DeleteBudget;
using MoneyTracker.BusinessLogic.Features.Budgets.GetBudgets;
using MoneyTracker.BusinessLogic.Features.Budgets.RestoreBudget;
using MoneyTracker.BusinessLogic.Features.Budgets.UpdateBudget;

namespace MoneyTracker.Api.Endpoints.Budgets;

public static class BudgetEndpoints
{
    internal static WebApplication AddBudgetApis(this WebApplication app)
    {
        var group = app.MapApiGroup(ApiRoutes.Budgets, "Budgets")
            .RequireReadAccess();

        group.MapGet("/", static async ([FromServices] IHandler<GetBudgetsQuery, List<BudgetDto>> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetBudgetsQuery(), cancellationToken);
                return Results.Ok(result.Select(static b => new BudgetResponse
                {
                    Id = b.Id,
                    Name = b.Name,
                    MonthlyAmount = b.MonthlyAmount,
                    Categories = b.Categories.Select(static c => new BudgetCategoryResponse { Id = c.Id, Name = c.Name }).ToList(),
                    Month = b.Month,
                    Spent = b.Spent,
                    Planned = b.Planned,
                    Remaining = b.Remaining,
                    ModifiedAt = b.ModifiedAt
                }));
            })
            .WithName("GetBudgets")
            .WithDescription("Retrieves the monthly budgets with their consumption in the current month")
            .Produces<IEnumerable<BudgetResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPost("/", static async ([FromServices] IHandler<CreateBudgetCommand, Guid> handler, BudgetRequest request, CancellationToken cancellationToken) =>
            {
                var command = new CreateBudgetCommand
                {
                    Name = request.Name,
                    MonthlyAmount = request.MonthlyAmount,
                    CategoryIds = request.CategoryIds
                };

                var id = await handler.Handle(command, cancellationToken);
                return ApiEndpointConventions.CreatedResource(ApiRoutes.Budgets, id);
            })
            .RequireWriteAccess()
            .WithName("CreateBudget")
            .WithDescription("Creates a monthly budget eroded by the given categories")
            .Accepts<BudgetRequest>("application/json")
            .Produces<Guid>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPut("/{id:guid}", static async ([FromServices] IHandler<UpdateBudgetCommand> handler, Guid id, BudgetRequest request, CancellationToken cancellationToken) =>
            {
                var command = new UpdateBudgetCommand
                {
                    Id = id,
                    Name = request.Name,
                    MonthlyAmount = request.MonthlyAmount,
                    CategoryIds = request.CategoryIds
                };

                await handler.Handle(command, cancellationToken);
                return Results.NoContent();
            })
            .RequireWriteAccess()
            .WithName("UpdateBudget")
            .WithDescription("Updates a monthly budget and its categories")
            .Accepts<BudgetRequest>("application/json")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapDelete("/{id:guid}", static async ([FromServices] IHandler<DeleteBudgetCommand> handler, Guid id, CancellationToken cancellationToken) =>
            {
                await handler.Handle(new DeleteBudgetCommand(id), cancellationToken);
                return Results.NoContent();
            })
            .RequireWriteAccess()
            .WithName("DeleteBudget")
            .WithDescription("Deletes a budget")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPost("/{id:guid}/restore", static async ([FromServices] IHandler<RestoreBudgetCommand> handler, Guid id, CancellationToken cancellationToken) =>
            {
                await handler.Handle(new RestoreBudgetCommand(id), cancellationToken);
                return Results.NoContent();
            })
            .RequireWriteAccess()
            .WithName("RestoreBudget")
            .WithDescription("Restores a deleted budget (undo)")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        return app;
    }
}
