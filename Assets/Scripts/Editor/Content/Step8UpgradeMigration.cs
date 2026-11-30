using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Step 8: fills UpgradeDefinition's new fields (slot, stats) from the old ShipUpgrade fields (type,
/// numericValue, upgradeData = MiningLaserStats) on assets that don't have them yet. upgrades.csv
/// then sets the tuned values. The old fields stay until the migration is confirmed.
/// </summary>
public static class Step8UpgradeMigration
{
    [MenuItem(ContentEditorUtility.MenuRoot + "Migrate/Step 8 Upgrades (old fields to slot and stats)", priority = 120)]
    public static void RunMenu()
    {
        string report = Run();
        EditorUtility.DisplayDialog("Step 8 upgrade migration", report, "OK");
    }

    public static string Run()
    {
        var log = new StringBuilder();
        int changed = 0;
        foreach (UpgradeDefinition u in ContentEditorUtility.FindAll<UpgradeDefinition>())
        {
            if (u.stats.Count > 0)
            {
                log.AppendLine($"{u.Id}: already has stats; left as is.");
                continue;
            }

            u.slot = InstalledUpgrade.SlotFor(u.type);
            if (u.type == UpgradeDefinition.UpgradeType.Cargo)
                u.stats.Add(new UpgradeStat(StatKeys.CargoUnits, u.numericValue));
            else if (u.type == UpgradeDefinition.UpgradeType.MiningLaser && u.upgradeData is MiningLaserStats laser)
            {
                u.stats.Add(new UpgradeStat(StatKeys.MiningSpeed, laser.miningSpeed));
                u.stats.Add(new UpgradeStat(StatKeys.BeamWobble, laser.beamWobble));
                u.stats.Add(new UpgradeStat(StatKeys.BonusYield, laser.bonusYieldChance));
                u.stats.Add(new UpgradeStat(StatKeys.MaxAsteroidSize, (int)laser.maxAsteriodSizeCapable));
            }
            EditorUtility.SetDirty(u);
            changed++;
            log.AppendLine($"{u.Id}: slot {u.slot}, {u.stats.Count} stat(s) from the old fields.");
        }
        AssetDatabase.SaveAssets();
        log.Insert(0, $"{changed} upgrade(s) migrated. Next: Import CSV > Upgrades, then Ship Hulls.\n\n");
        Debug.Log("[Content] Step 8 upgrade migration\n" + log);
        return log.ToString();
    }
}
