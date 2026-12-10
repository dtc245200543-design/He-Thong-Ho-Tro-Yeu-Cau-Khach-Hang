using System.Text.Json;
using CustomerSupport.Contracts.Events;
using RabbitMQ.Client;

namespace CustomerSupport.SupportApi.Messaging;

public sealed class RabbitMqTicketCreatedPublisher(
    IConfiguration configuration,
    ILogger<RabbitMqTicketCreatedPublisher> logger) : ITicketCreatedPublisher, IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private readonly SemaphoreSlim publishLock = new(1, 1);
    private IConnection? connection;
    private IChannel? channel;

    public async Task PublishAsync(
        TicketCreatedEvent message,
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
                Type = RabbitMqTopology.TicketCreatedRoutingKey
            };

            await channel!.BasicPublishAsync(
                exchange: RabbitMqTopology.Exchange,
                routingKey: RabbitMqTopology.TicketCreatedRoutingKey,
                mandatory: true,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken);

            logger.LogInformation(
                "RabbitMQ confirmed ticket-created event for ticket {TicketId}.",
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
                "Could not publish ticket-created event for ticket {TicketId}.",
                message.TicketId);
            throw new RabbitMqPublishException(
                "RabbitMQ did not confirm the ticket-created message.",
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

            var configuredUri = configuration.GetConnectionString("RabbitMq");
            if (!Uri.TryCreate(configuredUri, UriKind.Absolute, out var rabbitMqUri)
                || (rabbitMqUri.Scheme != "amqp" && rabbitMqUri.Scheme != "amqps"))
            {
                throw new InvalidOperationException(
                    "Set ConnectionStrings__RabbitMq to an AMQP or AMQPS URI.");
            }

            var factory = new ConnectionFactory
            {
                AutomaticRecoveryEnabled = false,
                ClientProvidedName = "CustomerSupport.SupportApi"
            };
            factory.Uri = rabbitMqUri;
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
                queue: RabbitMqTopology.AssignmentQueue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                cancellationToken: cancellationToken);
            await channel.QueueBindAsync(
                queue: RabbitMqTopology.AssignmentQueue,
                exchange: RabbitMqTopology.Exchange,
                routingKey: RabbitMqTopology.TicketCreatedRoutingKey,
                cancellationToken: cancellationToken);
        }
    }
}
