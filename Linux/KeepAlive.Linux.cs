// What the shared Keep Alive view needs set up by hand on this platform.
namespace KillerScan.Controls;

internal partial class NetworkToolsWindow
{
    protected override void OnInitialized()
    {
        base.OnInitialized();
        // Events inside a template cannot reach the shared handler, so the list passes a press on to the card under it.
        Cards.AddHandler(PointerPressedEvent, (_, e) =>
        {
            for (var at = e.Source as Visual; at != null && at != Cards; at = VisualTreeHelper.GetParent(at) as Visual)
                if (at is Border { Focusable: true } card) { card.Focus(); return; }
        }, RoutingStrategies.Tunnel);
    }
}
