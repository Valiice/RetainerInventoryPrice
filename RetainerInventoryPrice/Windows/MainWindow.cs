using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace RetainerInventoryPrice.Windows;

internal sealed class MainWindow : Window
{
    private const string Title = "RETAINER PRICES";
    private const int MaxPlacesShown = 12;
    private const float AmountWidth = 95;
    private const float HistoryWorldEdge = 0.65f;

    private static readonly Vector2 StartSize = new(480, 560);
    private static readonly Vector2 MinSize = new(420, 320);
    private static readonly string TraceTooltip = $"Records what the plugin sees and decides, for troubleshooting.{Environment.NewLine}{Diagnostics.TracePath}";

    private readonly Configuration config;
    private readonly PriceView view;
    private readonly PriceFetcher prices;
    private bool showSettings;

    public MainWindow(Configuration config, PriceView view, PriceFetcher prices)
        : base("Retainer Inventory Price###RetainerInventoryPriceMain", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar)
    {
        this.config = config;
        this.view = view;
        this.prices = prices;
        this.Size = StartSize;
        this.SizeCondition = ImGuiCond.FirstUseEver;
        this.SizeConstraints = new WindowSizeConstraints { MinimumSize = MinSize, MaximumSize = new Vector2(float.MaxValue) };
    }

    public void ShowSettings()
    {
        this.showSettings = true;
        this.IsOpen = true;
    }

    public override void PreDraw() => Theme.PushWindow();

    public override void PostDraw() => Theme.PopWindow();

    public override void Draw()
    {
        this.view.RefreshIfChanged();
        var open = this.IsOpen;
        if (Theme.Header(Title, ref open, "Hide. /retainerprice brings it back.", this.config.ShowHeaderLinks))
            this.showSettings = !this.showSettings;
        this.IsOpen = open;

        if (this.showSettings)
            this.DrawSettings();

        if (!this.config.DiscordNoticeDismissed)
        {
            DiscordNotice.Draw(
                this.config,
                "We now have a Discord!",
                "Help, ideas and release news for all of Vali's plugins.",
                "Join",
                ImGui.GetContentRegionAvail().X,
                markNew: false);
        }

        this.DrawPlaces();
        if (this.config.RetainerInventories.Count == 0)
            ImGui.TextColored(Theme.Amber, "Open each retainer at a summoning bell once to add their items.");

        ImGuiHelpers.ScaledDummy(4);
        this.DrawDetails();
    }

    private static void TextRight(string text, Vector4 color)
    {
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(0, ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize(text).X));
        ImGui.TextColored(color, text);
    }

    private static void DrawItem(ItemRow row)
    {
        var spacing = ImGui.GetStyle().ItemSpacing;
        var line = ImGui.GetTextLineHeight() + spacing.Y;
        var iconSize = ItemHeight();
        var start = ImGui.GetCursorPos();
        var textX = start.X + iconSize + spacing.X;

        var icon = Services.TextureProvider.GetFromGameIcon(new GameIconLookup(row.Icon, itemHq: row.Hq)).GetWrapOrEmpty();
        ImGui.Image(icon.Handle, new Vector2(iconSize));
        ImGui.SetCursorPos(start with { X = textX });
        ImGui.TextColored(Theme.Bright, row.Name);
        ImGui.SetCursorPos(start);
        TextRight(row.Total.World, Theme.Amber);
        ImGui.SetCursorPos(new Vector2(textX, start.Y + line));
        ImGui.TextColored(Theme.Muted, row.Detail);
        ImGui.SetCursorPos(start with { Y = start.Y + line });
        TextRight(row.Total.DataCenter, Theme.Green);
        ImGui.SetCursorPos(start);
        ImGui.Dummy(new Vector2(1, iconSize));
    }

    private static float ItemHeight() => (ImGui.GetTextLineHeight() * 2) + ImGui.GetStyle().ItemSpacing.Y;

    private static void DrawSnapshot(HistoryRow row)
    {
        var start = ImGui.GetCursorPos();
        var width = ImGui.GetContentRegionAvail().X;
        ImGui.TextColored(Theme.Muted, row.Time);
        ImGui.SetCursorPos(start with { X = start.X + (width * HistoryWorldEdge) - ImGui.CalcTextSize(row.Total.World).X });
        ImGui.TextColored(Theme.Amber, row.Total.World);
        ImGui.SetCursorPos(start);
        TextRight(row.Total.DataCenter, Theme.Green);
    }

    private static void DrawColumnTitles()
    {
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        ImGui.TableNextColumn();
        DrawAmountTitle("World", "Cheapest listing on your home world.\nIf it asks far more than the item sells for, the usual sale price counts.");
        DrawAmountTitle("Data centre", "Cheapest listing on any world of your data centre.\nIf it asks far more than the item sells for, the usual sale price counts.");
    }

    private static void DrawAmountTitle(string title, string tooltip)
    {
        ImGui.TableNextColumn();
        TextRight(title, Theme.Muted);
        ShowTooltip(tooltip);
    }

    private static void ShowTooltip(string text)
    {
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(text);
    }

    private void DrawPlaces()
    {
        using var colors = ImRaii.PushColor(ImGuiCol.Header, Theme.Track).Push(ImGuiCol.HeaderHovered, Theme.Hover).Push(ImGuiCol.HeaderActive, Theme.Pressed);
        var rowHeight = ImGui.GetTextLineHeight() + (ImGui.GetStyle().CellPadding.Y * 2);
        var height = rowHeight * (Math.Min(this.view.Places.Length, MaxPlacesShown) + 1);
        using var table = ImRaii.Table("places", 4, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.ScrollY, new Vector2(0, height));
        if (!table)
            return;

        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("place", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("items");
        ImGui.TableSetupColumn("world", ImGuiTableColumnFlags.WidthFixed, AmountWidth * ImGuiHelpers.GlobalScale);
        ImGui.TableSetupColumn("dc", ImGuiTableColumnFlags.WidthFixed, AmountWidth * ImGuiHelpers.GlobalScale);
        DrawColumnTitles();
        foreach (var place in this.view.Places)
            this.DrawPlace(place);
    }

    private void DrawPlace(PlaceRow place)
    {
        using var id = ImRaii.PushId(place.Key);
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        using (ImRaii.PushColor(ImGuiCol.Text, Theme.Bright))
        {
            if (ImGui.Selectable(place.Name, place.Key == this.view.SelectedKey, ImGuiSelectableFlags.SpanAllColumns))
                this.view.Select(place);
        }

        if (place.RetainerId is { } retainerId)
            this.DrawForget(retainerId);

        ImGui.TableNextColumn();
        ImGui.TextColored(Theme.Muted, place.Count);
        ImGui.TableNextColumn();
        TextRight(place.Worth.World, Theme.Amber);
        ImGui.TableNextColumn();
        TextRight(place.Worth.DataCenter, Theme.Green);
    }

    private void DrawForget(ulong retainerId)
    {
        ShowTooltip("Right-click to forget this retainer.");
        using var menu = ImRaii.ContextPopupItem("forget");
        if (!menu)
            return;

        if (ImGui.Selectable("Forget this retainer"))
            this.config.Forget(retainerId);
    }

    private void DrawDetails()
    {
        using var colors = ImRaii.PushColor(ImGuiCol.ScrollbarBg, Vector4.Zero).Push(ImGuiCol.ScrollbarGrab, Theme.Track).Push(ImGuiCol.ScrollbarGrabHovered, Theme.Hover);
        using var child = ImRaii.Child(this.view.SelectedKey);
        if (!child)
            return;

        var spacing = ImGui.GetStyle().ItemSpacing.Y;
        if (!this.view.ShowsHistory)
            ImGuiClip.ClippedDraw(this.view.Items, DrawItem, ItemHeight() + spacing);
        else if (this.view.History.Length > 0)
            ImGuiClip.ClippedDraw(this.view.History, DrawSnapshot, ImGui.GetTextLineHeight() + spacing);
        else
            ImGui.TextColored(Theme.Muted, "Your total is recorded here every hour, for 30 days.");
    }

    private void DrawSettings()
    {
        using var colors = Theme.ControlColors();
        using var style = Theme.ControlStyle();
        if (ImGui.Button("Refresh all prices"))
            this.prices.RefreshAll();
        ShowTooltip("Prices refresh by themselves once a day. This gets them all again now.");

        this.Toggle("Debug trace", this.config.DebugTrace, v => this.config.DebugTrace = Diagnostics.Enabled = v, TraceTooltip);
        this.Toggle("Show Support and Discord buttons", this.config.ShowHeaderLinks, v => this.config.ShowHeaderLinks = v, "Off: the header shows only the settings and close buttons.");
        ImGuiHelpers.ScaledDummy(4);
    }

    private void Toggle(string label, bool value, Action<bool> set, string tooltip)
    {
        if (ImGui.Checkbox(label, ref value))
        {
            set(value);
            this.config.Save();
        }

        ShowTooltip(tooltip);
    }
}
