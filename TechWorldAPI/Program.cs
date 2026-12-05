using Microsoft.EntityFrameworkCore;
using DistributorCore;
using TechWorldAPI.Data;

var builder = WebApplication.CreateBuilder(args);

// Database connection
var conn = builder.Configuration.GetConnectionString("TechWorldDB");
builder.Services.AddDbContext<TechWorldDBContext>(options =>
{
    options.UseSqlServer(conn);
    options.ConfigureWarnings(warnings => warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
});

builder.AddDistributorApi<TechWorldDBContext>(new DistributorSettings
{
    Name = "TechWorld",
    OrderDeliveryDays = 1,
    QuotationValidityHours = 48,
    QuotationNote = "TechWorld - Premium quality guaranteed",
    Discounts = { (20, 0.90m), (10, 0.95m) },
    DeliveryTiers = { (3, 1), (10, 2) },
    DefaultDeliveryDays = 4
});

var app = builder.Build();
app.UseDistributorApi();
app.Run();
