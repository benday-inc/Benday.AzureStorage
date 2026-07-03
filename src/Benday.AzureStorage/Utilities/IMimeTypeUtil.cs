namespace Benday.AzureStorage.Utilities;

/// <summary>
/// Resolves between file names/extensions and MIME content types.
/// </summary>
public interface IMimeTypeUtil
{
    /// <summary>
    /// Get content type from a filename or extension.
    /// Returns "application/octet-stream" if unknown.
    /// </summary>
    /// <param name="filenameOrExtension">A full file name or a bare extension (with or without a leading dot).</param>
    /// <returns>The resolved MIME content type, or "application/octet-stream" if unknown.</returns>
    string GetContentType(string filenameOrExtension);

    /// <summary>
    /// Get a file extension for a content type.
    /// Returns null if unknown.
    /// </summary>
    /// <param name="contentType">The MIME content type to look up.</param>
    /// <returns>The matching file extension (including the leading dot), or null if unknown.</returns>
    string? GetExtension(string contentType);
}
