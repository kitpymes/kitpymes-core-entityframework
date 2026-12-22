using System;
using System.Linq;
using System.Threading.Tasks;
using Kitpymes.Core.Entities.ShadowProperties;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>
    /// Qué se borra de verdad, qué sólo se marca y qué pasa con lo que cuelga de ello. Los dos fallos de partida (las
    /// suscripciones de un plan y los registros de una cuenta) dan lo mismo contra SQL Server.
    /// </summary>
    [TestClass]
    public class DeleteSqliteTests
    {
        [TestMethod]
        [DataRow(DeleteBehavior.Cascade)]
        [DataRow(DeleteBehavior.ClientCascade)]
        public void Modelo_BorradoLogicoEnCascadaDesdeUnoFisico_Lanza(DeleteBehavior behavior)
        {
            using var context = new CascadeContext(new DbContextOptionsBuilder<CascadeContext>().UseSqlite("DataSource=:memory:").WithoutModelCache().Options, behavior);

            // Borrar un plan borraría en la base las suscripciones de todos los inquilinos, cargadas o no.
            var exception = Assert.ThrowsExactly<InvalidOperationException>(() => _ = context.Model);

            StringAssert.Contains(exception.Message, nameof(Subscription));
            StringAssert.Contains(exception.Message, nameof(Plan));
            StringAssert.Contains(exception.Message, nameof(DeleteBehavior.Restrict));
        }

        [TestMethod]
        public void BorradoFisico_ConDependientesDeBorradoLogicoSinCargar_LoImpideLaBase()
        {
            using var db = new SaveDatabase();
            db.Seed(new Subscription(new Plan("básico")));

            using (var context = db.NewContext())
            {
                context.Remove(context.Set<Plan>().Single());
                Assert.ThrowsExactly<DbUpdateException>(() => context.SaveChanges());
            }

            Assert.AreEqual(1L, db.Scalar("SELECT COUNT(*) FROM Subscription"), "Borrar el plan ha borrado la suscripción.");
            Assert.AreEqual(1L, db.Scalar("SELECT COUNT(*) FROM 'Plan'"));
        }

        [TestMethod]
        public async Task BorradoLogico_ConRegistrosDeClaveOpcionalCargados_NoLosDejaSinDueno()
        {
            using var db = new SaveDatabase();
            var account = new Account("ana@kitpymes.com");
            account.Logs.Add(new AccountLog("entró"));
            account.Logs.Add(new AccountLog("salió"));
            db.Seed(account);

            using (var context = db.NewContext())
            {
                var loaded = context.Set<Account>().Include(x => x.Logs).Single();
                loaded.Logs[0].Text = "cambiado antes de borrar";
                context.Remove(loaded);
                await context.SaveChangesAsync();
            }

            using var check = db.NewContext();
            Assert.AreEqual(1, check.Set<Account>().Count(), "El borrado lógico ha borrado la fila.");
            Assert.AreEqual(2, check.Set<AccountLog>().Count(x => x.AccountId == account.Id), "Los registros se han quedado sin dueño.");
            Assert.AreEqual(1, check.Set<AccountLog>().Count(x => x.Text == "cambiado antes de borrar"), "Pierde lo que se cambió en el registro.");
        }

        [TestMethod]
        public void BorradoLogico_ConservaLosTiposPropiosYLosDependientesCargados()
        {
            using var db = new SaveDatabase();
            var account = SaveDatabase.FullAccount();
            var membership = new Membership(new Group("ventas"));
            membership.Notes.Add(new MembershipNote("nota"));
            account.Memberships.Add(membership);
            db.Seed(account);

            using (var context = db.NewContext())
            {
                var loaded = context.Set<Account>().Include(x => x.Memberships).ThenInclude(x => x.Notes).Single();
                context.Set<Group>().Load();
                context.Remove(loaded);
                context.SaveChanges();
            }

            using var check = db.NewContext();
            var stored = check.Set<Account>().Include(x => x.Memberships).ThenInclude(x => x.Notes).Single();
            var entry = check.Entry(stored);
            Assert.AreEqual(true, entry.Property(IDelete.IsDelete).CurrentValue);
            Assert.AreEqual(false, entry.Property(IActive.IsActive).CurrentValue);
            Assert.AreEqual(SaveDatabase.UserId, entry.Property(IAuditedDeletion.DeletedUserId).CurrentValue);
            Assert.IsNotNull(entry.Property(IAuditedDeletion.DeletedDate).CurrentValue);
            Assert.IsNull(entry.Property(IAuditedModification.ModifiedDate).CurrentValue, "Un borrado no es una modificación.");
            Assert.AreEqual("Ana", stored.Name?.First, "Vacía el tipo propio.");
            Assert.AreEqual("A", stored.Name?.Initials?.Value, "Vacía el tipo propio anidado.");
            Assert.AreEqual("600", stored.Contact?.Phone, "Borra el tipo propio con tabla.");
            Assert.AreEqual(2, stored.Tags.Count, "Borra la colección de tipos propios.");
            Assert.AreEqual(1, stored.Memberships.Count, "Borra una fila de unión de algo que sólo se marca.");
            Assert.AreEqual(1, stored.Memberships[0].Notes.Count, "Borra lo que cuelga de un dependiente devuelto.");
        }

        [TestMethod]
        public void BorradoLogico_GuardaLoQueSeCambioAntesDeBorrar()
        {
            using var db = new SaveDatabase();
            db.Seed(SaveDatabase.FullAccount());

            using (var context = db.NewContext())
            {
                var account = context.Set<Account>().Single();
                account.Email = "otra@kitpymes.com";
                account.Contact!.Phone = "700";
                context.Remove(account);
                context.SaveChanges();
            }

            Assert.AreEqual("otra@kitpymes.com", db.Scalar("SELECT Email FROM Account"));
            Assert.AreEqual("700", db.Scalar("SELECT Phone FROM Contacts"));
        }

        [TestMethod]
        public void BorradoLogico_ConLaVersionQueVieneDelCliente_LanzaSiYaNoEsLaDeLaBase()
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("ana@kitpymes.com"));
            using var context = db.NewContext();
            var account = context.Set<Account>().Single();
            var version = context.Entry(account).Property(IRowVersion.RowVersion);
            version.OriginalValue = (long)version.OriginalValue! - 1;
            context.Remove(account);

            Assert.ThrowsExactly<DbUpdateConcurrencyException>(() => context.SaveChanges());
            Assert.AreEqual(0L, db.Scalar("SELECT IsDelete FROM Account"));
        }

        [TestMethod]
        public void BorradoLogico_SinIDelete_QuedaInactivaYConFecha()
        {
            using var db = new SaveDatabase();
            db.Seed(new Subscription(new Plan("básico")));

            using (var context = db.NewContext())
            {
                context.Remove(context.Set<Subscription>().Single());
                context.SaveChanges();
            }

            Assert.AreEqual(1L, db.Scalar("SELECT COUNT(*) FROM Subscription WHERE IsActive = 0 AND DeletedDate IS NOT NULL AND DeletedUserId IS NOT NULL"));
        }

        [TestMethod]
        public void BorradoFisico_SinMarcaDeBorrado_BorraLaFilaYSePuedeVolverAAnadir()
        {
            using var db = new SaveDatabase();
            var account = new Account("ana@kitpymes.com");
            account.Memberships.Add(new Membership(new Group("ventas")));
            db.Seed(account);

            using (var context = db.NewContext())
            {
                context.Remove(context.Set<Membership>().Single());
                context.SaveChanges();
            }

            Assert.AreEqual(0L, db.Scalar("SELECT COUNT(*) FROM Membership"), "Una fila de unión quitada sigue ahí: IActive no es una marca de borrado.");

            using (var context = db.NewContext())
            {
                context.Add(new Membership(context.Set<Group>().Single()) { AccountId = account.Id });
                context.SaveChanges();
            }

            Assert.AreEqual(1L, db.Scalar("SELECT COUNT(*) FROM Membership WHERE IsActive = 1"));
        }

        [TestMethod]
        public void BorradoLogicoYFisicoALaVez_LaFilaDeUnionSeBorraConElFisico()
        {
            using var db = new SaveDatabase();
            var account = new Account("ana@kitpymes.com");
            account.Memberships.Add(new Membership(new Group("ventas")));
            account.Memberships.Add(new Membership(new Group("compras")));
            db.Seed(account);

            using (var context = db.NewContext())
            {
                var loaded = context.Set<Account>().Include(x => x.Memberships).ThenInclude(x => x.Group).Single();
                context.Remove(loaded.Memberships.Single(x => x.Group.Name == "ventas").Group);
                context.Remove(loaded);
                context.SaveChanges();
            }

            Assert.AreEqual("compras", db.Scalar("SELECT group_concat(g.Name) FROM Membership m JOIN 'Group' g ON g.Id = m.GroupId"));
            Assert.AreEqual(1L, db.Scalar("SELECT IsDelete FROM Account"));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task BorradoFisico_EstaticaSinSeguimiento_LeeLaBaseYLanza(bool asincrono)
        {
            using var db = new SaveDatabase();
            db.Seed(new Plan("básico"));
            db.Execute("UPDATE 'Plan' SET IsStatic = 1");
            using var context = db.NewContext();
            context.Remove(context.Set<Plan>().AsNoTracking().Single());

            var exception = asincrono
                ? await Assert.ThrowsExactlyAsync<DbUpdateException>(() => context.SaveChangesAsync())
                : Assert.ThrowsExactly<DbUpdateException>(() => context.SaveChanges());

            Assert.AreEqual(1, exception.Entries.Count);
            Assert.AreEqual(1L, db.Scalar("SELECT COUNT(*) FROM 'Plan'"));
        }

        [TestMethod]
        public void BorradoFisico_IStaticQueNoEsEstatica_SeBorra()
        {
            using var db = new SaveDatabase();
            db.Seed(new Plan("básico"));

            using (var context = db.NewContext())
            {
                context.Remove(context.Set<Plan>().Single());
                context.SaveChanges();
            }

            Assert.AreEqual(0L, db.Scalar("SELECT COUNT(*) FROM 'Plan'"));
        }

        [TestMethod]
        public void BorradoLogico_ReintentarTrasUnFallo_NoLoCuentaComoModificacion()
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("repetida@kitpymes.com"));
            db.Seed(new Account("ana@kitpymes.com"));
            using var context = db.NewContext();
            context.Remove(context.Set<Account>().Single(x => x.Email == "ana@kitpymes.com"));
            var repeated = new Account("repetida@kitpymes.com");
            context.Add(repeated);
            Assert.ThrowsExactly<DbUpdateException>(() => context.SaveChanges());

            repeated.Email = "nueva@kitpymes.com";
            context.SaveChanges();

            Assert.AreEqual("borrada=1 modificada=nunca por=" + System.Guid.Empty, db.Scalar("SELECT 'borrada=' || IsDelete || ' modificada=' || ifnull(ModifiedDate, 'nunca') || ' por=' || ifnull(ModifiedUserId, 'nadie') FROM Account WHERE Email = 'ana@kitpymes.com'"));
            Assert.AreEqual(3L, db.Scalar("SELECT COUNT(*) FROM Account"));
        }

        [TestMethod]
        public void BorradoLogico_YDespuesUnCambio_SiCuentaComoModificacion()
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("ana@kitpymes.com"));
            using var context = db.NewContext();
            var account = context.Set<Account>().Single();
            context.Remove(account);
            context.SaveChanges();

            account.Email = "otra@kitpymes.com";
            context.SaveChanges();

            Assert.IsNotNull(db.Scalar("SELECT ModifiedDate FROM Account"));
        }

        [TestMethod]
        public void TipoPropioQuitadoSinBorrarAlDueno_SeBorra()
        {
            using var db = new SaveDatabase();
            db.Seed(SaveDatabase.FullAccount());

            using (var context = db.NewContext())
            {
                context.Set<Account>().Single().Contact = null;
                context.SaveChanges();
            }

            Assert.AreEqual(0L, db.Scalar("SELECT COUNT(*) FROM Contacts"));
        }
    }
}
