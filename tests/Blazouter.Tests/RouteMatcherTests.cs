using Blazouter.Models;
using Blazouter.Services;
using Blazouter.Tests.Infrastructure;

namespace Blazouter.Tests
{
    public class RouteMatcherTests
    {
        private static RouteConfig Route(string path, params RouteConfig[] children)
        {
            return new RouteConfig { Path = path, Component = typeof(PageA), Children = [.. children] };
        }

        private static RouteMatch? Match(string url, params RouteConfig[] routes)
        {
            return new RouteMatcherService().MatchRoute(url, [.. routes]);
        }

        private static string? Paths(RouteMatch? match)
        {
            return match == null ? null : string.Join(" > ", match.Chain().Select(level => level.Route.Path));
        }

        [Theory]
        [InlineData("/", "/", true)]
        [InlineData("/about", "/about", true)]
        [InlineData("/about", "/about/", true)]
        [InlineData("about", "/about", true)]
        [InlineData("/about", "/about/team", false)]
        [InlineData("/about", "/other", false)]
        [InlineData("/about", "/About", false)]
        [InlineData("/a/*/c", "/a/b/c", true)]
        [InlineData("/a/*/c", "/a/b/d", false)]
        [InlineData("/*", "/foo", true)]
        [InlineData("/*", "/foo/bar", true)]
        [InlineData("/*", "/", false)]
        [InlineData("/docs/*", "/docs/a", true)]
        [InlineData("/docs/*", "/docs/a/b", true)]
        [InlineData("/docs/*", "/docs", false)]
        [InlineData("/docs/*", "/other/a", false)]
        public void Matches_paths(string route, string url, bool expected)
        {
            Assert.Equal(expected, Match(url, Route(route)) != null);
        }

        [Theory]
        [InlineData("/kullanıcı", "/kullan%C4%B1c%C4%B1")]
        [InlineData("/kullan%C4%B1c%C4%B1", "/kullan%C4%B1c%C4%B1")]
        [InlineData("/my page", "/my%20page")]
        public void Matches_encoded_static_segments(string route, string url)
        {
            Assert.NotNull(Match(url, Route(route)));
        }

        [Fact]
        public void Decodes_parameters()
        {
            Assert.Equal("a b/ç", Match("/users/a%20b%2F%C3%A7", Route("/users/:name"))!.Params["name"]);
        }

        [Fact]
        public void Exposes_the_rest_of_a_catch_all_route()
        {
            Assert.Equal("a/b c", Match("/docs/a/b%20c", Route("/docs/*"))!.Params["*"]);
        }

        [Fact]
        public void Tries_catch_all_routes_last_and_the_most_specific_first()
        {
            RouteConfig[] routes = [Route("/*"), Route("/docs/*"), Route("/docs/:page")];

            Assert.Equal("/docs/:page", Paths(Match("/docs/intro", routes)));
            Assert.Equal("/docs/*", Paths(Match("/docs/intro/more", routes)));
            Assert.Equal("/*", Paths(Match("/unknown", routes)));
        }

        [Fact]
        public void Uses_the_first_matching_route()
        {
            Assert.Equal("/users/:id", Paths(Match("/users/new", Route("/users/:id"), Route("/users/new"))));
            Assert.Equal("/users/new", Paths(Match("/users/new", Route("/users/new"), Route("/users/:id"))));
        }

        [Theory]
        [InlineData("int", "42", true)]
        [InlineData("int", "abc", false)]
        [InlineData("INT", "42", true)]
        [InlineData("long", "9999999999", true)]
        [InlineData("int", "9999999999", false)]
        [InlineData("guid", "3f2504e0-4f89-11d3-9a0c-0305e82c3301", true)]
        [InlineData("guid", "42", false)]
        [InlineData("bool", "true", true)]
        [InlineData("double", "1.5", true)]
        [InlineData("decimal", "1.5", true)]
        [InlineData("datetime", "2026-12-31", true)]
        [InlineData("datetime", "later", false)]
        public void Checks_parameter_constraints(string constraint, string value, bool expected)
        {
            RouteMatch? match = Match($"/items/{value}", Route($"/items/:id:{constraint}"));

            Assert.Equal(expected, match != null);
            Assert.Equal(expected ? value : null, match?.Params["id"]);
        }

        [Fact]
        public void Rejects_unknown_constraints()
        {
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Match("/items/1", Route("/items/:id:number")));
            Assert.Contains("'number'", exception.Message);
        }

        [Fact]
        public void Matches_nested_routes_of_any_depth()
        {
            RouteConfig route = Route("/a", Route("b", Route(":c", Route("d"))));

            RouteMatch? match = Match("/a/b/1/d", route);

            Assert.Equal("/a > b > :c > d", Paths(match));
            Assert.Equal("1", match!.Child!.Child!.Child!.Params["c"]);
        }

        [Fact]
        public void Prefers_the_index_route_over_the_parent_alone()
        {
            RouteConfig route = Route("/users", Route(""), Route(":id"));

            Assert.Equal("/users > ", Paths(Match("/users", route)));
            Assert.Equal("/users > :id", Paths(Match("/users/5", route)));
            Assert.Equal("/users", Paths(Match("/users", Route("/users", Route(":id")))));
            Assert.Null(Match("/users/5/unknown", route));
        }

        [Fact]
        public void Continues_with_other_routes_when_no_child_matches()
        {
            Assert.Equal("/a/c", Paths(Match("/a/c", Route("/a", Route("b")), Route("/a/c"))));
        }

        [Fact]
        public void Exact_routes_ignore_deeper_paths()
        {
            RouteConfig route = Route("/a", Route("b"));
            route.Exact = true;

            Assert.Equal("/a", Paths(Match("/a", route)));
            Assert.Null(Match("/a/b", route));
        }

        [Theory]
        [InlineData("token=ab==", "token", "ab==")]
        [InlineData("q=a+b", "q", "a b")]
        [InlineData("q=a%2Bb", "q", "a+b")]
        [InlineData("flag", "flag", "")]
        [InlineData("url=/x?y=1", "url", "/x?y=1")]
        [InlineData("tag=a&tag=b", "tag", "b")]
        [InlineData("", "missing", null)]
        [InlineData("=x&&a=1", "a", "1")]
        [InlineData("=x", "", null)]
        public void Parses_query_values(string query, string key, string? expected)
        {
            Assert.Equal(expected, Match($"/s?{query}", Route("/s"))!.Query.GetValueOrDefault(key));
        }

        [Fact]
        public void Keeps_all_values_of_a_repeated_query_parameter()
        {
            Assert.Equal(["a", "b"], Match("/s?tag=a&x=1&tag=b", Route("/s"))!.QueryValues["tag"]);
        }
    }
}
