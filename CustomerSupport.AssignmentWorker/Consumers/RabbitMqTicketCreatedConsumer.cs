using System.Text.Json;
using CustomerSupport.AssignmentWorker.Assignment;
using CustomerSupport.AssignmentWorker.Messaging;
using CustomerSupport.Contracts.Events;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace CustomerSupport.AssignmentWorker.Consumers;

public sealed class RabbitMqTicketCreatedConsumer(
    IConfiguration configuration,
    TicketAssignmentProcessor assignmentProcessor,
    ILogger<RabbitMqTicketCreatedConsumer> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = RabbitMqConnectionFactory.Create(
            configuration,
            "CustomerSupport.AssignmentWorker.Consumer");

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
                    queue: RabbitMqTopology.AssignmentQueue,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                logger.LogInformation(
                    "Consuming ticket-created messages from {Queue}.",
                    RabbitMqTopology.AssignmentQueue);

                while (connection.IsOpen && channel.IsOpen && !stoppingToken.IsCancellationRequested)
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
        TicketCreatedEvent? message;
        try
        {
            message = JsonSerializer.Deserialize<TicketCreatedEvent>(
                delivery.Body.Span,
                JsonOptions);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(
                exception,
                "Rejecting malformed ticket-created message {DeliveryTag}.",
                delivery.DeliveryTag);
            await channel.BasicRejectAsync(
                delivery.DeliveryTag,
                requeue: false,
                cancellationToken);
            return;
        }

        if (message is null)
        {
            logger.LogWarning(
                "Rejecting empty ticket-created message {DeliveryTag}.",
                delivery.DeliveryTag);
            await channel.BasicRejectAsync(
                delivery.DeliveryTag,
                requeue: false,
                cancellationToken);
            return;
        }

        try
        {
            var outcome = await assignmentProcessor.ProcessAsync(message, cancellationToken);
            if (outcome is AssignmentOutcome.InvalidMessage or AssignmentOutcome.TicketMissing)
            {
                logger.LogWarning(
                    "Rejecting ticket-created message for ticket {TicketId}: {Outcome}.",
                    message.TicketId,
                    outcome);
                await channel.BasicRejectAsync(
                    delivery.DeliveryTag,
                    requeue: false,
                    cancellationToken);
                return;
            }

            await channel.BasicAckAsync(
                delivery.DeliveryTag,
                multiple: false,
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
                "Assignment processing failed for ticket {TicketId}; message will be requeued.",
                message.TicketId);
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            await channel.BasicNackAsync(
                delivery.DeliveryTag,
                multiple: false,
                requeue: true,
                cancellationToken);
        }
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
