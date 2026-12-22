using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>
    /// Si sólo cambia un tipo propio, EF deja a su dueño sin cambios: aun así, el dueño pasa el inquilino, la auditoría y
    /// la versión.
    /// </summary>
    [TestClass]
    public class OwnedSqliteTests
    {
        private static readonly Dictionary<string, Action<Account>> Changes = new()
        {
            ["cambiar"] = x => x.Name!.First = "Eva",
            ["cambiar el anidado"] = x => x.Name!.Initials!.Value = "E",
            ["sustituir"] = x => x.Name = new FullName { First = "Eva" },
            ["quitar"] = x => x.Name = null,
            ["cambiar el de otra tabla"] = x => x.Contact!.Phone = "700",
            ["quitar uno de la colección"] = x => x.Tags.RemoveAt(0),
            ["añadir uno a la colección"] = x => x.Tags.Add(new Tag { Text = "tres" }),
        };

        public static IEnumerable<object[]> Cases() => Changes.Keys.Select(x => new object[] { x });

        [TestMethod]
        [DynamicData(nameof(Cases))]
        public void SoloCambiaUnTipoPropio_ElDuenoLlevaAuditoriaYVersion(string caso)
        {
            using var db = new SaveDatabase();
            db.Seed(SaveDatabase.FullAccount());
            db.Execute("UPDATE Account SET RowVersion = 5");
            Assert.IsNull(db.Scalar("SELECT ModifiedDate FROM Account"), "Un alta con tipos propios cuenta como modificación.");

            using (var context = db.NewContext())
            {
                Changes[caso](context.Set<Account>().Single());
                context.SaveChanges();
            }

            Assert.AreEqual(1L, db.Scalar("SELECT COUNT(*) FROM Account WHERE RowVersion > 5 AND ModifiedDate IS NOT NULL AND ModifiedUserId IS NOT NULL"), $"{caso}: el dueño no se entera.");
        }

        [TestMethod]
        public void TiposPropiosCargadosYSinCambios_NiAuditoriaNiVersionNiInquilino()
        {
            using var db = new SaveDatabase();
            db.Seed(SaveDatabase.FullAccount(), SaveDatabase.TenantB);
            db.Execute("UPDATE Account SET RowVersion = 5");

            using (var context = db.NewContext())
            {
                context.Set<Account>().Load();
                context.Add(new Account("otra@kitpymes.com"));
                context.SaveChanges();
            }

            Assert.AreEqual(1L, db.Scalar("SELECT COUNT(*) FROM Account WHERE RowVersion = 5 AND ModifiedDate IS NULL"));
            Assert.AreEqual(2L, db.Scalar("SELECT COUNT(*) FROM Account"));
        }

        [TestMethod]
        [DynamicData(nameof(Cases))]
        public void SoloCambiaUnTipoPropio_DeOtroInquilino_Lanza(string caso)
        {
            using var db = new SaveDatabase();
            db.Seed(SaveDatabase.FullAccount(), SaveDatabase.TenantB);
            using var context = db.NewContext();
            Changes[caso](context.Set<Account>().Single());

            var exception = Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChanges(), caso);
            StringAssert.Contains(exception.Message, "otro inquilino");
        }

        [TestMethod]
        public void SoloCambiaUnTipoPropioConTabla_ConVersionVieja_LanzaYNoLoGuarda()
        {
            using var db = new SaveDatabase();
            db.Seed(SaveDatabase.FullAccount());
            using var context = db.NewContext();
            context.Set<Account>().Single().Contact!.Phone = "700";
            db.Execute("UPDATE Account SET RowVersion = RowVersion + 1");

            Assert.ThrowsExactly<DbUpdateConcurrencyException>(() => context.SaveChanges());
            Assert.AreEqual("600", db.Scalar("SELECT Phone FROM Contacts"));
        }
    }
}
