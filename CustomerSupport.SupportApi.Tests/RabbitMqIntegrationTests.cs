using System.Text.Json;
using CustomerSupport.Contracts.Events;
using CustomerSupport.SupportApi.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;

namespace CustomerSupport.SupportApi.Tests;

public sealed class RabbitMqIntegrationTests
{
    [Fact]
    public async Task ReportsFailureWhenBrokerConnectionCannotBeEstablished()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:RabbitMq"] = "amqp://127.0.0.1:1/%2f"
            })
            .Build();
        await using var publisher = new RabbitMqTicketCreatedPublisher(
            configuration,
            NullLogger<RabbitMqTicketCreatedPublisher>.Instance);
        var message = new TicketCreatedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Connection failure test",
            "Normal",
            "New",
            DateTimeOffset.UtcNow);

        await Assert.ThrowsAsync<RabbitMqPublishException>(
            () => publisher.PublishAsync(message, CancellationToken.None));
    }

    [RabbitMqFact]
    public async Task PublishedTicketCreatedEventCanBeReceivedFromRabbitMq()
    {
        var rabbitMqUri = Environment.GetEnvironmentVariable("ConnectionStrings__RabbitMq")!;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:RabbitMq"] = rabbitMqUri
            })
            .Build();
        var connectionFactory = new ConnectionFactory { Uri = new Uri(rabbitMqUri) };

        await using var connection = await connectionFactory.CreateConnectionAsync();
        await using var consumerChannel = await connection.CreateChannelAsync();
        await consumerChannel.ExchangeDeclareAsync(
            exchange: RabbitMqTopology.Exchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false);
        var queue = await consumerChannel.QueueDeclareAsync(
            queue: string.Empty,
            durable: false,
            exclusive: true,
            autoDelete: true);
        await consumerChannel.QueueBindAsync(
            queue: queue.QueueName,
            exchange: RabbitMqTopology.Exchange,
            routingKey: RabbitMqTopology.TicketCreatedRoutingKey);

        await using var publisher = new RabbitMqTicketCreatedPublisher(
            configuration,
            NullLogger<RabbitMqTicketCreatedPublisher>.Instance);
        var message = new TicketCreatedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "RabbitMQ integration test",
            "Normal",
            "New",
            DateTimeOffset.UtcNow);

        await publisher.PublishAsync(message, CancellationToken.None);

        var received = await consumerChannel.BasicGetAsync(queue.QueueName, autoAck: false);
        Assert.NotNull(received);
        var deserialized = JsonSerializer.Deserialize<TicketCreatedEvent>(
            received.Body.Span,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(message, deserialized);
        await consumerChannel.BasicAckAsync(received.DeliveryTag, multiple: false);
    }
}

public sealed class RabbitMqFactAttribute : FactAttribute
{
    public RabbitMqFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("ConnectionStrings__RabbitMq")))
        {
            Skip = "Set ConnectionStrings__RabbitMq to run against a live, isolated RabbitMQ broker.";
        }
    }
}
