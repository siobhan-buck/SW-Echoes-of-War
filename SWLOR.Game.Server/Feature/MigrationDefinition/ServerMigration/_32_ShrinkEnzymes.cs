using SWLOR.Game.Server.Service.MigrationService;

namespace SWLOR.Game.Server.Feature.MigrationDefinition.ServerMigration;

/// <summary>Updates stored enzyme sizes, building inventory icons and Sandstorm Gaderffii looks in one pass.</summary>
public sealed class _32_ShrinkEnzymes : IServerMigration
{
    public int Version => 32;
    public MigrationExecutionType ExecutionType => MigrationExecutionType.PostCacheLoad;

    public void Migrate() => StoredItemSweep.MigrateEnzymes(Version);
}
