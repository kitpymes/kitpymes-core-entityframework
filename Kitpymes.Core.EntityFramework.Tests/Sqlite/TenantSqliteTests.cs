using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kitpymes.Core.Entities.ShadowProperties;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>
    /// Sólo se escribe en el inquilino de la sesión, salvo permiso explícito de ese guardado, y el inquilino de una
    /// entidad no se cambia.
    /// </summary>
    [TestClass]
    public class TenantSqliteTests
    {
        private static readonly Guid A = SaveDatabase.TenantA;
        private static readonly Guid B = SaveDatabase.TenantB;

        [TestMethod]
        public void Anadir_SinInquilino_CogeElDeLaSesion()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            var account = new Account("ana@kitpymes.com");
            context.Add(account);

            context.SaveChanges();

            Assert.AreEqual(A, context.Entry(account).Property(ITenant.TenantId).CurrentValue);
        }

        [TestMethod]
        public void Anadir_ConOtroInquilino_LanzaYNoLoCambia()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            var account = Add(context, B);

            StringAssert.Contains(Throws(context).Message, "Account es de otro inquilino");
            Assert.AreEqual(B, context.Entry(account).Property(ITenant.TenantId).CurrentValue);
            Assert.AreEqual(0L, db.Scalar("SELECT COUNT(*) FROM Account"));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ModificarOBorrar_DeOtroInquilino_Lanza(bool borrar)
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("ana@kitpymes.com"), B);
            using var context = db.NewContext();
            var account = context.Set<Account>().Single();

            if (borrar)
            {
                context.Remove(account);
            }
            else
            {
                account.Email = "otra@kitpymes.com";
            }

            StringAssert.Contains(Throws(context).Message, "otro inquilino");
        }

        [TestMethod]
        public void SesionSinInquilino_LanzaSoloSiHayAlgoDeUnInquilino()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            context.TenantId = null;
            context.Add(new Plan("básico"));
            context.SaveChanges();

            context.Add(new Account("ana@kitpymes.com"));
            StringAssert.Contains(Throws(context).Message, "ForTenants");

            context.TenantId = Guid.Empty;
            StringAssert.Contains(Throws(context).Message, "ForTenants");
        }

        [TestMethod]
        public void InquilinoDeOtroTipo_LoDice()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            context.TenantId = A.ToString();
            context.Add(new Account("ana@kitpymes.com"));
            StringAssert.Contains(Throws(context).Message, "El inquilino de la sesión es String y Account.TenantId es Guid");

            context.ChangeTracker.Clear();
            Add(context, A);
            StringAssert.Contains(Throws(context).Message, "es String y el de Account es Guid");
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void SinSeguimiento_DiceQueSeCargueConSeguimiento(bool borrar)
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("ana@kitpymes.com"));
            using var context = db.NewContext();
            var account = context.Set<Account>().AsNoTracking().Single();
            _ = borrar ? context.Remove(account) : context.Update(account);

            StringAssert.Contains(Throws(context).Message, "AsTracking");
        }

        [TestMethod]
        public void CambiarElInquilino_LanzaAunqueSeTenganLosDos()
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("ana@kitpymes.com"));
            using var context = db.NewContext();
            context.Entry(context.Set<Account>().Single()).Property(ITenant.TenantId).CurrentValue = B;

            StringAssert.Contains(Throws(context).Message, "otro inquilino");
            Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChanges(SaveOptions.ForTenants(A, B)));

            // Traerse a la sesión una fila de otro: el valor actual es el de la sesión y el original no.
            context.TenantId = B;
            StringAssert.Contains(Throws(context).Message, "otro inquilino");
            Assert.AreEqual(1L, db.Scalar($"SELECT COUNT(*) FROM Account WHERE upper(TenantId) = '{A.ToString().ToUpperInvariant()}'"));
        }

        [TestMethod]
        public void Update_DeUnaSeguida_GuardaSinTocarElInquilino()
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("ana@kitpymes.com"));
            using var context = db.NewContext();
            var account = context.Set<Account>().Single();
            account.Email = "otra@kitpymes.com";
            context.Update(account);

            context.SaveChanges();

            Assert.AreEqual("otra@kitpymes.com", db.Scalar("SELECT Email FROM Account"));
        }

        [TestMethod]
        public void ForTenants_GuardaEnEsosYSoloEnEseGuardado()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            context.TenantId = null;
            Add(context, A, "a@kitpymes.com");
            Add(context, B, "b@kitpymes.com");

            context.SaveChanges(SaveOptions.ForTenants(A, B));

            Assert.AreEqual(2L, db.Scalar("SELECT COUNT(*) FROM Account"));
            Add(context, B, "c@kitpymes.com");
            Throws(context);
        }

        [TestMethod]
        public void ForTenants_NoValeParaOtroNiRellena()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            Add(context, A);
            StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChanges(SaveOptions.ForTenants(B))).Message, "otro inquilino");

            context.ChangeTracker.Clear();
            context.Add(new Account("ana@kitpymes.com"));
            StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChanges(SaveOptions.ForTenants(A))).Message, "asígnalo al crearla");
        }

        [TestMethod]
        public void ElPropioInquilino_SeCompruebaConTenantIdOf()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            context.Add(new Company(B));

            StringAssert.Contains(Throws(context).Message, "Company es de otro inquilino");
            context.SaveChanges(SaveOptions.ForTenants(B));

            Assert.AreEqual(1L, db.Scalar("SELECT COUNT(*) FROM Company"));
        }

        [TestMethod]
        public void LoQueSeBorraEnCascada_TambienSeComprueba()
        {
            using var db = new SaveDatabase();
            var account = new Account("ana@kitpymes.com");
            account.Memberships.Add(new Membership(new Group("ventas")));
            db.Seed(account);
            using var context = db.NewContext();
            var membership = context.Set<Membership>().Include(x => x.Group).Single();
            context.Remove(membership.Group);

            context.SaveChanges();

            CollectionAssert.Contains(context.TenantQuestions, membership, "Lo que borra la cascada no pasa por la comprobación.");
        }

        [TestMethod]
        public void SinInquilinosEnElModelo_NoSeCompruebaNiSePregunta()
        {
            using var db = new SaveDatabase(multitenancy: false);
            using var context = db.NewContext();
            context.TenantId = null;
            context.AddRange(new Account("ana@kitpymes.com"), new Company(B));

            context.SaveChanges(SaveOptions.ForTenants(A));

            Assert.AreEqual(0, context.TenantQuestions.Count, "Pregunta por el inquilino con la multitenencia apagada.");
        }

        [TestMethod]
        public void Modelo_ConUnaEntidadConfiguradaDespues_Lanza()
        {
            using var context = new LateEntityContext(new DbContextOptionsBuilder<LateEntityContext>().UseSqlite("DataSource=:memory:").WithoutModelCache().Options);

            var exception = Assert.ThrowsExactly<InvalidOperationException>(() => _ = context.Model);

            StringAssert.Contains(exception.Message, "Subscription");
            StringAssert.Contains(exception.Message, "WithTenantShadowProperty");
        }

        [TestMethod]
        public void ForTenants_AdmiteSueltosYColecciones()
        {
            var expected = new object[] { A, B };

            CollectionAssert.AreEqual(expected, SaveOptions.ForTenants(A, B).TenantIds!.ToArray());
            CollectionAssert.AreEqual(expected, SaveOptions.ForTenants(new[] { A, B }).TenantIds!.ToArray());
            CollectionAssert.AreEqual(expected, SaveOptions.ForTenants(new List<Guid> { A, B }).TenantIds!.ToArray(), "Una lista cuenta como un id.");
            CollectionAssert.AreEquivalent(expected, SaveOptions.ForTenants(new HashSet<Guid> { A, B }).TenantIds!.ToArray());
            CollectionAssert.AreEqual(new object[] { "t1" }, SaveOptions.ForTenants("t1").TenantIds!.ToArray(), "Un texto cuenta como una lista de letras.");
            CollectionAssert.AreEqual(new object[] { "t1", "t2" }, SaveOptions.ForTenants(new List<string> { "t1", "t2" }).TenantIds!.ToArray());
        }

        [TestMethod]
        public void ForTenants_SinIdsOConAlgunoVacio_Lanza()
        {
            Assert.ThrowsExactly<ArgumentException>(() => SaveOptions.ForTenants<Guid>());
            Assert.ThrowsExactly<ArgumentException>(() => SaveOptions.ForTenants(A, Guid.Empty));
            Assert.ThrowsExactly<ArgumentException>(() => SaveOptions.ForTenants(0));
            Assert.ThrowsExactly<ArgumentException>(() => SaveOptions.ForTenants("t1", " "));
            Assert.ThrowsExactly<ArgumentException>(() => SaveOptions.ForTenants("t1", null!));
            Assert.ThrowsExactly<ArgumentNullException>(() => SaveOptions.ForTenants((IEnumerable<Guid>)null!));
        }

        [TestMethod]
        public void ForTenants_GuardaUnaCopia()
        {
            var ids = new List<Guid> { A };
            var options = SaveOptions.ForTenants(ids);

            ids.Add(B);

            Assert.AreEqual(1, options.TenantIds!.Count);
        }

        [TestMethod]
        public async Task Opciones_LleganATodosLosGuardados()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            var other = Guid.NewGuid();
            var options = SaveOptions.ForTenants(B) with { UserId = other };

            Add(context, B, "1@kitpymes.com");
            await context.SaveChangesAsync(options, CancellationToken.None);
            Add(context, B, "2@kitpymes.com");
            context.SaveChangesWithTransaction(options);
            Add(context, B, "3@kitpymes.com");
            await context.SaveChangesWithTransactionAsync(options);
            Add(context, B, "4@kitpymes.com");
            new SaveUnitOfWork(context).Save(options);
            Add(context, B, "5@kitpymes.com");
            await new SaveUnitOfWork(context).SaveAsync(options, CancellationToken.None);

            Assert.AreEqual(5L, db.Scalar("SELECT COUNT(*) FROM Account"));
            Assert.IsTrue(context.Set<Account>().All(x => EF.Property<Guid>(x, IAuditedCreation.CreatedUserId) == other), "SaveOptions.UserId no firma.");
        }

        private static Account Add(SaveContext context, Guid tenantId, string email = "ana@kitpymes.com")
        {
            var account = new Account(email);
            context.Add(account);
            context.Entry(account).Property(ITenant.TenantId).CurrentValue = tenantId;
            return account;
        }

        private static InvalidOperationException Throws(SaveContext context) => Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChanges());
    }
}
