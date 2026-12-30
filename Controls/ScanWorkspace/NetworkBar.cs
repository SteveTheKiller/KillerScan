using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KillerScan.Services;

namespace KillerScan.Controls
{
    // The bar at the foot of the table. A Location knows its networks by their router's MAC. When the machine is on a
    // network another Location knows, the bar offers to switch. On one no Location knows, it offers a new Place, so a
    // second site's scans don't end up in the first one. Nothing switches by itself.
    public partial class ScanWorkspace
    {
        // A dismissed switch is not offered again until the app restarts.
        private static readonly HashSet<string> DismissedGateways = new(StringComparer.OrdinalIgnoreCase);
        private LocationInfo? _suggested;
        private string _suggestedGateway = string.Empty;
        private bool _newNetwork;

        private void InitializeLocationSuggestions()
        {
            Loaded += (_, _) => CheckLocationSuggestion();
            System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
            TrackDeletedLocations();
        }

        private void DisposeLocationSuggestions()
        {
            System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
            UntrackDeletedLocations();
        }

        private void OnNetworkAddressChanged(object? sender, EventArgs e) =>
            Dispatcher.BeginInvoke(new Action(CheckLocationSuggestion));

        private async void RecordGateway(LocationData location, string targets)
        {
            if (location.Info is not { } info || location.IsShared) return;
            // The migrated "Saved scans" holding Location mixes every old site, so it never claims one.
            if (LocationService.IsImportedScans(info)) return;
            // The results are read here, on the UI thread; the adapter lookup and the neighbour
            // cache (an arp.exe run) happen off it, as the suggestion check does. Results count
            // only when they are this scan's: the table can hold a run of something else.
            bool sameScan = string.Equals(_active.ScannedTargets.Trim(), targets.Trim(), StringComparison.OrdinalIgnoreCase);
            var known = sameScan ? ScanNetwork.Macs(_active.Devices) : [];
            string choice = _adapterChoice, ranOn = _active.Adapter;
            ScanNetwork network;
            try
            {
                network = await System.Threading.Tasks.Task.Run(() =>
                {
                    string adapter = choice.Length > 0 ? choice : ScanNetwork.RouteAdapter(targets);
                    bool sameAdapter = string.Equals(ranOn, adapter, StringComparison.OrdinalIgnoreCase);
                    return ScanNetwork.Identify(targets, adapter, sameAdapter ? known : [], FindAdapter, AdapterGateway, AdapterIdentity);
                });
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { return; }
            if (network.GatewayMac.Length > 0) LocationService.AddGatewayMac(info, network.GatewayMac);
        }

        private int _suggestionCheck;
        private string _lastGatewayMac = string.Empty;

        /// <summary>
        /// Looks up the gateway's MAC in the ARP cache Windows already has, off the UI thread.
        /// It never asks the network: a suggestion sends no traffic by itself. When several
        /// checks overlap, as on a burst of network changes, only the latest one is shown.
        /// </summary>
        private async void CheckLocationSuggestion()
        {
            if (_disposed || DemoMode || !LocationService.Editable) return;
            int check = ++_suggestionCheck;
            string mac;
            try
            {
                mac = await System.Threading.Tasks.Task.Run(() =>
                {
                    var net = LocalNetwork.Detect();
                    string gateway = net?.Gateway ?? string.Empty;
                    string found = gateway.Length > 0 && NetworkPlatform.Current.ReadNeighborCache().TryGetValue(gateway, out var known) ? known : string.Empty;
                    return found;
                });
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { mac = string.Empty; }
            if (_disposed || check != _suggestionCheck) return;
            ShowLocationSuggestion(mac);
        }

        internal void ShowLocationSuggestion(string gatewayMac)
        {
            _lastGatewayMac = gatewayMac;
            _suggestedGateway = LocationInfo.NormalizeMac(gatewayMac);
            var knowing = LocationCatalog.Matching(LocationService.Items, gatewayMac);
            var matches = knowing.Where(item => item.Id != _location.Info?.Id).ToList();
            bool offer = matches.Count > 0 && matches.Count == knowing.Count && !DismissedGateways.Contains(_suggestedGateway);
            _suggested = offer && matches.Count == 1 ? matches[0] : null;
            // New is a router nobody knows while this Place knows another one. A Place that knows none yet, as on the very
            // first start, has nothing to tell it apart from, and while nothing is saved no Place gets the wrong scans.
            _newNetwork = _suggestedGateway.Length > 0 && knowing.Count == 0 && !LocationService.StayedNetworks.Contains(_suggestedGateway)
                && _location.Info is { } here && LocationService.Find(here.Id) is { GatewayMacs.Count: > 0 };
            bool show = offer || _newNetwork;
            ShowSuggestionBar(show);
            if (!show) return;
            LocationSuggestionText.Text = _newNetwork ? Loc("Str_Loc_NewNetwork")
                : matches.Count == 1 ? string.Format(Loc("Str_Loc_Suggest"), matches[0].DisplayName)
                : string.Format(Loc("Str_Loc_SuggestMany"), string.Join(", ", matches.Select(item => item.DisplayName)));
            LocationSuggestionSwitch.SetResourceReference(ContentControl.ContentProperty, _newNetwork ? "Str_Loc_NewTitle" : "Str_Loc_Switch");
            // With more than one match, the picker is the way to choose; nothing is preselected.
            LocationSuggestionSwitch.Visibility = _suggested != null || _newNetwork ? Visibility.Visible : Visibility.Collapsed;
            string dismiss = _newNetwork ? string.Format(Loc("Str_Loc_StayIn"), LocationName) : Loc("Str_Loc_Dismiss");
            LocationSuggestionDismiss.Content = new TextBlock { Text = dismiss, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 220 };
            System.Windows.Automation.AutomationProperties.SetName(LocationSuggestionDismiss, dismiss);
            // The text is a live region, so a screen reader announces the suggestion when it appears.
            System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(LocationSuggestionText)?
                .RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
        }

        private int _suggestionFade;

        // The bar floats over the table, so it fades in and out and nothing under it moves.
        internal void ShowSuggestionBar(bool show)
        {
            int fade = ++_suggestionFade;
            bool shown = LocationSuggestion.Visibility == Visibility.Visible;
            if (show)
            {
                LocationSuggestion.IsHitTestVisible = true;
                if (shown && LocationSuggestion.Opacity == 1) return;
                LocationSuggestion.Visibility = Visibility.Visible;
                Anim.FadeIn(LocationSuggestion);
                return;
            }
            // In a tab that isn't on screen there is nothing to see, so the bar goes at once there too.
            if (!shown || !Anim.Enabled || !LocationSuggestion.IsVisible) { LocationSuggestion.Visibility = Visibility.Collapsed; return; }
            LocationSuggestion.IsHitTestVisible = false;
            Anim.FadeOut(LocationSuggestion, () => { if (fade == _suggestionFade) LocationSuggestion.Visibility = Visibility.Collapsed; });
        }

        // After a Location change or a language change the bar may no longer apply, or
        // reads in the old language, so it is worked out again from the last gateway seen.
        private void RefreshLocationSuggestion()
        {
            if (_lastGatewayMac.Length > 0) ShowLocationSuggestion(_lastGatewayMac);
            else ShowSuggestionBar(false);
        }

        private void LocationSuggestionSwitch_Click(object sender, RoutedEventArgs e)
        {
            if (_newNetwork) NewLocationForNetwork(_suggestedGateway);
            else if (_suggested != null && SetLocation(LocationService.Get(_suggested))) ShowSuggestionBar(false);
        }

        private void LocationSuggestionDismiss_Click(object sender, RoutedEventArgs e)
        {
            // Staying put on a new network is for good. A switch that was turned down can come back after a restart.
            if (_newNetwork) LocationService.StayOn(_suggestedGateway);
            else if (_suggestedGateway.Length > 0) DismissedGateways.Add(_suggestedGateway);
            ShowSuggestionBar(false);
        }

        /// <summary>
        /// A new Place for the network this machine is on now. It knows the router from the start. Results on screen that
        /// came from this network go with it, out of the Place they were recorded in; older ones stay where they are.
        /// </summary>
        private void NewLocationForNetwork(string gatewayMac)
        {
            if (IsScanning) { StatusText.Text = Loc("Str_Loc_Busy"); return; }
            bool fromHere = _active.Devices.Count > 0 && LocationInfo.NormalizeMac(_active.Network.GatewayMac) == gatewayMac;
            if (CreateLocation(switchTo: false) is not { } created) return;
            LocationService.AddGatewayMac(created, gatewayMac);
            if (fromHere) SaveResultsTo(LocationService.Get(created), null, fromSaved: true);
            else SetLocation(LocationService.Get(created));
        }
    }
}
