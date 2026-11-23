using System.Text;
using VukinamP.Core.Settings;
using VukinamP.Infrastructure.Settings;
using VukinamP.Tests.Settings;
using static VukinamP.Tests.Settings.TestSettings;

namespace VukinamP.Tests.Infrastructure;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private const string CorruptContent = "{ \"version\": 1, \"values\": { \"test.count\": ";

    private static readonly string[] CatalogOrder = ["test.count", "test.delay", "test.mode", "test.flag"];

    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    private string SettingsPath => _directory.Combine("data", "settings.json");

    private JsonSettingsStore CreateStore() => new(SettingsPath, CreateCatalog());

    private static Dictionary<string, object> SampleValues() => new()
    {
        ["test.flag"] = true,
        ["test.count"] = 8,
        ["test.delay"] = TimeSpan.FromSeconds(95.5),
        ["test.mode"] = TestMode.Beta,
    };

    private static string Json(string text) => text.Replace('\'', '"');

    [Fact]
    public async Task Load_MissingFile_ReturnsInitialWithNoValues()
    {
        using var store = CreateStore();

        var result = await store.LoadAsync();

        Assert.Equal(SettingsLoadSource.Initial, result.Source);
        Assert.Empty(result.Values);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task SaveThenLoad_RoundTripsAllValues()
    {
        using var store = CreateStore();
        var values = SampleValues();

        await store.SaveAsync(values);
        var result = await store.LoadAsync();

        Assert.Equal(SettingsLoadSource.Main, result.Source);
        Assert.Empty(result.Issues);
        Assert.Equal(values.OrderBy(v => v.Key), result.Values.OrderBy(v => v.Key));
    }

    [Fact]
    public async Task Save_WritesReadableIndentedJsonWithVersionAndCatalogOrder()
    {
        using var store = CreateStore();

        await store.SaveAsync(SampleValues());

        var text = await File.ReadAllTextAsync(store.FilePath);
        Assert.Contains("\"version\": 1", text, StringComparison.Ordinal);
        Assert.Contains("\"test.mode\": \"Beta\"", text, StringComparison.Ordinal);
        Assert.Contains("\"test.delay\": 95.5", text, StringComparison.Ordinal);
        Assert.Contains(Environment.NewLine, text, StringComparison.Ordinal);

        // Po redosledu kataloga (order 1, 2, 3, 4), ne po redosledu u rečniku.
        var positions = CatalogOrder
            .Select(key => text.IndexOf(key, StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(positions.Order(), positions);
    }

    [Fact]
    public async Task Save_WithoutBom()
    {
        using var store = CreateStore();

        await store.SaveAsync(SampleValues());

        var bytes = await File.ReadAllBytesAsync(store.FilePath);
        Assert.NotEqual(0xEF, bytes[0]);
    }

    [Fact]
    public async Task Save_OnlyWritesKeysOfCatalog()
    {
        using var store = CreateStore();
        var values = SampleValues();
        values["nepoznato.podesavanje"] = 1;

        await store.SaveAsync(values);

        var text = await File.ReadAllTextAsync(store.FilePath);
        Assert.DoesNotContain("nepoznato", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Save_CreatesFolderAndLeavesNoTempFile()
    {
        using var store = CreateStore();

        await store.SaveAsync(SampleValues());

        Assert.True(File.Exists(store.FilePath));
        Assert.False(File.Exists(store.TempPath));
        Assert.False(File.Exists(store.BackupPath));
    }

    [Fact]
    public async Task Save_Twice_KeepsPreviousAsBackup()
    {
        using var store = CreateStore();
        var first = SampleValues();
        var second = SampleValues();
        second["test.count"] = 2;

        await store.SaveAsync(first);
        await store.SaveAsync(second);

        Assert.True(File.Exists(store.BackupPath));
        var current = await store.LoadAsync();
        Assert.Equal(2, current.Values["test.count"]);
        File.Delete(store.FilePath);
        var fromBackup = await store.LoadAsync();
        Assert.Equal(SettingsLoadSource.Backup, fromBackup.Source);
        Assert.Equal(8, fromBackup.Values["test.count"]);
    }

    [Fact]
    public async Task Load_CorruptMain_UsesBackupAndReportsIssue()
    {
        using var store = CreateStore();
        await store.SaveAsync(SampleValues());
        await store.SaveAsync(SampleValues());
        await File.WriteAllTextAsync(store.FilePath, CorruptContent);

        var result = await store.LoadAsync();

        Assert.Equal(SettingsLoadSource.Backup, result.Source);
        Assert.Equal(8, result.Values["test.count"]);
        Assert.Contains(result.Issues, issue => issue.Contains(store.FilePath, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Load_CorruptMainAndBackup_ReturnsInitial()
    {
        using var store = CreateStore();
        Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
        await File.WriteAllTextAsync(store.FilePath, CorruptContent);
        await File.WriteAllTextAsync(store.BackupPath, "null");

        var result = await store.LoadAsync();

        Assert.Equal(SettingsLoadSource.Initial, result.Source);
        Assert.Empty(result.Values);
        Assert.Equal(2, result.Issues.Length);
    }

    [Theory]
    [InlineData("[1, 2]")]
    [InlineData("'tekst'")]
    [InlineData("{ 'version': 1, 'values': [1] }")]
    [InlineData("{ 'version': 1, 'values': 5 }")]
    public async Task Load_WrongOverallShape_IsTreatedAsCorrupt(string content)
    {
        using var store = CreateStore();
        Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
        await File.WriteAllTextAsync(store.FilePath, Json(content));

        var result = await store.LoadAsync();

        Assert.Equal(SettingsLoadSource.Initial, result.Source);
        Assert.NotEmpty(result.Issues);
    }

    [Fact]
    public async Task Load_MissingValuesProperty_IsEmptyButValid()
    {
        using var store = CreateStore();
        Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
        await File.WriteAllTextAsync(store.FilePath, Json("{ 'version': 1 }"));

        var result = await store.LoadAsync();

        Assert.Equal(SettingsLoadSource.Main, result.Source);
        Assert.Empty(result.Values);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task Load_BadItems_AreSkippedAndReported_OthersKept()
    {
        using var store = CreateStore();
        Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
        await File.WriteAllTextAsync(store.FilePath, Json(
            """
            { 'version': 1, 'values': {
                'test.count': 99,
                'test.delay': 'dugo',
                'test.mode': 'Gamma',
                'test.flag': true,
                'neko.drugo': 3
            } }
            """));

        var result = await store.LoadAsync();

        Assert.Equal(SettingsLoadSource.Main, result.Source);
        Assert.Equal(true, Assert.Single(result.Values).Value);
        Assert.Equal(4, result.Issues.Length);
        Assert.Contains(result.Issues, issue => issue.Contains("test.count", StringComparison.Ordinal));
        Assert.Contains(result.Issues, issue => issue.Contains("test.delay", StringComparison.Ordinal));
        Assert.Contains(result.Issues, issue => issue.Contains("test.mode", StringComparison.Ordinal));
        Assert.Contains(result.Issues, issue => issue.Contains("neko.drugo", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Load_HandEditedFile_CommentsTrailingCommasAndBom()
    {
        using var store = CreateStore();
        Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
        var text = Json(
            """
            {
              // ručno menjano
              'version': 1,
              'values': {
                'test.count': 3, /* tri */
                'test.mode': 'beta',
              },
            }
            """);
        await File.WriteAllBytesAsync(store.FilePath, [.. new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble(), .. Encoding.UTF8.GetBytes(text)]);

        var result = await store.LoadAsync();

        Assert.Equal(SettingsLoadSource.Main, result.Source);
        Assert.Empty(result.Issues);
        Assert.Equal(3, result.Values["test.count"]);
        Assert.Equal(TestMode.Beta, result.Values["test.mode"]);
    }

    [Fact]
    public async Task Load_NewerVersion_IsReadAsFarAsKnown()
    {
        using var store = CreateStore();
        Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
        await File.WriteAllTextAsync(store.FilePath, Json("{ 'version': 7, 'values': { 'test.count': 4 }, 'novo': {} }"));

        var result = await store.LoadAsync();

        Assert.Equal(SettingsLoadSource.Main, result.Source);
        Assert.Equal(4, result.Values["test.count"]);
    }

    [Fact]
    public async Task Load_LeftoverTempFile_IsIgnored()
    {
        using var store = CreateStore();
        await store.SaveAsync(SampleValues());
        await File.WriteAllTextAsync(store.TempPath, CorruptContent);

        var result = await store.LoadAsync();

        Assert.Equal(SettingsLoadSource.Main, result.Source);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task Save_OverwritesLeftoverTempFile()
    {
        using var store = CreateStore();
        Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
        await File.WriteAllTextAsync(store.TempPath, CorruptContent);

        await store.SaveAsync(SampleValues());

        Assert.False(File.Exists(store.TempPath));
        Assert.Equal(8, (await store.LoadAsync()).Values["test.count"]);
    }

    [Fact]
    public void Constructor_RelativePath_Throws()
    {
        Assert.Throws<ArgumentException>(() => new JsonSettingsStore(@"data\settings.json", CreateCatalog()));
    }

    [Fact]
    public async Task ServiceAndStore_RoundTripThroughRealFile()
    {
        using var store = CreateStore();
        await using (var first = new SettingsService(CreateCatalog(), store))
        {
            first.Set(Count, 9);
            first.Set(Mode, TestMode.Beta);
            first.Set(Delay, TimeSpan.FromMinutes(2));
        }

        await using var second = new SettingsService(CreateCatalog(), store);
        await second.LoadAsync();

        Assert.Equal(9, second.GetValue(Count));
        Assert.Equal(TestMode.Beta, second.GetValue(Mode));
        Assert.Equal(TimeSpan.FromMinutes(2), second.GetValue(Delay));
        Assert.False(second.GetValue(Flag));
    }
}
