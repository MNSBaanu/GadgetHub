using Microsoft.EntityFrameworkCore;
using DistributorCore;
using ElectroComAPI.Data;

var builder = WebApplication.CreateBuilder(args);

// Database connection
var conn = builder.Configuration.GetConnectionString("ElectroComDB");
builder.Services.AddDbContext<ElectroComDBContext>(options =>
{
    options.UseSqlServer(conn);
    options.ConfigureWarnings(warnings => warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
});

builder.AddDistributorApi<ElectroComDBContext>(new DistributorSettings
{
    Name = "ElectroCom",
    OrderDeliveryDays = 2,
    QuotationValidityHours = 24,
    QuotationNote = "ElectroCom - Fast delivery guaranteed",
    Discounts = { (10, 0.95m), (5, 0.98m) },
    DeliveryTiers = { (5, 2), (20, 3) },
    DefaultDeliveryDays = 5
});

var app = builder.Build();
app.UseDistributorApi();
app.Run();
