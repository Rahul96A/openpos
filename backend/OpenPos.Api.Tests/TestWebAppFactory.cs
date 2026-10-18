using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace OpenPos.Api.Tests;

/// <summary>
/// Boots the real app against a throwaway SQLite file with a known admin key,
/// so integration tests hit the full HTTP pipeline, DI, and EF seed data.
/// </summary>
public class TestWebAppFactory : WebApplicationFactory<Program>, IDisposable
{
    public const string AdminKey = "test-admin-key";
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"openpos-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={_dbPath}");
        builder.UseSetting("Admin:ApiKey", AdminKey);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch { /* best effort */ }
    }
}
