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

// Photos are now WebP. Carts saved earlier still hold the old .jpg addresses, so serve the new file for those.
app.Use((context, next) =>
{
    var path = context.Request.Path.Value;
    if (path != null && path.StartsWith("/assets/products/") && path.EndsWith(".jpg")
        && !app.Environment.WebRootFileProvider.GetFileInfo(path).Exists)
    {
        context.Request.Path = path[..^4] + ".webp";
    }
    return next();
});

app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = response =>
    {
        // Browsers reuse pictures for a day, then check again, so a replaced photo appears by itself.
        if (response.Context.Request.Path.StartsWithSegments("/assets"))
        {
            response.Context.Response.Headers.CacheControl = "public, max-age=86400";
        }
    }
});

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
