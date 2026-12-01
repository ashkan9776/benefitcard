using System.Text.Json;
using BenefitCard.Tests.Shared;
using Microsoft.OpenApi;

namespace BenefitCard.IntegrationTests;

/// <summary>Guards the published API documentation: valid OpenAPI, and every endpoint fully described.</summary>
[Collection(ApiCollection.Name)]
public class OpenApiTests(TestApp app)
{
    private async Task<string> SpecAsync() => await app.Client().Http.GetStringAsync("/swagger/v1/swagger.json");

    [Fact]
    public async Task Spec_is_valid_openapi()
    {
        var result = OpenApiDocument.Parse(await SpecAsync(), "json");
        Assert.NotNull(result.Document);
        Assert.Empty(result.Diagnostic?.Errors ?? []);
    }

    [Fact]
    public async Task Every_operation_is_documented_and_secured()
    {
        using var doc = JsonDocument.Parse(await SpecAsync());
        var root = doc.RootElement;
        var schemes = root.GetProperty("components").GetProperty("securitySchemes").EnumerateObject().Select(p => p.Name).ToList();
        Assert.Equal(["cookieAuth", "csrfHeader", "bearerAuth"], schemes);
        Assert.True(root.GetProperty("components").GetProperty("schemas").TryGetProperty("ApiErrorResponse", out _));

        var ops = root.GetProperty("paths").EnumerateObject()
            .SelectMany(p => p.Value.EnumerateObject().Select(m => (Path: p.Name, Method: m.Name, Op: m.Value))).ToList();
        Assert.True(ops.Count >= 88, $"only {ops.Count} operations");
        foreach (var (path, method, op) in ops)
        {
            var id = $"{method.ToUpperInvariant()} {path}";
            Assert.True(op.TryGetProperty("summary", out var s) && s.GetString()!.Length > 10, $"{id}: missing summary");
            Assert.True(op.TryGetProperty("operationId", out _), $"{id}: missing operationId");
            var responses = op.GetProperty("responses");
            Assert.True(responses.TryGetProperty("500", out _), $"{id}: 500 not documented");
            var anonymous = op.GetProperty("description").GetString()!.Contains("Anonymous");
            if (!anonymous)
            {
                Assert.True(op.TryGetProperty("security", out var sec) && sec.GetArrayLength() == 2, $"{id}: security requirement missing");
                Assert.True(responses.TryGetProperty("401", out _) && responses.TryGetProperty("403", out _), $"{id}: 401/403 not documented");
            }
        }
    }

    [Theory]
    [InlineData("/api/v1/admin/reports/export", "post")]
    [InlineData("/api/v1/company/reports/export", "post")]
    [InlineData("/api/v1/admin/users/import-template", "get")]
    public async Task File_endpoints_declare_binary_content(string path, string method)
    {
        using var doc = JsonDocument.Parse(await SpecAsync());
        var content = doc.RootElement.GetProperty("paths").GetProperty(path).GetProperty(method)
            .GetProperty("responses").GetProperty("200").GetProperty("content");
        Assert.Contains(content.EnumerateObject(), c => c.Name.Contains("spreadsheetml"));
        Assert.All(content.EnumerateObject(), c => Assert.Equal("binary", c.Value.GetProperty("schema").GetProperty("format").GetString()));
    }
}
