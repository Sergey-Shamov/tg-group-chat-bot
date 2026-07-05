using System.Globalization;
using Gcb.Core.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gcb.Core.Updates;

/// <summary> Persists the next getUpdates offset to a local file so handled updates are not reprocessed across restarts. </summary>
public sealed class OffsetStore(IOptions<TelegramOptions> options, ILogger<OffsetStore> logger)
{
    private readonly string _filePath = options.Value.OffsetFilePath;

    /// <summary> Reads the persisted next offset. Returns <c>null</c> when no offset has been stored yet (start fresh). </summary>
    public async Task<int?> ReadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath))
        {
            return null;
        }

        var content = (await File.ReadAllTextAsync(_filePath, cancellationToken)).Trim();
        if (int.TryParse(content, NumberStyles.Integer, CultureInfo.InvariantCulture, out var offset))
        {
            return offset;
        }

        logger.LogWarning("Offset file {Path} contained non-numeric value {Content}; starting fresh.", _filePath, content);
        return null;
    }

    /// <summary> Persists the next offset (one past the highest handled update id). </summary>
    public async Task WriteAsync(int nextOffset, CancellationToken cancellationToken) =>
        await File.WriteAllTextAsync(_filePath, nextOffset.ToString(CultureInfo.InvariantCulture), cancellationToken);
}
