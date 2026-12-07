using KhoBackend.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddKhoObservability()
    .AddKhoPersistence(builder.Configuration)
    .AddKhoSecurityAndAuth(builder.Configuration, builder.Environment)
    .AddKhoApplicationServices();

var app = builder.Build();

if (await app.InitializeKhoDatabaseAsync(args))
{
    return;
}

app.UseKhoObservabilityAndWeb();

app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapKhoOperationalEndpoints();
app.MapControllers();

app.Run();

public partial class Program { }
