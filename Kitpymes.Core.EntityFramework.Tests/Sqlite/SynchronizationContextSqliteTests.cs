using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>
    /// Las operaciones asíncronas no vuelven al contexto de sincronización de quien llama (ConfigureAwait(false)):
    /// volver a él bloquea las aplicaciones con un único hilo de interfaz si esperan el resultado.
    /// </summary>
    /// <remarks>
    /// SQLite completa todo de forma síncrona; un interceptor retrasa sólo el paso que se prueba, y un contexto de
    /// sincronización cuenta las veces que alguien vuelve a él. Retrasar los comandos no sirve: con un comando
    /// asíncrono, EF Core vuelve una vez al contexto por su cuenta (visto en SaveChangesAsync y ToListAsync), así que
    /// el ConfigureAwait de las consultas y del guardado sin transacción queda sin medir.
    /// </remarks>
    [TestClass]
    public class SynchronizationContextSqliteTests
    {
        public enum Step
        {
            Begin,
            Commit,
            Close,
        }

        [TestMethod]
        [DataRow(Step.Begin)]
        [DataRow(Step.Commit)]
        public void Context_SaveChangesWithTransactionAsync_NoVuelveAlContexto(Step step)
        {
            using var db = new SqliteFileDatabase();
            using var context = db.NewContext(new Delay(step));
            context.Add(new StaticEntity { Name = "uno" });

            Assert.AreEqual(0, Posts(() => context.SaveChangesWithTransactionAsync()), $"Vuelve al contexto tras {step}.");
        }

        [TestMethod]
        public void Context_SaveChangesWithTransactionAsync_Falla_NoVuelveAlContexto()
        {
            using var db = new SqliteFileDatabase();
            using var context = WithDuplicate(db, new Delay(Step.Close));

            Assert.AreEqual(0, Posts(() => IgnoreUpdateException(context.SaveChangesWithTransactionAsync())));
        }

        [TestMethod]
        [DataRow(Step.Commit)]
        public void UnitOfWork_SaveAsync_NoVuelveAlContexto(Step step)
        {
            using var db = new SqliteFileDatabase();
            using var context = db.NewContext(new Delay(step));
            var unitOfWork = new SqliteUnitOfWork(context);
            unitOfWork.OpenTransaction();
            context.Add(new StaticEntity { Name = "uno" });

            Assert.AreEqual(0, Posts(() => unitOfWork.SaveAsync(useChangeTracker: false)), $"Vuelve al contexto tras {step}.");
        }

        [TestMethod]
        public void UnitOfWork_OpenTransactionAsync_NoVuelveAlContexto()
        {
            using var db = new SqliteFileDatabase();
            using var context = db.NewContext(new Delay(Step.Begin));
            var unitOfWork = new SqliteUnitOfWork(context);

            Assert.AreEqual(0, Posts(() => unitOfWork.OpenTransactionAsync()));
        }

        [TestMethod]
        public void UnitOfWork_SaveAsync_Falla_NoVuelveAlContexto()
        {
            using var db = new SqliteFileDatabase();
            using var context = WithDuplicate(db, new Delay(Step.Close));
            var unitOfWork = new SqliteUnitOfWork(context);
            unitOfWork.OpenTransaction();

            Assert.AreEqual(0, Posts(() => IgnoreUpdateException(unitOfWork.SaveAsync(useChangeTracker: false))));
        }

        // Ejecuta la acción con un contexto de sincronización propio y cuenta las veces que se vuelve a él.
        private static int Posts(Func<Task> action)
        {
            var counting = new CountingSynchronizationContext();
            var previous = SynchronizationContext.Current;
            Task task;
            SynchronizationContext.SetSynchronizationContext(counting);

            try
            {
                task = action();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            task.GetAwaiter().GetResult();
            return counting.Posts;
        }

        private static async Task IgnoreUpdateException(Task task)
        {
            try
            {
                await task.ConfigureAwait(false);
                Assert.Fail("Guardar un nombre repetido no falla.");
            }
            catch (DbUpdateException)
            {
            }
        }

        // Contexto con la conexión abierta por quien llama y un nombre repetido pendiente: al fallar, cerrarla es asíncrono.
        private static SqliteContext WithDuplicate(SqliteFileDatabase db, IInterceptor interceptor)
        {
            using (var seed = db.NewContext())
            {
                seed.Add(new StaticEntity { Name = "repetido" });
                seed.SaveChanges();
            }

            var context = db.NewContext(interceptor);
            context.Database.OpenConnection();
            context.Add(new StaticEntity { Name = "repetido" });
            return context;
        }

        private sealed class CountingSynchronizationContext : SynchronizationContext
        {
            private int posts;

            public int Posts => Volatile.Read(ref posts);

            public override void Post(SendOrPostCallback d, object? state)
            {
                Interlocked.Increment(ref posts);
                ThreadPool.QueueUserWorkItem(_ => d(state));
            }
        }

        // Hace asíncrono un único paso: el resto sigue completándose de forma síncrona, como en SQLite.
        private sealed class Delay(Step step) : IDbTransactionInterceptor, IDbConnectionInterceptor
        {
            public async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(DbConnection connection, TransactionStartingEventData eventData, InterceptionResult<DbTransaction> result, CancellationToken cancellationToken = default)
            {
                await Wait(Step.Begin).ConfigureAwait(false);
                return result;
            }

            public async ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
            {
                await Wait(Step.Commit).ConfigureAwait(false);
                return result;
            }

            public async ValueTask<InterceptionResult> ConnectionClosingAsync(DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
            {
                await Wait(Step.Close).ConfigureAwait(false);
                return result;
            }

            private Task Wait(Step current) => current == step ? Task.Delay(5) : Task.CompletedTask;
        }
    }
}
