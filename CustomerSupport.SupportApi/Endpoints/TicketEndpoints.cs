using CustomerSupport.SupportApi.Contracts;
using CustomerSupport.SupportApi.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CustomerSupport.SupportApi.Endpoints;

public static class TicketEndpoints
{
    public static void MapTickets(this WebApplication app)
    {
        app.MapPost("/tickets", async Task<Created<TicketDetailResponse>> (
            CreateTicketRequest request,
            ITicketService tickets,
            CancellationToken cancellationToken) =>
        {
            var ticket = await tickets.CreateAsync(request, cancellationToken);
            return TypedResults.Created($"/tickets/{ticket.TicketId}", ticket);
        })
        .WithName("CreateTicket")
        .WithSummary("Create a support ticket")
        .WithDescription("Creates a new, unassigned ticket with status New.")
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        app.MapGet("/tickets", async Task<Ok<IReadOnlyList<TicketSummaryResponse>>> (
            ITicketService tickets,
            CancellationToken cancellationToken) =>
        {
            var result = await tickets.GetAllAsync(cancellationToken);
            return TypedResults.Ok(result);
        })
        .WithName("GetTickets")
        .WithSummary("List support tickets")
        .WithDescription("Returns all support tickets with their current assignment and status.");

        app.MapGet("/tickets/{id:guid}", async Task<Results<Ok<TicketDetailResponse>, NotFound>> (
            Guid id,
            ITicketService tickets,
            CancellationToken cancellationToken) =>
        {
            var ticket = await tickets.GetByIdAsync(id, cancellationToken);
            return ticket is null
                ? TypedResults.NotFound()
                : TypedResults.Ok(ticket);
        })
        .WithName("GetTicketById")
        .WithSummary("Get a support ticket")
        .WithDescription("Returns one support ticket and its change history.")
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPatch("/tickets/{id:guid}/status", async Task<Results<Ok<TicketDetailResponse>, NotFound>> (
            Guid id,
            PatchTicketStatusRequest request,
            ITicketService tickets,
            CancellationToken cancellationToken) =>
        {
            var ticket = await tickets.UpdateStatusAsync(id, request, cancellationToken);
            return ticket is null
                ? TypedResults.NotFound()
                : TypedResults.Ok(ticket);
        })
        .WithName("UpdateTicketStatus")
        .WithSummary("Update a ticket status")
        .WithDescription("Sets the ticket status to New, Assigned, InProgress, or Resolved.")
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapGet("/users/{userId:guid}/tickets", async Task<Ok<IReadOnlyList<TicketSummaryResponse>>> (
            Guid userId,
            ITicketService tickets,
            CancellationToken cancellationToken) =>
        {
            var result = await tickets.GetBySubmitterAsync(userId, cancellationToken);
            return TypedResults.Ok(result);
        })
        .WithName("GetUserTickets")
        .WithSummary("List tickets submitted by a user")
        .WithDescription("Returns an empty list when the user has not submitted any tickets.");
    }
}
