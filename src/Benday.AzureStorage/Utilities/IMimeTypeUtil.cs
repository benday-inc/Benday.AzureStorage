namespace Benday.AzureStorage.Utilities;

public interface IMimeTypeUtil
{
    /// <summary>
    /// Get content type from a filename or extension.
    /// Returns "application/octet-stream" if unknown.
    /// </summary>
    string GetContentType(string filenameOrExtension);

    /// <summary>
    /// Get a file extension for a content type.
    /// Returns null if unknown.
    /// </summary>
    string? GetExtension(string contentType);
}
