using Microsoft.EntityFrameworkCore;
using OpenPos.Api.Data;
using OpenPos.Api.Payments;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// --- Database (SQLite; file created on first run) ---
builder.Services.AddDbContext<PosDbContext>(opt =>
    opt.UseSqlite(builder.Configuration.GetConnectionString("Default")
                  ?? "Data Source=openpos.db"));

// --- Payment providers ---
// The sandbox holds intent state in memory, so it must be a singleton.
builder.Services.AddSingleton<SandboxPaymentProvider>();
builder.Services.AddSingleton<IPaymentProvider>(sp => sp.GetRequiredService<SandboxPaymentProvider>());

// Razorpay options are always available (the webhook reports 503 when the
// secret is unset); the provider itself is only registered when keys exist,
// so the app still runs out of the box on the sandbox alone.
var razorpayOptions = builder.Configuration.GetSection("Payments:Razorpay").Get<RazorpayOptions>()
                      ?? new RazorpayOptions();
builder.Services.AddSingleton(razorpayOptions);
if (razorpayOptions.IsConfigured)
{
    builder.Services.AddSingleton<IPaymentProvider>(sp =>
        new RazorpayPaymentProvider(
            sp.GetRequiredService<RazorpayOptions>(),
            sp.GetRequiredService<ILogger<RazorpayPaymentProvider>>()));
}

// Pine Labs Plural — official Online APIs. Same pattern: options always
// present; the provider is registered only when UAT/live credentials exist.
builder.Services.AddHttpClient();
var pluralOptions = builder.Configuration.GetSection("Payments:Plural").Get<PluralOptions>()
                    ?? new PluralOptions();
builder.Services.AddSingleton(pluralOptions);
if (pluralOptions.IsConfigured)
{
    builder.Services.AddSingleton<IPaymentProvider>(sp =>
        new PluralPaymentProvider(
            sp.GetRequiredService<PluralOptions>(),
            sp.GetRequiredService<IHttpClientFactory>(),
            sp.GetRequiredService<ILogger<PluralPaymentProvider>>()));
}

builder.Services.AddSingleton<PaymentProviderRegistry>();
builder.Services.AddScoped<PaymentReconciler>();

// --- CORS for the React dev server ---
const string SpaCors = "spa";
builder.Services.AddCors(o => o.AddPolicy(SpaCors, p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
                 ?? new[] { "http://localhost:5173" })
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

// Create the database and apply seed data on startup.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PosDbContext>();
    db.Database.EnsureCreated();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseCors(SpaCors);
app.UseAuthorization();
app.MapControllers();

app.Run();

// Exposed so the integration test host (WebApplicationFactory<Program>) can boot the app.
public partial class Program { }
