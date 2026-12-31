using Microsoft.Playwright;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using static Microsoft.Playwright.Assertions;

namespace Blazouter.BrowserTests
{
    /// <summary>
    /// Runs the WebAssembly sample, because assemblies can only be loaded on demand in the browser.
    /// </summary>
    public sealed class WebAssemblySample : IAsyncLifetime
    {
        private readonly ConcurrentQueue<string> _output = [];
        private Process _process = null!;

        public string Address { get; } = $"http://127.0.0.1:{GetFreePort()}";

        public async ValueTask InitializeAsync()
        {
            _process = new Process
            {
                StartInfo = new ProcessStartInfo("dotnet", ["run", "--no-launch-profile", "--project", GetProjectPath(), "--urls", Address])
                {
                    RedirectStandardError = true,
                    RedirectStandardOutput = true
                }
            };
            _process.ErrorDataReceived += (_, args) => _output.Enqueue(args.Data ?? "");
            _process.OutputDataReceived += (_, args) => _output.Enqueue(args.Data ?? "");
            _process.Start();
            _process.BeginErrorReadLine();
            _process.BeginOutputReadLine();

            // The first start includes building the sample
            using HttpClient client = new(new HttpClientHandler { UseProxy = false });
            for (Stopwatch time = Stopwatch.StartNew(); ; await Task.Delay(500))
            {
                try
                {
                    (await client.GetAsync(Address)).EnsureSuccessStatusCode();
                    return;
                }
                catch (HttpRequestException) when (!_process.HasExited && time.Elapsed < TimeSpan.FromMinutes(4))
                {
                    // Not started yet
                }
                catch (HttpRequestException ex)
                {
                    await DisposeAsync();
                    throw new InvalidOperationException($"The sample did not start:{Environment.NewLine}{string.Join(Environment.NewLine, _output)}", ex);
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
                await _process.WaitForExitAsync();
            }

            _process.Dispose();
        }

        private static int GetFreePort()
        {
            using TcpListener listener = new(IPAddress.Loopback, 0);
            listener.Start();
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        private static string GetProjectPath([CallerFilePath] string sourceFile = "")
        {
            return Path.Combine(Path.GetDirectoryName(sourceFile)!, "..", "..", "samples", "Blazouter.WebAssembly.Sample");
        }
    }

    public class WebAssemblyTests(BrowserFixture fixture, WebAssemblySample sample) : IClassFixture<WebAssemblySample>
    {
        [Fact]
        public async Task Loads_nested_and_lazy_pages()
        {
            await using IBrowserContext context = await fixture.Browser.NewContextAsync(new() { ServiceWorkers = ServiceWorkerPolicy.Block });
            IPage page = await context.NewPageAsync();
            ConcurrentBag<string> errors = [];
            ConcurrentBag<string> requests = [];
            page.PageError += (_, error) => errors.Add(error);
            page.Request += (_, request) => requests.Add(request.Url);

            await page.GotoAsync(sample.Address);
            await Expect(page.Locator("nav").First).ToBeVisibleAsync(new() { Timeout = 60_000 });

            await FollowAsync(page, "/users", "Users");
            await page.GetByText("Jane Smith").ClickAsync();
            await AssertPageAsync(page, "/users/2", "Jane Smith");
            await FollowAsync(page, "/lazy", "Lazy Loaded Page");

            // The assembly is loaded by OnNavigateAsync, and then reused by a ComponentLoader
            Assert.DoesNotContain(requests, IsLazyAssembly);
            await FollowAsync(page, "/support", "Support Page");
            await FollowAsync(page, "/faq", "FAQ");
            Assert.Single(requests, IsLazyAssembly);

            Assert.Empty(errors);
        }

        private static bool IsLazyAssembly(string url)
        {
            // Debug builds load the symbols (.pdb) of all assemblies at the start
            return url.Contains("Blazouter.LazyModule", StringComparison.Ordinal) && url.EndsWith(".wasm", StringComparison.Ordinal);
        }

        private async Task FollowAsync(IPage page, string path, string heading)
        {
            // Some links are in menus that only open while the mouse is over them
            await page.Locator($"a[href='{path}']").First.DispatchEventAsync("click");
            await AssertPageAsync(page, path, heading);
        }

        private async Task AssertPageAsync(IPage page, string path, string heading)
        {
            await Expect(page.Locator("h1, h2").Filter(new() { HasText = heading }).First).ToBeVisibleAsync();
            Assert.Equal(sample.Address + path, page.Url);
        }
    }
}
