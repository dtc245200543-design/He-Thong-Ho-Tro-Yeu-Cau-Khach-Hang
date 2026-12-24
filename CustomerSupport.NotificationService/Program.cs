using CustomerSupport.Contracts.Security;
using CustomerSupport.NotificationService.Hubs;
using CustomerSupport.NotificationService.Messaging;
using CustomerSupport.NotificationService.Notifications;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.IdentityModel.Tokens;

namespace CustomerSupport.NotificationService;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var jwtOptions = JwtOptions.FromValues(
            builder.Configuration["Authentication:Issuer"],
            builder.Configuration["Authentication:Audience"],
            builder.Configuration["Authentication:SigningKey"]);
        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(
                        jwtOptions.GetSigningKeyBytes()),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(accessToken)
                            && context.HttpContext.Request.Path.StartsWithSegments(
                                "/hubs/ticket-notifications"))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    }
                };
            });
        builder.Services.AddAuthorization();
        builder.Services.AddSignalR();
        builder.Services.AddSingleton<IUserIdProvider, GuidSignalRUserIdProvider>();
        builder.Services.AddSingleton<INotificationDispatcher, SignalRNotificationDispatcher>();
        builder.Services.AddSingleton<TicketChangedNotificationProcessor>();
        if (builder.Configuration.GetValue(
                "NotificationService:RunRabbitMqConsumer",
                defaultValue: true))
        {
            builder.Services.AddHostedService<RabbitMqTicketChangedConsumer>();
        }

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/health", () => Results.Ok()).WithName("Health");
        app.MapHub<TicketNotificationsHub>("/hubs/ticket-notifications")
            .RequireAuthorization();
        await app.RunAsync();
    }
}
