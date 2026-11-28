using System.Collections.Generic;
using System.Globalization;
using UnityEditor;

/// <summary>
/// port_demand.csv: starting market settings per port and item (or item category).
/// Columns: id, port_id, item_id, category_id, price_multiplier, target_stock, max_stock,
/// production_per_hour, consumption_per_hour. Fill item_id or category_id, not both.
/// Empty number cells keep the asset's current value.
/// </summary>
public sealed class PortDemandTable : ContentTable<PortDemandDefinition>
{
    public override string FileName => "port_demand.csv";
    public override string ContentFolder => "PortDemand";
    public override string[] Columns => new[]
    {
        "id", "port_id", "item_id", "category_id", "price_multiplier", "target_stock", "max_stock",
        "production_per_hour", "consumption_per_hour",
    };

    private Dictionary<string, SpacePortDefinition> ports;
    private Dictionary<string, CollectibleItem> items;

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Port Demand", priority = 42)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new PortDemandTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Port Demand", priority = 61)]
    private static void ExportMenu() => ContentCsvImporter.Export(new PortDemandTable());

    protected override void Apply(PortDemandDefinition demand, CsvRow row, ContentImportReport report)
    {
        ports ??= ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<SpacePortDefinition>());
        items ??= ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<CollectibleItem>());
        string where = $"{FileName} row {row.RowNumber}";

        if (row.Has("port_id"))
        {
            string portId = row.Text("port_id").Trim();
            if (ports.TryGetValue(portId, out SpacePortDefinition port))
                demand.port = port;
            else
                report.Error($"{where}: unknown port_id '{portId}'.", demand);
        }

        if (row.Has("item_id"))
        {
            string itemId = row.Text("item_id").Trim();
            if (itemId.Length == 0)
                demand.item = null;
            else if (items.TryGetValue(itemId, out CollectibleItem item))
                demand.item = item;
            else
                report.Error($"{where}: unknown item_id '{itemId}'.", demand);
        }

        if (row.Has("category_id"))
            demand.categoryId = row.Text("category_id").Trim();

        if (demand.item != null && !string.IsNullOrEmpty(demand.categoryId))
            report.Warn($"{where}: has both item_id and category_id; the item wins and category_id is ignored.", demand);
        if (demand.item == null && string.IsNullOrEmpty(demand.categoryId))
            report.Error($"{where}: needs an item_id or a category_id.", demand);

        demand.priceMultiplier = ReadFloat(row, "price_multiplier", demand.priceMultiplier, where, report);
        demand.targetStock = System.Math.Max(1, ReadInt(row, "target_stock", demand.targetStock, where, report));
        demand.maxStock = System.Math.Max(0, ReadInt(row, "max_stock", demand.maxStock, where, report));
        demand.productionPerHour = ReadFloat(row, "production_per_hour", demand.productionPerHour, where, report);
        demand.consumptionPerHour = ReadFloat(row, "consumption_per_hour", demand.consumptionPerHour, where, report);

        if (demand.maxStock > 0 && demand.maxStock < demand.targetStock)
            report.Warn($"{where}: max_stock {demand.maxStock} is below target_stock {demand.targetStock}.", demand);
    }

    protected override string[] ToRow(PortDemandDefinition demand, ContentImportReport report) => new[]
    {
        demand.Id,
        demand.PortId,
        demand.ItemId,
        demand.item != null ? "" : demand.categoryId,
        Num(demand.priceMultiplier),
        demand.targetStock.ToString(CultureInfo.InvariantCulture),
        demand.maxStock.ToString(CultureInfo.InvariantCulture),
        Num(demand.productionPerHour),
        Num(demand.consumptionPerHour),
    };

    private static string Num(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    private float ReadFloat(CsvRow row, string column, float current, string where, ContentImportReport report)
    {
        if (!row.Has(column) || row.Text(column).Trim().Length == 0)
            return current;
        if (row.TryFloat(column, out float value) && value >= 0)
            return value;
        report.Warn($"{where}: {column} '{row.Text(column)}' is not a number of 0 or more; kept {current}.");
        return current;
    }

    private int ReadInt(CsvRow row, string column, int current, string where, ContentImportReport report)
    {
        if (!row.Has(column) || row.Text(column).Trim().Length == 0)
            return current;
        if (row.TryInt(column, out int value) && value >= 0)
            return value;
        report.Warn($"{where}: {column} '{row.Text(column)}' is not a whole number of 0 or more; kept {current}.");
        return current;
    }
}
