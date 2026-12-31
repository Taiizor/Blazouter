using AngleSharp.Dom;
using Blazouter.Components;
using Blazouter.Tests.Infrastructure;

namespace Blazouter.Tests
{
    public class RouterLinkTests : RouterTestContext
    {
        private IElement RenderLink(string href, string currentPath, bool exact = false)
        {
            RouterState.SetCurrentRoute(null, currentPath);
            return Render<RouterLink>(parameters => parameters.Add(link => link.Href, href).Add(link => link.Exact, exact)).Find("a");
        }

        [Theory]
        [InlineData("/users", "/users", false, true)]
        [InlineData("/users", "/users/", false, true)]
        [InlineData("/users?sort=name", "/users", false, true)]
        [InlineData("/users", "/users/5", false, true)]
        [InlineData("/users", "/users/5", true, false)]
        [InlineData("/user", "/users", false, false)]
        [InlineData("/", "/about", false, false)]
        [InlineData("/", "/", false, true)]
        [InlineData("/kullanıcı", "/kullan%C4%B1c%C4%B1", false, true)]
        [InlineData("https://example.com/users", "/users", false, false)]
        public void Is_active_for_its_path_and_the_paths_below(string href, string currentPath, bool exact, bool expected)
        {
            Assert.Equal(expected, RenderLink(href, currentPath, exact).ClassList.Contains("active"));
        }

        [Fact]
        public void Marks_the_current_page_for_assistive_technology()
        {
            Assert.Equal("page", RenderLink("/users", "/users").GetAttribute("aria-current"));
            Assert.Null(RenderLink("/users", "/users/5").GetAttribute("aria-current"));
        }

        [Fact]
        public void Leaves_clicks_to_the_browser_and_blazor()
        {
            // A click handler that prevents the default action would break Ctrl+click
            IElement link = RenderLink("/users", "/");
            Assert.DoesNotContain(link.Attributes, attribute => attribute.Name.Contains("onclick", StringComparison.Ordinal));
            Assert.Null(link.GetAttribute("target"));
        }

        [Fact]
        public void Can_load_the_page_from_the_server()
        {
            IRenderedComponent<RouterLink> link = Render<RouterLink>(parameters => parameters.Add(component => component.PreventDefault, false));
            Assert.Equal("_top", link.Find("a").GetAttribute("target"));
        }

        [Theory]
        [InlineData("/users", "nav-link current")]
        [InlineData("/other", "nav-link")]
        public void Combines_the_classes(string currentPath, string expected)
        {
            RouterState.SetCurrentRoute(null, currentPath);
            IRenderedComponent<RouterLink> link = Render<RouterLink>(parameters => parameters
                .Add(component => component.Href, "/users")
                .Add(component => component.Class, "nav-link")
                .Add(component => component.ActiveClass, "current")
                .AddChildContent("Users"));

            Assert.Equal(expected, link.Find("a").ClassName);
            Assert.Equal("Users", link.Find("a").TextContent.Trim());
        }

        [Fact]
        public async Task Follows_the_current_route()
        {
            IRenderedComponent<RouterLink> link = Render<RouterLink>(parameters => parameters.Add(component => component.Href, "/users"));
            Assert.DoesNotContain("active", link.Find("a").ClassList);

            await link.InvokeAsync(() => RouterState.SetCurrentRoute(null, "/users"));
            link.WaitForAssertion(() => Assert.Contains("active", link.Find("a").ClassList));
        }

        [Fact]
        public void Additional_attributes_take_precedence()
        {
            IRenderedComponent<RouterLink> link = Render<RouterLink>(parameters => parameters.AddUnmatched("target", "_blank"));
            Assert.Equal("_blank", link.Find("a").GetAttribute("target"));
        }

        [Theory]
        [InlineData("/users", "/app/users")]
        [InlineData("/app/users", "/app/users")]
        [InlineData("/application", "/app/application")]
        [InlineData("users", "users")]
        [InlineData("https://example.com/", "https://example.com/")]
        [InlineData("//example.com/", "//example.com/")]
        public void Stays_below_the_base_path(string href, string expected)
        {
            UseBaseUri("http://localhost/app/");
            Assert.Equal(expected, RenderLink(href, "/").GetAttribute("href"));
        }

        [Fact]
        public void Is_active_below_a_base_path()
        {
            UseBaseUri("http://localhost/app/");
            Assert.Contains("active", RenderLink("/users", "/users/5").ClassList);
        }
    }
}
