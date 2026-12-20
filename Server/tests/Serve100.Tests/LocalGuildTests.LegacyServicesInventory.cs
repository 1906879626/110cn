using MySqlConnector;
using Serve100.Infrastructure.Storage;

namespace Serve100.Tests;

internal static partial class LocalGuildTests
{
    // RemoveProgressSql restores the medal check only. Restore the inventory checks
    // from before format 12 in place, retaining all rows and identity triggers.
    internal static async Task RestoreServicesInventoryAsync(MySqlConnection db,CancellationToken token)
    {
        using var command=db.CreateCommand();
        command.CommandText=PublishedChecks("local_item_assets",5,11)+PublishedChecks("local_weapon_assets",1,8,9,16);
        await command.ExecuteNonQueryAsync(token);
        command.CommandText="UPDATE s9a1_storage_state SET format_version=11 WHERE singleton=1";
        Check.Equal(1,await command.ExecuteNonQueryAsync(token));
        foreach(string name in new[]{"local_item_assets","local_weapon_assets"})
            await MySqlSchemaValidator.ValidateTableAsync(db,MySqlSchemaDefinition.PreGuildProgressLocalEntry.Single(t=>t.Name==name),token);
    }
}
