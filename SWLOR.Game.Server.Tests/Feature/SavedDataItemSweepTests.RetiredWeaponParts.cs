#nullable enable
using System.Text.Json;
using FluentAssertions;
using NUnit.Framework;
using SWLOR.Game.Server.Feature.AppearanceDefinition.ItemAppearance;
using SWLOR.Game.Server.Feature.MigrationDefinition;
using SWLOR.Game.Server.Feature.MigrationDefinition.ServerMigration;
using SWLOR.NWN.API.NWScript.Enum.Item;

namespace SWLOR.Game.Server.Tests.Feature;

public partial class SavedDataItemSweepTests
{
    private static object RememberedPart(AppearanceWeapon part, int editorId) =>
        Node(0, Text("Name", WeaponOriginalParts.VariablePrefix + (int)part), Scalar(4, "Type", 1), Scalar(5, "Value", editorId));

    [Test]
    public void RetiredWeaponParts_ReplacementsAreOfferedAndRetiredPartsAreNot()
    {
        var greatsword = new GreatSwordAppearanceDefinition();
        foreach (var ((baseItem, part, retired), replacement) in RetiredWeaponParts.Replacements)
        {
            baseItem.Should().Be(BaseItem.GreatSword);
            var offered = part switch
            {
                AppearanceWeapon.Bottom => greatsword.BottomParts,
                AppearanceWeapon.Middle => greatsword.MiddleParts,
                _ => greatsword.TopParts,
            };
            offered.Should().Contain(RetiredWeaponParts.EditorId(replacement)).And.NotContain(RetiredWeaponParts.EditorId(retired));
        }
    }

    /// <summary>New copies take their parts from the blueprint, so no blueprint may bring a retired part back.</summary>
    [Test]
    public void RetiredWeaponParts_NoBlueprintUsesThem()
    {
        static int SavedPart(JsonElement root, string label) =>
            root.TryGetProperty("x" + label, out var extended) ? extended.GetProperty("value").GetInt32()
            : root.TryGetProperty(label, out var field) ? field.GetProperty("value").GetInt32() : 0;

        foreach (var path in Directory.EnumerateFiles(Path.Combine(FindRepositoryRoot(), "Module", "uti"), "*.uti.json"))
        {
            using var uti = JsonDocument.Parse(File.ReadAllBytes(path));
            var root = uti.RootElement;
            var baseItem = (BaseItem)root.GetProperty("BaseItem").GetProperty("value").GetInt32();
            foreach (var ((type, part, retired), _) in RetiredWeaponParts.Replacements)
                if (type == baseItem)
                    SavedPart(root, "ModelPart" + ((int)part + 1)).Should().NotBe(retired, Path.GetFileName(path));
        }
    }
}
