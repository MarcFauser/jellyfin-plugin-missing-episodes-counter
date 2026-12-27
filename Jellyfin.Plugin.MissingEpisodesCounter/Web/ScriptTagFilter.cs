using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Web;

/// <summary>
/// Adds the script to the web interface's start page while it is being delivered. The file on disk
/// stays as it is, so there is nothing to repeat after an update and nothing to undo.
/// </summary>
/// <remarks>
/// <para>
/// A startup filter comes before everything the server sets up itself, including the compression
/// and the delivery of static files (<c>Startup.cs</c>, v12.4, lines 191 and 214).
/// </para>
/// <para>
/// The request is changed so that the full, uncompressed page comes back. That includes the
/// conditions: a browser that already has the page asks whether it is still current, and the server,
/// which only knows its own file, would confirm the copy without the script. For the same reason
/// the page gets an ETag of its own.
/// </para>
/// </remarks>
/// <param name="script">The script to add.</param>
/// <param name="logger">Takes note when there is no place for it.</param>
internal sealed class ScriptTagFilter(ClientScript script, ILogger<ScriptTagFilter> logger) : IStartupFilter
{
    private const string EndOfBody = "</body>";

    /// <inheritdoc />
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.Use(InvokeAsync);
            next(app);
        };
    }

    /// <summary>
    /// Tells whether a request is for the start page. The path may begin with a base URL.
    /// </summary>
    private static bool IsStartPage(HttpRequest request)
    {
        return HttpMethods.IsGet(request.Method)
            && request.Path.Value is { } path
            && (path.EndsWith("/web/", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith("/web/index.html", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsCompleteHtml(HttpResponse response)
    {
        return response.StatusCode == StatusCodes.Status200OK
            && response.ContentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true
            && response.Headers.ContentEncoding.Count == 0;
    }

    private async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        if (!IsStartPage(context.Request))
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        var headers = context.Request.Headers;
        var knownVersion = headers.IfNoneMatch.ToString();
        headers.Remove(HeaderNames.AcceptEncoding);
        headers.Remove(HeaderNames.IfNoneMatch);
        headers.Remove(HeaderNames.IfModifiedSince);
        headers.Remove(HeaderNames.Range);
        headers.Remove(HeaderNames.IfRange);

        var response = context.Response;
        var client = response.Body;
        using var buffer = new MemoryStream();
        response.Body = buffer;
        try
        {
            await next(context).ConfigureAwait(false);
        }
        finally
        {
            response.Body = client;
        }

        var page = buffer.ToArray();
        if (IsCompleteHtml(response) && AddTag(page) is { } changed)
        {
            page = changed;
            var version = "\"" + Convert.ToHexStringLower(SHA256.HashData(page).AsSpan(0, 8)) + "\"";
            response.Headers.ETag = version;
            response.Headers.Remove(HeaderNames.LastModified);
            response.Headers.Remove(HeaderNames.AcceptRanges);

            if (knownVersion.Contains(version, StringComparison.Ordinal))
            {
                response.StatusCode = StatusCodes.Status304NotModified;
                response.ContentLength = null;
                return;
            }

            response.ContentLength = page.Length;
        }

        if (page.Length > 0)
        {
            await client.WriteAsync(page, context.RequestAborted).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Adds the script to the page.
    /// </summary>
    /// <returns>The page with the script, or <c>null</c> when it has no end to add it to.</returns>
    private byte[]? AddTag(byte[] page)
    {
        var html = Encoding.UTF8.GetString(page);
        var end = html.LastIndexOf(EndOfBody, StringComparison.OrdinalIgnoreCase);
        if (end < 0)
        {
            logger.LogWarning("The web interface's start page has no {EndOfBody}. Its numbers stay Jellyfin's own.", EndOfBody);
            return null;
        }

        return Encoding.UTF8.GetBytes(html.Insert(end, script.Tag));
    }
}
