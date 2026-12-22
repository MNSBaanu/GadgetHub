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
// Missing pages get our own page; the API routes under /api keep their plain status codes.
app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api"),
    pages => pages.UseStatusCodePagesWithReExecute("/Error", "?code={0}"));

app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

app.MapRazorPages();
app.MapControllers();

// Older pages and bookmarks link to /Support, which is covered by the contact page.
app.MapGet("/Support", () => Results.Redirect("/Contact", permanent: true));

app.MapGet("/api-config.js", (ServiceUrlResolver serviceUrls) =>
{
    var api = serviceUrls.GadgetHubApi;
    return Results.Content($"window.GADGETHUB_API_URL='{api}';", "application/javascript");
});

app.Run();
