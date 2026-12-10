using RabbitMQ.Client;

namespace CustomerSupport.AssignmentWorker.Messaging;

internal static class RabbitMqConnectionFactory
{
    public static ConnectionFactory Create(IConfiguration configuration, string clientName)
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
            ClientProvidedName = clientName
        };
        factory.Uri = rabbitMqUri;
        return factory;
    }
}
