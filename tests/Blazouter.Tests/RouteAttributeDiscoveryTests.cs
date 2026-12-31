using Blazouter.Attributes;
using Blazouter.Enums;
using Blazouter.Extensions;
using Blazouter.Models;
using Blazouter.Services;
using Blazouter.Tests.Infrastructure;

namespace Blazouter.Tests
{
    // The names put the general routes first in the alphabet as well as in the file
    [Route("/*")]
    public class DiscoveredCatchAll() : TextPage("[catch-all]");

    [Route("/discovered/:id")]
    [RouteData("Section", "base")]
    [RouteData("Kept", 1)]
    public class DiscoveredDetail() : TextPage("[detail]");

    [Route("/discovered/:id:int")]
    public class DiscoveredNumber() : TextPage("[number]");

    [Route("/discovered/new")]
    [RouteData("Section", "derived")]
    public class DiscoveredNew : DiscoveredDetail
    {
        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.AddContent(0, "[new]");
        }
    }

    [Route("/complete")]
    [RouteCache(false)]
    [RouteExact]
    [RouteTitle("Title")]
    [RouteRedirect("/target")]
    [RouteLayout(typeof(TestLayout))]
    [RouteTransition(RouteTransition.Fade)]
    [RouteGuard(typeof(TestGuard))]
    [RouteGuard(typeof(SecondTestGuard))]
    [RouteMiddleware(typeof(TestMiddleware))]
    [RouteMiddleware(typeof(SecondTestMiddleware))]
    public abstract class CompleteComponent() : TextPage("");

    [Route("/plain")]
    public abstract class PlainComponent() : TextPage("");

    public class RouteAttributeDiscoveryTests
    {
        [Fact]
        public void All_attributes_are_applied()
        {
            RouteConfig route = RouteAttributeDiscoveryService.FromType(typeof(CompleteComponent))!;

            Assert.Equal(typeof(CompleteComponent), route.Component);
            Assert.Equal("/complete", route.Path);
            Assert.Equal("Title", route.Title);
            Assert.Equal("/target", route.RedirectTo);
            Assert.Equal(typeof(TestLayout), route.Layout);
            Assert.Equal(RouteTransition.Fade, route.Transition);
            Assert.True(route.Exact);
            Assert.False(route.EnableCache);
            Assert.Equal([typeof(TestGuard), typeof(SecondTestGuard)], route.Guards.OrderByDescending(type => type.Name));
            Assert.Equal([typeof(TestMiddleware), typeof(SecondTestMiddleware)], route.Middleware.OrderByDescending(type => type.Name));
        }

        [Fact]
        public void Missing_attributes_leave_the_defaults()
        {
            RouteConfig route = RouteAttributeDiscoveryService.FromType(typeof(PlainComponent))!;

            Assert.Null(route.Title);
            Assert.Null(route.RedirectTo);
            Assert.Null(route.EnableCache);
            Assert.False(route.Exact);
            Assert.False(route.HasExplicitLayout);
            Assert.Equal(RouteTransition.None, route.Transition);
            Assert.Empty(route.Data);
            Assert.Empty(route.Guards);
            Assert.Empty(route.Middleware);
        }

        [Fact]
        public void Components_without_a_route_are_ignored()
        {
            Assert.Null(RouteAttributeDiscoveryService.FromType(typeof(PageA)));
            Assert.Throws<ArgumentNullException>(() => RouteAttributeDiscoveryService.FromType(null!));
        }

        [Fact]
        public void Attribute_routes_can_be_combined_with_others()
        {
            List<RouteConfig> routes = [new() { Path = "/first" }];

            Assert.Same(routes, routes.AddAttributeRoutes(typeof(RouteAttributeDiscoveryTests).Assembly));
            Assert.Equal("/first", routes[0].Path);
            Assert.Equal(RouteConfigExtensions.FromAttributes(typeof(RouteAttributeDiscoveryTests).Assembly).Count + 1, routes.Count);
        }

        [Fact]
        public void Specific_routes_come_first()
        {
            List<RouteConfig> routes = RouteAttributeDiscoveryService.DiscoverRoutes(typeof(RouteAttributeDiscoveryTests).Assembly);
            Assert.Equal(["/discovered/new", "/discovered/:id:int", "/discovered/:id", "/*"], routes.Select(route => route.Path));
        }

        [Fact]
        public void Derived_components_override_inherited_data()
        {
            RouteConfig route = RouteAttributeDiscoveryService.FromType(typeof(DiscoveredNew))!;
            Assert.Equal("derived", route.Data["Section"]);
            Assert.Equal(1, route.Data["Kept"]);
        }
    }
}
