using Microsoft.AspNetCore.StaticFiles;

namespace Benday.AzureStorage.Utilities;

public class MimeTypeUtil : IMimeTypeUtil
{
    private readonly FileExtensionContentTypeProvider _provider = new();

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

        // Use a dummy filename for the provider lookup
        if (_provider.TryGetContentType("file" + extension, out var contentType))
        {
            return contentType;
        }

        return "application/octet-stream";
    }

    public string? GetExtension(string contentType)
    {
        foreach (var mapping in _provider.Mappings)
        {
            if (string.Equals(mapping.Value, contentType, StringComparison.OrdinalIgnoreCase))
            {
                return mapping.Key;
            }
        }

        return null;
    }
}
