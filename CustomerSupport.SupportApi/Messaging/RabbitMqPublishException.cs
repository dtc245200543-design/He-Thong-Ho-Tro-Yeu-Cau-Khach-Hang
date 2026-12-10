namespace CustomerSupport.SupportApi.Messaging;

public sealed class RabbitMqPublishException(string message, Exception innerException)
    : Exception(message, innerException)
{
}
