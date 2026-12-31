using Blazouter.Interfaces;
using Blazouter.Models;

namespace Blazouter.Services
{
    /// <summary>
    /// Provides in-memory caching for route matches and component types with LRU eviction.
    /// </summary>
    /// <remarks>
    /// <para>
    /// RouteCacheService implements a thread-safe caching layer that improves routing
    /// performance by storing previously matched routes and lazily loaded component types.
    /// </para>
    /// <para>
    /// The cache uses a Least Recently Used (LRU) eviction policy when size limits are reached,
    /// ensuring that frequently accessed routes remain in cache while rarely used ones are evicted.
    /// </para>
    /// <para>
    /// This service is registered as a scoped service: in server-side scenarios every user has their own cache,
    /// because every user has their own route table.
    /// </para>
    /// </remarks>
    public class RouteCacheService : IRouteCacheService
    {
        private readonly object _lock = new();
        private readonly Dictionary<string, LinkedListNode<RouteMatchEntry>> _routeMatches = [];
        // Ordered from the most to the least recently used entry
        private readonly LinkedList<RouteMatchEntry> _routeMatchUsage = new();
        private readonly Dictionary<string, Type> _componentTypes = [];
        private readonly Queue<string> _componentTypeInsertionOrder = new();
        private readonly CacheOptions _options;
        private long _totalRequests = 0;
        private long _cacheHits = 0;
        private long _cacheMisses = 0;

        /// <summary>
        /// Initializes a new instance of the <see cref="RouteCacheService"/> class with specified options.
        /// </summary>
        /// <param name="options">The cache configuration options.</param>
        public RouteCacheService(CacheOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        /// <summary>
        /// Attempts to retrieve a cached route match for the specified path.
        /// </summary>
        /// <param name="path">The URL path to look up in the cache.</param>
        /// <returns>
        /// The cached <see cref="RouteMatch"/> if found and not expired, or null otherwise.
        /// </returns>
        /// <remarks>
        /// This method is thread-safe and can be called concurrently from multiple threads.
        /// Cache hits and misses are tracked if statistics are enabled.
        /// </remarks>
        public RouteMatch? GetCachedRouteMatch(string path)
        {
            if (!_options.EnableRouteMatchCache)
            {
                return null;
            }

            lock (_lock)
            {
                RouteMatch? match = null;

                if (_routeMatches.TryGetValue(path, out LinkedListNode<RouteMatchEntry>? node))
                {
                    if (IsExpired(node.Value))
                    {
                        RemoveRouteMatch(node);
                    }
                    else
                    {
                        _routeMatchUsage.Remove(node);
                        _routeMatchUsage.AddFirst(node);
                        match = node.Value.Match;
                    }
                }

                if (_options.EnableStatistics)
                {
                    _totalRequests++;
                    if (match != null)
                    {
                        _cacheHits++;
                    }
                    else
                    {
                        _cacheMisses++;
                    }
                }

                return match;
            }
        }

        /// <summary>
        /// Stores a route match in the cache for the specified path.
        /// </summary>
        /// <param name="path">The URL path to use as the cache key.</param>
        /// <param name="match">The route match to cache.</param>
        /// <remarks>
        /// <para>
        /// If the cache has reached its maximum size, the least recently used entry
        /// will be evicted before adding the new entry.
        /// </para>
        /// <para>
        /// This method is thread-safe and can be called concurrently from multiple threads.
        /// </para>
        /// </remarks>
        public void CacheRouteMatch(string path, RouteMatch match)
        {
            if (!_options.EnableRouteMatchCache || _options.MaxRouteMatchCacheSize <= 0 || match == null)
            {
                return;
            }

            lock (_lock)
            {
                if (_routeMatches.TryGetValue(path, out LinkedListNode<RouteMatchEntry>? existing))
                {
                    RemoveRouteMatch(existing);
                }

                while (_routeMatches.Count >= _options.MaxRouteMatchCacheSize)
                {
                    RemoveRouteMatch(_routeMatchUsage.Last!);
                }

                _routeMatches[path] = _routeMatchUsage.AddFirst(new RouteMatchEntry(path, match, DateTime.UtcNow));
            }
        }

        /// <summary>
        /// Attempts to retrieve a cached component type for lazy loading.
        /// </summary>
        /// <param name="routePath">The route path used to identify the component.</param>
        /// <returns>
        /// The cached component Type if found, or null if not in the cache.
        /// </returns>
        /// <remarks>
        /// Component types are cached indefinitely once loaded, as they do not expire.
        /// This method is thread-safe.
        /// </remarks>
        public Type? GetCachedComponentType(string routePath)
        {
            if (!_options.EnableComponentTypeCache)
            {
                return null;
            }

            lock (_lock)
            {
                return _componentTypes.GetValueOrDefault(routePath);
            }
        }

        /// <summary>
        /// Stores a component type in the cache for lazy loading.
        /// </summary>
        /// <param name="routePath">The route path to use as the cache key.</param>
        /// <param name="componentType">The component type to cache.</param>
        /// <remarks>
        /// <para>
        /// If the cache has reached its maximum size, the oldest entry (first inserted)
        /// will be evicted before adding the new entry using FIFO policy.
        /// </para>
        /// <para>
        /// This method is thread-safe and can be called concurrently from multiple threads.
        /// </para>
        /// </remarks>
        public void CacheComponentType(string routePath, Type componentType)
        {
            if (!_options.EnableComponentTypeCache || _options.MaxComponentTypeCacheSize <= 0 || componentType == null)
            {
                return;
            }

            lock (_lock)
            {
                if (!_componentTypes.ContainsKey(routePath))
                {
                    // Evict the oldest entries first (FIFO)
                    while (_componentTypes.Count >= _options.MaxComponentTypeCacheSize)
                    {
                        _componentTypes.Remove(_componentTypeInsertionOrder.Dequeue());
                    }

                    _componentTypeInsertionOrder.Enqueue(routePath);
                }

                _componentTypes[routePath] = componentType;
            }
        }

        /// <summary>
        /// Clears all cached route matches and component types.
        /// </summary>
        /// <remarks>
        /// This method also resets cache statistics if enabled. Use with caution in production
        /// environments as it will cause performance degradation until the cache is repopulated.
        /// </remarks>
        public void Clear()
        {
            lock (_lock)
            {
                _routeMatches.Clear();
                _routeMatchUsage.Clear();
                _componentTypes.Clear();
                _componentTypeInsertionOrder.Clear();

                _cacheHits = 0;
                _cacheMisses = 0;
                _totalRequests = 0;
            }
        }

        /// <summary>
        /// Removes a specific cached route match by path.
        /// </summary>
        /// <param name="path">The URL path to remove from the cache.</param>
        /// <remarks>
        /// This is useful when a route configuration changes dynamically and you need to
        /// invalidate specific cache entries.
        /// </remarks>
        public void InvalidateRouteMatch(string path)
        {
            lock (_lock)
            {
                if (_routeMatches.TryGetValue(path, out LinkedListNode<RouteMatchEntry>? node))
                {
                    RemoveRouteMatch(node);
                }
            }
        }

        /// <summary>
        /// Gets cache statistics including hit rate and entry counts.
        /// </summary>
        /// <returns>
        /// A <see cref="CacheStatistics"/> object containing current cache performance metrics.
        /// </returns>
        /// <remarks>
        /// Statistics are only tracked if <see cref="CacheOptions.EnableStatistics"/> is true.
        /// Otherwise, most statistics will return zero values.
        /// </remarks>
        public CacheStatistics GetStatistics()
        {
            lock (_lock)
            {
                return new CacheStatistics
                {
                    CacheHits = _cacheHits,
                    CacheMisses = _cacheMisses,
                    TotalRequests = _totalRequests,
                    RouteMatchCacheSize = _routeMatches.Count,
                    ComponentTypeCacheSize = _componentTypes.Count
                };
            }
        }

        private bool IsExpired(RouteMatchEntry entry)
        {
            return _options.RouteMatchCacheTTLSeconds > 0
                && DateTime.UtcNow - entry.CreatedAt > TimeSpan.FromSeconds(_options.RouteMatchCacheTTLSeconds);
        }

        private void RemoveRouteMatch(LinkedListNode<RouteMatchEntry> node)
        {
            _routeMatches.Remove(node.Value.Path);
            _routeMatchUsage.Remove(node);
        }

        private sealed record RouteMatchEntry(string Path, RouteMatch Match, DateTime CreatedAt);
    }
}
