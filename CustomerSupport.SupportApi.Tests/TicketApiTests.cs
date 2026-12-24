using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CustomerSupport.SupportApi.Contracts;
using CustomerSupport.SupportApi.Persistence.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CustomerSupport.SupportApi.Tests;

public sealed class TicketApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task CreatesAndReadsTicketsThroughAllReadEndpoints()
    {
        var submitterId = Guid.NewGuid();
        using var factory = new SupportApiFactory();
        await factory.SeedUsersAsync(submitterId);
        using var client = factory.CreateClient();

        using var createResponse = await client.PostAsJsonAsync(
            "/tickets",
            new CreateTicketRequest
            {
                SubmittedByUserId = submitterId,
                Content = "Unable to access my account",
                Priority = "High"
            });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await ReadJsonAsync<TicketDetailResponse>(createResponse.Content);
        Assert.NotNull(created);
        Assert.Equal(TicketStatus.New, created.Status);
        Assert.Null(created.AssignedUserId);
        Assert.Null(created.AssignedGroupId);
        Assert.Single(created.History);
        Assert.Equal("Created", created.History[0].ChangeType);
        Assert.Equal($"/tickets/{created.TicketId}", createResponse.Headers.Location?.OriginalString);
        var publishedMessage = Assert.Single(factory.Publisher.Messages);
        Assert.Equal(created.TicketId, publishedMessage.TicketId);
        Assert.Equal(submitterId, publishedMessage.SubmittedByUserId);
        Assert.Equal(created.Content, publishedMessage.Content);
        Assert.Equal(created.Priority, publishedMessage.Priority);
        Assert.Equal(created.CreatedAt, publishedMessage.CreatedAt);
        Assert.Equal("New", publishedMessage.Status);

        var list = await client.GetFromJsonAsync<List<TicketSummaryResponse>>("/tickets", JsonOptions);
        Assert.NotNull(list);
        Assert.Contains(list, ticket => ticket.TicketId == created.TicketId);

        var detail = await client.GetFromJsonAsync<TicketDetailResponse>(
            $"/tickets/{created.TicketId}",
            JsonOptions);
        Assert.NotNull(detail);
        Assert.Equal(created.Content, detail.Content);
        Assert.Single(detail.History);

        var userTickets = await client.GetFromJsonAsync<List<TicketSummaryResponse>>(
            $"/users/{submitterId}/tickets",
            JsonOptions);
        Assert.NotNull(userTickets);
        Assert.Contains(userTickets, ticket => ticket.TicketId == created.TicketId);

        var emptyUserTickets = await client.GetFromJsonAsync<List<TicketSummaryResponse>>(
            $"/users/{Guid.NewGuid()}/tickets",
            JsonOptions);
        Assert.NotNull(emptyUserTickets);
        Assert.Empty(emptyUserTickets);
    }

    [Fact]
    public async Task UpdatesStatusAndRecordsHistory()
    {
        var submitterId = Guid.NewGuid();
        var assigneeId = Guid.NewGuid();
        var ticketId = Guid.NewGuid();
        using var factory = new SupportApiFactory();
        await factory.SeedUsersAsync(submitterId, assigneeId);
        await factory.SeedAssignedTicketAsync(ticketId, submitterId, assigneeId);
        using var client = factory.CreateClient();

        var storedTicket = await client.GetFromJsonAsync<TicketDetailResponse>(
            $"/tickets/{ticketId}",
            JsonOptions);
        Assert.NotNull(storedTicket);
        Assert.Equal(assigneeId, storedTicket.AssignedUserId);

        using var response = await client.PatchAsJsonAsync(
            $"/tickets/{ticketId}/status",
            new PatchTicketStatusRequest { Status = "InProgress" });

        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            await response.Content.ReadAsStringAsync());
        var updated = await ReadJsonAsync<TicketDetailResponse>(response.Content);
        Assert.NotNull(updated);
        Assert.Equal(TicketStatus.InProgress, updated.Status);
        Assert.Equal(assigneeId, updated.AssignedUserId);
        var history = Assert.Single(updated.History);
        Assert.Equal(TicketStatus.Assigned, history.OldStatus);
        Assert.Equal(TicketStatus.InProgress, history.NewStatus);
        var inProgressEvent = Assert.Single(factory.Publisher.ChangedMessages);
        Assert.Equal(ticketId, inProgressEvent.TicketId);
        Assert.Equal(submitterId, inProgressEvent.SubmittedByUserId);
        Assert.Equal(nameof(TicketStatus.InProgress), inProgressEvent.Status);
        Assert.Equal(assigneeId, inProgressEvent.AssignedUserId);
        Assert.Null(inProgressEvent.AssignedGroupId);

        using var resolvedResponse = await client.PatchAsJsonAsync(
            $"/tickets/{ticketId}/status",
            new PatchTicketStatusRequest { Status = "Resolved" });
        Assert.True(
            resolvedResponse.StatusCode == HttpStatusCode.OK,
            await resolvedResponse.Content.ReadAsStringAsync());
        var resolved = await ReadJsonAsync<TicketDetailResponse>(resolvedResponse.Content);
        Assert.NotNull(resolved);
        Assert.Equal(TicketStatus.Resolved, resolved.Status);
        Assert.Equal(2, resolved.History.Count);
        Assert.Equal(
            TicketStatus.Resolved.ToString(),
            factory.Publisher.ChangedMessages[1].Status);

        using var unchangedResponse = await client.PatchAsJsonAsync(
            $"/tickets/{ticketId}/status",
            new PatchTicketStatusRequest { Status = "Resolved" });
        Assert.Equal(HttpStatusCode.OK, unchangedResponse.StatusCode);
        Assert.Equal(2, factory.Publisher.ChangedMessages.Count);

        using var reopenResponse = await client.PatchAsJsonAsync(
            $"/tickets/{ticketId}/status",
            new PatchTicketStatusRequest { Status = "New" });
        Assert.Equal(HttpStatusCode.OK, reopenResponse.StatusCode);
        var reopened = await ReadJsonAsync<TicketDetailResponse>(reopenResponse.Content);
        Assert.NotNull(reopened);
        Assert.Null(reopened.AssignedUserId);
        Assert.Equal(3, reopened.History.Count);
        Assert.Equal(TicketStatus.New.ToString(), factory.Publisher.ChangedMessages[2].Status);
        Assert.Null(factory.Publisher.ChangedMessages[2].AssignedUserId);
        Assert.Null(factory.Publisher.ChangedMessages[2].AssignedGroupId);
    }

    [Fact]
    public async Task ReturnsProblemDetailsForInvalidInputAndUnknownSubmitter()
    {
        using var factory = new SupportApiFactory();
        using var client = factory.CreateClient();

        using var invalidRequest = await client.PostAsJsonAsync(
            "/tickets",
            new
            {
                submittedByUserId = Guid.Empty,
                content = "Request",
                priority = "Normal"
            });
        Assert.Equal(HttpStatusCode.BadRequest, invalidRequest.StatusCode);

        using var unknownSubmitter = await client.PostAsJsonAsync(
            "/tickets",
            new CreateTicketRequest
            {
                SubmittedByUserId = Guid.NewGuid(),
                Content = "Request",
                Priority = "Normal"
            });
        Assert.Equal(HttpStatusCode.BadRequest, unknownSubmitter.StatusCode);
        var problem = await unknownSubmitter.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        Assert.Equal(StatusCodes.Status400BadRequest, problem?.Status);
        Assert.StartsWith(
            "application/problem+json",
            unknownSubmitter.Content.Headers.ContentType?.ToString(),
            StringComparison.Ordinal);

        using var invalidStatus = await client.PatchAsJsonAsync(
            $"/tickets/{Guid.NewGuid()}/status",
            new PatchTicketStatusRequest { Status = "Unsupported" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);

        using var numericStatus = await client.PatchAsJsonAsync(
            $"/tickets/{Guid.NewGuid()}/status",
            new PatchTicketStatusRequest { Status = "0" });
        Assert.Equal(HttpStatusCode.BadRequest, numericStatus.StatusCode);
    }

    [Fact]
    public async Task ReturnsConflictWhenChangingUnassignedTicketToAssignedStatus()
    {
        var submitterId = Guid.NewGuid();
        using var factory = new SupportApiFactory();
        await factory.SeedUsersAsync(submitterId);
        using var client = factory.CreateClient();

        using var createResponse = await client.PostAsJsonAsync(
            "/tickets",
            new CreateTicketRequest
            {
                SubmittedByUserId = submitterId,
                Content = "Request",
                Priority = "Normal"
            });
        var created = await ReadJsonAsync<TicketDetailResponse>(createResponse.Content);
        Assert.NotNull(created);

        using var updateResponse = await client.PatchAsJsonAsync(
            $"/tickets/{created.TicketId}/status",
            new PatchTicketStatusRequest { Status = "Assigned" });

        Assert.Equal(HttpStatusCode.Conflict, updateResponse.StatusCode);
    }

    [Fact]
    public async Task ReturnsNotFoundForMissingTickets()
    {
        using var factory = new SupportApiFactory();
        using var client = factory.CreateClient();
        var ticketId = Guid.NewGuid();

        using var getResponse = await client.GetAsync($"/tickets/{ticketId}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);

        using var patchResponse = await client.PatchAsJsonAsync(
            $"/tickets/{ticketId}/status",
            new PatchTicketStatusRequest { Status = "Resolved" });
        Assert.Equal(HttpStatusCode.NotFound, patchResponse.StatusCode);
    }

    [Fact]
    public async Task ReturnsServiceUnavailableIfMessagePublishingFailsAfterSavingTicket()
    {
        var submitterId = Guid.NewGuid();
        using var factory = new SupportApiFactory(publisherFails: true);
        await factory.SeedUsersAsync(submitterId);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/tickets",
            new CreateTicketRequest
            {
                SubmittedByUserId = submitterId,
                Content = "Request",
                Priority = "Normal"
            });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Empty(factory.Publisher.Messages);
        var storedTickets = await client.GetFromJsonAsync<List<TicketSummaryResponse>>(
            "/tickets",
            JsonOptions);
        Assert.NotNull(storedTickets);
        Assert.Single(storedTickets);
    }

    [Fact]
    public async Task ReturnsServiceUnavailableIfStatusEventPublishingFailsAfterSavingStatus()
    {
        var submitterId = Guid.NewGuid();
        var assigneeId = Guid.NewGuid();
        var ticketId = Guid.NewGuid();
        using var factory = new SupportApiFactory(publisherFails: true);
        await factory.SeedUsersAsync(submitterId, assigneeId);
        await factory.SeedAssignedTicketAsync(ticketId, submitterId, assigneeId);
        using var client = factory.CreateClient();

        using var response = await client.PatchAsJsonAsync(
            $"/tickets/{ticketId}/status",
            new PatchTicketStatusRequest { Status = "InProgress" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var storedTicket = await client.GetFromJsonAsync<TicketDetailResponse>(
            $"/tickets/{ticketId}",
            JsonOptions);
        Assert.Equal(TicketStatus.InProgress, storedTicket?.Status);
        Assert.Empty(factory.Publisher.ChangedMessages);
    }

    [Fact]
    public async Task ExposesOpenApiDocumentWithAllRequiredEndpoints()
    {
        using var factory = new SupportApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"/tickets\"", document, StringComparison.Ordinal);
        Assert.Contains("\"/tickets/{id}\"", document, StringComparison.Ordinal);
        Assert.Contains("\"/tickets/{id}/status\"", document, StringComparison.Ordinal);
        Assert.Contains("\"/users/{userId}/tickets\"", document, StringComparison.Ordinal);
    }

    private static Task<T?> ReadJsonAsync<T>(HttpContent content) =>
        content.ReadFromJsonAsync<T>(JsonOptions);
}
