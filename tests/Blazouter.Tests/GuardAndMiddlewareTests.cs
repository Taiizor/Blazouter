using Blazouter.Components;
using Blazouter.Guards;
using Blazouter.Interfaces;
using Blazouter.Models;
using Blazouter.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Blazouter.Tests
{
    public class GuardAndMiddlewareTests : RouterTestContext
    {
        private readonly TestGuard _guard = new();
        private readonly SecondTestGuard _secondGuard = new();
        private readonly TestMiddleware _middleware = new();
        private readonly SecondTestMiddleware _secondMiddleware = new();

        public GuardAndMiddlewareTests()
        {
            Services.AddSingleton(_guard);
            Services.AddSingleton(_secondGuard);
            Services.AddSingleton(_middleware);
            Services.AddSingleton(_secondMiddleware);
        }

        private static RouteConfig Guarded<TComponent>(string path, Type guard, params RouteConfig[] children) where TComponent : Microsoft.AspNetCore.Components.IComponent
        {
            RouteConfig route = Route<TComponent>(path, children);
            route.Guards.Add(guard);
            return route;
        }

        [Fact]
        public void An_allowing_guard_opens_the_page()
        {
            Assert.Contains("[secret]", Open("/s", Guarded<SecretPage>("/s", typeof(TestGuard))).Markup);
        }

        [Theory]
        [InlineData(typeof(DenyingGuard))]
        [InlineData(typeof(GuardWithDependency))]
        [InlineData(typeof(UnregisteredDependency))]
        public void Anything_but_an_allowing_guard_blocks_the_page(Type guard)
        {
            Assert.DoesNotContain("[secret]", Open("/s", Guarded<SecretPage>("/s", guard)).Markup);
        }

        [Fact]
        public void A_guard_that_cannot_be_created_reports_an_error()
        {
            RouterErrorEventArgs? error = null;
            Open("/s", parameters => parameters.Add(router => router.OnError, args => error = args), Guarded<SecretPage>("/s", typeof(GuardWithDependency)));

            Assert.Contains("AddScoped<GuardWithDependency>()", error!.Exception.Message);
        }

        [Fact]
        public void A_guard_without_registration_gets_its_dependencies_injected()
        {
            Services.AddSingleton<UnregisteredDependency>();
            RouterErrorEventArgs? error = null;

            Open("/s", parameters => parameters.Add(router => router.OnError, args => error = args), Guarded<SecretPage>("/s", typeof(GuardWithDependency)));

            Assert.Null(error);
        }

        [Fact]
        public void Guards_can_be_registered_with_any_service_type()
        {
            Services.AddSingleton<IFormattable>(new FormattableGuard());
            Assert.Contains("[secret]", Open("/s", Guarded<SecretPage>("/s", typeof(IFormattable))).Markup);
        }

        private sealed class FormattableGuard : TestGuard, IFormattable
        {
            public string ToString(string? format, IFormatProvider? formatProvider) => nameof(FormattableGuard);
        }

        [Fact]
        public void Guards_created_by_the_router_are_disposed()
        {
            int disposed = DisposableGuard.Disposed;
            int asyncDisposed = AsyncDisposableGuard.Disposed;

            Open("/s", Guarded<SecretPage>("/s", typeof(DisposableGuard)));
            Open("/t", Guarded<SecretPage>("/t", typeof(AsyncDisposableGuard)));

            Assert.Equal((disposed + 1, asyncDisposed + 1), (DisposableGuard.Disposed, AsyncDisposableGuard.Disposed));
        }

        [Fact]
        public void Registered_guards_are_not_disposed()
        {
            int disposed = DisposableGuard.Disposed;
            Services.AddSingleton<DisposableGuard>();
            Open("/s", Guarded<SecretPage>("/s", typeof(DisposableGuard)));
            Assert.Equal(disposed, DisposableGuard.Disposed);
        }

        [Fact]
        public void The_guard_of_a_parent_protects_its_children()
        {
            IRenderedComponent<Router> router = Open("/admin/users", Guarded<ParentPage>("/admin", typeof(DenyingGuard), Route<SecretPage>("users")));
            Assert.DoesNotContain("[secret]", router.Markup);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_built_in_guard_redirects_to_the_login_page(bool isAuthenticated)
        {
            Services.AddSingleton(new AuthGuard(() => Task.FromResult(isAuthenticated)));

            string markup = Open("/s", Guarded<SecretPage>("/s", typeof(AuthGuard)), Route<LoginPage>("/login")).Markup;

            Assert.Contains(isAuthenticated ? "[secret]" : "[login]", markup);
        }

        [Fact]
        public void The_built_in_guard_rejects_everyone_until_it_is_configured()
        {
            Assert.Contains("[login]", Open("/s", Guarded<SecretPage>("/s", typeof(AuthGuard)), Route<LoginPage>("/login")).Markup);
        }

        [Fact]
        public void A_guard_without_a_redirect_path_leads_to_the_home_page()
        {
            Open("/s", Guarded<SecretPage>("/s", typeof(MinimalGuard)), Route<HomePage>("/"));
            Assert.Equal("/", Navigation.Location);
        }

        private sealed class MinimalGuard : IRouteGuard
        {
            public Task<bool> CanActivateAsync(RouteMatch match) => Task.FromResult(false);
        }

        [Fact]
        public void Guards_run_from_the_outermost_to_the_innermost_route()
        {
            _secondGuard.CanActivate = _ =>
            {
                Assert.Equal(["/admin"], _guard.Calls);
                return Task.FromResult(true);
            };

            IRenderedComponent<Router> router = Open("/admin/users", Guarded<ParentPage>("/admin", typeof(TestGuard), Guarded<SecretPage>("users", typeof(SecondTestGuard))));

            Assert.Equal(["users"], _secondGuard.Calls);
            Assert.Contains("[secret]", router.Markup);
        }

        [Fact]
        public void Inner_guards_do_not_run_after_a_rejection()
        {
            _guard.CanActivate = _ => Task.FromResult(false);
            Open("/admin/users", Guarded<ParentPage>("/admin", typeof(TestGuard), Guarded<SecretPage>("users", typeof(SecondTestGuard))));
            Assert.Empty(_secondGuard.Calls);
        }

        [Fact]
        public void A_guard_redirect_replaces_the_history_entry()
        {
            _guard.CanActivate = _ => Task.FromResult(false);
            _guard.RedirectPath = "/login";

            IRenderedComponent<Router> router = Open("/s", Guarded<SecretPage>("/s", typeof(TestGuard)), Route<LoginPage>("/login"));

            router.WaitForAssertion(() => Assert.Contains("[login]", router.Markup));
            Assert.True(Assert.Single(Navigation.History).Options.ReplaceHistoryEntry);
        }

        [Fact]
        public void A_login_page_behind_its_own_guard_reports_a_redirect_loop()
        {
            _guard.CanActivate = _ => Task.FromResult(false);
            _guard.RedirectPath = "/login";
            RouterErrorEventArgs? error = null;

            Open("/", parameters => parameters.Add(router => router.OnError, args => error = args), Guarded<ParentPage>("/", typeof(TestGuard), Route<LoginPage>("login")));

            Assert.Contains("Too many redirects", error!.Exception.Message);
        }

        [Fact]
        public async Task Guards_and_middleware_run_once_per_navigation()
        {
            int middlewareCalls = 0;
            _middleware.Handler = (_, next) =>
            {
                middlewareCalls++;
                return next();
            };
            RouteConfig route = Guarded<PageA>("/a", typeof(TestGuard));
            route.Middleware.Add(typeof(TestMiddleware));

            IRenderedComponent<Router> router = Open("/a", route);
            Assert.Equal((1, 1), (_guard.Calls.Count, middlewareCalls));

            // The parent renders again and passes an equivalent route table
            RouteConfig copy = Guarded<PageA>("/a", typeof(TestGuard));
            copy.Middleware.Add(typeof(TestMiddleware));
            router.Render(parameters => parameters.Add(component => component.Routes, [copy]));
            Assert.Equal((1, 1), (_guard.Calls.Count, middlewareCalls));

            await router.InvokeAsync(() => Navigation.NavigateTo("/a?page=2"));
            Assert.Equal((2, 2), (_guard.Calls.Count, middlewareCalls));
        }

        [Fact]
        public void Changed_routes_are_applied()
        {
            IRenderedComponent<Router> router = Open("/a", Route<PageA>("/a"));
            router.Render(parameters => parameters.Add(component => component.Routes, [Route<PageB>("/a")]));
            Assert.Contains("[b]", router.Markup);
        }

        [Fact]
        public void Routes_added_to_the_same_list_are_applied()
        {
            List<RouteConfig> routes = [Route<PageA>("/a")];
            Navigation.NavigateTo("/b");
            IRenderedComponent<Router> router = Render<Router>(parameters => parameters.Add(component => component.Routes, routes));
            Assert.Contains("Route not found: /b", router.Markup);

            routes.Add(Route<PageB>("/b"));
            router.Render(parameters => parameters.Add(component => component.Routes, routes));

            Assert.Contains("[b]", router.Markup);
        }

        [Fact]
        public async Task Refresh_removes_a_page_that_is_no_longer_allowed()
        {
            IRenderedComponent<Router> router = Open("/s", Guarded<SecretPage>("/s", typeof(TestGuard)));
            Assert.Contains("[secret]", router.Markup);

            _guard.CanActivate = _ => Task.FromResult(false);
            await router.Instance.RefreshAsync();

            Assert.DoesNotContain("[secret]", router.Markup);
            Assert.Null(RouterState.CurrentRoute);
        }

        [Fact]
        public async Task A_rejected_navigation_keeps_the_previous_page()
        {
            IRenderedComponent<Router> router = Open("/a", Route<PageA>("/a"), Guarded<SecretPage>("/s", typeof(DenyingGuard)));
            await router.InvokeAsync(() => Navigation.NavigateTo("/s"));
            Assert.Contains("[a]", router.Markup);
        }

        [Fact]
        public void The_not_found_content_does_not_flash_while_the_first_guard_is_running()
        {
            TaskCompletionSource<bool> completion = new();
            _guard.CanActivate = _ => completion.Task;

            IRenderedComponent<Router> router = Open("/s", Guarded<SecretPage>("/s", typeof(TestGuard)));
            Assert.DoesNotContain("not found", router.Markup);
            Assert.DoesNotContain("[secret]", router.Markup);

            completion.SetResult(true);
            router.WaitForAssertion(() => Assert.Contains("[secret]", router.Markup));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task A_slow_navigation_does_not_replace_a_newer_one(bool isAllowed)
        {
            TaskCompletionSource<bool> completion = new();
            _guard.CanActivate = _ => completion.Task;
            _guard.RedirectPath = "/login";
            IRenderedComponent<Router> router = Open("/", Route<HomePage>("/"), Guarded<SecretPage>("/slow", typeof(TestGuard)), Route<PageB>("/b"), Route<LoginPage>("/login"));

            await router.InvokeAsync(() => Navigation.NavigateTo("/slow"));
            await router.InvokeAsync(() => Navigation.NavigateTo("/b"));
            await router.InvokeAsync(() => completion.SetResult(isAllowed));

            Assert.Equal("/b", Navigation.Location);
            Assert.Equal("/b", RouterState.CurrentPath);
            Assert.Contains("[b]", router.Markup);
        }

        [Fact]
        public void Middleware_wraps_all_levels_and_sees_its_own_match()
        {
            List<string> log = [];
            _middleware.Handler = async (context, next) =>
            {
                log.Add($"outer in {context.Match.Route.Path}");
                await next();
                log.Add($"outer out {context.Match.Route.Path}");
            };
            _secondMiddleware.Handler = async (context, next) =>
            {
                log.Add($"inner in {context.Match.Route.Path}");
                await next();
                log.Add($"inner out {context.Match.Route.Path}");
            };
            RouteConfig child = Route<PageA>("c");
            child.Middleware.Add(typeof(SecondTestMiddleware));
            RouteConfig parent = Route<ParentPage>("/p", child);
            parent.Middleware.Add(typeof(TestMiddleware));

            Open("/p/c", parent);

            Assert.Equal(["outer in /p", "inner in c", "inner out c", "outer out /p"], log);
        }

        [Fact]
        public async Task Middleware_data_reaches_every_level_and_is_dropped_afterwards()
        {
            _middleware.Handler = (context, next) =>
            {
                context.Data["Shared"] = "x";
                return next();
            };
            RouteConfig child = Route<DataPage>(":id");
            child.Middleware.Add(typeof(TestMiddleware));

            IRenderedComponent<Router> router = Open("/p/1", Route<ParentPage>("/p", child), Route<DataPage>("/plain"));
            Assert.Contains("&lt;parent:x&gt;", router.Markup);
            Assert.Contains("[id=0 shared=x]", router.Markup);

            await router.InvokeAsync(() => Navigation.NavigateTo("/plain"));
            Assert.Contains("[id=0 shared=]", router.Markup);
        }

        [Theory]
        [InlineData("/a", "/b")]
        [InlineData("/p/1?data", "/p/1")]
        public async Task A_reused_component_forgets_the_middleware_data_of_the_previous_page(string first, string second)
        {
            _middleware.Handler = (context, next) =>
            {
                if (context.Path == "/a" || context.Match.Query.ContainsKey("data"))
                {
                    context.Data["Shared"] = "x";
                }

                return next();
            };
            RouteConfig[] routes = [Route<DataPage>("/a"), Route<DataPage>("/b"), Route<ParentPage>("/p", Route<DataPage>(":id"))];
            routes[0].Middleware.Add(typeof(TestMiddleware));
            routes[2].Children[0].Middleware.Add(typeof(TestMiddleware));

            IRenderedComponent<Router> router = Open(first, routes);
            Assert.Contains("[id=0 shared=x]", router.Markup);

            await router.InvokeAsync(() => Navigation.NavigateTo(second));
            Assert.Contains("[id=0 shared=]", router.Markup);
        }

        [Fact]
        public void Middleware_can_abort_and_redirect()
        {
            _middleware.Handler = (context, _) =>
            {
                context.Abort = true;
                context.RedirectPath = "/login";
                return Task.CompletedTask;
            };
            RouteConfig route = Route<SecretPage>("/s");
            route.Middleware.Add(typeof(TestMiddleware));

            IRenderedComponent<Router> router = Open("/s", route, Route<LoginPage>("/login"));

            router.WaitForAssertion(() => Assert.Contains("[login]", router.Markup));
        }

        [Fact]
        public void Middleware_that_cannot_be_created_reports_an_error()
        {
            RouterErrorEventArgs? error = null;
            RouteConfig route = Route<SecretPage>("/s");
            route.Middleware.Add(typeof(MiddlewareWithDependency));

            IRenderedComponent<Router> router = Open("/s", parameters => parameters.Add(component => component.OnError, args => error = args), route);

            Assert.DoesNotContain("[secret]", router.Markup);
            Assert.Contains("MiddlewareWithDependency", error!.Exception.Message);
        }

        [Fact]
        public async Task The_middleware_token_is_cancelled_by_a_newer_navigation()
        {
            CancellationToken token = default;
            _middleware.Handler = (context, _) =>
            {
                token = context.CancellationToken;
                return Task.Delay(Timeout.Infinite, token);
            };
            RouteConfig slow = Route<PageA>("/slow");
            slow.Middleware.Add(typeof(TestMiddleware));
            IRenderedComponent<Router> router = Open("/", Route<HomePage>("/"), slow, Route<PageB>("/b"));

            await router.InvokeAsync(() => Navigation.NavigateTo("/slow"));
            await router.InvokeAsync(() => Navigation.NavigateTo("/b"));

            Assert.True(token.IsCancellationRequested);
            Assert.Contains("[b]", router.Markup);
            Assert.DoesNotContain("Routing Error", router.Markup);
        }
    }
}
