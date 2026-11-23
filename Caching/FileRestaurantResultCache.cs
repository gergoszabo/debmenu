using System.Text.Json;
using debmenu.Logging;
using debmenu.Utils;
using Serilog;

namespace debmenu.Caching;

/// <summary>
/// File-backed implementation of <see cref="IRestaurantResultCache"/> that persists offers as JSON.
/// </summary>
public class FileRestaurantResultCache(IPathProvider pathProvider, ILogger logger) : IRestaurantResultCache
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <inheritdoc/>
    public async Task<(Dictionary<string, List<string>> Offers, string ContentHash)?> GetAsync(string restaurantName)
    {
        using var op = logger.CreateTimedOperation(GetType(), nameof(GetAsync), restaurantName);

        var filePath = pathProvider.Combine("Cache", "offers.json");
        if (!File.Exists(filePath))
            return null;

        var json = await File.ReadAllTextAsync(filePath);
        var all = JsonSerializer.Deserialize<Dictionary<string, RestaurantResultCacheEntry>>(json, JsonOptions);

        if (all is not null && all.TryGetValue(restaurantName, out var entry) && entry is not null)
        {
            logger.Information("[{Class}] Cache hit for {Restaurant}", GetType().Name, restaurantName);
            return (entry.Offers, entry.ContentHash);
        }

        logger.Information("[{Class}] Cache miss for {Restaurant}", GetType().Name, restaurantName);
        return null;
    }

    /// <inheritdoc/>
    public async Task SetAsync(string restaurantName, Dictionary<string, List<string>> offers, string contentHash)
    {
        using var op = logger.CreateTimedOperation(GetType(), nameof(SetAsync), restaurantName);

        var filePath = pathProvider.Combine("Cache", "offers.json");
        Dictionary<string, RestaurantResultCacheEntry> all;
        if (File.Exists(filePath))
        {
            var json = await File.ReadAllTextAsync(filePath);
            all = JsonSerializer.Deserialize<Dictionary<string, RestaurantResultCacheEntry>>(json, JsonOptions) ?? [];
        }
        else
        {
            all = [];
        }

        all[restaurantName] = new(offers, contentHash);

        var newJson = JsonSerializer.Serialize(all, JsonOptions);
        await AtomicFileWriter.WriteTextAtomicAsync(filePath, newJson);

        logger.Information("[{Class}] Cached offers for {Restaurant} ({Count} days)", GetType().Name, restaurantName, offers.Count);
    }
}

/// <summary>
/// A single per-restaurant cache entry: the parsed offers plus the identity of the source
/// content they were computed from.
/// </summary>
public record RestaurantResultCacheEntry(Dictionary<string, List<string>> Offers, string ContentHash);