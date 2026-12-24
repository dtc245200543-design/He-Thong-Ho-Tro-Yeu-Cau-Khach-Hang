using System.Text.Json.Serialization;
using CustomerSupport.SupportApi.Endpoints;
using CustomerSupport.SupportApi.Messaging;
using CustomerSupport.SupportApi.Middleware;
using CustomerSupport.SupportApi.Persistence;
using CustomerSupport.SupportApi.Persistence.Entities;
using CustomerSupport.SupportApi.Services;
using CustomerSupport.Contracts.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("SupportDatabase")
    ?? throw new InvalidOperationException(
        "Connection string 'SupportDatabase' is required. Set ConnectionStrings__SupportDatabase.");
var jwtOptions = JwtOptions.FromValues(
    builder.Configuration["Authentication:Issuer"],
    builder.Configuration["Authentication:Audience"],
    builder.Configuration["Authentication:SigningKey"]);

builder.Services.AddDbContext<SupportDbContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddSingleton<RabbitMqTicketEventPublisher>();
builder.Services.AddSingleton<ITicketCreatedPublisher>(
    services => services.GetRequiredService<RabbitMqTicketEventPublisher>());
builder.Services.AddSingleton<ITicketChangedPublisher>(
    services => services.GetRequiredService<RabbitMqTicketEventPublisher>());
builder.Services.AddScoped<ITicketService, TicketService>();
builder.Services.AddSingleton(jwtOptions);
builder.Services.AddScoped<ClientIdentityService>();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddValidation();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<SupportDbContext>();
    if (dbContext.Database.IsRelational())
    {
        await dbContext.Database.MigrateAsync();
    }
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapTickets();
app.MapClientIdentity();
app.MapGet("/health", () => TypedResults.Ok()).WithName("Health");

app.Run();

public partial class Program
{
}
