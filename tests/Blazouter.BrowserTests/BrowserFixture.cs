using Blazouter.BrowserTests;
using Blazouter.BrowserTests.App;
using Blazouter.Extensions;
using Microsoft.Playwright;

[assembly: AssemblyFixture(typeof(BrowserFixture))]

namespace Blazouter.BrowserTests
{
    /// <summary>
    /// Runs a Blazor Server application and a Chromium browser for all tests.
    /// </summary>
    /// <remarks>
    /// Playwright normally uses its own browser, which <c>playwright.ps1 install chromium</c> downloads. Set the
    /// environment variable BLAZOUTER_TEST_BROWSER to the path of an executable to use another one.
    /// </remarks>
    public sealed class BrowserFixture : IAsyncLifetime
    {
        private IPlaywright _playwright = null!;
        private WebApplication _app = null!;

        public IBrowser Browser { get; private set; } = null!;

        /// <summary>
        /// Gets the address of the application, without a slash at the end.
        /// </summary>
        public string Address { get; private set; } = null!;

        public async ValueTask InitializeAsync()
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = AppContext.BaseDirectory,
                ApplicationName = typeof(BrowserFixture).Assembly.GetName().Name
            });
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.WebHost.UseStaticWebAssets();
            builder.Logging.SetMinimumLevel(LogLevel.Warning);
            builder.Services.AddRazorComponents().AddInteractiveServerComponents();
            builder.Services.AddBlazouterInterop();
            builder.Services.AddBlazouter();

            _app = builder.Build();
            _app.UsePathBase("/sub");
            _app.UseRouting();
            _app.UseAntiforgery();
            _app.MapStaticAssets();
            _app.MapGet("/endpoint", () => "from the server");
            _app.MapRazorComponents<TestApp>().AddInteractiveServerRenderMode();
            await _app.StartAsync();
            Address = _app.Urls.Single();

            _playwright = await Playwright.CreateAsync();
            Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Args = ["--no-proxy-server"],
                ExecutablePath = Environment.GetEnvironmentVariable("BLAZOUTER_TEST_BROWSER")
            });
        }

        public async ValueTask DisposeAsync()
        {
            await Browser.DisposeAsync();
            _playwright.Dispose();
            await _app.DisposeAsync();
        }
    }
}
