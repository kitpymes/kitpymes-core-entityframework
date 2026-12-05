using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>
    /// Si guardar con transacción falla, la conexión queda cerrada aunque quien llama la hubiera abierto: no se queda
    /// una conexión abierta con una transacción a medias.
    /// </summary>
    [TestClass]
    public class ConnectionSqliteTests
    {
        [TestMethod]
        public void Context_SaveChangesWithTransaction_Falla_CierraLaConexion()
        {
            using var db = new SqliteFileDatabase();
            using var context = ConDuplicado(db);

            Assert.ThrowsExactly<DbUpdateException>(() => context.SaveChangesWithTransaction());

            Assert.AreEqual(ConnectionState.Closed, context.Database.GetDbConnection().State, "La conexión sigue abierta.");
        }

        [TestMethod]
        public async Task Context_SaveChangesWithTransactionAsync_Falla_CierraLaConexion()
        {
            using var db = new SqliteFileDatabase();
            using var context = ConDuplicado(db);

            await Assert.ThrowsExactlyAsync<DbUpdateException>(() => context.SaveChangesWithTransactionAsync());

            Assert.AreEqual(ConnectionState.Closed, context.Database.GetDbConnection().State, "La conexión sigue abierta.");
        }

        [TestMethod]
        public void UnitOfWork_Save_Falla_CierraLaConexion()
        {
            using var db = new SqliteFileDatabase();
            using var context = ConDuplicado(db);
            var unitOfWork = new SqliteUnitOfWork(context);
            unitOfWork.OpenTransaction();

            Assert.ThrowsExactly<DbUpdateException>(() => unitOfWork.Save(useChangeTracker: false));

            Assert.AreEqual(ConnectionState.Closed, context.Database.GetDbConnection().State, "La conexión sigue abierta.");
            Assert.IsNull(context.Database.CurrentTransaction, "La transacción sigue abierta.");
        }

        [TestMethod]
        public async Task UnitOfWork_SaveAsync_Falla_CierraLaConexion()
        {
            using var db = new SqliteFileDatabase();
            using var context = ConDuplicado(db);
            var unitOfWork = new SqliteUnitOfWork(context);
            await unitOfWork.OpenTransactionAsync();

            await Assert.ThrowsExactlyAsync<DbUpdateException>(() => unitOfWork.SaveAsync(useChangeTracker: false));

            Assert.AreEqual(ConnectionState.Closed, context.Database.GetDbConnection().State, "La conexión sigue abierta.");
            Assert.IsNull(context.Database.CurrentTransaction, "La transacción sigue abierta.");
        }

        [TestMethod]
        public void UnitOfWork_Save_Confirma_YLaSiguienteTransaccionEmpiezaLimpia()
        {
            using var db = new SqliteFileDatabase();
            using var context = db.NewContext();
            var unitOfWork = new SqliteUnitOfWork(context);
            unitOfWork.OpenTransaction();
            context.Add(new StaticEntity { Name = "uno" });
            unitOfWork.Save(useChangeTracker: false);

            unitOfWork.OpenTransaction();
            context.Add(new StaticEntity { Name = "dos" });
            unitOfWork.Save(useChangeTracker: false);

            using var other = db.NewContext();
            Assert.AreEqual(2, other.Set<StaticEntity>().Count());
        }

        // Contexto con la conexión abierta por quien llama y un nombre repetido pendiente de guardar.
        private static SqliteContext ConDuplicado(SqliteFileDatabase db)
        {
            using (var seed = db.NewContext())
            {
                seed.Add(new StaticEntity { Name = "repetido" });
                seed.SaveChanges();
            }

            var context = db.NewContext();
            context.Database.OpenConnection();
            context.Add(new StaticEntity { Name = "repetido" });
            return context;
        }
    }
}
