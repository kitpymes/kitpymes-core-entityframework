using System;
using System.Linq;
using Kitpymes.Core.Entities.ShadowProperties;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>
    /// IRowVersion: una modificación normal se guarda con una versión nueva, y una versión distinta de la leída lanza.
    /// </summary>
    [TestClass]
    public class RowVersionSqliteTests
    {
        [TestMethod]
        public void WithChangeTracker_Modified_GuardaConAuditoriaYVersionNueva()
        {
            using var db = new SqliteDatabase();
            var id = ChangeTrackerSqliteTests.Guardar(db, new AuditedEntity("ana"));
            using (var context = db.NewContext())
            {
                // Una versión antigua conocida: la nueva tiene que ser otra.
                context.Database.ExecuteSqlRaw("UPDATE AuditedEntity SET RowVersion = 1");
                var entity = context.Set<AuditedEntity>().Single(x => x.Id == id);
                entity.Name = "ana maría";

                try
                {
                    context.WithChangeTracker("usuario-2");
                }
                catch (DbUpdateConcurrencyException)
                {
                    Assert.Fail("Una modificación sin nadie más en medio lanza DbUpdateConcurrencyException.");
                }

                var entry = context.Entry(entity);
                Assert.AreEqual("usuario-2", entry.Property(IAuditedModification.ModifiedUserId).CurrentValue);
                Assert.IsNotNull(entry.Property(IAuditedModification.ModifiedDate).CurrentValue);
                Assert.AreNotEqual(1L, entry.Property(IRowVersion.RowVersion).CurrentValue, "No sube la versión.");
                context.SaveChanges();
            }

            using var other = db.NewContext();
            Assert.AreEqual("ana maría", other.Set<AuditedEntity>().Single(x => x.Id == id).Name);
        }

        [TestMethod]
        public void WithChangeTracker_Modified_VersionDistintaDeLaLeida_Lanza()
        {
            using var db = new SqliteDatabase();
            var id = ChangeTrackerSqliteTests.Guardar(db, new AuditedEntity("ana"));
            using var context = db.NewContext();
            var entity = context.Set<AuditedEntity>().Single(x => x.Id == id);
            entity.Name = "otra";
            var entry = context.Entry(entity).Property(IRowVersion.RowVersion);
            entry.CurrentValue = (long)entry.OriginalValue! - 1;

            var exception = Assert.ThrowsExactly<DbUpdateConcurrencyException>(() => context.WithChangeTracker("usuario-2"));
            StringAssert.Contains(exception.Message, "modificado por otro usuario");
        }

        [TestMethod]
        public void WithChangeTracker_Modified_SinUsuario_Lanza()
        {
            using var db = new SqliteDatabase();
            var id = ChangeTrackerSqliteTests.Guardar(db, new AuditedEntity("ana"));
            using var context = db.NewContext();
            context.Set<AuditedEntity>().Single(x => x.Id == id).Name = "otra";

            Assert.ThrowsExactly<Kitpymes.Core.Shared.Util.SharedException>(() => context.WithChangeTracker<string?>(null));
        }
    }
}
