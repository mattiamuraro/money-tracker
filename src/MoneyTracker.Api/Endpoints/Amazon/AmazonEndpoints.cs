using Microsoft.AspNetCore.Mvc;
using MoneyTracker.Api.Endpoints.Amazon.Contracts;
using MoneyTracker.Api.ExtensionMethods;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Features.Amazon.ApplyAmazonReconciliation;
using MoneyTracker.BusinessLogic.Features.Amazon.GetAmazonReconciliation;
using MoneyTracker.BusinessLogic.Features.Amazon.ImportAmazonCharges;
using MoneyTracker.BusinessLogic.Features.Amazon.UndoAmazonReconciliation;

namespace MoneyTracker.Api.Endpoints.Amazon;

/// <summary>
/// Reconciliation of the card payments that only say "Amazon" with the Amazon charges and products
/// exported by the bookmarklet.
/// </summary>
public static class AmazonEndpoints
{
    internal static WebApplication AddAmazonApis(this WebApplication app)
    {
        var group = app.MapApiGroup(ApiRoutes.Amazon, "Amazon")
            .RequireReadAccess();

        group.MapPost("/import", static async ([FromServices] IHandler<ImportAmazonChargesCommand, ImportAmazonChargesResult> handler, AmazonImportRequest request, CancellationToken cancellationToken) =>
            {
                var command = new ImportAmazonChargesCommand
                {
                    Orders = request.Orders.Select(static o => new AmazonOrderInput
                    {
                        OrderNumber = o.OrderNumber,
                        Items = o.Items.Select(static i => new AmazonOrderItemInput { Title = i.Title, Quantity = i.Quantity, Price = i.Price }).ToList(),
                    }).ToList(),
                    Charges = request.Charges.Select(static c => new AmazonChargeInput
                    {
                        OrderNumber = c.OrderNumber,
                        Date = c.Date,
                        Amount = c.Amount,
                        PaymentMethod = c.PaymentMethod,
                    }).ToList(),
                };

                return Results.Ok(await handler.Handle(command, cancellationToken));
            })
            .RequireWriteAccess()
            .WithName("ImportAmazonCharges")
            .WithDescription("Stores the Amazon charges and order products exported by the bookmarklet, skipping those already imported")
            .Accepts<AmazonImportRequest>("application/json")
            .Produces<ImportAmazonChargesResult>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapGet("/reconciliation", static async ([FromServices] IHandler<GetAmazonReconciliationQuery, AmazonReconciliationDto> handler, CancellationToken cancellationToken) =>
                Results.Ok(await handler.Handle(new GetAmazonReconciliationQuery(), cancellationToken)))
            .WithName("GetAmazonReconciliation")
            .WithDescription("Pending Amazon charges, unlinked Amazon card payments and the proposed pairs")
            .Produces<AmazonReconciliationDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPost("/reconciliation", static async ([FromServices] IHandler<ApplyAmazonReconciliationCommand, ApplyAmazonReconciliationResult> handler, AmazonReconciliationRequest request, CancellationToken cancellationToken) =>
            {
                var command = new ApplyAmazonReconciliationCommand
                {
                    Assignments = request.Assignments.Select(static a => new AmazonPaymentAssignment
                    {
                        PaymentId = a.PaymentId,
                        ChargeId = a.ChargeId,
                        CategoryId = a.CategoryId,
                    }).ToList(),
                    IgnoredChargeIds = request.IgnoredChargeIds,
                    UpdateDescriptions = request.UpdateDescriptions,
                };

                return Results.Ok(await handler.Handle(command, cancellationToken));
            })
            .RequireWriteAccess()
            .WithName("ApplyAmazonReconciliation")
            .WithDescription("Links card payments to Amazon charges and sets their categories in one transaction")
            .Accepts<AmazonReconciliationRequest>("application/json")
            .Produces<ApplyAmazonReconciliationResult>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPost("/reconciliation/undo", static async ([FromServices] IHandler<UndoAmazonReconciliationCommand> handler, AmazonReconciliationUndo request, CancellationToken cancellationToken) =>
            {
                await handler.Handle(new UndoAmazonReconciliationCommand { Undo = request }, cancellationToken);
                return Results.NoContent();
            })
            .RequireWriteAccess()
            .WithName("UndoAmazonReconciliation")
            .WithDescription("Undoes a reconciliation with the data returned when it was applied")
            .Accepts<AmazonReconciliationUndo>("application/json")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        return app;
    }
}
