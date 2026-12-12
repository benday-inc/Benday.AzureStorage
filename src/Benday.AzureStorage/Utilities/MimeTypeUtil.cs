namespace Benday.AzureStorage.Utilities;

/// <summary>
/// Default <see cref="IMimeTypeUtil"/> implementation backed by a built-in table of
/// extension-to-content-type mappings. Extensions are matched case-insensitively.
/// </summary>
public class MimeTypeUtil : IMimeTypeUtil
{
    /// <inheritdoc />
    public string GetContentType(string filenameOrExtension)
    {
        var extension = filenameOrExtension;

        // Extract extension if it's a full filename
        if (extension.Contains('.'))
        {
            extension = Path.GetExtension(filenameOrExtension);
        }

        // Ensure it starts with a dot
        if (!extension.StartsWith('.'))
        {
            extension = "." + extension;
        }

        if (MimeTypeMappings.ByExtension.TryGetValue(extension, out var contentType))
        {
            return contentType;
        }

        return "application/octet-stream";
    }

    /// <inheritdoc />
    public string? GetExtension(string contentType)
    {
        // First match wins, in the table's declared order.
        foreach (var (extension, mappedContentType) in MimeTypeMappings.All)
        {
            if (string.Equals(mappedContentType, contentType, StringComparison.OrdinalIgnoreCase))
            {
                return extension;
            }
        }

        return null;
    }
}
