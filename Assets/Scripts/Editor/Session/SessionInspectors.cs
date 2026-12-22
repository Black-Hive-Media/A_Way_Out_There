using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Shared drawing for the play-mode cargo and ledger views.</summary>
internal static class SessionInspectorGUI
{
    public const int LedgerRowsShown = 20;

    private static GUIStyle mono;
    public static GUIStyle MonoStyle => Mono;
    private static GUIStyle Mono => mono ??= new GUIStyle(EditorStyles.miniLabel)
    {
        font = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New" }, 11),
        richText = false,
    };

    public static void NotPlaying()
    {
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("Enter Play mode to see cargo instances and ledger rows.", MessageType.None);
    }

    public static void Cargo(Ship ship)
    {
        ShipState state = ship.State;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField(
            $"Cargo: {state.cargo.Count} item(s), {state.CargoUnitsUsed}/{state.cargoUnitsMax} units   Credits: {state.credits}",
            EditorStyles.boldLabel);

        if (state.cargo.Count == 0)
        {
            EditorGUILayout.LabelField("  (empty)", EditorStyles.miniLabel);
            return;
        }

        EditorGUILayout.LabelField("  item                     id        source  system     acquired  cond", Mono);
        foreach (ItemInstance item in state.cargo)
        {
            string line = $"  {item.itemId,-24} {item.ShortId}  {item.source,-6}  {item.acquiredSystemId,-9}  {item.acquiredAt,7:0.0}s  {item.condition:0.00}";
            Rect rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(rect, new GUIContent(line, $"instanceId: {item.instanceId}\nshipId: {item.shipId}"), Mono);
        }
    }

    public static void Ledger(IReadOnlyList<LedgerRow> newestFirst, string title)
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        if (newestFirst.Count == 0)
        {
            EditorGUILayout.LabelField("  (no rows yet)", EditorStyles.miniLabel);
            return;
        }
        foreach (LedgerRow row in newestFirst)
        {
            Rect rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(rect, new GUIContent("  " + row, $"instanceId: {row.instanceId}"), Mono);
        }
    }
}

[CustomEditor(typeof(Ship))]
public class ShipInspector : Editor
{
    public override bool RequiresConstantRepaint() => Application.isPlaying;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        if (!Application.isPlaying)
        {
            SessionInspectorGUI.NotPlaying();
            return;
        }

        var ship = (Ship)target;
        SessionInspectorGUI.Cargo(ship);

        GameSession session = ship.Session;
        if (session == null)
            return;
        string id = ship.Id;
        List<LedgerRow> rows = session.Ledger.Latest(SessionInspectorGUI.LedgerRowsShown,
            r => r.fromShipId == id || r.toShipId == id);
        SessionInspectorGUI.Ledger(rows, $"Ledger for {id} (last {SessionInspectorGUI.LedgerRowsShown}, newest first)");
    }
}

[CustomEditor(typeof(GameSession))]
public class GameSessionInspector : Editor
{
    public override bool RequiresConstantRepaint() => Application.isPlaying;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var session = (GameSession)target;
        int slot = serializedObject.FindProperty("autosaveSlot").intValue;
        SaveButtons(session, slot);

        if (!Application.isPlaying)
        {
            SessionInspectorGUI.NotPlaying();
            return;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"Sim time: {session.Clock.Now:0.0}s   Home system: {(session.HomeSystem != null ? session.HomeSystem.Id : "-")}", EditorStyles.boldLabel);
        EditorGUILayout.LabelField($"Ledger rows: {session.Ledger.rows.Count}   Item totals: {session.Universe.itemHistory.Count}   Save format: {SaveMigrator.CurrentVersion}", EditorStyles.miniLabel);
        if (session.AutosaveBlocked)
            EditorGUILayout.HelpBox($"Autosave is off: slot {slot} couldn't be loaded. {session.Saves.LastError}", MessageType.Error);

        foreach (Ship ship in FindObjectsByType<Ship>())
            SessionInspectorGUI.Cargo(ship);

        Economy(session);
        Markets(session);

        SessionInspectorGUI.Ledger(session.Ledger.Latest(SessionInspectorGUI.LedgerRowsShown),
            $"Ledger (last {SessionInspectorGUI.LedgerRowsShown}, newest first)");
    }

    /// <summary>Tick timing, market events (with Start / End) and NPC traders.</summary>
    private static void Economy(GameSession session)
    {
        EconomySimulation economy = session.Economy;
        if (economy == null)
            return;
        EconomyState state = economy.State;
        double now = session.Clock.Now;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"Economy: tick {state.tickCount}, next in {state.nextTickAt - now:0.0}s   Seed {session.Universe.seed}", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(new GUIContent("Run 1 Tick", "Runs one economy tick now, outside the schedule.")))
                economy.RunTick(now);
            if (GUILayout.Button(new GUIContent("Run 60 Ticks", "Ten sim minutes of economy at once (the sim clock doesn't move).")))
                for (int i = 0; i < 60; i++)
                    economy.RunTick(now);
        }

        EditorGUILayout.LabelField("  Market events", EditorStyles.miniBoldLabel);
        if (economy.Events.Count == 0)
            EditorGUILayout.LabelField("    (none in the ContentDatabase)", EditorStyles.miniLabel);
        foreach (MarketEventDefinition def in economy.Events)
        {
            ActiveMarketEvent active = state.activeEvents.Find(a => a.eventId == def.Id);
            double cooldown = TimedEntry.Get(state.eventCooldowns, def.Id) - now;
            string status = active != null ? $"ACTIVE, ends in {active.endsAt - now:0}s"
                : cooldown > 0 ? $"cooling down {cooldown:0}s" : $"{def.chancePerHour:0.##}/hour";
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"    {def.displayName} ({def.Id})", status, SessionInspectorGUI.MonoStyle);
                if (active == null ? GUILayout.Button("Start", GUILayout.Width(60)) : GUILayout.Button("End", GUILayout.Width(60)))
                {
                    if (active == null) economy.StartEvent(def.Id, now);
                    else economy.EndEvent(def.Id, now);
                }
            }
        }

        EditorGUILayout.LabelField($"  NPC traders ({state.npcs.Count})", EditorStyles.miniBoldLabel);
        if (state.npcs.Count == 0)
            EditorGUILayout.LabelField("    (none yet: they appear one per tick)", EditorStyles.miniLabel);
        foreach (NpcTraderState npc in state.npcs)
        {
            string trip = now >= npc.arriveAt ? $"at {npc.destinationPortId}"
                : $"{npc.originPortId} -> {npc.destinationPortId} ({npc.Progress(now) * 100:0}%, {npc.arriveAt - now:0}s)";
            var cargo = new Dictionary<string, int>();
            foreach (ItemInstance item in npc.cargo)
                if (item != null)
                    cargo[item.itemId] = cargo.TryGetValue(item.itemId, out int n) ? n + 1 : 1;
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> pair in cargo)
                parts.Add($"{pair.Value}x {pair.Key}");
            string hold = parts.Count > 0 ? string.Join(", ", parts) : "empty";
            EditorGUILayout.LabelField($"    {npc.id} {npc.name,-15} {npc.credits,6} CR  {trip}  [{hold}]", SessionInspectorGUI.MonoStyle);
        }
    }

    /// <summary>Every port market row made so far: stock against target, and the port's buy / sell price.</summary>
    private static void Markets(GameSession session)
    {
        MarketService markets = session.Markets;
        List<PortMarketRow> rows = session.Universe.markets;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"Port markets ({rows?.Count ?? 0} rows)", EditorStyles.boldLabel);
        if (markets == null || rows == null || rows.Count == 0)
        {
            EditorGUILayout.LabelField("  (none yet: rows appear when an item is priced at a port)", EditorStyles.miniLabel);
            return;
        }

        EditorGUILayout.LabelField("  port              item                    stock/target   port buys  port sells", SessionInspectorGUI.MonoStyle);
        foreach (PortMarketRow row in rows)
        {
            CollectibleItem item = null;
            if (session.Content != null)
                session.Content.TryGet(row.itemId, out item);
            int target = markets.TargetStock(markets.FindDemand(row.portId, item));
            string buy = item != null ? markets.PortBuyPrice(row.portId, item).ToString() : "?";
            string sell = item != null && markets.SellsItem(row.portId, item) ? markets.PortSellPrice(row.portId, item).ToString() : "-";
            EditorGUILayout.LabelField($"  {row.portId,-17} {row.itemId,-23} {row.stock,6:0.#}/{target,-6}  {buy,9}  {sell,10}", SessionInspectorGUI.MonoStyle);
        }
    }

    private static void SaveButtons(GameSession session, int slot)
    {
        var storage = Application.isPlaying && session.Saves != null ? session.Saves.Storage as PcSaveStorage : new PcSaveStorage();
        if (storage == null)
            return;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"Save slot {slot}", EditorStyles.boldLabel);
        string path = storage.PathFor(slot);
        if (System.IO.File.Exists(path))
        {
            var info = new System.IO.FileInfo(path);
            EditorGUILayout.LabelField($"  {info.Length / 1024f:0.0} KB, saved {info.LastWriteTime:g}", EditorStyles.miniLabel);
        }
        else
        {
            EditorGUILayout.LabelField("  No save yet.", EditorStyles.miniLabel);
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button(new GUIContent("Save Now", "Play mode only")))
                    session.Saves.Save(slot);
                if (GUILayout.Button(new GUIContent("Load", "Play mode only")))
                    session.Saves.Load(slot);
            }
            if (GUILayout.Button("Delete Save") &&
                EditorUtility.DisplayDialog("Delete save", $"Delete slot {slot} and its backup?\n{path}", "Delete", "Cancel"))
            {
                storage.Delete(slot);
                Debug.Log($"[Save] Slot {slot} deleted.");
            }
            if (GUILayout.Button("Open Save Folder"))
            {
                System.IO.Directory.CreateDirectory(storage.Folder);
                EditorUtility.RevealInFinder(System.IO.File.Exists(path) ? path : storage.Folder);
            }
        }
    }
}
