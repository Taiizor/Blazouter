using Blazouter.Interfaces;
using Blazouter.Models;

namespace Blazouter.Services
{
    /// <summary>
    /// Provides cached route matching logic that wraps RouteMatcherService with caching layer.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CachedRouteMatcherService decorates the standard RouteMatcherService with a caching layer
    /// to improve performance for repeated route lookups. It delegates to the underlying matcher
    /// on cache misses and stores results for subsequent requests.
    /// </para>
    /// <para>
    /// This implementation is thread-safe and registered as a scoped service, because every user has their own
    /// route table. Cache behavior is controlled by CacheOptions configured during service registration.
    /// </para>
    /// </remarks>
    public class CachedRouteMatcherService : IRouteMatcherService
    {
        private readonly RouteMatcherService _innerMatcher;
        private readonly IRouteCacheService _cacheService;
        private RouteConfig[]? _sourceRoutes;

        /// <summary>
        /// Initializes a new instance of the <see cref="CachedRouteMatcherService"/> class.
        /// </summary>
        /// <param name="cacheService">The cache service for storing and retrieving route matches.</param>
        public CachedRouteMatcherService(IRouteCacheService cacheService)
        {
            _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
            _innerMatcher = new RouteMatcherService();
        }

        /// <summary>
        /// Matches a URL path against a collection of route configurations with caching.
        /// </summary>
        /// <param name="path">
        /// The URL path to match, optionally including a query string (e.g., "/users/123?tab=profile").
        /// </param>
        /// <param name="routes">
        /// The collection of route configurations representing the application's route tree.
        /// </param>
        /// <returns>
        /// A <see cref="RouteMatch"/> object containing the matched route configuration, extracted parameters,
        /// and query string values, or null if no route matches the path.
        /// </returns>
        /// <remarks>
        /// <para>
        /// This method first checks the cache for a previously matched route. On a cache hit,
        /// it returns the cached result immediately. On a cache miss, it delegates to the
        /// underlying RouteMatcherService and caches the result if successful.
        /// </para>
        /// <para>
        /// Note: Only successful route matches are cached. Failed matches (null results) are
        /// not cached to allow for dynamic route additions or configuration changes.
        /// </para>
        /// <para>
        /// Query parameters are part of the cache key, so different query strings
        /// for the same path will result in separate cache entries.
        /// </para>
        /// <para>
        /// Per-route caching can be controlled via RouteConfig.EnableCache property. When set to false,
        /// that specific route will never be cached regardless of global cache settings.
        /// </para>
        /// </remarks>
        public RouteMatch? MatchRoute(string path, List<RouteConfig> routes)
        {
            RouteMatch? cachedMatch = _cacheService.GetCachedRouteMatch(path);
            if (cachedMatch != null)
            {
                // The entry is only valid for the routes it came from, and as long as they allow caching
                if (AllowsCaching(cachedMatch) && ComesFrom(cachedMatch, routes))
                {
                    return cachedMatch;
                }

                _cacheService.InvalidateRouteMatch(path);
            }

            RouteMatch? match = _innerMatcher.MatchRoute(path, routes);

            if (match != null && AllowsCaching(match))
            {
                match.SourceRoutes = GetSourceRoutes(routes);
                _cacheService.CacheRouteMatch(path, match);
            }

            return match;
        }

        private static bool AllowsCaching(RouteMatch match)
        {
            // null means use the global settings
            return match.Chain().All(level => level.Route.EnableCache != false);
        }

        private static bool ComesFrom(RouteMatch match, List<RouteConfig> routes)
        {
            return match.SourceRoutes != null && match.SourceRoutes.SequenceEqual(routes);
        }

        private RouteConfig[] GetSourceRoutes(List<RouteConfig> routes)
        {
            // All entries of an unchanged route table share one copy of it
            RouteConfig[]? sourceRoutes = _sourceRoutes;
            if (sourceRoutes == null || !sourceRoutes.SequenceEqual(routes))
            {
                sourceRoutes = [.. routes];
                _sourceRoutes = sourceRoutes;
            }

            return sourceRoutes;
        }
    }
}
