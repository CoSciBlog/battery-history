using BatteryHistory.Application;
using Microsoft.Extensions.DependencyInjection;

namespace BatteryHistory.Persistence;

public static class PersistenceServices
{
    public static IServiceCollection AddBatteryHistoryDatabase(this IServiceCollection services) =>
        services.AddSingleton(provider =>
        {
            var paths = provider.GetRequiredService<StoragePaths>();
            return new SqliteDatabase(paths.DatabaseFile, paths.Backups);
        })
            .AddSingleton<SqliteHistoryStore>()
            .AddSingleton<IHistoryStore>(provider => provider.GetRequiredService<SqliteHistoryStore>());
}
