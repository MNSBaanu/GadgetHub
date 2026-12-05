using DistributorCore.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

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
            if (string.IsNullOrEmpty(distributorApiKey))
            {
                app.Logger.LogWarning("DistributorApiKey is not set: write endpoints accept requests without an API key.");
            }
            app.Use(async (context, next) =>
            {
                if (!IsAllowed(context.Request, distributorApiKey))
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

        public static bool IsAllowed(HttpRequest request, string? apiKey)
        {
            var method = request.Method;
            var isReadOnly = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);
            return isReadOnly || string.IsNullOrEmpty(apiKey) || request.Headers["X-Api-Key"].ToString() == apiKey;
        }
    }
}
