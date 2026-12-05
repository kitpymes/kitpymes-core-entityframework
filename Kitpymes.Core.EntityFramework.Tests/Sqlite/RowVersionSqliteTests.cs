using System;
using System.Linq;
using Kitpymes.Core.Entities.ShadowProperties;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>
    /// IRowVersion: una modificación normal se guarda con una versión nueva, y dos usuarios que modifican a la vez la
    /// misma fila no se pisan: el segundo recibe DbUpdateConcurrencyException.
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
                var entity = context.Set<AuditedEntity>().Single(x => x.Id == id);
                var antes = (long)context.Entry(entity).Property(IRowVersion.RowVersion).CurrentValue!;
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
                Assert.IsTrue((long)entry.Property(IRowVersion.RowVersion).CurrentValue! >= antes);
                context.SaveChanges();
            }

            using var other = db.NewContext();
            Assert.AreEqual("ana maría", other.Set<AuditedEntity>().Single(x => x.Id == id).Name);
        }

        [TestMethod]
        public void SaveChanges_DosUsuariosALaVez_ElSegundoNoPisaAlPrimero()
        {
            using var db = new SqliteDatabase();
            var id = ChangeTrackerSqliteTests.Guardar(db, new AuditedEntity("ana"));
            using var primero = db.NewContext();
            using var segundo = db.NewContext();
            var delPrimero = primero.Set<AuditedEntity>().Single(x => x.Id == id);
            var delSegundo = segundo.Set<AuditedEntity>().Single(x => x.Id == id);

            delPrimero.Name = "del primero";
            primero.Entry(delPrimero).Property(IRowVersion.RowVersion).CurrentValue = (long)primero.Entry(delPrimero).Property(IRowVersion.RowVersion).OriginalValue! + 1;
            primero.SaveChanges();

            delSegundo.Name = "del segundo";
            segundo.Entry(delSegundo).Property(IRowVersion.RowVersion).CurrentValue = (long)segundo.Entry(delSegundo).Property(IRowVersion.RowVersion).OriginalValue! + 2;

            Assert.ThrowsExactly<DbUpdateConcurrencyException>(() => segundo.SaveChanges(), "El segundo usuario pisa la modificación del primero.");

            using var other = db.NewContext();
            Assert.AreEqual("del primero", other.Set<AuditedEntity>().Single(x => x.Id == id).Name);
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

        [TestMethod]
        public void RowVersion_EsTokenDeConcurrencia()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();

            Assert.IsTrue(context.Model.FindEntityType(typeof(AuditedEntity))!.FindProperty(IRowVersion.RowVersion)!.IsConcurrencyToken, "RowVersion no es token de concurrencia.");
        }
    }
}
