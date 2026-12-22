using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Tests;

public class LlmModelsSeedTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    [Fact]
    public async Task Every_configured_model_exists_in_the_database()
    {
        using var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "web-appsettings.json")));
        var configured = settings.RootElement.GetProperty("Llm").GetProperty("Models").EnumerateArray()
            .Select(m => (Id: m.GetProperty("ModelId").GetInt32(), Name: m.GetProperty("Name").GetString()!)).ToList();
        Assert.Equal(3, configured.Count);

        await using var db = fixture.NewContext();
        var rows = await db.FraudModels.AsNoTracking().ToListAsync();

        Assert.Equal(4, rows.Count);   // Rules + 3 LLMs
        foreach (var (id, name) in configured)
        {
            var row = Assert.Single(rows, r => r.ModelId == id);
            Assert.Equal(name, row.Name);
            Assert.Equal("LLM", row.ModelKind);
            Assert.Equal("Groq", row.Provider);
            Assert.True(row.IsActive);
        }
    }
}
