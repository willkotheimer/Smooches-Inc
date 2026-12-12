using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SmoochesApp.Auth;
using SmoochesApp.Data;
using SmoochesApp.Models;
using SmoochesApp.Services;
using Xunit;

namespace SmoochesApp.Tests.Services;

/// <summary>Runs only when SMOOCHES_SQL_TEST_CONNECTION points at a scratch database.</summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public const string EnvVar = "SMOOCHES_SQL_TEST_CONNECTION";

    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(EnvVar)))
            Skip = $"Set {EnvVar} to a scratch database with sql/01 + sql/02 applied to run this.";
    }
}

/// <summary>
/// The relink against REAL SQL Server, where foreign keys and transactions exist (the in-memory
/// provider has neither). Guards the Services.Uid -> Users.Uid FK: without ON UPDATE CASCADE
/// (sql/02) and the users-first ordering, the relink fails here.
///
/// Setup (never point this at a database you care about):
///   sqlcmd -S localhost -E -C -i sql/01-create-database.sql   (edited to a scratch DB name)
///   sqlcmd -S localhost -E -C -d SmoochesScratch -i sql/02-entra-relink.sql
///   set SMOOCHES_SQL_TEST_CONNECTION=Server=localhost;Database=SmoochesScratch;Trusted_Connection=True;TrustServerCertificate=True
/// </summary>
public class UserProvisioningSqlServerTests
{
    private record Caller(string Uid, string? Email) : ICurrentUser
    {
        public string? Name => null;
    }

    private static SmoochesDbContext NewDb() => new(new DbContextOptionsBuilder<SmoochesDbContext>()
        .UseSqlServer(Environment.GetEnvironmentVariable(SqlServerFactAttribute.EnvVar)).Options);

    [SqlServerFact]
    public async Task Relink_succeeds_on_sql_server_with_the_services_foreign_key()
    {
        var run = Guid.NewGuid().ToString("N")[..10];
        var (willUid, rachUid) = ($"FbWill{run}", $"FbRach{run}");
        var (willEmail, rachEmail) = ($"will-{run}@example.com", $"rach-{run}@example.com");
        var (willOid, rachOid) = (Guid.NewGuid().ToString(), Guid.NewGuid().ToString());

        await using (var db = NewDb())
        {
            db.Users.AddRange(
                new User { UsersKey = $"u1{run}", Uid = willUid, Email = willEmail, Name = "Will" },
                new User { UsersKey = $"u2{run}", Uid = rachUid, Email = rachEmail, Name = "Rach" });
            await db.SaveChangesAsync();
            db.Services.AddRange(
                new Service { ServicesKey = $"s1{run}", Uid = willUid, Name = "Coffee" },
                new Service { ServicesKey = $"s2{run}", Uid = rachUid, Name = "Dishes" });
            await db.SaveChangesAsync();
            db.Todos.Add(new ToDo { TodosKey = $"t1{run}", Uid = rachUid, RequesterId = willUid, TaskId = $"s2{run}" });
            db.UserJoins.Add(new UserJoin { UserJoinsKey = $"j1{run}", User1FBKey = willUid, User2FBKey = rachUid, Confirm = true });
            await db.SaveChangesAsync();
        }

        try
        {
            // Each partner signs in once, in separate requests (fresh contexts), like the real app.
            await using (var db = NewDb())
                await new UserProvisioningService(db, new Caller(willOid, willEmail), NullLogger<UserProvisioningService>.Instance).ProvisionAsync(null);
            await using (var db = NewDb())
                await new UserProvisioningService(db, new Caller(rachOid, rachEmail), NullLogger<UserProvisioningService>.Instance).ProvisionAsync(null);

            await using var check = NewDb();
            Assert.Equal(willOid, (await check.Services.SingleAsync(s => s.ServicesKey == $"s1{run}")).Uid);
            Assert.Equal(rachOid, (await check.Services.SingleAsync(s => s.ServicesKey == $"s2{run}")).Uid);

            var todo = await check.Todos.SingleAsync(t => t.TodosKey == $"t1{run}");
            Assert.Equal(rachOid, todo.Uid);
            Assert.Equal(willOid, todo.RequesterId);

            var join = await check.UserJoins.SingleAsync(j => j.UserJoinsKey == $"j1{run}");
            Assert.Equal((willOid, rachOid), (join.User1FBKey, join.User2FBKey));
            Assert.Equal(willUid, (await check.Users.SingleAsync(u => u.UsersKey == $"u1{run}")).LegacyFirebaseUid);
        }
        finally
        {
            await using var cleanup = NewDb();
            await cleanup.Todos.Where(t => t.TodosKey == $"t1{run}").ExecuteDeleteAsync();
            await cleanup.UserJoins.Where(j => j.UserJoinsKey == $"j1{run}").ExecuteDeleteAsync();
            await cleanup.Services.Where(s => s.ServicesKey.EndsWith(run)).ExecuteDeleteAsync();
            await cleanup.Users.Where(u => u.UsersKey.EndsWith(run)).ExecuteDeleteAsync();
        }
    }
}
