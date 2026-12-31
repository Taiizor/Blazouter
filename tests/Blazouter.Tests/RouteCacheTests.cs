using Blazouter.Extensions;
using Blazouter.Interfaces;
using Blazouter.Models;
using Blazouter.Services;
using Blazouter.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Blazouter.Tests
{
    public class RouteCacheTests
    {
        private static RouteMatch NewMatch() => new() { Route = new RouteConfig() };

        [Fact]
        public void Evicts_the_least_recently_used_match()
        {
            RouteCacheService cache = new(new CacheOptions { MaxRouteMatchCacheSize = 2 });
            cache.CacheRouteMatch("/a", NewMatch());
            cache.CacheRouteMatch("/b", NewMatch());
            Assert.NotNull(cache.GetCachedRouteMatch("/a"));

            cache.CacheRouteMatch("/c", NewMatch());

            Assert.NotNull(cache.GetCachedRouteMatch("/a"));
            Assert.Null(cache.GetCachedRouteMatch("/b"));
            Assert.NotNull(cache.GetCachedRouteMatch("/c"));
        }

        [Fact]
        public void Replacing_a_match_does_not_evict_another_one()
        {
            RouteCacheService cache = new(new CacheOptions { MaxRouteMatchCacheSize = 2 });
            RouteMatch replacement = NewMatch();
            cache.CacheRouteMatch("/a", NewMatch());
            cache.CacheRouteMatch("/b", NewMatch());
            cache.CacheRouteMatch("/b", replacement);

            Assert.NotNull(cache.GetCachedRouteMatch("/a"));
            Assert.Same(replacement, cache.GetCachedRouteMatch("/b"));
        }

        [Fact]
        public void A_size_of_zero_disables_the_caches()
        {
            RouteCacheService cache = new(new CacheOptions { MaxRouteMatchCacheSize = 0, MaxComponentTypeCacheSize = 0 });
            cache.CacheRouteMatch("/a", NewMatch());
            cache.CacheComponentType("/a", typeof(PageA));

            Assert.Null(cache.GetCachedRouteMatch("/a"));
            Assert.Null(cache.GetCachedComponentType("/a"));
        }

        [Fact]
        public void Evicts_the_oldest_component_type_and_replaces_existing_ones()
        {
            RouteCacheService cache = new(new CacheOptions { MaxComponentTypeCacheSize = 2 });
            cache.CacheComponentType("/a", typeof(PageA));
            cache.CacheComponentType("/b", typeof(PageA));
            cache.CacheComponentType("/b", typeof(PageB));
            cache.CacheComponentType("/c", typeof(PageA));

            Assert.Null(cache.GetCachedComponentType("/a"));
            Assert.Equal(typeof(PageB), cache.GetCachedComponentType("/b"));
            Assert.Equal(typeof(PageA), cache.GetCachedComponentType("/c"));
        }

        [Fact]
        public void Counts_hits_and_misses_until_cleared()
        {
            RouteCacheService cache = new(new CacheOptions { EnableStatistics = true });
            cache.GetCachedRouteMatch("/a");
            cache.CacheRouteMatch("/a", NewMatch());
            cache.GetCachedRouteMatch("/a");

            CacheStatistics statistics = cache.GetStatistics();
            Assert.Equal((2, 1, 1, 1), (statistics.TotalRequests, statistics.CacheHits, statistics.CacheMisses, statistics.RouteMatchCacheSize));

            cache.Clear();
            statistics = cache.GetStatistics();
            Assert.Equal((0, 0, 0, 0), (statistics.TotalRequests, statistics.CacheHits, statistics.CacheMisses, statistics.RouteMatchCacheSize));
        }

        [Fact]
        public async Task Entries_expire()
        {
            RouteCacheService cache = new(new CacheOptions { RouteMatchCacheTTLSeconds = 1 });
            cache.CacheRouteMatch("/a", NewMatch());
            Assert.NotNull(cache.GetCachedRouteMatch("/a"));

            await Task.Delay(1100, TestContext.Current.CancellationToken);

            Assert.Null(cache.GetCachedRouteMatch("/a"));
            Assert.Equal(0, cache.GetStatistics().RouteMatchCacheSize);
        }

        [Fact]
        public void Each_cache_can_be_disabled()
        {
            RouteCacheService cache = new(new CacheOptions { EnableRouteMatchCache = false, EnableComponentTypeCache = false });
            cache.CacheRouteMatch("/a", NewMatch());
            cache.CacheComponentType("/a", typeof(PageA));

            Assert.Null(cache.GetCachedRouteMatch("/a"));
            Assert.Null(cache.GetCachedComponentType("/a"));
        }

        [Fact]
        public void Matches_can_be_invalidated()
        {
            RouteCacheService cache = new(new CacheOptions());
            cache.CacheRouteMatch("/a", NewMatch());
            cache.CacheRouteMatch("/b", NewMatch());

            cache.InvalidateRouteMatch("/a");
            cache.InvalidateRouteMatch("/missing");

            Assert.Null(cache.GetCachedRouteMatch("/a"));
            Assert.NotNull(cache.GetCachedRouteMatch("/b"));
        }

        [Fact]
        public void Formats_statistics()
        {
            RouteCacheService cache = new(new CacheOptions { EnableStatistics = true });
            Assert.Equal(0, cache.GetStatistics().HitRate);

            cache.GetCachedRouteMatch("/a");
            cache.CacheRouteMatch("/a", NewMatch());
            cache.GetCachedRouteMatch("/a");
            cache.CacheComponentType("/a", typeof(PageA));

            Assert.Equal(50, cache.GetStatistics().HitRate);
            string text = cache.GetFormattedStatistics();
            Assert.Contains("Total Requests: 2", text);
            Assert.Contains("Component Cache Size: 1", text);
        }

        [Fact]
        public void Options_reach_the_cache()
        {
            using ServiceProvider services = new ServiceCollection().AddBlazouter(options => options.MaxRouteMatchCacheSize = 0).BuildServiceProvider();
            using IServiceScope scope = services.CreateScope();
            scope.ServiceProvider.GetRequiredService<IRouteMatcherService>().MatchRoute("/x", [new() { Path = "/x" }]);

            Assert.Equal(0, scope.ServiceProvider.GetRequiredService<IRouteCacheService>().GetStatistics().RouteMatchCacheSize);
        }

        [Fact]
        public void Returns_cached_matches_for_the_same_routes_only()
        {
            CachedRouteMatcherService matcher = new(new RouteCacheService(new CacheOptions()));
            List<RouteConfig> routes = [new() { Path = "/x", Component = typeof(PageA) }];

            RouteMatch? first = matcher.MatchRoute("/x", routes);
            Assert.Same(first, matcher.MatchRoute("/x", routes));

            // Another route table
            Assert.Equal(typeof(PageB), matcher.MatchRoute("/x", [new() { Path = "/x", Component = typeof(PageB) }])!.ComponentType);

            // The same list with other content
            routes.Insert(0, new RouteConfig { Path = "/:page", Component = typeof(HomePage) });
            Assert.Equal(typeof(HomePage), matcher.MatchRoute("/x", routes)!.ComponentType);
        }

        [Fact]
        public void Does_not_cache_when_any_level_forbids_it()
        {
            RouteCacheService cache = new(new CacheOptions());
            CachedRouteMatcherService matcher = new(cache);

            matcher.MatchRoute("/a/b", [new() { Path = "/a", Children = [new() { Path = "b", EnableCache = false }] }]);

            Assert.Equal(0, cache.GetStatistics().RouteMatchCacheSize);
        }
    }
}
