using System;
using System.IO;
using System.Security.Cryptography;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Web;

/// <summary>
/// The script that writes the numbers in the web interface.
/// </summary>
internal sealed class ClientScript
{
    /// <summary>
    /// The first part of the address of everything the plugin serves.
    /// </summary>
    public const string Route = "MissingEpisodesCounter";

    /// <summary>
    /// The last part of the script's address.
    /// </summary>
    public const string FileName = "client.js";

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientScript"/> class.
    /// </summary>
    public ClientScript()
    {
        using var resource = typeof(ClientScript).Assembly.GetManifestResourceStream(FileName)
            ?? throw new InvalidOperationException($"{FileName} is not part of the assembly.");
        using var buffer = new MemoryStream();
        resource.CopyTo(buffer);
        Content = buffer.ToArray();

        // Relative to /web/, so it is also right when the server has a base URL.
        var hash = Convert.ToHexStringLower(SHA256.HashData(Content).AsSpan(0, 8));
        Tag = $"<script defer src=\"../{Route}/{FileName}?v={hash}\"></script>";
    }

    /// <summary>
    /// Gets the script, encoded as UTF-8.
    /// </summary>
    public byte[] Content { get; }

    /// <summary>
    /// Gets the element that loads the script into the page.
    /// </summary>
    public string Tag { get; }
}
