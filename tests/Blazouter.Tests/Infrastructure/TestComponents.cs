using Blazouter.Components;
using Blazouter.Enums;
using Blazouter.Models;
using Blazouter.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;

namespace Blazouter.Tests.Infrastructure
{
    public abstract class TextPage(string text) : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, text);
        }
    }

    public class HomePage() : TextPage("[home]");

    public class PageA() : TextPage("[a]");

    public class PageB() : TextPage("[b]");

    public class LoginPage() : TextPage("[login]");

    public class SecretPage() : TextPage("[secret]");

    /// <summary>
    /// Renders its name, its middleware data and an outlet for the next level.
    /// </summary>
    public abstract class OutletPage(string name) : ComponentBase
    {
        [Parameter] public string? Shared { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, $"<{name}:{Shared}>");
            builder.OpenComponent<RouterOutlet>(1);
            builder.AddAttribute(2, nameof(RouterOutlet.DefaultContent), (RenderFragment)(content => content.AddContent(0, $"[{name} default]")));
            builder.CloseComponent();
        }
    }

    public class ParentPage() : OutletPage("parent");

    public class MiddlePage : OutletPage
    {
        public static int Instances;

        public MiddlePage() : base("middle")
        {
            Interlocked.Increment(ref Instances);
        }
    }

    /// <summary>
    /// Shows the values that it has received as parameters.
    /// </summary>
    public class DataPage : ComponentBase
    {
        [Parameter] public int Id { get; set; }

        [Parameter] public string? Shared { get; set; }

        [CascadingParameter] public string? Cascading { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, $"[id={Id} shared={Shared}]");
        }
    }

    /// <summary>
    /// Shows the "id" parameter from the router state.
    /// </summary>
    public class StatePage : ComponentBase
    {
        [Inject] private RouterStateService RouterState { get; set; } = null!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, $"[path={RouterState.CurrentPath} id={RouterState.GetParam("id")}]");
        }
    }

    /// <summary>
    /// Has a property of every type that URL parameters can be converted to.
    /// </summary>
    public class TypedPage : ComponentBase
    {
        [Parameter] public string? Text { get; set; }

        [Parameter] public long Long { get; set; }

        [Parameter] public Guid Guid { get; set; }

        [Parameter] public bool Bool { get; set; }

        [Parameter] public double Double { get; set; }

        [Parameter] public decimal Decimal { get; set; }

        [Parameter] public DateTime Date { get; set; }

        [Parameter] public RouteTransition Enum { get; set; }

        [Parameter] public int? Optional { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, FormattableString.Invariant($"[{Text}|{Long}|{Guid}|{Bool}|{Double}|{Decimal}|{Date:yyyy-MM-dd}|{Enum}|{Optional}]"));
        }
    }

    public class TitledPage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<PageTitle>(0);
            builder.AddAttribute(1, nameof(PageTitle.ChildContent), (RenderFragment)(content => content.AddContent(0, "Own title")));
            builder.CloseComponent();
        }
    }

    public class TestLayout : LayoutComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, "{layout}");
            builder.AddContent(1, Body);
        }
    }

    /// <summary>
    /// A parent that handles router errors and builds its routes inline on every render.
    /// </summary>
    public class ErrorHandlingApp : ComponentBase
    {
        public int Errors { get; private set; }

        [Parameter] public Func<List<RouteConfig>> CreateRoutes { get; set; } = null!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, $"errors: {Errors}");
            builder.OpenComponent<Router>(1);
            builder.AddAttribute(2, nameof(Router.Routes), CreateRoutes());
            builder.AddAttribute(3, nameof(Router.OnError), EventCallback.Factory.Create<RouterErrorEventArgs>(this, _ => Errors++));
            builder.CloseComponent();
        }
    }
}
