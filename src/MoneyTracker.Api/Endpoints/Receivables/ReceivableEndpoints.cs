using Microsoft.AspNetCore.Mvc;
using MoneyTracker.Api.Endpoints.Receivables.Contracts;
using MoneyTracker.Api.ExtensionMethods;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Features.Receivables.CloseReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.CreateReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.DeleteReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.GetReceivables;
using MoneyTracker.BusinessLogic.Features.Receivables.ReopenReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.RestoreReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.UpdateReceivable;

namespace MoneyTracker.Api.Endpoints.Receivables;

public static class ReceivableEndpoints
{
    internal static WebApplication AddReceivableApis(this WebApplication app)
    {
        var group = app.MapApiGroup(ApiRoutes.Receivables, "Receivables")
            .RequireReadAccess();

        group.MapGet("/", static async ([FromServices] IHandler<GetReceivablesQuery, List<ReceivableDto>> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetReceivablesQuery(), cancellationToken);
                return Results.Ok(result.Select(static r => new ReceivableResponse
                {
                    Id = r.Id,
                    Description = r.Description,
                    Counterparty = r.Counterparty,
                    Amount = r.Amount,
                    StartDate = r.StartDate,
                    ExpectedCloseDate = r.ExpectedCloseDate,
                    ClosedDate = r.ClosedDate,
                    ModifiedAt = r.ModifiedAt
                }));
            })
            .WithName("GetReceivables")
            .WithDescription("Retrieves all receivables, open ones first")
            .Produces<IEnumerable<ReceivableResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPost("/", static async ([FromServices] IHandler<CreateReceivableCommand, Guid> handler, ReceivableRequest request, CancellationToken cancellationToken) =>
            {
                var command = new CreateReceivableCommand
                {
                    Description = request.Description,
                    Counterparty = request.Counterparty,
                    Amount = request.Amount,
                    StartDate = request.StartDate,
                    ExpectedCloseDate = request.ExpectedCloseDate
                };

                var id = await handler.Handle(command, cancellationToken);
                return ApiEndpointConventions.CreatedResource(ApiRoutes.Receivables, id);
            })
            .RequireWriteAccess()
            .WithName("CreateReceivable")
            .WithDescription("Creates a receivable")
            .Accepts<ReceivableRequest>("application/json")
            .Produces<Guid>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPut("/{id:guid}", static async ([FromServices] IHandler<UpdateReceivableCommand> handler, Guid id, ReceivableRequest request, CancellationToken cancellationToken) =>
            {
                var command = new UpdateReceivableCommand
                {
                    Id = id,
                    Description = request.Description,
                    Counterparty = request.Counterparty,
                    Amount = request.Amount,
                    StartDate = request.StartDate,
                    ExpectedCloseDate = request.ExpectedCloseDate
                };

                await handler.Handle(command, cancellationToken);
                return Results.NoContent();
            })
            .RequireWriteAccess()
            .WithName("UpdateReceivable")
            .WithDescription("Updates a receivable")
            .Accepts<ReceivableRequest>("application/json")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPost("/{id:guid}/close", static async ([FromServices] IHandler<CloseReceivableCommand> handler, Guid id, CloseReceivableRequest request, CancellationToken cancellationToken) =>
            {
                await handler.Handle(new CloseReceivableCommand { ReceivableId = id, ClosedDate = request.ClosedDate }, cancellationToken);
                return Results.NoContent();
            })
            .RequireWriteAccess()
            .WithName("CloseReceivable")
            .WithDescription("Marks a receivable as collected")
            .Accepts<CloseReceivableRequest>("application/json")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPost("/{id:guid}/reopen", static async ([FromServices] IHandler<ReopenReceivableCommand> handler, Guid id, CancellationToken cancellationToken) =>
            {
                await handler.Handle(new ReopenReceivableCommand(id), cancellationToken);
                return Results.NoContent();
            })
            .RequireWriteAccess()
            .WithName("ReopenReceivable")
            .WithDescription("Marks a collected receivable as open again")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapDelete("/{id:guid}", static async ([FromServices] IHandler<DeleteReceivableCommand> handler, Guid id, CancellationToken cancellationToken) =>
            {
                await handler.Handle(new DeleteReceivableCommand(id), cancellationToken);
                return Results.NoContent();
            })
            .RequireWriteAccess()
            .WithName("DeleteReceivable")
            .WithDescription("Deletes a receivable")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPost("/{id:guid}/restore", static async ([FromServices] IHandler<RestoreReceivableCommand> handler, Guid id, CancellationToken cancellationToken) =>
            {
                await handler.Handle(new RestoreReceivableCommand(id), cancellationToken);
                return Results.NoContent();
            })
            .RequireWriteAccess()
            .WithName("RestoreReceivable")
            .WithDescription("Restores a deleted receivable (undo)")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        return app;
    }
}
