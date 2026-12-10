using System.Text.Json.Serialization;
using CustomerSupport.SupportApi.Endpoints;
using CustomerSupport.SupportApi.Messaging;
using CustomerSupport.SupportApi.Middleware;
using CustomerSupport.SupportApi.Persistence;
using CustomerSupport.SupportApi.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("SupportDatabase")
    ?? throw new InvalidOperationException(
        "Connection string 'SupportDatabase' is required. Set ConnectionStrings__SupportDatabase.");

builder.Services.AddDbContext<SupportDbContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddSingleton<ITicketCreatedPublisher, RabbitMqTicketCreatedPublisher>();
builder.Services.AddScoped<ITicketService, TicketService>();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddValidation();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapTickets();

app.Run();

public partial class Program
{
}
