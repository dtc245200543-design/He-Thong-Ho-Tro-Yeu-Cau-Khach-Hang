using System.Text.Json;
using CustomerSupport.AssignmentWorker.Assignment;
using CustomerSupport.Contracts.Events;
using RabbitMQ.Client;

namespace CustomerSupport.AssignmentWorker.Messaging;

public sealed class RabbitMqTicketChangedPublisher(
    IConfiguration configuration,
    ILogger<RabbitMqTicketChangedPublisher> logger)
    : ITicketChangedPublisher, IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private readonly SemaphoreSlim publishLock = new(1, 1);
    private IConnection? connection;
    private IChannel? channel;

    public async Task PublishAsync(
        TicketChangedEvent message,
        CancellationToken cancellationToken)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions);
        await publishLock.WaitAsync(cancellationToken);

        try
        {
            await EnsureChannelAsync(cancellationToken);

            var properties = new BasicProperties
            {
                ContentType = "application/json",
                MessageId = message.TicketId.ToString("D"),
                Persistent = true,
                Type = RabbitMqTopology.TicketChangedRoutingKey
            };

            await channel!.BasicPublishAsync(
                exchange: RabbitMqTopology.Exchange,
                routingKey: RabbitMqTopology.TicketChangedRoutingKey,
                mandatory: true,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken);

            logger.LogInformation(
                "RabbitMQ confirmed ticket-changed event for ticket {TicketId}.",
                message.TicketId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Could not publish ticket-changed event for ticket {TicketId}.",
                message.TicketId);
            throw new RabbitMqPublishException(
                "RabbitMQ did not confirm the ticket-changed message.",
                exception);
        }
        finally
        {
            publishLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await publishLock.WaitAsync();
        try
        {
            if (channel is not null)
            {
                await channel.DisposeAsync();
                channel = null;
            }

            if (connection is not null)
            {
                await connection.DisposeAsync();
                connection = null;
            }
        }
        finally
        {
            publishLock.Release();
            publishLock.Dispose();
        }
    }

    private async Task EnsureChannelAsync(CancellationToken cancellationToken)
    {
        if (connection is null || !connection.IsOpen)
        {
            if (channel is not null)
            {
                await channel.DisposeAsync();
                channel = null;
            }

            if (connection is not null)
            {
                await connection.DisposeAsync();
                connection = null;
            }

            var factory = RabbitMqConnectionFactory.Create(
                configuration,
                "CustomerSupport.AssignmentWorker.Publisher");
            connection = await factory.CreateConnectionAsync(cancellationToken);
        }

        if (channel is null || !channel.IsOpen)
        {
            if (channel is not null)
            {
                await channel.DisposeAsync();
            }

            channel = await connection.CreateChannelAsync(
                new CreateChannelOptions(
                    publisherConfirmationsEnabled: true,
                    publisherConfirmationTrackingEnabled: true),
                cancellationToken);

            await channel.ExchangeDeclareAsync(
                exchange: RabbitMqTopology.Exchange,
                type: ExchangeType.Topic,
                durable: true,
                autoDelete: false,
                cancellationToken: cancellationToken);
            await channel.QueueDeclareAsync(
                queue: RabbitMqTopology.NotificationQueue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                cancellationToken: cancellationToken);
            await channel.QueueBindAsync(
                queue: RabbitMqTopology.NotificationQueue,
                exchange: RabbitMqTopology.Exchange,
                routingKey: RabbitMqTopology.TicketChangedRoutingKey,
                cancellationToken: cancellationToken);
        }
    }
}

public sealed class RabbitMqPublishException(string message, Exception innerException)
    : Exception(message, innerException);
