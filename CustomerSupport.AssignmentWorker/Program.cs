using CustomerSupport.AssignmentWorker.Assignment;
using CustomerSupport.AssignmentWorker.Consumers;
using CustomerSupport.AssignmentWorker.Messaging;
using CustomerSupport.AssignmentWorker.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);

var supportDatabase = builder.Configuration.GetConnectionString("SupportDatabase");
if (string.IsNullOrWhiteSpace(supportDatabase))
{
    throw new InvalidOperationException(
        "Set ConnectionStrings__SupportDatabase to the PostgreSQL connection string.");
}

builder.Services.AddDbContextFactory<AssignmentDbContext>(
    options => options.UseNpgsql(supportDatabase));
builder.Services.AddSingleton<ITicketChangedPublisher, RabbitMqTicketChangedPublisher>();
builder.Services.AddSingleton<TicketAssignmentProcessor>();
builder.Services.AddHostedService<RabbitMqTicketCreatedConsumer>();

using var host = builder.Build();
await host.RunAsync();
