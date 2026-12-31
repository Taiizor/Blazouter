using Blazouter.Components;
using Blazouter.Enums;
using Blazouter.Extensions;
using Blazouter.Handlers;
using Blazouter.Interfaces;
using Blazouter.Models;
using Blazouter.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Blazouter.Tests
{
    public class ErrorHandlingTests : RouterTestContext
    {
        private static readonly InvalidOperationException _exception = new("boom");

        private static RouteConfig Failing(RouterErrorType type)
        {
            RouteConfig route = new() { Path = ":id" };

            switch (type)
            {
                case RouterErrorType.GuardExecution:
                    route.Component = typeof(PageA);
                    route.Guards.Add(typeof(TestGuard));
                    break;
                case RouterErrorType.MiddlewareExecution:
                    route.Component = typeof(PageA);
                    route.Middleware.Add(typeof(TestMiddleware));
                    break;
                case RouterErrorType.ComponentLoading:
                    route.ComponentLoader = () => throw _exception;
                    break;
                default:
                    route.Path = ":id:unknown";
                    break;
            }

            return Route<ParentPage>("/p", route);
        }

        [Theory]
        [InlineData(RouterErrorType.GuardExecution, ":id")]
        [InlineData(RouterErrorType.MiddlewareExecution, ":id")]
        [InlineData(RouterErrorType.ComponentLoading, ":id")]
        [InlineData(RouterErrorType.Unknown, null)]
        public void Every_error_is_reported_with_its_context(RouterErrorType type, string? routePath)
        {
            Services.AddSingleton(new TestGuard { CanActivate = _ => throw _exception });
            Services.AddSingleton(new TestMiddleware { Handler = (_, _) => throw _exception });
            TestErrorHandler handler = new();
            Services.AddSingleton<IRouterErrorHandler>(handler);
            RouterErrorEventArgs? raised = null;
            RouterErrorInfo? shown = null;

            Open("/p/1", parameters => parameters
                .Add(router => router.OnError, args => raised = args)
                .Add(router => router.ErrorContent, info => builder =>
                {
                    shown = info;
                    builder.AddContent(0, "[custom error]");
                }), Failing(type));

            Assert.Equal((type, "/p/1", routePath), (handler.Context!.ErrorType, handler.Context.Url, handler.Context.RoutePath));
            Assert.Same(handler.Context, raised!.Context);
            Assert.Same(handler.Exception, raised.Exception);
            Assert.Equal((type, "/p/1", routePath), (shown!.ErrorType, shown.Url, shown.RoutePath));
            Assert.Same(handler.Exception, shown.Exception);
            Assert.Equal(handler.Exception!.Message, shown.Message);
            Assert.Contains(handler.Exception.Message, shown.FullDetails);
            Assert.NotNull(shown.Retry);
        }

        [Fact]
        public void Custom_error_content_replaces_the_default()
        {
            string markup = Open("/p/1", parameters => parameters.Add(router => router.ErrorContent, info => $"[custom: {info.Message}]"), Failing(RouterErrorType.ComponentLoading)).Markup;

            Assert.Contains("[custom: boom]", markup);
            Assert.DoesNotContain("Routing Error", markup);
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(true, true)]
        public void Errors_can_be_handled_silently(bool showError, bool isHandled)
        {
            // Either the registered handler or the OnError callback hides the error
            Services.AddSingleton<IRouterErrorHandler>(new TestErrorHandler { ShowError = showError });

            string markup = Open("/p/1", parameters => parameters.Add(router => router.OnError, args => args.Handled = isHandled), Failing(RouterErrorType.ComponentLoading)).Markup;

            Assert.DoesNotContain("Routing Error", markup);
            Assert.Contains("Route not found: /p/1", markup);
        }

        [Fact]
        public async Task An_error_disappears_with_the_next_navigation()
        {
            IRenderedComponent<Router> router = Open("/p/1", Failing(RouterErrorType.ComponentLoading), Route<PageA>("/a"));
            Assert.Contains("Routing Error", router.Markup);

            await router.InvokeAsync(() => Navigation.NavigateTo("/a"));

            Assert.Contains("[a]", router.Markup);
            Assert.DoesNotContain("Routing Error", router.Markup);
        }

        [Fact]
        public async Task A_failing_guard_never_leaves_the_protected_page_visible()
        {
            TestGuard guard = new();
            Services.AddSingleton(guard);
            RouteConfig route = Route<SecretPage>("/s");
            route.Guards.Add(typeof(TestGuard));
            IRenderedComponent<Router> router = Open("/s", route);
            Assert.Contains("[secret]", router.Markup);

            guard.CanActivate = _ => throw _exception;
            await router.Instance.RefreshAsync();

            Assert.DoesNotContain("[secret]", router.Markup);
        }

        [Fact]
        public void A_loader_that_returns_nothing_is_an_error()
        {
            string markup = Open("/a", parameters => parameters.Add(router => router.ShowErrorDetails, true), new RouteConfig { Path = "/a", ComponentLoader = () => Task.FromResult<Type>(null!) }).Markup;
            Assert.Contains("did not return a component type", markup);
        }

        [Fact]
        public async Task The_default_handler_works_without_a_logger()
        {
            Assert.True(await new DefaultRouterErrorHandler().HandleErrorAsync(_exception, new RouterErrorContext()));
        }

        [Fact]
        public void Handlers_are_registered_per_user()
        {
            ServiceDescriptor descriptor = Assert.Single(new ServiceCollection().AddBlazouterErrorHandler<TestErrorHandler>());
            Assert.Equal((typeof(IRouterErrorHandler), typeof(TestErrorHandler), ServiceLifetime.Scoped), (descriptor.ServiceType, descriptor.ImplementationType, descriptor.Lifetime));
        }

        private sealed class TestErrorHandler : IRouterErrorHandler
        {
            public bool ShowError { get; init; } = true;

            public Exception? Exception { get; private set; }

            public RouterErrorContext? Context { get; private set; }

            public Task<bool> HandleErrorAsync(Exception exception, RouterErrorContext context)
            {
                Exception = exception;
                Context = context;
                return Task.FromResult(ShowError);
            }
        }
    }
}
