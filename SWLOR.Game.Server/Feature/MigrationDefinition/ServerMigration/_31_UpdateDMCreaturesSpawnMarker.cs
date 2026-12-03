using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SWLOR.Game.Server.Entity;
using SWLOR.Game.Server.Service;
using SWLOR.Game.Server.Service.DBService;
using SWLOR.Game.Server.Service.MigrationService;
using SWLOR.NWN.API.NWNX;

namespace SWLOR.Game.Server.Feature.MigrationDefinition.ServerMigration;

/// <summary>
/// Adds the spawned by DM marker to all data in the DM Creature Manager
/// </summary>
public sealed class _31_UpdateDMCreaturesSpawnMarker : IServerMigration
{
    public int Version => 31;
    public MigrationExecutionType ExecutionType => MigrationExecutionType.PostCacheLoad;

    public void Migrate()
    {
        var progress = new ServerMigrationProgress(Version, ServerMigrationProgress.CountRecords<DMCreature>());
        var count = progress.BeginSection<DMCreature>();
        if (count > 0)
        {
            foreach(var dbCreature in DB.Search(new DBQuery<DMCreature>()))
            {
                var deserialized = ObjectPlugin.Deserialize(dbCreature.Data);
                SetLocalInt(deserialized, "DM_SPAWNED_OBJECT", 1);

                var serialized = ObjectPlugin.Serialize(deserialized);
                dbCreature.Data = serialized;
                // var updated = new DMCreature(dbCreature.Name, dbCreature.Tag, serialized);
                DB.Set(dbCreature);

                DestroyObject(deserialized);
                progress.RecordProcessed(true);
            }
        }
        progress.FinishSection();
    }
}
