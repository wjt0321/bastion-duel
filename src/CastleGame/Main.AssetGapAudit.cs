using System.Text.Json;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

public partial class Main
{
    private string? _assetGapAuditDirectory;

    /// <summary>
    /// Read-only asset/skill-icon audit (--asset-gap-audit=&lt;dir&gt;). Uses the real
    /// GameDataLoader definitions and ProductionHudCatalog.BuildUnitSkillItems so
    /// reported icon buckets and portrait coverage match what cards render.
    /// </summary>
    private async Task RunAssetGapAuditAsync(string directory)
    {
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            Directory.CreateDirectory(directory);
            var units = _gameData.Units.Values.OrderBy(u => u.Id, StringComparer.Ordinal).ToList();
            var missingHeadUnits = new List<string>();
            var missingFullUnits = new List<string>();
            var fallbackUnits = new List<Dictionary<string, object>>();

            var iconCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            var fallbackExamples = new HashSet<string>(StringComparer.Ordinal);
            var totalSkillItems = 0;
            var semanticToIcon = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in UiIconSemantics.Map)
            {
                semanticToIcon[pair.Value] = pair.Key;
            }

            foreach (var def in units)
            {
                if (!PortraitLibrary.HasPortrait(def.Id) || PortraitLibrary.GetHead(def.Id, 32) is null)
                {
                    missingHeadUnits.Add(def.Id);
                }

                if (PortraitLibrary.GetFull(def.Id, 32) is null)
                {
                    missingFullUnits.Add(def.Id);
                }

                var items = ProductionHudCatalog.BuildUnitSkillItems(def);
                var unitFallback = new List<string>();
                foreach (var item in items)
                {
                    totalSkillItems++;
                    iconCounts[item.IconKey] = iconCounts.GetValueOrDefault(item.IconKey) + 1;
                    if (item.IconKey == UiIconSemantics.Map["skill_fallback"])
                    {
                        var label = string.IsNullOrEmpty(item.Name) ? item.Summary : item.Name + "：" + item.Summary;
                        unitFallback.Add(label);
                        if (fallbackExamples.Count < 80)
                        {
                            fallbackExamples.Add(label);
                        }
                    }
                }

                if (unitFallback.Count > 0)
                {
                    fallbackUnits.Add(new Dictionary<string, object>
                    {
                        ["unitId"] = def.Id,
                        ["name"] = ZhHans.Simplify(def.Name),
                        ["fallbackCount"] = unitFallback.Count,
                        ["fallbackClauses"] = unitFallback,
                    });
                }
            }

            var iconSummary = iconCounts
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new Dictionary<string, object>
                {
                    ["iconKey"] = kv.Key,
                    ["semanticKey"] = semanticToIcon.GetValueOrDefault(kv.Key, "status_chip_or_direct"),
                    ["count"] = kv.Value,
                })
                .ToList();

            var report = new Dictionary<string, object?>
            {
                ["unitsTotal"] = units.Count,
                ["unitsMissingLoadableHeadPortrait"] = missingHeadUnits,
                ["unitsMissingLoadableFullPortrait"] = missingFullUnits,
                ["portraitAliasCount"] = PortraitLibrary.AliasCount,
                ["placeholderIconKey"] = UiIconSemantics.PlaceholderIconKey,
                ["unmappedSemanticsEncountered"] = UiIconSemantics.MissingSemantics.OrderBy(x => x, StringComparer.Ordinal).ToList(),
                ["totalUnitSkillItems"] = totalSkillItems,
                ["skillFallbackIconKey"] = UiIconSemantics.Map["skill_fallback"],
                ["skillFallbackTotalClauses"] = iconCounts.GetValueOrDefault(UiIconSemantics.Map["skill_fallback"]),
                ["unitsWithSkillFallback"] = fallbackUnits.Count,
                ["skillFallbackDistinctSummaries"] = fallbackExamples.Count,
                ["skillFallbackExampleClauses"] = fallbackExamples.OrderBy(x => x, StringComparer.Ordinal).ToList(),
                ["skillIconBuckets"] = iconSummary,
                ["skillFallbackByUnit"] = fallbackUnits,
            };

            var options = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
            var outPath = Path.Combine(directory, "engine_audit.json");
            await System.IO.File.WriteAllTextAsync(outPath, JsonSerializer.Serialize(report, options));
            GD.Print($"[BastionDuel] ASSET_GAP_AUDIT_OK units={units.Count} missingHead={missingHeadUnits.Count} missingFull={missingFullUnits.Count} skillItems={totalSkillItems} skillFallback={iconCounts.GetValueOrDefault(UiIconSemantics.Map["skill_fallback"])} unitsWithFallback={fallbackUnits.Count} unmappedSemantics={UiIconSemantics.MissingSemantics.Count} path={outPath}");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[BastionDuel] ASSET_GAP_AUDIT_FAILED: {ex}");
            GetTree().Quit(1);
        }
    }
}
