using Blazouter.Enums;
using Blazouter.Utilities;

namespace Blazouter.Tests
{
    public class QueryStringBuilderTests
    {
        private static readonly Guid _guid = new("3f2504e0-4f89-11d3-9a0c-0305e82c3301");
        private static readonly DateTime _date = new(2026, 12, 31, 8, 30, 0, DateTimeKind.Utc);
        private const string AllTypes = "i=1&l=2&m=1.5&d=2.5&b=true&t=2026-12-31T08%3A30%3A00.0000000Z&g=3f2504e0-4f89-11d3-9a0c-0305e82c3301";

        [Fact]
        public void Adds_every_supported_type()
        {
            Assert.Equal(AllTypes + "&e=Fade", new QueryStringBuilder()
                .Add("i", 1).Add("l", 2L).Add("m", 1.5m).Add("d", 2.5).Add("b", true).Add("t", _date).Add("g", _guid).Add("e", RouteTransition.Fade).Build());
            Assert.Equal(AllTypes, new QueryStringBuilder()
                .Add("i", (int?)1).Add("l", (long?)2).Add("m", (decimal?)1.5m).Add("d", (double?)2.5).Add("b", (bool?)true).Add("t", (DateTime?)_date).Add("g", (Guid?)_guid).Build());
        }

        [Fact]
        public void Sets_every_supported_type()
        {
            Assert.Equal(AllTypes + "&e=Fade", new QueryStringBuilder()
                .Set("i", 1).Set("l", 2L).Set("m", 1.5m).Set("d", 2.5).Set("b", true).Set("t", _date).Set("g", _guid).Set("e", RouteTransition.Fade).Build());
            Assert.Equal(AllTypes, new QueryStringBuilder()
                .Set("i", (int?)1).Set("l", (long?)2).Set("m", (decimal?)1.5m).Set("d", (double?)2.5).Set("b", (bool?)true).Set("t", (DateTime?)_date).Set("g", (Guid?)_guid).Build());
        }

        [Fact]
        public void Ignores_missing_values()
        {
            QueryStringBuilder builder = new QueryStringBuilder()
                .Add("", "x").Add("s", (string?)null)
                .Add("i", (int?)null).Add("l", (long?)null).Add("m", (decimal?)null).Add("d", (double?)null)
                .Add("b", (bool?)null).Add("t", (DateTime?)null).Add("g", (Guid?)null)
                .Set("", "x").Set("i", (int?)null).Set("l", (long?)null).Set("m", (decimal?)null).Set("d", (double?)null)
                .Set("b", (bool?)null).Set("t", (DateTime?)null).Set("g", (Guid?)null)
                .AddRange("r", null).SetRange("r", null);

            Assert.Equal("", builder.Build());
            Assert.Equal("", builder.BuildWithPrefix());
        }

        [Fact]
        public void Add_appends_and_set_replaces()
        {
            Assert.Equal("a=1&a=2", new QueryStringBuilder().Add("a", 1).Add("a", 2).Build());
            Assert.Equal("a=3", new QueryStringBuilder().Add("a", 1).Add("a", 2).Set("a", 3).Build());
            Assert.Equal("a=1", new QueryStringBuilder().Add("a", 1).Set("a", (string?)null).Build());
        }

        [Fact]
        public void Handles_ranges()
        {
            Assert.Equal("a=0&a=1&a=2", new QueryStringBuilder().Add("a", 0).AddRange("a", ["1", null!, "2"]).Build());
            Assert.Equal("a=1&a=2", new QueryStringBuilder().Add("a", 0).SetRange("a", ["1", null!, "2"]).Build());
            Assert.Equal("", new QueryStringBuilder().Add("a", 0).SetRange("a", []).Build());
        }

        [Fact]
        public void Handles_conditions()
        {
            Assert.Equal("a=1", new QueryStringBuilder().AddIf(true, "a", "1").AddIf(false, "b", "2").Build());
            Assert.Equal("a=2", new QueryStringBuilder().Add("a", 1).SetIf(true, "a", "2").SetIf(false, "a", "3").Build());
        }

        [Fact]
        public void Removes_parameters()
        {
            QueryStringBuilder builder = new QueryStringBuilder().Add("a", 1).Add("b", 2);

            Assert.Equal("b=2", builder.Remove("a").Remove("missing").Build());
            Assert.Equal("", builder.Clear().Build());
        }

        [Fact]
        public void Encodes_names_and_values()
        {
            Assert.Equal("?a%20b=%26%3D%3F%2B%23%C3%A7", new QueryStringBuilder().Add("a b", "&=?+#ç").BuildWithPrefix());
        }

        [Fact]
        public void Converts_to_a_dictionary_with_the_last_values()
        {
            Assert.Equal(new Dictionary<string, string> { ["a"] = "2", ["b"] = "x" }, new QueryStringBuilder().Add("a", 1).Add("a", 2).Add("b", "x").ToDictionary());
        }
    }
}
