// -----------------------------------------------------------------------
// <copyright file="ExtensionMethods.cs" company="RossKing">
// Copyright (c) RossKing. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace EBook.Downloader.Common;

using Microsoft.Extensions.Logging;

/// <summary>
/// Extension methods.
/// </summary>
public static class ExtensionMethods
{
    /// <summary>
    /// Checks to see whether the specified <see cref="Uri" /> needs to be downloaded based on the last modified date.
    /// </summary>
    /// <param name="uri">The uri to check.</param>
    /// <param name="dateTime">The last modified date time.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="client">The client.</param>
    /// <param name="modifier">The URI modifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Returns the download URI if the last modified date does not match; otherwise <see langword="null"/>.</returns>
    public static async Task<Uri?> ShouldDownloadAsync(this Uri uri, DateTime dateTime, ILogger logger, HttpClient client, Func<Uri, HttpClient, CancellationToken, Task<Uri>>? modifier = default, CancellationToken cancellationToken = default)
    {
        var lastModified = await GetDateTimeOffsetAsync(uri, client, logger, cancellationToken).ConfigureAwait(false);
        if (!lastModified.HasValue && modifier is not null)
        {
            Uri updated;
            while ((updated = await modifier(uri, client, cancellationToken).ConfigureAwait(false)) != uri)
            {
                uri = updated;
                lastModified = await GetDateTimeOffsetAsync(uri, client, logger, cancellationToken).ConfigureAwait(false);
                if (lastModified.HasValue)
                {
                    break;
                }
            }
        }

        return lastModified.HasValue && Math.Abs((dateTime - lastModified.Value.DateTime).TotalSeconds) > 2D
            ? uri
            : default;

        static async Task<DateTimeOffset?> GetDateTimeOffsetAsync(Uri uri, HttpClient client, ILogger logger, CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, uri);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return response.Content.Headers.LastModified;
            }

            if (logger.IsEnabled(LogLevel.Debug))
            {
                logger.LogDebug("HEAD request to \"{Uri}\" returned status code {StatusCode}.", uri, response.StatusCode);
            }

            return default;
        }
    }

    /// <summary>
    /// Downloads the specified <see cref="Uri" /> as a file.
    /// </summary>
    /// <param name="uri">The uri to download.</param>
    /// <param name="fileName">The file name to download to.</param>
    /// <param name="overwrite">Set to true to overwrite.</param>
    /// <param name="client">The client.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The task to download the file.</returns>
    public static async Task DownloadAsFileAsync(this Uri uri, string fileName, bool overwrite, HttpClient client, CancellationToken cancellationToken = default)
    {
        using var response = await client.GetAsync(uri, cancellationToken).ConfigureAwait(false);
        _ = response.EnsureSuccessStatusCode();
        await response.Content.ReadAsFileAsync(fileName, overwrite, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Downloads the specified <see cref="Uri" /> as a string.
    /// </summary>
    /// <param name="uri">The uri to download.</param>
    /// <param name="client">The client.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The task to download the string.</returns>
    public static async Task<string> DownloadAsStringAsync(this Uri uri, HttpClient client, CancellationToken cancellationToken = default)
    {
#if NET5_0_OR_GREATER
        var value = await client.GetStringAsync(uri, cancellationToken).ConfigureAwait(false);
#else
        var value = await client.GetStringAsync(uri).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
#endif
        return value;
    }

    /// <summary>
    /// Determines whether the collect is a <see cref="EpubCollectionType.Series"/>.
    /// </summary>
    /// <param name="collection">The collection.</param>
    /// <param name="forcedSeries">The list of <see cref="EpubCollectionType.Set"/> that should be considered to be a <see cref="EpubCollectionType.Series"/>.</param>
    /// <param name="forcedSets">The list of <see cref="EpubCollectionType.Series"/> that should be considered to be a <see cref="EpubCollectionType.Set"/>.</param>
    /// <returns><see langword="true"/> if the collection a <see cref="EpubCollectionType.Series"/>; otherwise <see langword="false"/>.</returns>
    public static bool IsSeries(this EpubCollection collection, IEnumerable<System.Text.RegularExpressions.Regex> forcedSeries, IEnumerable<System.Text.RegularExpressions.Regex> forcedSets) => collection switch
    {
        { Position: 0, Type: EpubCollectionType.Series } => true,
        { Type: EpubCollectionType.Series } => !forcedSets.IsAnyMatch(collection.Name),
        { Type: EpubCollectionType.Set } => forcedSeries.IsAnyMatch(collection.Name),
        _ => false,
    };

    /// <summary>
    /// Determines whether the collect is a <see cref="EpubCollectionType.Set"/>.
    /// </summary>
    /// <param name="collection">The collection.</param>
    /// <param name="forcedSeries">The list of <see cref="EpubCollectionType.Set"/> that should be considered to be a <see cref="EpubCollectionType.Series"/>.</param>
    /// <param name="forcedSets">The list of <see cref="EpubCollectionType.Series"/> that should be considered to be a <see cref="EpubCollectionType.Set"/>.</param>
    /// <returns><see langword="true"/> if the collection a <see cref="EpubCollectionType.Set"/>; otherwise <see langword="false"/>.</returns>
    public static bool IsSet(this EpubCollection collection, IEnumerable<System.Text.RegularExpressions.Regex> forcedSeries, IEnumerable<System.Text.RegularExpressions.Regex> forcedSets) => collection switch
    {
        { Position: 0, Type: EpubCollectionType.Set } => true,
        { Type: EpubCollectionType.Series } => forcedSets.IsAnyMatch(collection.Name),
        { Type: EpubCollectionType.Set } => !forcedSeries.IsAnyMatch(collection.Name),
        _ => false,
    };

    private static bool IsAnyMatch(this IEnumerable<System.Text.RegularExpressions.Regex> regexs, string input) => regexs.Any(regex => regex.IsMatch(input));

    private static async Task ReadAsFileAsync(this HttpContent content, string fileName, bool overwrite, CancellationToken cancellationToken = default)
    {
        if (!overwrite && File.Exists(fileName))
        {
            throw new InvalidOperationException($"\"{fileName}\" already exists.");
        }

        var pathName = Path.GetFullPath(fileName);
        FileStream? fileStream = default;
        try
        {
            fileStream = new FileStream(pathName, FileMode.Create, FileAccess.Write, FileShare.None);

            var task =
#if NET5_0_OR_GREATER
                content.CopyToAsync(fileStream, cancellationToken);
#else
                content.CopyToAsync(fileStream);
#endif
            await task
                .ContinueWith(
                _ =>
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    fileStream.Close();
                    var dateTimeOffset = content.Headers.LastModified;
                    if (dateTimeOffset.HasValue)
                    {
                        File.SetLastWriteTimeUtc(pathName, dateTimeOffset.Value.UtcDateTime);
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.None,
                TaskScheduler.Default).ConfigureAwait(false);
        }
        catch
        {
            fileStream?.Close();
            if (File.Exists(fileName))
            {
                File.Delete(fileName);
            }

            throw;
        }
        finally
        {
            if (fileStream is not null)
            {
#if NET5_0_OR_GREATER
                await fileStream.DisposeAsync().ConfigureAwait(false);
#else
                fileStream.Dispose();
#endif
            }
        }
    }
}