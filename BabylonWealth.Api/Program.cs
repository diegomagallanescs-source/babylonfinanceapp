using System.Reflection;
using System.Text.Json.Serialization;
using BabylonWealth.Api.BackgroundServices;
using BabylonWealth.Api.Middleware;
using BabylonWealth.Infrastructure.Extensions;
using BabylonWealth.Infrastructure.Persistence;
using BabylonWealth.Infrastructure.Seeders;
using Microsoft.EntityFrameworkCore;
using BabylonWealth.Services.Extensions;
using Microsoft.OpenApi.Models;

namespace Babylon.Api
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddControllers()
                .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen(options =>
            {
                options.SwaggerDoc("v1", new OpenApiInfo { Title = "Babylon Wealth API", Version = "v1" });

                // Add the JWT lock button to Swagger UI
                var scheme = new OpenApiSecurityScheme
                {
                    Name = "Authorization",
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "Paste your JWT here (without the 'Bearer ' prefix)."
                };
                options.AddSecurityDefinition("Bearer", scheme);
                options.AddSecurityRequirement(new OpenApiSecurityRequirement
                {
                    {
                        new OpenApiSecurityScheme
                        {
                            Reference = new OpenApiReference
                            {
                                Type = ReferenceType.SecurityScheme,
                                Id = "Bearer"
                            }
                        },
                        Array.Empty<string>()
                    }
                });

                var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
                var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
                options.IncludeXmlComments(xmlPath);
            });
            builder.Services.AddInfrastructure(builder.Configuration);
            builder.Services.AddApplicationServices();
            builder.Services.AddHostedService<SnapshotBackgroundService>();

            builder.Services.AddCors(options =>
            {
                options.AddPolicy("FrontendPolicy", policy =>
                {
                    var configured = builder.Configuration
                        .GetSection("AllowedOrigins")
                        .Get<string[]>() ?? [];
                    var frontendUrl = Environment.GetEnvironmentVariable("FRONTEND_URL");
                    var allowedOrigins = string.IsNullOrEmpty(frontendUrl)
                        ? configured
                        : [.. configured, frontendUrl];
                    policy.WithOrigins(allowedOrigins)
                          .AllowAnyHeader()
                          .AllowAnyMethod()
                          .AllowCredentials();
                });
            });

            var app = builder.Build();

            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<BabylonDbContext>();

                // Migrate() is relational-only. Guarding it lets the integration tests boot the
                // real app against an in-memory provider; against Postgres this is unchanged.
                if (db.Database.IsRelational())
                    db.Database.Migrate();
            }

            await BankSeeder.SeedAsync(app.Services);

            if (app.Environment.IsDevelopment())
            {
                // Dev-only troubleshooting: say WHICH config source supplied each Plaid setting and how long
                // the value is — never the value itself. Answers "is my secret actually being read?".
                var root = (IConfigurationRoot)builder.Configuration;
                foreach (var key in new[] { "Plaid:Environment", "Plaid:ClientId", "Plaid:Secret", "Plaid:TokenEncryptionKey", "Anthropic:ApiKey" })
                {
                    string? source = null;
                    string? value = null;
                    foreach (var provider in root.Providers.Reverse())
                    {
                        if (provider.TryGet(key, out var v)) { source = provider.ToString(); value = v; break; }
                    }
                    app.Logger.LogInformation("Config {Key}: from {Source}, length {Length}{Shown}",
                        key, source ?? "NOT SET", value?.Length ?? 0,
                        key == "Plaid:Environment" ? $", value '{value}'" : string.Empty);
                }
            }

            app.UseCors("FrontendPolicy");
            app.UseMiddleware<ErrorHandlingMiddleware>();

            app.UseSwagger();
            app.UseSwaggerUI();

            if (app.Environment.IsDevelopment())
            {
                app.UseHttpsRedirection();
            }
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();
            app.Run();
        }
    }
}