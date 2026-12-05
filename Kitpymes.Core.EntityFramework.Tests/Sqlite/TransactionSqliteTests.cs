using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>
    /// Transacciones de la unidad de trabajo y del contexto contra una base de datos de verdad (SQLite): lo confirmado
    /// queda guardado, lo de una transacción que falla se deshace y no queda ninguna transacción abierta.
    /// </summary>
    [TestClass]
    public class TransactionSqliteTests
    {
        [TestMethod]
        public void UnitOfWork_Save_ConTransaccion_ConfirmaYNoDejaTransaccion()
        {
            using var db = new SqliteDatabase();
            using (var context = db.NewContext())
            {
                var unitOfWork = new SqliteUnitOfWork(context);
                unitOfWork.OpenTransaction();
                context.Add(new StaticEntity { Name = "uno" });
                context.SaveChanges();
                context.Add(new StaticEntity { Name = "dos" });
                unitOfWork.Save(useChangeTracker: false);

                Assert.IsNull(unitOfWork.Transaction);
                Assert.IsNull(context.Database.CurrentTransaction, "La transacción confirmada sigue abierta en el contexto.");
            }

            using var other = db.NewContext();
            CollectionAssert.AreEquivalent(new[] { "uno", "dos" }, other.Set<StaticEntity>().Select(x => x.Name).ToArray());
        }

        [TestMethod]
        public async Task UnitOfWork_SaveAsync_ConTransaccion_ConfirmaYNoDejaTransaccion()
        {
            using var db = new SqliteDatabase();
            await using (var context = db.NewContext())
            {
                var unitOfWork = new SqliteUnitOfWork(context);
                await unitOfWork.OpenTransactionAsync();
                context.Add(new StaticEntity { Name = "uno" });
                await context.SaveChangesAsync();
                context.Add(new StaticEntity { Name = "dos" });
                await unitOfWork.SaveAsync(useChangeTracker: false);

                Assert.IsNull(unitOfWork.Transaction);
                Assert.IsNull(context.Database.CurrentTransaction, "La transacción confirmada sigue abierta en el contexto.");
            }

            await using var other = db.NewContext();
            Assert.AreEqual(2, await other.Set<StaticEntity>().CountAsync());
        }

        [TestMethod]
        public void UnitOfWork_Save_QueFalla_DeshaceLaTransaccionYRelanza()
        {
            using var db = new SqliteDatabase();
            GuardarEstatica(db, "repetido");
            using (var context = db.NewContext())
            {
                var unitOfWork = new SqliteUnitOfWork(context);
                unitOfWork.OpenTransaction();
                context.Add(new StaticEntity { Name = "dentro de la transacción" });
                context.SaveChanges();
                context.Add(new StaticEntity { Name = "repetido" });

                Assert.ThrowsExactly<DbUpdateException>(() => unitOfWork.Save(useChangeTracker: false));

                Assert.IsNull(unitOfWork.Transaction);
                Assert.IsNull(context.Database.CurrentTransaction);
            }

            using var other = db.NewContext();
            CollectionAssert.AreEqual(new[] { "repetido" }, other.Set<StaticEntity>().Select(x => x.Name).ToArray(), "Lo guardado dentro de la transacción que falló no se ha deshecho.");
        }

        [TestMethod]
        public async Task UnitOfWork_SaveAsync_QueFalla_DeshaceLaTransaccionYRelanza()
        {
            using var db = new SqliteDatabase();
            GuardarEstatica(db, "repetido");
            await using (var context = db.NewContext())
            {
                var unitOfWork = new SqliteUnitOfWork(context);
                await unitOfWork.OpenTransactionAsync();
                context.Add(new StaticEntity { Name = "dentro de la transacción" });
                await context.SaveChangesAsync();
                context.Add(new StaticEntity { Name = "repetido" });

                await Assert.ThrowsExactlyAsync<DbUpdateException>(() => unitOfWork.SaveAsync(useChangeTracker: false));

                Assert.IsNull(unitOfWork.Transaction);
                Assert.IsNull(context.Database.CurrentTransaction);
            }

            await using var other = db.NewContext();
            CollectionAssert.AreEqual(new[] { "repetido" }, await other.Set<StaticEntity>().Select(x => x.Name).ToArrayAsync(), "Lo guardado dentro de la transacción que falló no se ha deshecho.");
        }

        [TestMethod]
        public void UnitOfWork_OpenTransaction_DosVeces_DeshaceLaPrimera()
        {
            using var db = new SqliteDatabase();
            using (var context = db.NewContext())
            {
                var unitOfWork = new SqliteUnitOfWork(context);
                unitOfWork.OpenTransaction();
                context.Add(new StaticEntity { Name = "de la primera" });
                context.SaveChanges();

                // Al deshacer, EF no deja de seguir la entidad ya guardada (y SQLite repetiría su Id): se limpia.
                context.ChangeTracker.Clear();
                unitOfWork.OpenTransaction();
                context.Add(new StaticEntity { Name = "de la segunda" });
                unitOfWork.Save(useChangeTracker: false);
            }

            using var other = db.NewContext();
            CollectionAssert.AreEqual(new[] { "de la segunda" }, other.Set<StaticEntity>().Select(x => x.Name).ToArray());
        }

        [TestMethod]
        public async Task UnitOfWork_OpenTransactionAsync_DosVeces_DeshaceLaPrimera()
        {
            using var db = new SqliteDatabase();
            await using (var context = db.NewContext())
            {
                var unitOfWork = new SqliteUnitOfWork(context);
                await unitOfWork.OpenTransactionAsync();
                context.Add(new StaticEntity { Name = "de la primera" });
                await context.SaveChangesAsync();

                // Al deshacer, EF no deja de seguir la entidad ya guardada (y SQLite repetiría su Id): se limpia.
                context.ChangeTracker.Clear();
                await unitOfWork.OpenTransactionAsync();
                context.Add(new StaticEntity { Name = "de la segunda" });
                await unitOfWork.SaveAsync(useChangeTracker: false);
            }

            await using var other = db.NewContext();
            CollectionAssert.AreEqual(new[] { "de la segunda" }, other.Set<StaticEntity>().Select(x => x.Name).ToArray());
        }

        [TestMethod]
        public void UnitOfWork_SinTransaccion_QueFalla_NoDejaNadaAbierto()
        {
            using var db = new SqliteDatabase();
            GuardarEstatica(db, "repetido");
            using var context = db.NewContext();
            var unitOfWork = new SqliteUnitOfWork(context);
            context.Add(new StaticEntity { Name = "repetido" });

            Assert.ThrowsExactly<DbUpdateException>(() => unitOfWork.Save(useChangeTracker: false));

            Assert.IsNull(unitOfWork.Transaction);
            Assert.IsNull(context.Database.CurrentTransaction);
        }

        [TestMethod]
        public void Context_SaveChangesWithTransaction_ConfirmaYSePuedeSeguirUsando()
        {
            using var db = new SqliteDatabase();
            using (var context = db.NewContext())
            {
                context.Add(new StaticEntity { Name = "uno" });
                context.SaveChangesWithTransaction();

                // Después se puede abrir otra transacción en el mismo contexto.
                var unitOfWork = new SqliteUnitOfWork(context);
                unitOfWork.OpenTransaction();
                context.Add(new StaticEntity { Name = "dos" });
                unitOfWork.Save(useChangeTracker: false);
            }

            using var other = db.NewContext();
            Assert.AreEqual(2, other.Set<StaticEntity>().Count());
        }

        [TestMethod]
        public async Task Context_SaveChangesWithTransactionAsync_ConfirmaYSePuedeSeguirUsando()
        {
            using var db = new SqliteDatabase();
            await using (var context = db.NewContext())
            {
                context.Add(new StaticEntity { Name = "uno" });
                await context.SaveChangesWithTransactionAsync();

                var unitOfWork = new SqliteUnitOfWork(context);
                await unitOfWork.OpenTransactionAsync();
                context.Add(new StaticEntity { Name = "dos" });
                await unitOfWork.SaveAsync(useChangeTracker: false);
            }

            await using var other = db.NewContext();
            Assert.AreEqual(2, await other.Set<StaticEntity>().CountAsync());
        }

        [TestMethod]
        public void Context_SaveChangesWithTransaction_QueFalla_NoGuardaNadaYRelanza()
        {
            using var db = new SqliteDatabase();
            GuardarEstatica(db, "repetido");
            using (var context = db.NewContext())
            {
                context.Add(new StaticEntity { Name = "junto al error" });
                context.Add(new StaticEntity { Name = "repetido" });

                Assert.ThrowsExactly<DbUpdateException>(() => context.SaveChangesWithTransaction());
                Assert.IsNull(context.Database.CurrentTransaction);
            }

            using var other = db.NewContext();
            CollectionAssert.AreEqual(new[] { "repetido" }, other.Set<StaticEntity>().Select(x => x.Name).ToArray());
        }

        [TestMethod]
        public async Task Context_SaveChangesWithTransactionAsync_QueFalla_NoGuardaNadaYRelanza()
        {
            using var db = new SqliteDatabase();
            GuardarEstatica(db, "repetido");
            await using (var context = db.NewContext())
            {
                context.Add(new StaticEntity { Name = "junto al error" });
                context.Add(new StaticEntity { Name = "repetido" });

                await Assert.ThrowsExactlyAsync<DbUpdateException>(() => context.SaveChangesWithTransactionAsync());
                Assert.IsNull(context.Database.CurrentTransaction);
            }

            await using var other = db.NewContext();
            CollectionAssert.AreEqual(new[] { "repetido" }, await other.Set<StaticEntity>().Select(x => x.Name).ToArrayAsync());
        }

        [TestMethod]
        public void Context_SaveChanges_Guarda()
        {
            using var db = new SqliteDatabase();
            using (var context = db.NewContext())
            {
                context.Add(new StaticEntity { Name = "uno" });
                context.SaveChanges();
            }

            using var other = db.NewContext();
            Assert.AreEqual(1, other.Set<StaticEntity>().Count());
        }

        [TestMethod]
        public async Task Context_SaveChangesAsync_Guarda()
        {
            using var db = new SqliteDatabase();
            await using (var context = db.NewContext())
            {
                context.Add(new StaticEntity { Name = "uno" });
                await context.SaveChangesAsync();
            }

            await using var other = db.NewContext();
            Assert.AreEqual(1, await other.Set<StaticEntity>().CountAsync());
        }

        internal static void GuardarEstatica(SqliteDatabase db, string name)
        {
            using var context = db.NewContext();
            context.Add(new StaticEntity { Name = name });
            context.SaveChanges();
        }
    }
}
