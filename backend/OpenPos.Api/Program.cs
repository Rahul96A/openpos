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
// Register real providers (Razorpay/Stripe/Plural/...) the same way and
// set Payments:DefaultProvider in appsettings to switch the default.
builder.Services.AddSingleton<SandboxPaymentProvider>();
builder.Services.AddSingleton<IPaymentProvider>(sp => sp.GetRequiredService<SandboxPaymentProvider>());
builder.Services.AddSingleton<PaymentProviderRegistry>();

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
