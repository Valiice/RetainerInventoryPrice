using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.Text;
using Dalamud.Interface.Utility;
using RetainerInventoryPrice.Windows;

namespace RetainerInventoryPrice;

internal sealed class RetainerListOverlay : IDisposable
{
    private readonly Configuration config;
    private readonly Valuation valuation;
    private readonly List<RetainerListRow> rows = [];
    private readonly Dictionary<ulong, string> labels = [];
    private int labelsRevision = -1;

    public RetainerListOverlay(Configuration config, Valuation valuation)
    {
        this.config = config;
        this.valuation = valuation;
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostSetup, RetainerListReader.AddonName, this.OnOpened);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, RetainerListReader.AddonName, this.OnClosed);
        Services.Framework.RunOnFrameworkThread(() => this.SetShown(RetainerListReader.Exists));
    }

    public bool Shown { get; private set; }

    public IReadOnlyList<RetainerListRow> Rows => this.rows;

    public IReadOnlyDictionary<ulong, string> Labels => this.labels;

    public void Dispose()
    {
        this.SetShown(false);
        Services.AddonLifecycle.UnregisterListener(this.OnOpened, this.OnClosed);
    }

    private static void DrawLabel(ImDrawListPtr draw, Vector2 rightCenter, float fontSize, string label)
    {
        var font = ImGui.GetFont();
        var size = ImGui.CalcTextSize(label) * (fontSize / ImGui.GetFontSize());
        var position = rightCenter - new Vector2(size.X, size.Y / 2);
        draw.AddText(font, fontSize, position + Vector2.One, ImGui.GetColorU32(Theme.Background), label);
        draw.AddText(font, fontSize, position, ImGui.GetColorU32(Theme.Amber), label);
    }

    private void OnOpened(AddonEvent type, AddonArgs args) => this.SetShown(true);

    private void OnClosed(AddonEvent type, AddonArgs args) => this.SetShown(false);

    private void SetShown(bool shown)
    {
        if (shown == this.Shown)
            return;

        this.Shown = shown;
        Diagnostics.Event($"retainer list open={shown}, rows drawn before={this.rows.Count}");
        this.rows.Clear();
        if (shown)
            Services.PluginInterface.UiBuilder.Draw += this.Draw;
        else
            Services.PluginInterface.UiBuilder.Draw -= this.Draw;
    }

    private void Draw()
    {
        RetainerListReader.ReadRows(this.rows);
        if (this.rows.Count == 0)
            return;

        this.RefreshLabels();
        var viewport = ImGuiHelpers.MainViewport;
        var draw = ImGui.GetBackgroundDrawList(viewport);
        foreach (var row in this.rows)
        {
            if (this.labels.TryGetValue(row.RetainerId, out var label))
                DrawLabel(draw, viewport.Pos + row.NameRightCenter, row.FontSize, label);
        }
    }

    private void RefreshLabels()
    {
        var revision = this.config.Revision;
        if (this.labelsRevision == revision)
            return;

        this.labelsRevision = revision;
        this.labels.Clear();
        foreach (var (id, items) in this.config.RetainerInventories)
        {
            var worth = this.valuation.Of(items).World;
            if (worth > 0)
                this.labels[id] = $"{worth:N0}{SeIconChar.Gil.ToIconString()}";
        }
    }
}
