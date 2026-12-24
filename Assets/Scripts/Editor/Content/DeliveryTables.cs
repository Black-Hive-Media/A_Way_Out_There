using System;
using UnityEditor;

/// <summary>
/// deliveries.csv. Columns: id, item_id, origin_system_id, source (Found, Board),
/// destination_port_id, destination_port_type (used when destination_port_id is empty),
/// base_reward, bonus_reward (empty or 0 = half the base), bonus_window_seconds, dialog_key,
/// passenger_name (empty = the item's passenger name).
/// </summary>
public sealed class DeliveryTable : ContentTable<DeliveryDefinition>
{
    public override string FileName => "deliveries.csv";
    public override string ContentFolder => "Deliveries";
    public override string[] Columns => new[]
    {
        "id", "item_id", "origin_system_id", "source", "destination_port_id", "destination_port_type",
        "base_reward", "bonus_reward", "bonus_window_seconds", "dialog_key", "passenger_name",
    };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Deliveries", priority = 54)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new DeliveryTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Deliveries", priority = 73)]
    private static void ExportMenu() => ContentCsvImporter.Export(new DeliveryTable());

    protected override void Apply(DeliveryDefinition d, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        d.item = TableCells.Ref(row, "item_id", d.item, ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<CollectibleItem>()), where, report);
        if (d.item == null)
            report.Error($"{where}: item_id is empty; nobody rides.", d);
        else if (!(d.item is LivingCargo))
            report.Error($"{where}: {d.item.Id} isn't Living Cargo; only passengers are delivered.", d);
        d.originSystem = TableCells.Ref(row, "origin_system_id", d.originSystem, ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<SolarSystemDefinition>()), where, report);
        if (row.Has("source"))
        {
            string text = row.Text("source").Trim();
            if (Enum.TryParse(text, true, out DeliveryDefinition.Source source) && Enum.IsDefined(typeof(DeliveryDefinition.Source), source))
                d.source = source;
            else
                report.Error($"{where}: source '{text}' isn't Found or Board; kept {d.source}.", d);
        }
        d.destinationPort = TableCells.Ref(row, "destination_port_id", d.destinationPort, ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<SpacePortDefinition>()), where, report);
        if (d.destinationPort != null && d.destinationPort.Retired)
            report.Error($"{where}: destination_port_id '{d.destinationPort.Id}' is retired; use '{d.destinationPort.retiredInto.Id}'.", d);
        string type = row.Has("destination_port_type") ? row.Text("destination_port_type").Trim() : "";
        d.anyPortOfType = type.Length > 0;
        if (d.anyPortOfType)
        {
            if (Enum.TryParse(type, true, out SpacePortDefinition.PortType portType) && Enum.IsDefined(typeof(SpacePortDefinition.PortType), portType))
                d.destinationPortType = portType;
            else
                report.Error($"{where}: destination_port_type '{type}' isn't one of {string.Join(", ", Enum.GetNames(typeof(SpacePortDefinition.PortType)))}.", d);
        }
        if (d.destinationPort == null && !d.anyPortOfType)
            report.Error($"{where}: needs destination_port_id or destination_port_type.", d);
        d.baseReward = TableCells.Int(row, "base_reward", d.baseReward, where, report);
        d.bonusReward = TableCells.Int(row, "bonus_reward", d.bonusReward, where, report);
        d.bonusWindowSeconds = TableCells.Float(row, "bonus_window_seconds", d.bonusWindowSeconds, where, report, FileName);
        if (row.Has("dialog_key")) d.dialogKey = row.Text("dialog_key").Trim();
        if (row.Has("passenger_name")) d.passengerName = row.Text("passenger_name").Trim();
    }

    protected override string[] ToRow(DeliveryDefinition d, ContentImportReport report) => new[]
    {
        d.Id,
        d.item != null ? d.item.Id : "",
        d.originSystem != null ? d.originSystem.Id : "",
        d.source.ToString(),
        d.destinationPort != null ? d.destinationPort.Id : "",
        d.anyPortOfType ? d.destinationPortType.ToString() : "",
        TableCells.Num(d.baseReward),
        TableCells.Num(d.bonusReward),
        TableCells.Num(d.bonusWindowSeconds),
        d.dialogKey,
        d.passengerName,
    };
}

/// <summary>
/// passenger_lines.csv. Columns: id, dialog_key, moment (Boarding, Chatter, Thanks),
/// lines (| variations; tokens {name}, {port}).
/// </summary>
public sealed class PassengerLineTable : ContentTable<PassengerLineDefinition>
{
    public override string FileName => "passenger_lines.csv";
    public override string ContentFolder => "PassengerLines";
    public override string[] Columns => new[] { "id", "dialog_key", "moment", "lines" };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Passenger Lines", priority = 55)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new PassengerLineTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Passenger Lines", priority = 74)]
    private static void ExportMenu() => ContentCsvImporter.Export(new PassengerLineTable());

    protected override void Apply(PassengerLineDefinition p, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        if (row.Has("dialog_key")) p.dialogKey = row.Text("dialog_key").Trim();
        if (row.Has("moment"))
        {
            string text = row.Text("moment").Trim();
            if (Enum.TryParse(text, true, out PassengerLineDefinition.Moment moment) && Enum.IsDefined(typeof(PassengerLineDefinition.Moment), moment))
                p.moment = moment;
            else
                report.Error($"{where}: moment '{text}' isn't Boarding, Chatter or Thanks.", p);
        }
        if (row.Has("lines")) p.lines = row.List("lines");
    }

    protected override string[] ToRow(PassengerLineDefinition p, ContentImportReport report) =>
        new[] { p.Id, p.dialogKey, p.moment.ToString(), JoinList(p.lines, p, "lines", report) };
}
