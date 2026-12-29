using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace RetainerInventoryPrice;

internal readonly record struct RetainerListRow(ulong RetainerId, Vector2 NameRightCenter, float FontSize);

internal static unsafe class RetainerListReader
{
    public const string AddonName = "RetainerList";
    private const uint ListNodeId = 27;
    private const uint NameNodeId = 3;

    public static bool Exists => !Services.GameGui.GetAddonByName(AddonName).IsNull;

    public static void ReadRows(List<RetainerListRow> rows)
    {
        rows.Clear();
        var addon = (AtkUnitBase*)Services.GameGui.GetAddonByName(AddonName).Address;
        if (addon == null || !addon->IsVisible || !addon->IsReady)
            return;

        var list = addon->GetComponentListById(ListNodeId);
        if (list == null)
            return;

        for (var i = 0; i < list->ListLength; i++)
        {
            if (ReadRow(list->ItemRendererList[i].AtkComponentListItemRenderer, addon->Scale) is { } row)
                rows.Add(row);
        }
    }

    private static RetainerListRow? ReadRow(AtkComponentListItemRenderer* renderer, float scale)
    {
        if (renderer == null || renderer->ListItemIndex < 0 || !renderer->OwnerNode->IsVisible())
            return null;

        var name = renderer->GetTextNodeById(NameNodeId);
        var retainer = RetainerManager.Instance()->GetRetainerBySortedIndex((uint)renderer->ListItemIndex);
        if (name == null || retainer == null || retainer->RetainerId == 0)
            return null;

        var rightCenter = new Vector2(name->ScreenX + (name->Width * scale), name->ScreenY + (name->Height * scale / 2));
        return new RetainerListRow(retainer->RetainerId, rightCenter, name->FontSize * scale);
    }
}
