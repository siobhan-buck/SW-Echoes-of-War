using System;
using System.Numerics;
using System.Threading;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json.Nodes;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SWLOR.Game.Server.Entity;
using SWLOR.Game.Server.Service;
using SWLOR.Game.Server.Service.DBService;
using SWLOR.Game.Server.Service.MigrationService;
using SWLOR.NWN.API.NWNX;
using SWLOR.NWN.API.NWScript.Enum;

namespace SWLOR.Game.Server.Feature.MigrationDefinition.ServerMigration;

/// <summary>
/// Removes the deprated fields and ensures default values for the new fields
/// </summary>
public sealed class _31_MigrateLayoutEntriesToFullData : IServerMigration
{
    public int Version => 31;
    public MigrationExecutionType ExecutionType => MigrationExecutionType.PostCacheLoad;

    public void Migrate()
    {
        var progress = new ServerMigrationProgress(Version, ServerMigrationProgress.CountRecords<DMAreaPlaceableLayout>());
        var count = progress.BeginSection<DMAreaPlaceableLayout>();
        if (count > 0)
        {
            foreach(var json in DB.SearchRawJson(new DBQuery<DMAreaPlaceableLayout>()))
            {
                JToken raw = JObject.Parse(json);
                JArray entriesToken = raw[nameof(DMAreaPlaceableLayout.Entries)]?.Value<JArray>();
                // var migratedEntries = new JArray();
                foreach(JToken entryToken in entriesToken)
                {
                    // remove scale as it is now handled in serialization data
                    entryToken["Scale"]?.Remove();
                }
                // now, can deserialize into object
                var layout = raw.ToObject<DMAreaPlaceableLayout>();

                var area = GetAreaFromResref(layout.AreaResref);
                if (area == OBJECT_INVALID)
                {
                    progress.RecordProcessed(false);
                    continue;
                }

                foreach (var entry in layout.Entries)
                {
                    var location = Location(area, new Vector3(entry.X, entry.Y, entry.Z), entry.Facing);
                    var spawn = CreateObject(entry.Type, entry.Resref, location);

                    if (!string.IsNullOrWhiteSpace(entry.Tag))
                        SetTag(spawn, entry.Tag);

                    if (ObjectType.Creature == entry.Type)
                    {
                        Spawn.PrepareDMSpawnedCreature(spawn);
                        DMActions.MakeInventoryUndroppable(spawn);
                    }
                    ObjectPlugin.SetPosition(spawn, new Vector3(entry.X, entry.Y, entry.Z));
                    AssignCommand(spawn, () => SetFacing(entry.Facing));
                    // give time for the command to execute
                    Thread.Sleep(100);

                    var data = ObjectPlugin.Serialize(spawn);
                    entry.Data = data;
                }

                // var deserialized = ObjectPlugin.Deserialize(dbCreature.Data);
                // SetLocalInt(deserialized, "DM_SPAWNED_OBJECT", 1);

                // var serialized = ObjectPlugin.Serialize(deserialized);
                // dbCreature.Data = serialized;
                // // var updated = new DMCreature(dbCreature.Name, dbCreature.Tag, serialized);
                // DB.Set(dbCreature);

                // DestroyObject(deserialized);

                DB.Set(layout);
                progress.RecordProcessed(true);
            }
        }
        progress.FinishSection();
    }

    private uint GetAreaFromResref(string resref)
    {
        var area = GetFirstArea();
        while (GetIsObjectValid(area))
        {
            if (GetResRef(area) == resref)
                return area;
            area = GetNextArea();
        }
        return OBJECT_INVALID;
    }
}
