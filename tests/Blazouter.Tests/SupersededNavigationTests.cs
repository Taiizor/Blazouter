using Blazouter.Components;
using Blazouter.Interfaces;
using Blazouter.Models;
using Blazouter.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Blazouter.Tests
{
    /// <summary>
    /// A navigation that the user has already left must not change anything, whatever it was waiting for.
    /// </summary>
    public class SupersededNavigationTests : RouterTestContext
    {
        private readonly TaskCompletionSource _completion = new();

        private async Task AssertSlowNavigationIsIgnoredAsync(IRenderedComponent<Router> router)
        {
            await router.InvokeAsync(() => Navigation.NavigateTo("/slow"));
            await router.InvokeAsync(() => Navigation.NavigateTo("/b"));
            Assert.Contains("[b]", router.Markup);

            await router.InvokeAsync(_completion.SetResult);

            Assert.Contains("[b]", router.Markup);
            Assert.DoesNotContain("Routing Error", router.Markup);
            Assert.Equal("/b", RouterState.CurrentPath);
            Assert.Equal("/b", Navigation.Location);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Callback(bool fails)
        {
            List<CancellationToken> tokens = [];

            await AssertSlowNavigationIsIgnoredAsync(Open("/", parameters => parameters.Add(router => router.OnNavigateAsync, async context =>
            {
                tokens.Add(context.CancellationToken);
                if (context.Path == "/slow")
                {
                    await _completion.Task;
                    if (fails)
                    {
                        throw new InvalidOperationException();
                    }
                }
            }), Route<HomePage>("/"), Route<PageA>("/slow"), Route<PageB>("/b")));

            Assert.Equal([true, true, false], tokens.Select(token => token.IsCancellationRequested));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Middleware(bool fails)
        {
            Services.AddSingleton(new TestMiddleware
            {
                Handler = async (context, _) =>
                {
                    await _completion.Task;
                    context.Abort = true;
                    context.RedirectPath = "/";
                    if (fails)
                    {
                        throw new InvalidOperationException();
                    }
                }
            });
            RouteConfig slow = Route<PageA>("/slow");
            slow.Middleware.Add(typeof(TestMiddleware));

            await AssertSlowNavigationIsIgnoredAsync(Open("/", Route<HomePage>("/"), slow, Route<PageB>("/b")));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Component_loader(bool fails)
        {
            RouteConfig slow = new()
            {
                Path = "/slow",
                ComponentLoader = async () =>
                {
                    await _completion.Task;
                    return fails ? throw new InvalidOperationException() : typeof(PageA);
                }
            };

            await AssertSlowNavigationIsIgnoredAsync(Open("/", Route<HomePage>("/"), slow, Route<PageB>("/b")));
        }

        [Fact]
        public async Task Error_handler()
        {
            Services.AddSingleton<IRouterErrorHandler>(new SlowErrorHandler(_completion.Task));
            RouteConfig slow = new() { Path = "/slow", ComponentLoader = () => throw new InvalidOperationException() };

            await AssertSlowNavigationIsIgnoredAsync(Open("/", Route<HomePage>("/"), slow, Route<PageB>("/b")));
        }

        [Fact]
        public async Task Disposed_router()
        {
            Services.AddSingleton(new TestGuard { CanActivate = async _ => { await _completion.Task; return true; } });
            RouteConfig slow = Route<PageA>("/slow");
            slow.Guards.Add(typeof(TestGuard));
            IRenderedComponent<Router> router = Open("/", Route<HomePage>("/"), slow);
            await router.InvokeAsync(() => Navigation.NavigateTo("/slow"));

            await DisposeComponentsAsync();
            _completion.SetResult();
            Navigation.NavigateTo("/");

            Assert.Equal("/", RouterState.CurrentPath);
        }

        [Fact]
        public async Task A_callback_can_cancel_the_navigation()
        {
            IRenderedComponent<Router> router = Open("/", parameters => parameters.Add(
                component => component.OnNavigateAsync,
                context => context.Path == "/a" ? throw new OperationCanceledException() : Task.CompletedTask), Route<HomePage>("/"), Route<PageA>("/a"));

            await router.InvokeAsync(() => Navigation.NavigateTo("/a"));

            Assert.Contains("[home]", router.Markup);
            Assert.DoesNotContain("Routing Error", router.Markup);
        }

        [Fact]
        public async Task A_failed_callback_runs_again_on_retry()
        {
            int calls = 0;
            IRenderedComponent<Router> router = Open("/a", parameters => parameters.Add(
                component => component.OnNavigateAsync,
                _ => ++calls == 1 ? throw new InvalidOperationException() : Task.CompletedTask), Route<PageA>("/a"));
            Assert.Contains("Routing Error", router.Markup);

            await router.Find(".blazouter-retry-button").ClickAsync(new());

            Assert.Contains("[a]", router.Markup);
            Assert.Equal(2, calls);
        }

        private sealed class SlowErrorHandler(Task completion) : IRouterErrorHandler
        {
            public async Task<bool> HandleErrorAsync(Exception exception, RouterErrorContext context)
            {
                await completion;
                return true;
            }
        }
    }
}
