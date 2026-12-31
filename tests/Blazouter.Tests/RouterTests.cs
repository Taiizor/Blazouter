using Blazouter.Components;
using Blazouter.Enums;
using Blazouter.Extensions;
using Blazouter.Models;
using Blazouter.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;

namespace Blazouter.Tests
{
    public class RouterTests : RouterTestContext
    {
        private static RouteConfig Lazy(string path, Func<Task<Type>> loader, params RouteConfig[] children)
        {
            return new RouteConfig { Path = path, ComponentLoader = loader, Children = [.. children] };
        }

        private static RouteConfig Failing(string path)
        {
            return Lazy(path, () => throw new InvalidOperationException("secret details"));
        }

        private IRenderedComponent<HeadOutlet> RenderHead()
        {
            JSInterop.Setup<string>("Blazor._internal.PageTitle.getAndRemoveExistingTitle").SetResult("");
            return Render<HeadOutlet>();
        }

        [Fact]
        public async Task Renders_the_matched_page_and_the_not_found_content()
        {
            IRenderedComponent<Router> router = Open("/a", parameters => parameters.Add(component => component.NotFound, "nothing here"), Route<PageA>("/a"));
            Assert.Contains("[a]", router.Markup);

            await router.InvokeAsync(() => Navigation.NavigateTo("/unknown"));
            Assert.Contains("nothing here", router.Markup);
            Assert.Equal("/unknown", RouterState.CurrentPath);
        }

        [Fact]
        public void Matches_routes_with_non_ascii_characters()
        {
            Assert.Contains("[a]", Open("/kullanıcı", Route<PageA>("/kullanıcı")).Markup);
        }

        [Fact]
        public async Task Works_below_a_base_path()
        {
            UseBaseUri("http://localhost/app/");

            IRenderedComponent<Router> router = Open("users/5", Route<StatePage>("/users/:id"), new RouteConfig { Path = "/old", RedirectTo = "/users/7" });
            Assert.Contains("[path=/users/5 id=5]", router.Markup);

            await router.InvokeAsync(() => Navigation.NavigateTo("old"));
            Assert.Equal("/app/users/7", Navigation.Location);
        }

        [Fact]
        public void Enables_client_side_navigation_for_links()
        {
            TestNavigationInterception interception = new();
            Services.AddSingleton<Microsoft.AspNetCore.Components.Routing.INavigationInterception>(interception);

            Open("/a", Route<PageA>("/a"));

            Assert.True(interception.IsEnabled);
        }

        [Fact]
        public async Task Loads_unknown_links_from_the_server()
        {
            IRenderedComponent<Router> router = Open("/a", Route<PageA>("/a"));

            await router.InvokeAsync(() => Navigation.ClickLink("/download.zip"));

            (string uri, NavigationOptions options) = Assert.Single(Navigation.History);
            Assert.Equal("http://localhost/download.zip", uri);
            Assert.True(options.ForceLoad);
        }

        [Theory]
        [InlineData("/old", "/new")]
        [InlineData("/users/a%20b", "/people/a%20b?from=users")]
        [InlineData("/p/child", "/new")]
        public void Redirects(string url, string expected)
        {
            Open(url,
                new RouteConfig { Path = "/old", RedirectTo = "/new" },
                new RouteConfig { Path = "/users/:name", RedirectTo = "/people/:name?from=users" },
                Route<ParentPage>("/p", new RouteConfig { Path = "child", RedirectTo = "/new" }),
                Route<PageA>("/new"),
                Route<PageA>("/people/:name"));

            Assert.Equal(expected, Navigation.Location);
            Assert.True(Assert.Single(Navigation.History).Options.ReplaceHistoryEntry);
        }

        [Fact]
        public void Reports_a_redirect_loop()
        {
            RouterErrorEventArgs? error = null;

            Open("/a",
                parameters => parameters.Add(router => router.OnError, args => error = args),
                new RouteConfig { Path = "/a", RedirectTo = "/b" },
                new RouteConfig { Path = "/b", RedirectTo = "/a" });

            Assert.Contains("Too many redirects", error!.Exception.Message);
        }

        [Fact]
        public async Task Lazy_routes_with_the_same_path_below_different_parents_load_their_own_component()
        {
            IRenderedComponent<Router> router = Open("/x/1",
                Route<ParentPage>("/x", Lazy(":id", () => Task.FromResult(typeof(PageA)))),
                Route<ParentPage>("/y", Lazy(":id", () => Task.FromResult(typeof(PageB)))));
            Assert.Contains("[a]", router.Markup);

            await router.InvokeAsync(() => Navigation.NavigateTo("/y/1"));
            Assert.Contains("[b]", router.Markup);
        }

        [Fact]
        public void A_replaced_route_table_does_not_reuse_lazy_components()
        {
            IRenderedComponent<Router> router = Open("/x", Lazy("/x", () => Task.FromResult(typeof(PageA))));
            Assert.Contains("[a]", router.Markup);

            router.Render(parameters => parameters.Add(component => component.Routes, [Lazy("/x", () => Task.FromResult(typeof(PageB)))]));
            Assert.Contains("[b]", router.Markup);
        }

        [Fact]
        public void Lazy_parents_and_children_are_both_loaded()
        {
            IRenderedComponent<Router> router = Open("/p/c", Lazy("/p", () => Task.FromResult(typeof(ParentPage)), Lazy("c", () => Task.FromResult(typeof(PageB)))));
            Assert.Contains("[b]", router.Markup);
        }

        [Fact]
        public async Task Lazy_components_are_loaded_once()
        {
            int loads = 0;
            TaskCompletionSource<Type> completion = new();
            IRenderedComponent<Router> router = Open("/", Route<HomePage>("/"), Lazy("/lazy", () =>
            {
                loads++;
                return completion.Task;
            }));

            // Leaving and returning while the component is still loading must not load it again
            await router.InvokeAsync(() => Navigation.NavigateTo("/lazy"));
            Assert.Contains("Loading...", router.Markup);
            await router.InvokeAsync(() => Navigation.NavigateTo("/"));
            await router.InvokeAsync(() => Navigation.NavigateTo("/lazy"));
            await router.InvokeAsync(() => completion.SetResult(typeof(PageA)));
            router.WaitForAssertion(() => Assert.Contains("[a]", router.Markup));

            await router.InvokeAsync(() => Navigation.NavigateTo("/"));
            await router.InvokeAsync(() => Navigation.NavigateTo("/lazy"));
            Assert.Contains("[a]", router.Markup);
            Assert.Equal(1, loads);
        }

        [Fact]
        public async Task OnNavigateAsync_can_add_assemblies_and_runs_once_per_path()
        {
            List<string> paths = [];
            List<System.Reflection.Assembly> assemblies = [];
            TaskCompletionSource completion = new();

            IRenderedComponent<Router> router = Open("/discovered/new", parameters => parameters
                .Add(component => component.AdditionalAssemblies, assemblies)
                .Add(component => component.OnNavigateAsync, async context =>
                {
                    paths.Add(context.Path);
                    await completion.Task;
                    assemblies.Add(typeof(RouterTests).Assembly);
                }));
            Assert.Contains("Loading...", router.Markup);

            await router.InvokeAsync(completion.SetResult);
            router.WaitForAssertion(() => Assert.Contains("[new]", router.Markup));
            Assert.Equal(["/discovered/new"], paths);
        }

        [Fact]
        public void Data_is_limited_to_declared_parameters()
        {
            RouteConfig route = Route<DataPage>("/d");
            route.Data["Shared"] = "x";
            route.Data["Unknown"] = 1;
            route.Data["Cascading"] = "y";

            Assert.Contains("[id=0 shared=x]", Open("/d", route).Markup);
        }

        [Theory]
        [InlineData(true, "[id=5 shared=]")]
        [InlineData(false, "[id=0 shared=]")]
        public void Url_parameters_are_bound_on_request(bool bind, string expected)
        {
            Assert.Contains(expected, Open("/users/5", parameters => parameters.Add(router => router.BindRouteParameters, bind), Route<DataPage>("/users/:id")).Markup);
            Assert.Contains(expected, Open("/p/5", parameters => parameters.Add(router => router.BindRouteParameters, bind), Route<ParentPage>("/p", Route<DataPage>(":id"))).Markup);
        }

        [Fact]
        public void Url_parameters_are_converted_to_the_type_of_the_property()
        {
            RouteConfig route = Route<TypedPage>("/:text/:long/:guid/:bool/:double/:decimal/:date/:enum/:optional");

            Assert.Contains("[a b|9999999999|3f2504e0-4f89-11d3-9a0c-0305e82c3301|True|1.5|2.5|2026-12-31|Fade|7]", Open(
                "/a%20b/9999999999/3f2504e0-4f89-11d3-9a0c-0305e82c3301/true/1.5/2.5/2026-12-31/fade/7",
                parameters => parameters.Add(router => router.BindRouteParameters, true), route).Markup);
        }

        [Fact]
        public void Url_parameters_that_cannot_be_converted_are_not_bound()
        {
            Assert.Contains("[id=0 shared=]", Open("/users/abc", parameters => parameters.Add(router => router.BindRouteParameters, true), Route<DataPage>("/users/:id")).Markup);
        }

        [Fact]
        public async Task A_page_without_a_transition_does_not_keep_the_previous_one()
        {
            RouteConfig animated = Route<PageA>("/a");
            animated.Transition = RouteTransition.Fade;
            IRenderedComponent<Router> router = Open("/a", animated, Route<PageB>("/b"));
            Assert.Contains("transition-fade", router.Markup);

            await router.InvokeAsync(() => Navigation.NavigateTo("/b"));
            Assert.DoesNotContain("transition-", router.Markup);
        }

        [Fact]
        public void Transitions_can_be_disabled()
        {
            RouteConfig route = Route<ParentPage>("/p", Route<PageA>("a"));
            route.Transition = RouteTransition.Fade;

            Assert.DoesNotContain("transition-", Open("/p/a", parameters => parameters.Add(router => router.EnableTransitions, false), route).Markup);
        }

        [Fact]
        public void Every_transition_has_a_style()
        {
            foreach (string file in new[] { "blazouter.css", "blazouter.min.css" })
            {
                string css = File.ReadAllText(Path.Combine(InteropTests.GetLibraryPath("wwwroot"), file));

                foreach (RouteTransition transition in Enum.GetValues<RouteTransition>().Where(value => value != RouteTransition.None))
                {
                    Assert.Matches($@"\.transition-{transition.ToCssClass()}\s*\{{\s*animation", css);
                }
            }

            Assert.Empty(RouteTransition.None.ToCssClass());
        }

        [Fact]
        public void Custom_loading_content_is_used()
        {
            string markup = Open("/lazy", parameters => parameters.Add(router => router.Loading, "please wait"), Lazy("/lazy", () => new TaskCompletionSource<Type>().Task)).Markup;

            Assert.Contains("please wait", markup);
            Assert.DoesNotContain("Loading...", markup);
        }

        [Fact]
        public async Task Layouts_can_be_overridden_and_disabled()
        {
            RouteConfig withoutLayout = Route<PageB>("/b");
            withoutLayout.Layout = null;
            IRenderedComponent<Router> router = Open("/a", parameters => parameters.Add(component => component.DefaultLayout, typeof(TestLayout)), Route<PageA>("/a"), withoutLayout);
            Assert.Contains("{layout}", router.Markup);

            await router.InvokeAsync(() => Navigation.NavigateTo("/b"));
            Assert.DoesNotContain("{layout}", router.Markup);
        }

        [Fact]
        public async Task The_title_of_the_innermost_route_is_applied()
        {
            RouteConfig child = Route<PageA>("c");
            child.Title = "Child";
            RouteConfig parent = Route<ParentPage>("/p", child, Route<PageA>("untitled"));
            parent.Title = "Parent";
            IRenderedComponent<HeadOutlet> head = RenderHead();

            IRenderedComponent<Router> router = Open("/p/c", parent, Route<TitledPage>("/own"));
            Assert.Equal("Child", head.Find("title").TextContent);

            await router.InvokeAsync(() => Navigation.NavigateTo("/p/untitled"));
            Assert.Equal("Parent", head.Find("title").TextContent);
        }

        [Fact]
        public void The_title_of_the_page_itself_takes_precedence()
        {
            RouteConfig route = Route<TitledPage>("/own");
            route.Title = "Route title";
            IRenderedComponent<HeadOutlet> head = RenderHead();

            Open("/own", route);

            Assert.Equal("Own title", head.Find("title").TextContent);
        }

        [Fact]
        public void Errors_are_logged_but_not_revealed()
        {
            TestLoggerProvider logs = new();
            Services.AddLogging(logging => logging.AddProvider(logs));

            IRenderedComponent<Router> router = Open("/e", Failing("/e"));

            Assert.Contains("Routing Error", router.Markup);
            Assert.DoesNotContain("secret details", router.Markup);
            Assert.Contains(logs.Exceptions, exception => exception.Message == "secret details");
        }

        [Fact]
        public void Error_details_are_shown_on_request()
        {
            Assert.Contains("secret details", Open("/e", parameters => parameters.Add(router => router.ShowErrorDetails, true), Failing("/e")).Markup);
        }

        [Fact]
        public void The_retry_button_navigates_again()
        {
            bool fail = true;
            IRenderedComponent<Router> router = Open("/e", Lazy("/e", () => fail ? throw new InvalidOperationException() : Task.FromResult(typeof(PageA))));

            fail = false;
            router.Find(".blazouter-retry-button").Click();

            Assert.Contains("[a]", router.Markup);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task OnError_does_not_start_the_failed_navigation_again(bool isAsync)
        {
            int loads = 0;
            Navigation.NavigateTo("/e");

            IRenderedComponent<ErrorHandlingApp> app = Render<ErrorHandlingApp>(parameters => parameters.Add(component => component.CreateRoutes, () =>
            {
                // Built inline: every render creates new instances and new closures
                object captured = new();
                return
                [
                    new RouteConfig
                    {
                        Path = "/e",
                        Data = new() { ["Instance"] = captured },
                        ComponentLoader = async () =>
                        {
                            if (++loads > 20)
                            {
                                return captured.GetType();
                            }

                            if (isAsync)
                            {
                                await Task.Yield();
                            }

                            throw new InvalidOperationException();
                        }
                    }
                ];
            }));

            app.WaitForAssertion(() => Assert.Contains("Routing Error", app.Markup));

            // The handler has rendered the parent by now. Rendering it again must not navigate either.
            app.Render();
            Assert.Equal((1, 1), (loads, app.Instance.Errors));
        }

        private sealed class TestNavigationInterception : Microsoft.AspNetCore.Components.Routing.INavigationInterception
        {
            public bool IsEnabled { get; private set; }

            public Task EnableNavigationInterceptionAsync()
            {
                IsEnabled = true;
                return Task.CompletedTask;
            }
        }

        private sealed class TestLoggerProvider : ILoggerProvider, ILogger
        {
            public List<Exception> Exceptions { get; } = [];

            public ILogger CreateLogger(string categoryName) => this;

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (exception != null)
                {
                    Exceptions.Add(exception);
                }
            }

            public void Dispose()
            {
            }
        }
    }
}
