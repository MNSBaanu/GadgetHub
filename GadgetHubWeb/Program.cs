using GadgetHubWeb.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddControllers();

// Add HttpClient for API calls
builder.Services.AddHttpClient();

builder.Services.AddSingleton<AdminSessionStore>();
builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ServiceUrlResolver>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

app.MapRazorPages();
app.MapControllers();

app.MapGet("/api-config.js", (ServiceUrlResolver serviceUrls) =>
{
    var api = serviceUrls.GadgetHubApi;
    return Results.Content($"window.GADGETHUB_API_URL='{api}';", "application/javascript");
});

app.Run();
