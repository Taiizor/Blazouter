using Blazouter.Enums;
using Blazouter.Extensions;
using Blazouter.Models;
using Blazouter.Services;
using Blazouter.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Blazouter.Tests
{
    public class NavigationServiceTests
    {
        private readonly TestNavigationManager _navigation = new();
        private readonly TestJSRuntime _js = new("true");
        private readonly RouterStateService _state;
        private readonly RouterNavigationService _service;

        public NavigationServiceTests()
        {
            IServiceProvider services = CreateServices(withInterop: true);
            _state = services.GetRequiredService<RouterStateService>();
            _service = services.GetRequiredService<RouterNavigationService>();

            _state.SetCurrentRoute(new RouteMatcherService().MatchRoute("/list?page=2&sort=name", [new RouteConfig { Path = "/list" }]), "/list");
        }

        private IServiceProvider CreateServices(bool withInterop)
        {
            IServiceCollection services = new ServiceCollection()
                .AddBlazouter()
                .AddSingleton<IJSRuntime>(_js)
                .AddSingleton<NavigationManager>(_navigation);

            if (withInterop)
            {
                services.AddBlazouterInterop();
            }

            return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }).CreateScope().ServiceProvider;
        }

        [Fact]
        public void Navigates_with_and_without_loading_the_page()
        {
            _service.NavigateTo("/a");
            Assert.False(_navigation.History[^1].Options.ForceLoad);
            Assert.Equal("http://localhost/a", _service.GetCurrentUri());
            Assert.Equal("http://localhost/", _service.GetBaseUri());

            _service.NavigateTo("/b", forceLoad: true);
            Assert.True(_navigation.History[^1].Options.ForceLoad);
        }

        [Fact]
        public void Navigates_with_a_query()
        {
            _service.NavigateTo("/a", new Dictionary<string, string> { ["q"] = "x&y" });
            Assert.Equal("/a?q=x%26y", _navigation.Location);

            _service.NavigateTo("/a", []);
            Assert.Equal("/a", _navigation.Location);

            _service.NavigateToWithQuery("/a", query => query.Add("q", 1));
            Assert.Equal("/a?q=1", _navigation.Location);

            _service.NavigateToWithReplacedQuery("/a", query => query.Add("r", 1));
            Assert.Equal("/a?r=1", _navigation.Location);

            _service.NavigateToWithQuery("/a", query => query);
            Assert.Equal("/a", _navigation.Location);
        }

        [Fact]
        public void Changes_the_current_query()
        {
            _service.NavigateToWithUpdatedQuery(_state, null, query => query.Set("page", 3));
            Assert.Equal("/list?page=3&sort=name", _navigation.Location);

            _service.NavigateToWithUpdatedQuery(_state, "/other", query => query.Remove("page"));
            Assert.Equal("/other?sort=name", _navigation.Location);

            _service.NavigateToWithRemovedQuery(_state, "page", "sort");
            Assert.Equal("/list", _navigation.Location);

            _service.NavigateToWithClearedQuery(_state);
            Assert.Equal("/list", _navigation.Location);
        }

        [Fact]
        public void Navigates_with_a_single_value_of_any_type()
        {
            _service.NavigateToWithSingleQuery("/a", "v", "text");
            Assert.Equal("/a?v=text", _navigation.Location);

            AssertValue(1, "1");
            AssertValue(2L, "2");
            AssertValue(1.5m, "1.5");
            AssertValue(2.5, "2.5");
            AssertValue(true, "true");
            AssertValue(new DateTime(2026, 12, 31), "2026-12-31T00%3A00%3A00.0000000");
            AssertValue(new Guid("3f2504e0-4f89-11d3-9a0c-0305e82c3301"), "3f2504e0-4f89-11d3-9a0c-0305e82c3301");
            AssertValue(RouteTransition.Fade, "Fade");
            AssertValue('x', "x");

            _service.NavigateToWithSingleQuery<object?>("/a", "v", null);
            Assert.Equal("/a", _navigation.Location);
        }

        private void AssertValue<T>(T value, string expected)
        {
            _service.NavigateToWithSingleQuery("/a", "v", value);
            Assert.Equal($"/a?v={expected}", _navigation.Location);
        }

        [Fact]
        public async Task Moves_through_the_browser_history()
        {
            await _service.GoBackAsync();
            await _service.GoForwardAsync();
            Assert.True(await _service.CanGoBackAsync());

            Assert.Equal(["blazouterNavigation.goBack", "blazouterNavigation.goForward", "blazouterNavigation.canGoBack"], _js.Calls.Select(call => call.Identifier));
        }

        [Fact]
        public async Task Explains_that_the_history_needs_interop()
        {
            RouterNavigationService service = CreateServices(withInterop: false).GetRequiredService<RouterNavigationService>();

            foreach (Func<Task> call in new Func<Task>[] { service.GoBackAsync, service.GoForwardAsync, service.CanGoBackAsync })
            {
                Assert.Contains("AddBlazouterInterop()", (await Assert.ThrowsAsync<InvalidOperationException>(call)).Message);
            }
        }

        [Fact]
        public void The_obsolete_method_stays_on_the_current_path()
        {
#pragma warning disable CS0618
            _service.GoBack();
#pragma warning restore CS0618
            Assert.Equal("/list", _navigation.Location);
        }
    }
}
