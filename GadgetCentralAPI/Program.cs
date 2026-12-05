using Microsoft.EntityFrameworkCore;
using DistributorCore;
using GadgetCentralAPI.Data;

var builder = WebApplication.CreateBuilder(args);

// Database connection
var conn = builder.Configuration.GetConnectionString("GadgetCentralDB");
builder.Services.AddDbContext<GadgetCentralDBContext>(options => options.UseSqlServer(conn));

builder.AddDistributorApi<GadgetCentralDBContext>(new DistributorSettings
{
    Name = "GadgetCentral",
    OrderDeliveryDays = 3,
    QuotationValidityHours = 72,
    QuotationNote = "GadgetCentral - Best value for money",
    Discounts = { (50, 0.85m), (25, 0.90m), (10, 0.95m) },
    DeliveryTiers = { (10, 3), (30, 4) },
    DefaultDeliveryDays = 6
});

var app = builder.Build();
app.UseDistributorApi();
app.Run();
