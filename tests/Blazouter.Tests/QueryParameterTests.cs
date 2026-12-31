using Blazouter.Enums;
using Blazouter.Extensions;
using Blazouter.Models;
using Blazouter.Services;
using Blazouter.Tests.Infrastructure;
using Blazouter.Utilities;
using System.Globalization;

namespace Blazouter.Tests
{
    public class QueryParameterTests
    {
        private static RouterStateService Query(string query)
        {
            RouterStateService state = new();
            state.SetCurrentRoute(new RouteMatcherService().MatchRoute($"/page?{query}", [new RouteConfig { Path = "/page", Component = typeof(PageA) }]), "/page");
            return state;
        }

        [Theory]
        [InlineData("v=42", 42)]
        [InlineData("v=-1", -1)]
        [InlineData("v=abc", null)]
        [InlineData("v=1.5", null)]
        [InlineData("v=9999999999", null)]
        [InlineData("v=", null)]
        [InlineData("other=1", null)]
        public void Reads_integers(string query, int? expected)
        {
            Assert.Equal(expected, Query(query).GetQueryIntOrNull("v"));
            Assert.Equal(expected ?? 7, Query(query).GetQueryInt("v", 7));
        }

        [Theory]
        [InlineData("v=9999999999", 9999999999L)]
        [InlineData("v=abc", null)]
        [InlineData("", null)]
        public void Reads_long_integers(string query, long? expected)
        {
            Assert.Equal(expected, Query(query).GetQueryLongOrNull("v"));
            Assert.Equal(expected ?? 7, Query(query).GetQueryLong("v", 7));
        }

        [Theory]
        [InlineData("v=1.5", 1.5)]
        [InlineData("v=-0.25", -0.25)]
        [InlineData("v=abc", null)]
        [InlineData("", null)]
        public void Reads_decimal_numbers(string query, double? expected)
        {
            Assert.Equal(expected, Query(query).GetQueryDoubleOrNull("v"));
            Assert.Equal(expected ?? 7, Query(query).GetQueryDouble("v", 7));
            Assert.Equal((decimal?)expected, Query(query).GetQueryDecimalOrNull("v"));
            Assert.Equal((decimal?)expected ?? 7, Query(query).GetQueryDecimal("v", 7));
        }

        [Theory]
        [InlineData("v=true", true)]
        [InlineData("v=TRUE", true)]
        [InlineData("v=1", true)]
        [InlineData("v=yes", true)]
        [InlineData("v=on", true)]
        [InlineData("v=false", false)]
        [InlineData("v=0", false)]
        [InlineData("v=no", false)]
        [InlineData("v=off", false)]
        [InlineData("v=maybe", null)]
        [InlineData("v", null)]
        [InlineData("", null)]
        public void Reads_booleans(string query, bool? expected)
        {
            Assert.Equal(expected, Query(query).GetQueryBoolOrNull("v"));
            Assert.Equal(expected ?? true, Query(query).GetQueryBool("v", true));
            Assert.Equal(expected ?? false, Query(query).GetQueryBool("v"));
        }

        [Fact]
        public void Reads_dates()
        {
            DateTime expected = new(2026, 12, 31, 8, 30, 0);
            DateTime fallback = new(2000, 1, 1);

            Assert.Equal(expected, Query("v=2026-12-31T08:30:00").GetQueryDateTime("v", fallback));
            Assert.Equal(expected, Query("v=2026-12-31T08:30:00").GetQueryDateTimeOrNull("v"));
            Assert.Equal(fallback, Query("v=later").GetQueryDateTime("v", fallback));
            Assert.Null(Query("v=later").GetQueryDateTimeOrNull("v"));
        }

        [Fact]
        public void Reads_guids()
        {
            Guid expected = new("3f2504e0-4f89-11d3-9a0c-0305e82c3301");

            Assert.Equal(expected, Query($"v={expected}").GetQueryGuid("v", Guid.Empty));
            Assert.Equal(expected, Query($"v={expected}").GetQueryGuidOrNull("v"));
            Assert.Equal(Guid.Empty, Query("v=abc").GetQueryGuid("v", Guid.Empty));
            Assert.Null(Query("v=abc").GetQueryGuidOrNull("v"));
        }

        [Fact]
        public void Reads_enums()
        {
            Assert.Equal(RouteTransition.Fade, Query("v=fade").GetQueryEnum("v", RouteTransition.None));
            Assert.Equal(RouteTransition.Fade, Query("v=fade").GetQueryEnumOrNull<RouteTransition>("v"));
            Assert.Equal(RouteTransition.None, Query("v=fade").GetQueryEnum("v", RouteTransition.None, ignoreCase: false));
            Assert.Equal(RouteTransition.None, Query("v=unknown").GetQueryEnum("v", RouteTransition.None));
            Assert.Null(Query("v=unknown").GetQueryEnumOrNull<RouteTransition>("v"));
        }

        [Fact]
        public void Reads_values_without_a_route()
        {
            RouterStateService state = new();

            Assert.Null(state.GetParam("v"));
            Assert.Null(state.GetQuery("v"));
            Assert.Empty(state.GetQueryArray("v"));
            Assert.Empty(state.GetAllQueryParams());
            Assert.False(state.HasQuery("v"));
        }

        [Fact]
        public void Lists_all_parameters()
        {
            RouterStateService state = Query("a=1&b=2&flag");

            Assert.Equal(new Dictionary<string, string> { ["a"] = "1", ["b"] = "2", ["flag"] = "" }, state.GetAllQueryParams());
            Assert.True(state.HasQuery("flag"));
            Assert.False(state.HasQuery("c"));
        }

        [Fact]
        public void Parameters_of_child_routes_are_found()
        {
            RouterStateService state = new();
            RouteConfig route = new() { Path = "/a/:first", Children = [new() { Path = ":second" }] };
            state.SetCurrentRoute(new RouteMatcherService().MatchRoute("/a/1/2", [route]), "/a/1/2");

            Assert.Equal(("1", "2"), (state.GetParam("first"), state.GetParam("second")));
            Assert.Null(state.GetParam("third"));
        }

        [Theory]
        [InlineData("tr-TR")]
        [InlineData("en-US")]
        [InlineData("ar-SA")]
        public void Written_values_can_be_read_in_every_culture(string culture)
        {
            CultureInfo previous = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo(culture);

            try
            {
                DateTime date = new(2026, 12, 31, 8, 30, 15, DateTimeKind.Utc);
                RouterStateService state = Query(new QueryStringBuilder()
                    .Add("int", -1234567)
                    .Add("double", 1234.5)
                    .Add("decimal", 0.25m)
                    .Add("bool", true)
                    .Add("date", date)
                    .Add("enum", RouteTransition.Slide)
                    .Add("text", "ığüşöç İI + & = ?")
                    .Build());

                Assert.Equal(-1234567, state.GetQueryInt("int"));
                Assert.Equal(1234.5, state.GetQueryDouble("double"));
                Assert.Equal(0.25m, state.GetQueryDecimal("decimal"));
                Assert.True(state.GetQueryBool("bool"));
                Assert.Equal(date, state.GetQueryDateTime("date", default).ToUniversalTime());
                Assert.Equal(RouteTransition.Slide, state.GetQueryEnum("enum", RouteTransition.None));
                Assert.Equal("ığüşöç İI + & = ?", state.GetQuery("text"));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }
    }
}
