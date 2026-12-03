using CustomerSupport.SupportApi.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("SupportDatabase")
    ?? throw new InvalidOperationException(
        "Connection string 'SupportDatabase' is required. Set ConnectionStrings__SupportDatabase.");

builder.Services.AddDbContext<SupportDbContext>(options =>
    options.UseNpgsql(connectionString));

var app = builder.Build();

app.Run();
