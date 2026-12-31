using Blazouter.Attributes;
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

    public class RouteAttributeDiscoveryTests
    {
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
