using System;
using System.Linq;
using Kitpymes.Core.Entities.ShadowProperties;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>
    /// IRowVersion: una modificación normal se guarda con una versión nueva, y guardar con una versión que ya no es la de la base lanza.
    /// </summary>
    [TestClass]
    public class RowVersionSqliteTests
    {
        [TestMethod]
        public void Guardar_Modified_GuardaConAuditoriaYVersionNueva()
        {
            using var db = new SqliteDatabase();
            var id = ChangeTrackerSqliteTests.Guardar(db, new AuditedEntity("ana"));
            using (var context = db.NewContext())
            {
                // Una versión antigua conocida: la nueva tiene que ser otra.
                context.Database.ExecuteSqlRaw("UPDATE AuditedEntity SET RowVersion = 1");
                var entity = context.Set<AuditedEntity>().Single(x => x.Id == id);
                entity.Name = "ana maría";

                context.UserId = "usuario-2";
                context.SaveChanges();

                var entry = context.Entry(entity);
                Assert.AreEqual("usuario-2", entry.Property(IAuditedModification.ModifiedUserId).CurrentValue);
                Assert.IsNotNull(entry.Property(IAuditedModification.ModifiedDate).CurrentValue);
                Assert.AreNotEqual(1L, entry.Property(IRowVersion.RowVersion).CurrentValue, "No sube la versión.");
            }

            using var other = db.NewContext();
            Assert.AreEqual("ana maría", other.Set<AuditedEntity>().Single(x => x.Id == id).Name);
        }

        [TestMethod]
        public void Guardar_ConLaVersionDeOtro_Lanza()
        {
            using var db = new SqliteDatabase();
            var id = ChangeTrackerSqliteTests.Guardar(db, new AuditedEntity("ana"));
            using var uno = db.NewContext();
            using var otro = db.NewContext();
            uno.Set<AuditedEntity>().Single(x => x.Id == id).Name = "uno";
            otro.Set<AuditedEntity>().Single(x => x.Id == id).Name = "otro";

            uno.SaveChanges();

            Assert.ThrowsExactly<DbUpdateConcurrencyException>(() => otro.SaveChanges());
            using var check = db.NewContext();
            Assert.AreEqual("uno", check.Set<AuditedEntity>().Single(x => x.Id == id).Name, "El segundo ha pisado al primero.");
        }

        [TestMethod]
        public void Guardar_DosVecesEnElMismoMilisegundo_SubeLaVersion()
        {
            using var db = new SqliteDatabase();
            var id = ChangeTrackerSqliteTests.Guardar(db, new AuditedEntity("ana"));
            var futura = DateTimeOffset.UtcNow.AddDays(1).ToUnixTimeMilliseconds();
            using var context = db.NewContext();
            context.Database.ExecuteSqlRaw("UPDATE AuditedEntity SET RowVersion = {0}", futura);
            var entity = context.Set<AuditedEntity>().Single(x => x.Id == id);
            entity.Name = "otra";

            context.SaveChanges();

            Assert.AreEqual(futura + 1, context.Entry(entity).Property(IRowVersion.RowVersion).CurrentValue);
        }

        [TestMethod]
        public void Guardar_Modified_SinUsuario_Lanza()
        {
            using var db = new SqliteDatabase();
            var id = ChangeTrackerSqliteTests.Guardar(db, new AuditedEntity("ana"));
            using var context = db.NewContext();
            context.Set<AuditedEntity>().Single(x => x.Id == id).Name = "otra";

            context.UserId = null;

            Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChanges());
        }
    }
}
