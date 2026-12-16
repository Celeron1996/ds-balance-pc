using System.IO;
using DsBalancePet.Models;
using DsBalancePet.Services;
using Xunit;

namespace DsBalancePet.Tests;

public class ConfigAndHistoryTests : IDisposable
{
    private readonly string _tempDir;

    public ConfigAndHistoryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "DsBalancePetTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { /* ignore */ }
    }

    [Fact]
    public void ConfigStore_SaveThenLoad_RoundTripsAllFields()
    {
        var store = new ConfigStore(_tempDir);
        var config = new AppConfig
        {
            ApiKeyProtected = "c2VjcmV0",
            PollIntervalSeconds = 120,
            LowBalanceThreshold = 20.5m,
            Currency = "usd",
            PetSize = 260,
            OpacityPercent = 65,
            ShowBalanceTag = false,
            AlwaysOnTop = false,
            AutoStart = true,
            PetLeft = 123.5,
            PetTop = 456.25,
            CustomGifs = new Dictionary<string, string>
            {
                ["Idle"] = @"C:\gifs\my-idle.gif",
                ["BalanceUp"] = @"C:\gifs\my-up.gif"
            }
        };

        store.Save(config);
        var loaded = new ConfigStore(_tempDir).Load();

        Assert.True(File.Exists(store.ConfigPath));
        Assert.Equal("c2VjcmV0", loaded.ApiKeyProtected);
        Assert.Equal(120, loaded.PollIntervalSeconds);
        Assert.Equal(20.5m, loaded.LowBalanceThreshold);
        Assert.Equal("USD", loaded.Currency);
        Assert.Equal(260, loaded.PetSize);
        Assert.Equal(65, loaded.OpacityPercent);
        Assert.False(loaded.ShowBalanceTag);
        Assert.False(loaded.AlwaysOnTop);
        Assert.True(loaded.AutoStart);
        Assert.Equal(123.5, loaded.PetLeft);
        Assert.Equal(456.25, loaded.PetTop);
        Assert.Equal(2, loaded.CustomGifs.Count);
        Assert.Equal(@"C:\gifs\my-idle.gif", loaded.CustomGifs["Idle"]);
        Assert.Equal(@"C:\gifs\my-up.gif", loaded.CustomGifs["BalanceUp"]);
    }

    [Fact]
    public void ConfigStore_MissingFile_ReturnsDefaults()
    {
        var config = new ConfigStore(_tempDir).Load();

        Assert.Null(config.ApiKeyProtected);
        Assert.Equal(60, config.PollIntervalSeconds);
        Assert.Equal(10m, config.LowBalanceThreshold);
        Assert.Equal("CNY", config.Currency);
        Assert.Equal(200, config.PetSize);
        Assert.Equal(100, config.OpacityPercent);
        Assert.NotNull(config.CustomGifs);
        Assert.Empty(config.CustomGifs);
        Assert.True(config.ShowBalanceTag);
        Assert.True(config.AlwaysOnTop);
        Assert.False(config.AutoStart);
        Assert.Null(config.PetLeft);
        Assert.Null(config.PetTop);
    }

    [Fact]
    public void ConfigStore_CorruptFile_ReturnsDefaults()
    {
        File.WriteAllText(Path.Combine(_tempDir, "config.json"), "{ not valid json");
        var config = new ConfigStore(_tempDir).Load();
        Assert.Equal(60, config.PollIntervalSeconds);
    }

    [Fact]
    public void ConfigStore_Save_NormalizesOutOfRangeValues()
    {
        var store = new ConfigStore(_tempDir);
        store.Save(new AppConfig
        {
            PollIntervalSeconds = 1,
            PetSize = 9999,
            OpacityPercent = 5,
            LowBalanceThreshold = -5m,
            Currency = "  "
        });

        var loaded = store.Load();
        Assert.Equal(SettingsRules.MinPollIntervalSeconds, loaded.PollIntervalSeconds);
        Assert.Equal(SettingsRules.MaxPetSize, loaded.PetSize);
        Assert.Equal(SettingsRules.MinOpacityPercent, loaded.OpacityPercent);
        Assert.Equal(0m, loaded.LowBalanceThreshold);
        Assert.Equal("CNY", loaded.Currency);
    }

    [Fact]
    public void SettingsRules_Normalize_CleansCustomGifsAndCloneIsIndependent()
    {
        var original = new AppConfig
        {
            CustomGifs = new Dictionary<string, string>
            {
                ["idle"] = "  C:\\gifs\\my-idle.gif  ",
                ["Bogus"] = "C:\\gifs\\ignored.gif",
                ["Low"] = "   ",
                ["Success"] = "C:\\gifs\\my-success.gif"
            }
        };

        var normalized = SettingsRules.Normalize(original);

        Assert.Equal(2, normalized.CustomGifs.Count);
        Assert.Equal(@"C:\gifs\my-idle.gif", normalized.CustomGifs["Idle"]);
        Assert.Equal(@"C:\gifs\my-success.gif", normalized.CustomGifs["Success"]);
        Assert.DoesNotContain("Bogus", normalized.CustomGifs.Keys);
        Assert.DoesNotContain("Low", normalized.CustomGifs.Keys);
        // Normalize works on a clone: the source dictionary is untouched.
        Assert.Equal(4, original.CustomGifs.Count);

        var clone = normalized.Clone();
        clone.CustomGifs["Idle"] = @"C:\gifs\other.gif";
        Assert.Equal(@"C:\gifs\my-idle.gif", normalized.CustomGifs["Idle"]);
    }

    [Theory]
    [InlineData(-10, 20)]
    [InlineData(0, 20)]
    [InlineData(19, 20)]
    [InlineData(20, 20)]
    [InlineData(65, 65)]
    [InlineData(100, 100)]
    [InlineData(101, 100)]
    [InlineData(250, 100)]
    public void SettingsRules_ClampOpacityPercent_EnforcesRange(int input, int expected)
    {
        Assert.Equal(expected, SettingsRules.ClampOpacityPercent(input));
    }

    [Fact]
    public void SecretProtector_RoundTrips()
    {
        const string secret = "sk-test-1234567890";
        var protectedValue = SecretProtector.Protect(secret);

        Assert.NotEqual(secret, protectedValue);
        Assert.Equal(secret, SecretProtector.Unprotect(protectedValue));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-base64!!")]
    [InlineData("c2VjcmV0")] // valid base64, but not DPAPI-protected data
    public void SecretProtector_InvalidInput_ReturnsNull(string? input)
    {
        Assert.Null(SecretProtector.Unprotect(input));
    }

    [Fact]
    public void HistoryStore_Add_PersistsAndReloads()
    {
        var now = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.FromHours(8));
        var store = new HistoryStore(_tempDir);
        store.Add(new BalanceResponse(true, new[] { new BalanceInfo("CNY", 28.64m, 0m, 28.64m) }, now), now);

        var reloaded = new HistoryStore(_tempDir);
        var entry = Assert.Single(reloaded.GetEntries());
        Assert.Equal(now, entry.Timestamp);
        Assert.True(entry.IsAvailable);
        var amount = Assert.Single(entry.Balances);
        Assert.Equal("CNY", amount.Currency);
        Assert.Equal(28.64m, amount.Total);
        Assert.Equal(28.64m, amount.ToppedUp);
    }

    [Fact]
    public void HistoryStore_Add_PrunesEntriesOlderThanSevenDays()
    {
        var now = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.FromHours(8));
        var store = new HistoryStore(_tempDir);
        var oldTime = now.AddDays(-8);

        store.Add(new BalanceResponse(true, new[] { new BalanceInfo("CNY", 50m, 0m, 50m) }, oldTime), now);
        store.Add(new BalanceResponse(true, new[] { new BalanceInfo("CNY", 49m, 0m, 49m) }, now), now);

        var entry = Assert.Single(store.GetEntries());
        Assert.Equal(now, entry.Timestamp);
    }

    [Fact]
    public void HistoryStore_CorruptFile_StartsEmpty()
    {
        File.WriteAllText(Path.Combine(_tempDir, "history.json"), "not json at all");
        var store = new HistoryStore(_tempDir);
        Assert.Empty(store.GetEntries());
    }

    [Fact]
    public void SettingsRules_TryParsePollInterval_EnforcesBounds()
    {
        Assert.True(SettingsRules.TryParsePollInterval("60", out var seconds));
        Assert.Equal(60, seconds);
        Assert.True(SettingsRules.TryParsePollInterval(" 15 ", out _));
        Assert.True(SettingsRules.TryParsePollInterval("3600", out _));
        Assert.False(SettingsRules.TryParsePollInterval("14", out _));
        Assert.False(SettingsRules.TryParsePollInterval("3601", out _));
        Assert.False(SettingsRules.TryParsePollInterval("abc", out _));
        Assert.False(SettingsRules.TryParsePollInterval("", out _));
    }

    [Fact]
    public void SettingsRules_TryParseThreshold_AcceptsNonNegativeNumbers()
    {
        Assert.True(SettingsRules.TryParseThreshold("10", out var threshold));
        Assert.Equal(10m, threshold);
        Assert.True(SettingsRules.TryParseThreshold("0", out var zero));
        Assert.Equal(0m, zero);
        Assert.True(SettingsRules.TryParseThreshold("12.5", out var fractional));
        Assert.Equal(12.5m, fractional);
        Assert.False(SettingsRules.TryParseThreshold("-1", out _));
        Assert.False(SettingsRules.TryParseThreshold("abc", out _));
        Assert.False(SettingsRules.TryParseThreshold("1000001", out _));
    }

    [Fact]
    public void CurrencyFormatter_FormatsAndTruncates()
    {
        Assert.Equal("¥28.64", CurrencyFormatter.FormatAmount("CNY", 28.64m));
        Assert.Equal("$5.00", CurrencyFormatter.FormatAmount("usd", 5m));
        Assert.Equal("€3.10", CurrencyFormatter.FormatAmount("EUR", 3.1m));
        Assert.Equal("SGD 1.00", CurrencyFormatter.FormatAmount("SGD", 1m));
        Assert.Equal(63, CurrencyFormatter.Truncate(new string('x', 100), 63).Length);
        Assert.Equal("abc", CurrencyFormatter.Truncate("abc", 63));
        Assert.Equal(string.Empty, CurrencyFormatter.Truncate(null, 63));
    }

    [Fact]
    public void StartupManager_BuildCommand_QuotesExecutablePath()
    {
        Assert.Equal("\"C:\\Apps\\DsBalancePet.exe\" --autostart", StartupManager.BuildCommand("C:\\Apps\\DsBalancePet.exe"));
        Assert.Equal("\"C:\\My Apps\\Pet.exe\" --autostart", StartupManager.BuildCommand("  \"C:\\My Apps\\Pet.exe\"  "));
    }
}
