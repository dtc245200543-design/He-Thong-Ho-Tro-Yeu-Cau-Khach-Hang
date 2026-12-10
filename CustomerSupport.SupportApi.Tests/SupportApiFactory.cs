using CustomerSupport.SupportApi.Persistence;
using CustomerSupport.SupportApi.Persistence.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CustomerSupport.SupportApi.Tests;

internal sealed class SupportApiFactory : WebApplicationFactory<Program>
{
    private readonly string databaseName = Guid.NewGuid().ToString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting(
            "ConnectionStrings:SupportDatabase",
            "Host=localhost;Database=customersupport_tests;Username=test");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<SupportDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<SupportDbContext>>();
            services.RemoveAll<SupportDbContext>();
            services.AddDbContext<SupportDbContext>(options =>
                options.UseInMemoryDatabase(databaseName));
        });
    }

    public async Task SeedUsersAsync(params Guid[] userIds)
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SupportDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        dbContext.Users.AddRange(userIds.Select(userId => new User { UserId = userId }));
        await dbContext.SaveChangesAsync();
    }

    public async Task SeedAssignedTicketAsync(
        Guid ticketId,
        Guid submitterId,
        Guid assigneeId)
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SupportDbContext>();
        dbContext.Tickets.Add(new Ticket
        {
            TicketId = ticketId,
            SubmittedByUserId = submitterId,
            Content = "Existing assigned request",
            Priority = "Normal",
            Status = TicketStatus.Assigned,
            AssignedUserId = assigneeId,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        });
        await dbContext.SaveChangesAsync();
    }
}
