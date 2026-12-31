using Blazouter.Extensions;
using Blazouter.Interfaces;
using Blazouter.Interops;
using Blazouter.Models;
using Blazouter.Services;
using Blazouter.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using System.Text.Json;

namespace Blazouter.Tests
{
    public class ServiceTests
    {
        private static readonly List<RouteConfig> _routes = [new() { Path = "/search/:id", Component = typeof(PageA) }];

        private static ServiceProvider CreateServices(TestNavigationManager? navigation = null)
        {
            return new ServiceCollection()
                .AddBlazouter()
                .AddSingleton<NavigationManager>(navigation ?? new TestNavigationManager())
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        }

        [Theory]
        [InlineData(typeof(RouterStateService))]
        [InlineData(typeof(IRouteCacheService))]
        [InlineData(typeof(IRouteMatcherService))]
        [InlineData(typeof(RouterNavigationService))]
        public void Users_do_not_share_services(Type serviceType)
        {
            using ServiceProvider services = CreateServices();
            using IServiceScope firstUser = services.CreateScope();
            using IServiceScope secondUser = services.CreateScope();

            Assert.NotSame(firstUser.ServiceProvider.GetRequiredService(serviceType), secondUser.ServiceProvider.GetRequiredService(serviceType));
        }

        [Fact]
        public void Users_do_not_see_each_others_route()
        {
            using ServiceProvider services = CreateServices();
            using IServiceScope firstUser = services.CreateScope();
            using IServiceScope secondUser = services.CreateScope();
            RouteMatch? match = new RouteMatcherService().MatchRoute("/search/42", _routes);

            firstUser.ServiceProvider.GetRequiredService<RouterStateService>().SetCurrentRoute(match, "/search/42");

            Assert.Null(secondUser.ServiceProvider.GetRequiredService<RouterStateService>().GetParam("id"));
        }

        [Fact]
        public void Query_updates_keep_repeated_parameters()
        {
            TestNavigationManager navigation = new();
            using ServiceProvider services = CreateServices(navigation);
            using IServiceScope scope = services.CreateScope();
            RouterStateService state = scope.ServiceProvider.GetRequiredService<RouterStateService>();
            RouterNavigationService navigationService = scope.ServiceProvider.GetRequiredService<RouterNavigationService>();
            state.SetCurrentRoute(new RouteMatcherService().MatchRoute("/search/1?tag=a&tag=b&page=1", _routes), "/search/1");

            Assert.Equal(["a", "b"], state.GetQueryArray("tag"));
            Assert.Empty(state.GetQueryArray("missing"));

            navigationService.NavigateToWithUpdatedQuery(state, null, query => query.Set("page", 2));
            Assert.Equal("/search/1?tag=a&tag=b&page=2", navigation.Location);

            navigationService.NavigateToWithRemovedQuery(state, "page");
            Assert.Equal("/search/1?tag=a&tag=b", navigation.Location);
        }

        [Fact]
        public void Navigation_stays_below_the_base_path()
        {
            TestNavigationManager navigation = new("http://localhost/app/");
            using ServiceProvider services = CreateServices(navigation);
            using IServiceScope scope = services.CreateScope();

            scope.ServiceProvider.GetRequiredService<RouterNavigationService>().NavigateTo("/users", new Dictionary<string, string> { ["q"] = "a b" });

            Assert.Equal("/app/users?q=a%20b", navigation.Location);
        }

        [Fact]
        public async Task Interop_reads_objects_from_javascript()
        {
            TestJSRuntime js = new("""{ "x": 1.6, "y": 200, "width": 1280, "height": 720 }""");

            Assert.Equal(new DocumentInterop.ScrollPosition(2, 200), await new DocumentInterop(js).GetScrollPositionAsync());
            Assert.Equal(new ViewportInterop.Size(1280, 720), await new ViewportInterop(js).GetViewportSizeAsync());
            Assert.Equal(new ViewportInterop.Size(1280, 720), await new ViewportInterop(js).GetScreenSizeAsync());
        }

        [Theory]
        [InlineData("""{ "page": 2 }""", 2)]
        [InlineData("null", null)]
        public async Task Interop_reads_the_history_state(string json, int? expected)
        {
            object? state = await new NavigationInterop(new TestJSRuntime(json)).GetStateAsync();
            Assert.Equal(expected, state is JsonElement element ? element.GetProperty("page").GetInt32() : null);
        }

        /// <summary>
        /// Deserializes a fixed result in the same way as Blazor.
        /// </summary>
        private sealed class TestJSRuntime(string json) : IJSRuntime
        {
            private static readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web);

            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            {
                return ValueTask.FromResult(JsonSerializer.Deserialize<TValue>(json, _options)!);
            }

            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            {
                return InvokeAsync<TValue>(identifier, args);
            }
        }
    }
}
