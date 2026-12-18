using System.Text.Json;
using CustomerSupport.Contracts.Events;
using CustomerSupport.NotificationService.Notifications;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace CustomerSupport.NotificationService.Messaging;

public sealed class RabbitMqTicketChangedConsumer(
    IConfiguration configuration,
    TicketChangedNotificationProcessor notificationProcessor,
    ILogger<RabbitMqTicketChangedConsumer> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = CreateConnectionFactory(configuration);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection =
                    await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync();
                await DeclareTopologyAsync(channel, stoppingToken);
                await channel.BasicQosAsync(
                    prefetchSize: 0,
                    prefetchCount: 1,
                    global: false,
                    cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += (_, delivery) =>
                    HandleDeliveryAsync(channel, delivery, stoppingToken);

                await channel.BasicConsumeAsync(
                    queue: RabbitMqTopology.NotificationQueue,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                logger.LogInformation(
                    "Consuming ticket-changed events from {Queue}.",
                    RabbitMqTopology.NotificationQueue);

                while (connection.IsOpen
                    && channel.IsOpen
                    && !stoppingToken.IsCancellationRequested)
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                }

                if (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning("RabbitMQ connection closed; reconnecting.");
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "RabbitMQ consumer failed; reconnecting.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task HandleDeliveryAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        CancellationToken cancellationToken)
    {
        TicketChangedEvent? ticketChanged;
        try
        {
            ticketChanged = JsonSerializer.Deserialize<TicketChangedEvent>(
                delivery.Body.Span,
                JsonOptions);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(
                exception,
                "Rejecting malformed ticket-changed message {DeliveryTag}.",
                delivery.DeliveryTag);
            await channel.BasicRejectAsync(
                delivery.DeliveryTag,
                requeue: false,
                cancellationToken);
            return;
        }

        if (ticketChanged is null)
        {
            logger.LogWarning(
                "Rejecting empty ticket-changed message {DeliveryTag}.",
                delivery.DeliveryTag);
            await channel.BasicRejectAsync(
                delivery.DeliveryTag,
                requeue: false,
                cancellationToken);
            return;
        }

        try
        {
            await notificationProcessor.ProcessAsync(ticketChanged, cancellationToken);
            await channel.BasicAckAsync(
                delivery.DeliveryTag,
                multiple: false,
                cancellationToken);
        }
        catch (InvalidTicketChangedEventException exception)
        {
            logger.LogWarning(
                exception,
                "Rejecting invalid ticket-changed event for ticket {TicketId}.",
                ticketChanged.TicketId);
            await channel.BasicRejectAsync(
                delivery.DeliveryTag,
                requeue: false,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Notification processing failed for ticket {TicketId}; message will be requeued.",
                ticketChanged.TicketId);
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            await channel.BasicNackAsync(
                delivery.DeliveryTag,
                multiple: false,
                requeue: true,
                cancellationToken);
        }
    }

    private static ConnectionFactory CreateConnectionFactory(IConfiguration configuration)
    {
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
            ClientProvidedName = "CustomerSupport.NotificationService"
        };
        factory.Uri = rabbitMqUri;
        return factory;
    }

    private static async Task DeclareTopologyAsync(
        IChannel channel,
        CancellationToken cancellationToken)
    {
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
