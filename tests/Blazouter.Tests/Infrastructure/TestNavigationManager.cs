using Microsoft.AspNetCore.Components;

namespace Blazouter.Tests.Infrastructure
{
    /// <summary>
    /// A navigation manager that records navigations and can simulate clicks on links.
    /// </summary>
    public sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager(string baseUri = "http://localhost/")
        {
            Initialize(baseUri, baseUri);
        }

        public List<(string Uri, NavigationOptions Options)> History { get; } = [];

        /// <summary>
        /// Gets the current location without the scheme and the host.
        /// </summary>
        public string Location => new Uri(Uri).PathAndQuery;

        /// <summary>
        /// Simulates a click on a link, which Blazor reports as an intercepted navigation.
        /// </summary>
        public void ClickLink(string uri)
        {
            Uri = ToAbsoluteUri(uri).AbsoluteUri;
            NotifyLocationChanged(isInterceptedLink: true);
        }

        protected override void NavigateToCore(string uri, NavigationOptions options)
        {
            History.Add((uri, options));

            if (!options.ForceLoad)
            {
                Uri = ToAbsoluteUri(uri).AbsoluteUri;
                NotifyLocationChanged(isInterceptedLink: false);
            }
        }
    }
}
