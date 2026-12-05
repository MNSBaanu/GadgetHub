using Microsoft.EntityFrameworkCore;
using GadgetHubAPI.Data;
using GadgetHubAPI.Services;
using GadgetHubAPI.Configuration;
using GadgetHubAPI.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ServiceUrlsOptions>(
    builder.Configuration.GetSection(ServiceUrlsOptions.SectionName));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ServiceUrlResolver>();
builder.Services.AddScoped(sp => sp.GetRequiredService<ServiceUrlResolver>().GetUrls());

// Database connection
var conn = builder.Configuration.GetConnectionString("GadgetHubDB");
builder.Services.AddDbContext<GadgetHubDBContext>(options => options.UseSqlServer(conn));

// Repository services
builder.Services.AddScoped<ProductRepo>();
builder.Services.AddScoped<CustomerRepo>();
builder.Services.AddScoped<OrderRepo>();
builder.Services.AddScoped<QuotationComparisonRepo>();

builder.Services.AddMemoryCache();
builder.Services.AddScoped<SessionValidator>();
builder.Services.AddTransient<DistributorApiKeyHandler>();
builder.Services.AddHttpClient("Distributor").AddHttpMessageHandler<DistributorApiKeyHandler>();

// HTTP client for distributor services
builder.Services.AddHttpClient<DistributorService>(client =>
{
    client.DefaultRequestHeaders.Add("User-Agent", "GadgetHub-API/1.0");
}).AddHttpMessageHandler<DistributorApiKeyHandler>();

builder.Services.AddHttpClient<OrderProcessingService>().AddHttpMessageHandler<DistributorApiKeyHandler>();
builder.Services.AddHttpClient<ProductService>();

// AutoMapper
builder.Services.AddAutoMapper(AppDomain.CurrentDomain.GetAssemblies());

// Business services
builder.Services.AddScoped<DistributorService>();
builder.Services.AddScoped<OrderProcessingService>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<ProductAdminService>();
builder.Services.AddScoped<DistributorOpsService>();
builder.Services.AddScoped<AppSettingsService>();
builder.Services.AddScoped<CatalogSelectionService>();
builder.Services.AddSingleton<DistributorSessionStore>();
builder.Services.AddScoped<NotificationService>();

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var corsOrigins = new List<string>
{
    "https://gadgethub.runasp.net",
    "http://localhost:7234",
    "https://localhost:7234"
};
corsOrigins.AddRange(builder.Configuration.GetSection("CorsOrigins").Get<string[]>() ?? Array.Empty<string>());

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowGadgetHubWeb", policy =>
    {
        policy.WithOrigins(corsOrigins.Distinct().ToArray())
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

await SchemaUpdater.EnsureAsync(app.Services);

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Use CORS
app.UseCors("AllowGadgetHubWeb");

app.UseAuthorization();
app.MapControllers();

app.Run();
