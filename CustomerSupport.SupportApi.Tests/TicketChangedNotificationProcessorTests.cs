using CustomerSupport.Contracts.Events;
using CustomerSupport.NotificationService.Notifications;

namespace CustomerSupport.SupportApi.Tests;

public sealed class TicketChangedNotificationProcessorTests
{
    [Fact]
    public async Task SendsNotificationToSubmitterAndAssignedUserOnce()
    {
        var userId = Guid.NewGuid();
        var dispatcher = new RecordingNotificationDispatcher();
        var processor = new TicketChangedNotificationProcessor(dispatcher);
        var ticketChanged = CreateTicketChangedEvent(
            submittedByUserId: userId,
            assignedUserId: userId);

        await processor.ProcessAsync(ticketChanged, CancellationToken.None);

        var notification = Assert.Single(dispatcher.Notifications);
        Assert.Equal(ticketChanged.TicketId, notification.TicketId);
        Assert.Equal(ticketChanged.Status, notification.Status);
        Assert.Equal(ticketChanged.ChangedAt, notification.ChangedAt);
        Assert.Equal([userId], notification.RecipientUserIds);
    }

    [Fact]
    public async Task PreservesAssignedGroupForGroupNotificationDelivery()
    {
        var groupId = Guid.NewGuid();
        var dispatcher = new RecordingNotificationDispatcher();
        var processor = new TicketChangedNotificationProcessor(dispatcher);

        await processor.ProcessAsync(
            CreateTicketChangedEvent(assignedGroupId: groupId),
            CancellationToken.None);

        var notification = Assert.Single(dispatcher.Notifications);
        Assert.Equal(groupId, notification.AssignedGroupId);
        Assert.Single(notification.RecipientUserIds);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Unknown")]
    public async Task RejectsUnsupportedStatus(string status)
    {
        var dispatcher = new RecordingNotificationDispatcher();
        var processor = new TicketChangedNotificationProcessor(dispatcher);

        await Assert.ThrowsAsync<InvalidTicketChangedEventException>(
            () => processor.ProcessAsync(
                CreateTicketChangedEvent(status: status),
                CancellationToken.None));

        Assert.Empty(dispatcher.Notifications);
    }

    [Fact]
    public async Task RejectsAssignedTicketWithoutExactlyOneTarget()
    {
        var dispatcher = new RecordingNotificationDispatcher();
        var processor = new TicketChangedNotificationProcessor(dispatcher);

        await Assert.ThrowsAsync<InvalidTicketChangedEventException>(
            () => processor.ProcessAsync(
                CreateTicketChangedEvent(),
                CancellationToken.None));

        Assert.Empty(dispatcher.Notifications);
    }

    private static TicketChangedEvent CreateTicketChangedEvent(
        Guid? submittedByUserId = null,
        Guid? assignedUserId = null,
        Guid? assignedGroupId = null,
        string status = "Assigned") =>
        new(
            Guid.NewGuid(),
            submittedByUserId ?? Guid.NewGuid(),
            status,
            assignedUserId,
            assignedGroupId,
            DateTimeOffset.UtcNow);

    private sealed class RecordingNotificationDispatcher : INotificationDispatcher
    {
        public List<TicketNotification> Notifications { get; } = [];

        public Task DispatchAsync(
            TicketNotification notification,
            CancellationToken cancellationToken)
        {
            Notifications.Add(notification);
            return Task.CompletedTask;
        }
    }
}
