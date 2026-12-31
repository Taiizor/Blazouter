using Blazouter.Components;
using Blazouter.Enums;
using Blazouter.Models;
using Blazouter.Tests.Infrastructure;

namespace Blazouter.Tests
{
    public class RouterOutletTests : RouterTestContext
    {
        private static RouteConfig NestedRoutes()
        {
            return Route<ParentPage>("/p", Route<MiddlePage>("m", Route<PageA>("a"), Route<PageB>("b")));
        }

        [Fact]
        public void Every_outlet_renders_the_next_level()
        {
            string markup = Open("/p/m/a", NestedRoutes()).Markup;

            Assert.Contains("&lt;parent:&gt;", markup);
            Assert.Contains("&lt;middle:&gt;", markup);
            Assert.Contains("[a]", markup);
        }

        [Fact]
        public void The_innermost_outlet_renders_its_default_content()
        {
            string markup = Open("/p/m", NestedRoutes()).Markup;

            Assert.Equal(1, markup.Split("&lt;middle:&gt;").Length - 1);
            Assert.Contains("[middle default]", markup);
        }

        [Fact]
        public async Task Outer_components_survive_a_change_of_the_innermost_route()
        {
            IRenderedComponent<Router> router = Open("/p/m/a", NestedRoutes());
            int instances = MiddlePage.Instances;

            await router.InvokeAsync(() => Navigation.NavigateTo("/p/m/b"));

            Assert.Contains("[b]", router.Markup);
            Assert.DoesNotContain("[a]", router.Markup);
            Assert.Equal(instances, MiddlePage.Instances);
        }

        [Fact]
        public void Unknown_route_data_is_ignored()
        {
            RouteConfig child = Route<PageA>("c");
            child.Data["Unknown"] = 1;
            Assert.Contains("[a]", Open("/p/c", Route<ParentPage>("/p", child)).Markup);
        }

        [Fact]
        public async Task A_child_without_a_transition_does_not_keep_the_previous_one()
        {
            RouteConfig animated = Route<PageA>("a");
            animated.Transition = RouteTransition.Fade;
            IRenderedComponent<Router> router = Open("/p/a", Route<ParentPage>("/p", animated, Route<PageB>("b")));
            Assert.Contains("transition-fade", router.Markup);

            await router.InvokeAsync(() => Navigation.NavigateTo("/p/b"));
            Assert.DoesNotContain("transition-", router.Markup);
        }

        [Fact]
        public void An_outlet_outside_of_the_router_follows_the_router_state()
        {
            IRenderedComponent<RouterOutlet> outlet = Render<RouterOutlet>();
            Open("/p/c", Route<ParentPage>("/p", Route<PageA>("c")));
            outlet.WaitForAssertion(() => Assert.Contains("[a]", outlet.Markup));
        }
    }
}
