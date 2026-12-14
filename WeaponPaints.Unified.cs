#if FOURILL_UI
using CounterStrikeSharp.API;
using FourIll.UI.Contracts;
using WeaponPaints.Hud;

namespace WeaponPaints;

public partial class WeaponPaints
{
    private IDisposable? _unifiedLease;

    private bool EditUnifiedDraft(Viewer viewer, int team, AppearanceDraft input)
    {
        if (_hudCatalog is not { } catalog || WeaponSync == null || !Config.Additional.SkinEnabled
            || team is not (0 or 2 or 3) || !catalog.TryGet(input.Item, out var item)
            || item.Category != "weapons" || item.Definition != input.Definition || (item.Kit ?? 0) != input.Paint
            || item.Capabilities?.TryLimits(out var limits) != true
            || input.Stickers is not { Length: 5 } || input.Stickers.Any(x => x == null) || input.Nametag == null)
            return false;
        // An unfiltered catalog includes finishes available to just one side.
        if (team == 0 && item.AvailableTo(2) != item.AvailableTo(3)) team = item.AvailableTo(2) ? 2 : 3;
        if (HudTeams(team).Any(t => !item.AvailableTo(t))) return false;
        var draft = new HudSkinDraft {
            Paint = input.Paint, Seed = input.Seed, Wear = input.Wear, Nametag = input.Nametag, StatTrak = input.StatTrak,
            Stickers = input.Stickers.Select(k => new HudSticker(k.Id,k.Anchor,k.X,k.Y,k.Wear,k.Scale,k.Rotation)).ToArray(),
            Keychain = input.Charm is { } c ? new HudKeychain(c.Id,c.X,c.Y,c.Z,c.Seed,c.SlabSticker) : null
        };
        if (!draft.ValidateStock(limits, catalog.KitIds("stickers"), catalog.KitIds("charms"))) return false;
        if (!OpenUnifiedCatalogue(viewer, "weapons", team, null)
            || !_hudSessions.TryGetValue(viewer.Slot, out var session)) return false;
        var query = session.Browser.FindUnifiedItem(HudSection.Weapons, item);
        HandleHudIntent(session, query, () =>
        {
            if (session.Browser.Team != team || session.Browser.Definition != input.Definition
                || session.Browser.CurrentPage?.Items.Any(x => x.Id == item.Id) != true)
            {
                session.Message = new HudModalView("Не удалось открыть черновик", "Проверьте доступность предмета для выбранной стороны.", ["Понятно"]);
                RenderHud(session);
                return;
            }
            session.Selected = item;
            LoadHudSkin(session, draft);
            if (!session.Native.Busy)
            {
                session.Message = new HudModalView("Редактор недоступен", "Черновик сохранён в общем меню.", ["Понятно"]);
                RenderHud(session);
            }
        });
        return true;
    }

    // Enter the owner's normal browser. No inventory updates or implicit confirmations.
    private bool OpenUnifiedCatalogue(Viewer viewer, string category, int team, int? id)
    {
        var player = Utilities.GetPlayerFromSlot(viewer.Slot);
        if (player is not { IsValid: true, IsBot: false, PawnIsAlive: true } || player.SteamID != viewer.SteamId
            || _hudSessions.ContainsKey(viewer.Slot) || _hudCatalog == null || team is not (0 or 2 or 3)) return false;
        if (!Enum.TryParse<HudSection>(category, true, out var section)
            || !string.Equals(section.ToString(), category, StringComparison.OrdinalIgnoreCase)) return false;
        if (section == HudSection.Collections && !Config.PanoramaHud.CollectionsEnabled) return false;
        HudCatalogItem? selected = null;
        if (id is int key)
        {
            if (!_hudCatalog.TryGet(key, out var item) || item.Category != category
                || team != 0 && !item.AvailableTo(team)) return false;
            selected = item;
        }
        OpenHud(player);
        if (!_hudSessions.TryGetValue(viewer.Slot, out var session)) return false;
        if (team != 0) session.Browser.SetTeam(team);
        if (section == HudSection.Collections) OpenHudCollections(session);
        else if (selected != null) HandleHudIntent(session, session.Browser.FindUnifiedItem(section, selected));
        else if (section != HudSection.Weapons) HandleHudIntent(session, session.Browser.OpenSection(section));
        else RenderHud(session);
        return true;
    }
}
#endif
