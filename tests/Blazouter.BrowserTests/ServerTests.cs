using Microsoft.Playwright;
using System.Collections.Concurrent;
using static Microsoft.Playwright.Assertions;

namespace Blazouter.BrowserTests
{
    /// <summary>
    /// Covers what only a real browser with a real connection to the server can show.
    /// </summary>
    public class ServerTests(BrowserFixture fixture) : IAsyncLifetime
    {
        private readonly List<IBrowserContext> _contexts = [];

        public ValueTask InitializeAsync() => ValueTask.CompletedTask;

        public async ValueTask DisposeAsync()
        {
            foreach (IBrowserContext context in _contexts)
            {
                await context.DisposeAsync();
            }

            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Opens a page as a new user and waits until it is interactive.
        /// </summary>
        private async Task<IPage> OpenAsync(string path, BrowserNewContextOptions? options = null)
        {
            IBrowserContext context = await fixture.Browser.NewContextAsync(options);
            _contexts.Add(context);

            IPage page = await context.NewPageAsync();
            await page.GotoAsync(fixture.Address + path);
            await Expect(async () =>
            {
                await page.Locator("#ping").ClickAsync();
                await Expect(page.Locator("#ping")).Not.ToHaveTextAsync("0", new() { Timeout = 250 });
            });

            return page;
        }

        private static async Task Expect(Func<Task> action)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    await action();
                    return;
                }
                catch (PlaywrightException) when (attempt < 40)
                {
                    // Not connected yet
                }
            }
        }

        private static ILocatorAssertions Expect(ILocator locator) => Assertions.Expect(locator);

        private async Task AssertPageAsync(IPage page, string path, string heading)
        {
            await Expect(page.Locator("h1")).ToHaveTextAsync(heading);
            Assert.Equal(fixture.Address + path, page.Url);
        }

        [Fact]
        public async Task Users_do_not_see_each_others_parameters()
        {
            IPage first = await OpenAsync("/user/1");
            IPage second = await OpenAsync("/user/999");

            await first.Locator("#render").ClickAsync();
            await Expect(first.Locator("#render")).ToHaveTextAsync("1");

            await AssertPageAsync(first, "/user/1", "user 1");
            await AssertPageAsync(second, "/user/999", "user 999");
        }

        [Fact]
        public async Task Links_do_not_fetch_the_page_from_the_server()
        {
            IPage page = await OpenAsync("/");
            ConcurrentBag<string> requests = [];
            page.Request += (_, request) => requests.Add($"{request.Method} {request.Url}");
            await page.EvaluateAsync("() => window.isSameDocument = true");

            await page.Locator("#login").ClickAsync();
            await AssertPageAsync(page, "/login", "login page");
            await page.Locator("#home").ClickAsync();
            await AssertPageAsync(page, "/", "home page");

            Assert.Empty(requests);
            Assert.True(await page.EvaluateAsync<bool>("() => window.isSameDocument === true"));
        }

        [Fact]
        public async Task Links_can_be_opened_in_a_new_tab()
        {
            IPage page = await OpenAsync("/");

            IPage newTab = await page.Context.RunAndWaitForPageAsync(() => page.Locator("#login").ClickAsync(new() { Modifiers = [KeyboardModifier.Control] }));

            await AssertPageAsync(newTab, "/login", "login page");
            await AssertPageAsync(page, "/", "home page");
        }

        [Fact]
        public async Task Links_to_other_endpoints_reach_the_server()
        {
            IPage page = await OpenAsync("/");
            await page.Locator("#endpoint").ClickAsync();
            await Expect(page.Locator("body")).ToHaveTextAsync("from the server");
        }

        [Fact]
        public async Task The_back_button_skips_a_redirect()
        {
            IPage page = await OpenAsync("/user/1");
            await page.Locator("#home").ClickAsync();
            await AssertPageAsync(page, "/", "home page");

            await page.Locator("#secret").ClickAsync();
            await AssertPageAsync(page, "/login", "login page");

            await page.GoBackAsync();
            await AssertPageAsync(page, "/", "home page");
        }

        [Fact]
        public async Task Works_in_a_subdirectory()
        {
            IPage page = await OpenAsync("/sub/user/7");
            await AssertPageAsync(page, "/sub/user/7", "user 7");

            await page.Locator("#login").ClickAsync();
            await AssertPageAsync(page, "/sub/login", "login page");
            await Expect(page.Locator("#login")).ToHaveAttributeAsync("aria-current", "page");
        }

        [Fact]
        public async Task The_title_follows_the_route()
        {
            IPage page = await OpenAsync("/");
            await Assertions.Expect(page).ToHaveTitleAsync("Home");

            await page.Locator("#login").ClickAsync();
            await Assertions.Expect(page).ToHaveTitleAsync("Login");
        }

        [Theory]
        [InlineData(ReducedMotion.NoPreference, "fadeIn")]
        [InlineData(ReducedMotion.Reduce, "none")]
        public async Task Transitions_respect_the_motion_preference(ReducedMotion preference, string expected)
        {
            IPage page = await OpenAsync("/", new() { ReducedMotion = preference });
            await page.Locator("#login").ClickAsync();
            await Expect(page.Locator(".transition-fade")).ToHaveCSSAsync("animation-name", expected);
        }

        [Fact]
        public async Task The_javascript_modules_work_with_their_wrappers()
        {
            IPage page = await OpenAsync("/interop?a=1&b=2", new() { ViewportSize = new() { Width = 900, Height = 600 } });

            await page.Locator("#run").ClickAsync();
            await Expect(page.Locator("li").Last).ToHaveTextAsync("done: True");

            Assert.Equal(
            [
                "local: Settings { Theme = dark, Size = 2 }",
                "local keys: settings",
                "local removed: null",
                "session: 5",
                "viewport: Size { Width = 900, Height = 600 }",
                "device: tablet",
                "scroll: ScrollPosition { X = 0, Y = 300 }",
                "missing element: False",
                "meta: from the test",
                "state: {\"page\":2}",
                "path: /interop",
                "query: [a, 1],[b, 2]",
                "done: True"
            ], await page.Locator("li").AllInnerTextsAsync());
            await Expect(page.Locator("#target")).ToHaveClassAsync("first second");
        }
    }
}
