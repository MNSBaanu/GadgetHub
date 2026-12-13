using DistributorCore.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using System.Text;

namespace DistributorCore
{
    public static class DistributorApiExtensions
    {
        private const string CorsPolicy = "AllowGadgetHub";

        public static WebApplicationBuilder AddDistributorApi<TContext>(this WebApplicationBuilder builder, DistributorSettings settings)
            where TContext : DistributorDbContext
        {
            builder.Services.AddSingleton(settings);
            builder.Services.AddScoped<DistributorDbContext>(sp => sp.GetRequiredService<TContext>());
            builder.Services.AddScoped<ProductRepo>();
            builder.Services.AddScoped<QuotationRepo>();
            builder.Services.AddAutoMapper(typeof(DistributorSettings).Assembly);

            var corsOrigins = new List<string>
            {
                "http://localhost:7234",
                "https://localhost:7234",
                "http://localhost:7091",
                "https://localhost:7091",
                "http://gadgethub.runasp.net",
                "https://gadgethub.runasp.net",
                "http://gadgethub-gadgethub.runasp.net",
                "https://gadgethub-gadgethub.runasp.net"
            };
            corsOrigins.AddRange(builder.Configuration.GetSection("CorsOrigins").Get<string[]>() ?? Array.Empty<string>());

            builder.Services.AddCors(options =>
            {
                options.AddPolicy(CorsPolicy, policy =>
                {
                    policy.WithOrigins(corsOrigins.Distinct().ToArray())
                          .AllowAnyMethod()
                          .AllowAnyHeader()
                          .AllowCredentials()
                          .SetIsOriginAllowedToAllowWildcardSubdomains();
                });
            });

            builder.Services.AddControllers().AddApplicationPart(typeof(DistributorSettings).Assembly);
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();
            return builder;
        }

        public static WebApplication UseDistributorApi(this WebApplication app)
        {
            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseHttpsRedirection();
            app.UseCors(CorsPolicy);

            var distributorApiKey = app.Configuration["DistributorApiKey"];
            var isDevelopment = app.Environment.IsDevelopment();
            if (string.IsNullOrEmpty(distributorApiKey))
            {
                if (isDevelopment)
                    app.Logger.LogWarning("DistributorApiKey is not set: order and quotation endpoints accept requests without an API key (Development only).");
                else
                    app.Logger.LogError("DistributorApiKey is not set: order, quotation and product write endpoints will refuse every request.");
            }
            app.Use(async (context, next) =>
            {
                if (!IsAllowed(context.Request, distributorApiKey, isDevelopment))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }
                await next();
            });

            app.UseAuthorization();
            app.MapControllers();
            return app;
        }

        // The product catalogue is public (the storefront reads it from the browser).
        // Everything else - orders and quotations, which hold customer details, and every write - needs the API key.
        // With no key configured, only Development accepts those requests.
        public static bool IsAllowed(HttpRequest request, string? apiKey, bool isDevelopment = false)
        {
            var method = request.Method;
            if (HttpMethods.IsOptions(method))
                return true;

            var isRead = HttpMethods.IsGet(method) || HttpMethods.IsHead(method);
            if (isRead && request.Path.StartsWithSegments("/api/product", StringComparison.OrdinalIgnoreCase))
                return true;
            if (isRead && isDevelopment && request.Path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase))
                return true;

            if (string.IsNullOrEmpty(apiKey))
                return isDevelopment;

            var supplied = request.Headers["X-Api-Key"].ToString();
            return CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(supplied)),
                SHA256.HashData(Encoding.UTF8.GetBytes(apiKey)));
        }
    }
}
