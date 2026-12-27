using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.MissingEpisodesCounter.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Tests;

/// <summary>
/// The way of the script into the web interface, behind the same middleware as in Jellyfin
/// (<c>Startup.cs</c>, v12.4, lines 173-226).
/// </summary>
public sealed class StartPageTests : IDisposable
{
    private const string Page = "<!DOCTYPE html><html><head><title>Jellyfin</title></head><body dir=\"ltr\"><div>größer</div></body></html>";

    private readonly string _web = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "data", Guid.NewGuid().ToString("N"))).FullName;

    public StartPageTests()
    {
        File.WriteAllText(Path.Combine(_web, "index.html"), Page);
        File.WriteAllText(Path.Combine(_web, "other.html"), Page);
        File.WriteAllText(Path.Combine(_web, "main.js"), "void 0;");
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_web, true);

    [Theory]
    [InlineData("", "/web/")]
    [InlineData("", "/web/index.html")]
    [InlineData("/jellyfin", "/jellyfin/web/")]
    [InlineData("/jellyfin", "/jellyfin/web/index.html")]
    public async Task TheStartPageLoadsTheScript(string baseUrl, string address)
    {
        using var host = await Start(baseUrl);

        using var response = await host.GetTestClient().GetAsync(address, Cancel);
        var html = await response.Content.ReadAsStringAsync(Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Page.Replace("</body>", new ClientScript().Tag + "</body>", StringComparison.Ordinal), html);
        Assert.Equal(Encoding.UTF8.GetByteCount(html), response.Content.Headers.ContentLength);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
        Assert.Null(response.Content.Headers.LastModified);
    }

    [Fact]
    public async Task ABrowserThatAsksForCompressionGetsTheWholePage()
    {
        using var host = await Start();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/web/");
        request.Headers.AcceptEncoding.ParseAdd("gzip, br");
        request.Headers.Range = new RangeHeaderValue(0, 10);

        using var response = await host.GetTestClient().SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentEncoding);
        Assert.Contains(new ClientScript().Tag, await response.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
    }

    /// <summary>A browser that knows the page from before the plugin must not be told it is current.</summary>
    [Fact]
    public async Task TheCopyFromBeforeThePluginIsReplaced()
    {
        using var plain = await Start(withPlugin: false);
        using var before = await plain.GetTestClient().GetAsync("/web/", Cancel);
        using var host = await Start();

        using var again = new HttpRequestMessage(HttpMethod.Get, "/web/");
        again.Headers.IfNoneMatch.Add(before.Headers.ETag!);
        again.Headers.IfModifiedSince = before.Content.Headers.LastModified;
        using var control = await plain.GetTestClient().SendAsync(Copy(again), Cancel);
        using var response = await host.GetTestClient().SendAsync(again, Cancel);

        Assert.Equal(HttpStatusCode.NotModified, control.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ABrowserThatHasTheCurrentPageIsToldSo()
    {
        using var host = await Start();
        using var first = await host.GetTestClient().GetAsync("/web/", Cancel);

        using var again = new HttpRequestMessage(HttpMethod.Get, "/web/");
        again.Headers.IfNoneMatch.Add(first.Headers.ETag!);
        using var response = await host.GetTestClient().SendAsync(again, Cancel);

        Assert.Equal(HttpStatusCode.NotModified, response.StatusCode);
        Assert.Equal(first.Headers.ETag, response.Headers.ETag);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(Cancel));
    }

    [Theory]
    [InlineData("/web/other.html")]
    [InlineData("/web/main.js")]
    [InlineData("/web/missing.html")]
    [InlineData("/System/Info")]
    public async Task EverythingElseIsLeftAlone(string address)
    {
        using var plain = await Start(withPlugin: false);
        using var host = await Start();

        using var expected = await plain.GetTestClient().GetAsync(address, Cancel);
        using var actual = await host.GetTestClient().GetAsync(address, Cancel);

        Assert.Equal(expected.StatusCode, actual.StatusCode);
        Assert.Equal(expected.Headers.ETag, actual.Headers.ETag);
        Assert.Equal(await expected.Content.ReadAsStringAsync(Cancel), await actual.Content.ReadAsStringAsync(Cancel));
    }

    [Fact]
    public async Task APageWithoutAnEndStaysAsItIs()
    {
        const string Fragment = "<html>half a page";
        await File.WriteAllTextAsync(Path.Combine(_web, "index.html"), Fragment, Cancel);
        using var host = await Start();

        Assert.Equal(Fragment, await host.GetTestClient().GetStringAsync("/web/", Cancel));
    }

    [Fact]
    public async Task AnErrorFurtherDownIsPassedOn()
    {
        File.Delete(Path.Combine(_web, "index.html"));
        using var host = await Start();

        await Assert.ThrowsAsync<InvalidOperationException>(() => host.GetTestClient().GetAsync("/web/?fail", Cancel));
    }

    private static HttpRequestMessage Copy(HttpRequestMessage request)
    {
        var copy = new HttpRequestMessage(request.Method, request.RequestUri);
        foreach (var (name, values) in request.Headers)
        {
            copy.Headers.TryAddWithoutValidation(name, values);
        }

        return copy;
    }

    private async Task<IHost> Start(string baseUrl = "", bool withPlugin = true)
    {
        var host = new HostBuilder().ConfigureWebHost(web => web
            .UseTestServer()
            .ConfigureServices(services =>
            {
                services.AddResponseCompression(options => options.EnableForHttps = true);
                if (withPlugin)
                {
                    services.AddSingleton<ClientScript>();
                    services.AddSingleton<IStartupFilter, ScriptTagFilter>();
                }
            })
            .Configure(app => app.Map(baseUrl, server =>
            {
                server.UseResponseCompression();
                var files = new PhysicalFileProvider(_web);
                server.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files, RequestPath = "/web" });
                server.UseStaticFiles(new StaticFileOptions
                {
                    FileProvider = files,
                    RequestPath = "/web",
                    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache"
                });
                server.Run(context =>
                {
                    if (context.Request.QueryString.Value == "?fail")
                    {
                        throw new InvalidOperationException("Something else is broken.");
                    }

                    context.Response.StatusCode = context.Request.Path.StartsWithSegments("/web", StringComparison.Ordinal) ? 404 : 200;
                    return context.Response.WriteAsync("{}");
                });
            }))).Build();
        await host.StartAsync(Cancel);
        return host;
    }
}
