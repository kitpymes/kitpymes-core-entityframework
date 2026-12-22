using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kitpymes.Core.Entities.ShadowProperties;
using Kitpymes.Core.Mediator.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>
    /// Eventos de dominio: se publican una vez, antes de guardar, y sólo se quitan de su entidad cuando lo guardado queda
    /// confirmado. Y los demás ganchos: antes de guardar, traducir el error y nacer inactiva.
    /// </summary>
    [TestClass]
    public class DomainEventsSqliteTests
    {
        private readonly List<string> published = new();

        [TestMethod]
        public async Task Asincrono_PublicaAntesDeGuardarYQuitaLosEventos()
        {
            using var db = new SaveDatabase();
            using var context = Context(db);
            var account = WithEvents("ana@kitpymes.com", "uno", "dos");
            context.Add(account);
            context.Publish = e =>
            {
                Assert.AreEqual(0L, db.Scalar("SELECT COUNT(*) FROM Account"), "Publica después de guardar.");
                return Record(e);
            };

            await context.SaveChangesAsync();
            await context.SaveChangesAsync();

            CollectionAssert.AreEqual(new[] { "uno", "dos" }, published);
            Assert.AreEqual(0, account.DomainEvents.Count);
        }

        [TestMethod]
        public async Task DosEventosIguales_SePublicanLosDosYSeQuitan()
        {
            using var db = new SaveDatabase();
            using var context = Context(db);
            var account = WithEvents("ana@kitpymes.com", "igual", "igual");
            context.Add(account);

            await context.SaveChangesAsync();

            CollectionAssert.AreEqual(new[] { "igual", "igual" }, published);
            Assert.AreEqual(0, account.DomainEvents.Count);
        }

        [TestMethod]
        public async Task EventosQueLevantanEventos_SePublicanTodosYSeGuardaLoQueCambian()
        {
            using var db = new SaveDatabase();
            using var context = Context(db);
            context.Add(WithEvents("ana@kitpymes.com", "alta"));
            context.Publish = e =>
            {
                if (((SomethingHappened)e).What == "alta")
                {
                    context.Add(WithEvents("eva@kitpymes.com", "otra alta"));
                }

                return Record(e);
            };

            await context.SaveChangesWithTransactionAsync();

            CollectionAssert.AreEqual(new[] { "alta", "otra alta" }, published);
            Assert.AreEqual(2L, db.Scalar("SELECT COUNT(*) FROM Account"));
        }

        [TestMethod]
        [DataRow(0, 10)]
        [DataRow(3, 3)]
        public async Task EventosSinFin_ParaEnElTope(int rounds, int expected)
        {
            using var db = new SaveDatabase();
            using var context = rounds == 0
                ? db.NewContext()
                : new ServiceCollection().LoadContext<SaveContext>(o => o.WithOptions(b => b.UseSqlite("DataSource=:memory:")).WithDomainEventsMaxRounds(rounds));
            var account = WithEvents("ana@kitpymes.com", "sin fin");
            context.Add(account);
            context.Publish = async e =>
            {
                await Record(e);
                account.AddDomainEvent(new SomethingHappened("sin fin"));
            };

            var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => context.SaveChangesAsync());

            StringAssert.Contains(exception.Message, $"{expected} vueltas");
            StringAssert.Contains(exception.Message, nameof(SomethingHappened));
            Assert.IsFalse(exception.Message.Contains("sin fin", StringComparison.Ordinal), "Saca los datos del evento.");
            Assert.AreEqual(expected, published.Count);
        }

        [TestMethod]
        public void Tope_MenorQueUno_Lanza()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new EntityFrameworkOptions().WithDomainEventsMaxRounds(0));
            Assert.AreEqual(1, new EntityFrameworkOptions().WithDomainEventsMaxRounds(1).EntityFrameworkSettings.DomainEventsMaxRounds);
        }

        [TestMethod]
        public async Task SinSobrescribir_ConEventos_Lanza()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            context.Add(WithEvents("ana@kitpymes.com", "dato"));

            var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => context.SaveChangesAsync());

            StringAssert.Contains(exception.Message, "PublishDomainEventAsync");
            Assert.IsFalse(exception.Message.Contains("dato", StringComparison.Ordinal), "Saca los datos del evento.");
            Assert.AreEqual(0L, db.Scalar("SELECT COUNT(*) FROM Account"));
        }

        [TestMethod]
        public void Sincrono_ConEventos_LanzaSinGuardar_YSinEllosGuarda()
        {
            using var db = new SaveDatabase();
            using var context = Context(db);
            var account = WithEvents("ana@kitpymes.com", "alta");
            context.Add(account);

            StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChanges()).Message, "ClearDomainEvents");
            Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChangesWithTransaction());
            Assert.IsNull(context.Database.CurrentTransaction);
            Assert.ThrowsExactly<InvalidOperationException>(() => ((DbContext)context).SaveChanges(), "Por DbContext no pasa por el mismo camino.");
            Assert.AreEqual(0, published.Count);

            account.ClearDomainEvents();
            context.SaveChanges();
            Assert.AreEqual(1L, db.Scalar("SELECT COUNT(*) FROM Account"));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task FallaLaBase_ReintentarGuardaLoMismoYNoRepiteEventos(bool transaction)
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("repetida@kitpymes.com"));
            using var context = Context(db);
            var account = WithEvents("repetida@kitpymes.com", "alta");
            context.Add(account);
            Func<Task> save = transaction ? () => context.SaveChangesWithTransactionAsync() : () => context.SaveChangesAsync();
            await Assert.ThrowsExactlyAsync<DbUpdateException>(save);
            Assert.AreEqual(1, account.DomainEvents.Count, "Pierde los eventos de algo que no se guardó.");
            Assert.AreEqual(EntityState.Added, context.Entry(account).State);

            account.Email = "nueva@kitpymes.com";
            await save();

            CollectionAssert.AreEqual(new[] { "alta" }, published);
            Assert.AreEqual(0, account.DomainEvents.Count);
            Assert.AreEqual(2L, db.Scalar("SELECT COUNT(*) FROM Account"));
        }

        [TestMethod]
        public async Task FallaElManejador_ConTransaccion_NoGuardaNada()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            context.Add(WithEvents("ana@kitpymes.com", "alta"));
            context.Publish = _ => throw new NotSupportedException();

            await Assert.ThrowsExactlyAsync<NotSupportedException>(() => context.SaveChangesWithTransactionAsync());

            Assert.IsNull(context.Database.CurrentTransaction);
            Assert.AreEqual(0L, db.Scalar("SELECT COUNT(*) FROM Account"));
        }

        [TestMethod]
        public async Task ErrorDeOtroContextoEnUnManejador_NoSeTraduce()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            context.Add(WithEvents("ana@kitpymes.com", "alta"));
            var foreign = new DbUpdateException("de otro contexto");
            context.Publish = _ => throw foreign;
            context.Translate = _ => new NotSupportedException();

            Assert.AreSame(foreign, await Assert.ThrowsExactlyAsync<DbUpdateException>(() => context.SaveChangesAsync()));
        }

        [TestMethod]
        public async Task ManejadorQueGuardaElMismoContexto_Lanza_YDespuesSePuedeSeguir()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            var account = WithEvents("ana@kitpymes.com", "alta");
            context.Add(account);
            context.Publish = _ => context.SaveChangesAsync();

            StringAssert.Contains((await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => context.SaveChangesAsync())).Message, "ya se está guardando");

            account.ClearDomainEvents();
            context.SaveChanges();
            Assert.AreEqual(1L, db.Scalar("SELECT COUNT(*) FROM Account"));
        }

        [TestMethod]
        public async Task ManejadorQueGuardaElMismoContextoEnSincrono_Lanza()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            var account = WithEvents("ana@kitpymes.com", "alta");
            context.Add(account);
            context.Publish = _ =>
            {
                account.ClearDomainEvents();
                context.SaveChanges();
                return Task.CompletedTask;
            };

            StringAssert.Contains((await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => context.SaveChangesAsync())).Message, "ya se está guardando");
            Assert.AreEqual(0L, db.Scalar("SELECT COUNT(*) FROM Account"));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task FallaElCommit_NoDaNadaPorGuardadoYSePuedeReintentar(bool asincrono)
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext(new FailingCommit());
            var account = new Account("ana@kitpymes.com");
            context.Add(account);

            if (asincrono)
            {
                await Assert.ThrowsExactlyAsync<NotSupportedException>(() => context.SaveChangesWithTransactionAsync());
            }
            else
            {
                Assert.ThrowsExactly<NotSupportedException>(() => context.SaveChangesWithTransaction());
            }

            Assert.AreEqual(EntityState.Added, context.Entry(account).State, "Da por guardado algo que se ha deshecho.");
            Assert.AreEqual(0L, db.Scalar("SELECT COUNT(*) FROM Account"));

            context.SaveChangesWithTransaction();
            Assert.AreEqual(1L, db.Scalar("SELECT COUNT(*) FROM Account"));
        }

        [TestMethod]
        public async Task ElMismoEventoOtraVez_SeVuelveAPublicar()
        {
            using var db = new SaveDatabase();
            using var context = Context(db);
            var plan = new Plan("básico");
            var domainEvent = new SomethingHappened("otra vez");
            plan.AddDomainEvent(domainEvent);
            context.Add(plan);
            await context.SaveChangesAsync();

            plan.AddDomainEvent(domainEvent);
            await context.SaveChangesAsync();

            Assert.AreEqual(2, published.Count);
            Assert.AreEqual(0, plan.DomainEvents.Count);
        }

        [TestMethod]
        public void SinLaSombraEnElModelo_LoDice()
        {
            using var context = new NoShadowContext(new DbContextOptionsBuilder<NoShadowContext>().UseSqlite("DataSource=:memory:").Options);
            context.Entry(new Subscription(new Plan("básico"))).State = EntityState.Deleted;

            var exception = Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChanges());

            StringAssert.Contains(exception.Message, "Subscription no tiene la propiedad DeletedDate");
            StringAssert.Contains(exception.Message, "WithShadowProperties");
        }

        [TestMethod]
        public async Task UnidadDeTrabajo_QuitaLosEventosAlConfirmar()
        {
            using var db = new SaveDatabase();
            using var context = Context(db);
            var unitOfWork = new SaveUnitOfWork(context);
            var plan = new Plan("básico");
            plan.AddDomainEvent(new SomethingHappened("plan"));
            await unitOfWork.OpenTransactionAsync();
            context.Add(plan);
            await context.SaveChangesAsync();
            Assert.AreEqual(1, plan.DomainEvents.Count, "Quita los eventos antes de confirmar.");

            // Borrada, deja de seguirse: sus eventos se quitan igual.
            context.Remove(plan);
            await context.SaveChangesWithTransactionAsync();
            Assert.IsNotNull(context.Database.CurrentTransaction, "Confirma una transacción que no es suya.");
            var account = WithEvents("ana@kitpymes.com", "cuenta");
            context.Add(account);
            await unitOfWork.SaveAsync();

            CollectionAssert.AreEqual(new[] { "plan", "cuenta" }, published);
            Assert.AreEqual(0, plan.DomainEvents.Count);
            Assert.AreEqual(0, account.DomainEvents.Count);
            Assert.AreEqual(1L, db.Scalar("SELECT COUNT(*) FROM Account"));

            account.AddDomainEvent(new SomethingHappened("fuera"));
            await context.SaveChangesAsync();
            Assert.AreEqual(0, account.DomainEvents.Count, "Sigue esperando a una transacción que ya se confirmó.");
        }

        [TestMethod]
        public async Task UnidadDeTrabajoSincrona_QuitaLosEventosAlConfirmarYNoSiFalla()
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("repetida@kitpymes.com"));
            using var context = Context(db);
            var unitOfWork = new SaveUnitOfWork(context);
            var plan = new Plan("básico");
            plan.AddDomainEvent(new SomethingHappened("plan"));
            unitOfWork.OpenTransaction();
            context.Add(plan);
            await context.SaveChangesAsync();
            Assert.AreEqual(1, plan.DomainEvents.Count, "Quita los eventos antes de confirmar.");

            unitOfWork.Save();
            Assert.AreEqual(0, plan.DomainEvents.Count);

            unitOfWork.OpenTransaction();
            plan.AddDomainEvent(new SomethingHappened("otro"));
            await context.SaveChangesAsync();
            context.Add(new Account("repetida@kitpymes.com"));
            Assert.ThrowsExactly<DbUpdateException>(() => unitOfWork.Save());
            Assert.AreEqual(1, plan.DomainEvents.Count, "Quita los eventos de algo que se ha deshecho.");
        }

        [TestMethod]
        public async Task TransaccionDeQuienLlama_SeUsaYNoSeConfirma()
        {
            using var db = new SaveDatabase();
            using var context = Context(db);
            var account = WithEvents("ana@kitpymes.com", "alta");

            using (var transaction = await context.Database.BeginTransactionAsync())
            {
                context.Add(account);
                await context.SaveChangesWithTransactionAsync();
                Assert.AreSame(transaction, context.Database.CurrentTransaction);
                Assert.AreEqual(0, account.DomainEvents.Count);
                await transaction.RollbackAsync();
            }

            Assert.AreEqual(0L, db.Scalar("SELECT COUNT(*) FROM Account"));
        }

        [TestMethod]
        public async Task SinAceptarLosCambios_LosEventosEsperanYNoSeRepiten()
        {
            using var db = new SaveDatabase();
            using var context = Context(db);
            var account = WithEvents("ana@kitpymes.com", "alta");
            context.Add(account);

            Assert.AreEqual(1, await context.SaveChangesAsync(false));

            Assert.AreEqual(EntityState.Added, context.Entry(account).State);
            Assert.AreEqual(1, account.DomainEvents.Count);
            context.ChangeTracker.AcceptAllChanges();
            await context.SaveChangesAsync();
            CollectionAssert.AreEqual(new[] { "alta" }, published);
            Assert.AreEqual(0, account.DomainEvents.Count);
        }

        [TestMethod]
        public async Task OnSaving_VaAntesDeLosEventosYSoloEnElAsincrono()
        {
            using var db = new SaveDatabase();
            using var context = Context(db);
            var account = new Account("ana@kitpymes.com");
            context.Add(account);
            context.Saving = () =>
            {
                account.AddDomainEvent(new SomethingHappened("desde OnSaving"));
                return Task.CompletedTask;
            };

            context.SaveChanges();
            Assert.AreEqual(0, account.DomainEvents.Count);

            await context.SaveChangesAsync();
            CollectionAssert.AreEqual(new[] { "desde OnSaving" }, published);
        }

        [TestMethod]
        public async Task TranslateException_CambiaElErrorEnTodosLosGuardados()
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("repetida@kitpymes.com"));
            using var context = db.NewContext();
            context.Add(new Account("repetida@kitpymes.com"));
            var translated = new NotSupportedException("valor repetido");
            context.Translate = _ => translated;

            Assert.AreSame(translated, Assert.ThrowsExactly<NotSupportedException>(() => context.SaveChanges()));
            Assert.AreSame(translated, Assert.ThrowsExactly<NotSupportedException>(() => context.SaveChangesWithTransaction()));
            Assert.AreSame(translated, await Assert.ThrowsExactlyAsync<NotSupportedException>(() => context.SaveChangesAsync()));
            Assert.AreSame(translated, await Assert.ThrowsExactlyAsync<NotSupportedException>(() => context.SaveChangesWithTransactionAsync()));
            Assert.IsNull(context.Database.CurrentTransaction);
        }

        [TestMethod]
        public void IsActiveOnCreate_False_ConservaLoQueSePuso()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            context.StartsActive = _ => false;
            var active = new Account("activa@kitpymes.com");
            var inactive = new Account("inactiva@kitpymes.com");
            var unset = new Account("sinponer@kitpymes.com");
            context.AddRange(active, inactive, unset);
            context.Entry(active).Property(IActive.IsActive).CurrentValue = true;
            context.Entry(inactive).Property(IActive.IsActive).CurrentValue = false;

            context.SaveChanges();

            Assert.AreEqual("activa@kitpymes.com", db.Scalar("SELECT group_concat(Email) FROM Account WHERE IsActive = 1"));
        }

        [TestMethod]
        public void UsuarioDeOtroTipo_LoDice()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            context.Add(new Account("eva@kitpymes.com"));
            context.UserId = " ";
            StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChanges()).Message, "CurrentUserId");

            context.UserId = "usuario-1";
            context.Add(new Account("ana@kitpymes.com"));

            StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChanges()).Message, "El usuario es String y Account.CreatedUserId es Guid");
        }

        [TestMethod]
        public async Task OpcionesNulas_Lanza()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();

            Assert.ThrowsExactly<ArgumentNullException>(() => context.SaveChanges((SaveOptions)null!));
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => context.SaveChangesAsync((SaveOptions)null!, CancellationToken.None));
        }

        [TestMethod]
        public void Pool_Lanza()
        {
            using var pooled = new ServiceCollection().AddDbContextPool<SaveContextPooled>(o => o.UseSqlite("DataSource=:memory:")).BuildServiceProvider();
            using var scope = pooled.CreateScope();
            StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<SaveContextPooled>()).Message, "pool");

            using var factory = new ServiceCollection().AddPooledDbContextFactory<SaveContextPooled>(o => o.UseSqlite("DataSource=:memory:")).BuildServiceProvider();
            Assert.ThrowsExactly<InvalidOperationException>(() => factory.GetRequiredService<IDbContextFactory<SaveContextPooled>>().CreateDbContext());
        }

        /// <summary>El primer commit falla; los demás, no.</summary>
        private sealed class FailingCommit : Microsoft.EntityFrameworkCore.Diagnostics.DbTransactionInterceptor
        {
            private bool failed;

            public override Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult TransactionCommitting(System.Data.Common.DbTransaction transaction, Microsoft.EntityFrameworkCore.Diagnostics.TransactionEventData eventData, Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult result)
            {
                FailOnce();
                return result;
            }

            public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult> TransactionCommittingAsync(System.Data.Common.DbTransaction transaction, Microsoft.EntityFrameworkCore.Diagnostics.TransactionEventData eventData, Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult result, CancellationToken cancellationToken = default)
            {
                FailOnce();
                return ValueTask.FromResult(result);
            }

            private void FailOnce()
            {
                if (!failed)
                {
                    failed = true;
                    throw new NotSupportedException("falla el commit");
                }
            }
        }

        private static Account WithEvents(string email, params string[] events)
        {
            var account = new Account(email);

            foreach (var domainEvent in events)
            {
                account.AddDomainEvent(new SomethingHappened(domainEvent));
            }

            return account;
        }

        private SaveContext Context(SaveDatabase db)
        {
            var context = db.NewContext();
            context.Publish = Record;
            return context;
        }

        private Task Record(INotification domainEvent)
        {
            published.Add(((SomethingHappened)domainEvent).What);
            return Task.CompletedTask;
        }
    }
}
