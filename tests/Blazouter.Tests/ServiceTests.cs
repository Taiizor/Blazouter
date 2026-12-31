using Blazouter.Extensions;
using Blazouter.Interfaces;
using Blazouter.Models;
using Blazouter.Services;
using Blazouter.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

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
    }
}
