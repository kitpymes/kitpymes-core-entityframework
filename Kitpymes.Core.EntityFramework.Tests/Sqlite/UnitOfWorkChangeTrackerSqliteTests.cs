using System;
using System.Threading.Tasks;
using Kitpymes.Core.Entities.ShadowProperties;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>
    /// Save(useChangeTracker) de la unidad de trabajo: con false no se toca nada de lo que pone WithChangeTracker.
    /// </summary>
    [TestClass]
    public class UnitOfWorkChangeTrackerSqliteTests
    {
        [TestMethod]
        public void Save_SinChangeTracker_NoTocaLaAuditoria()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            var entity = new AuditedEntity("ana");
            context.Add(entity);
            context.WithChangeTracker("usuario-1");

            NoDebeLanzar(() => new SqliteUnitOfWork(context).Save(useChangeTracker: false));

            Assert.AreEqual("usuario-1", context.Entry(entity).Property(IAuditedCreation.CreatedUserId).CurrentValue, "Save(useChangeTracker: false) cambia el usuario de la auditoría.");
        }

        [TestMethod]
        public async Task SaveAsync_SinChangeTracker_NoTocaLaAuditoria()
        {
            using var db = new SqliteDatabase();
            await using var context = db.NewContext();
            var entity = new AuditedEntity("ana");
            context.Add(entity);
            context.WithChangeTracker("usuario-1");

            await NoDebeLanzarAsync(() => new SqliteUnitOfWork(context).SaveAsync(useChangeTracker: false));

            Assert.AreEqual("usuario-1", context.Entry(entity).Property(IAuditedCreation.CreatedUserId).CurrentValue, "SaveAsync(useChangeTracker: false) cambia el usuario de la auditoría.");
        }

        [TestMethod]
        public void Save_SinChangeTracker_NoHaceBorradoLogico()
        {
            using var db = new SqliteDatabase();
            var id = ChangeTrackerSqliteTests.Guardar(db, new AuditedEntity("ana"));
            using (var context = db.NewContext())
            {
                context.Remove(context.Set<AuditedEntity>().Find(id)!);
                NoDebeLanzar(() => new SqliteUnitOfWork(context).Save(useChangeTracker: false));
            }

            using var other = db.NewContext();
            Assert.IsNull(other.Set<AuditedEntity>().Find(id), "Save(useChangeTracker: false) convierte el borrado en lógico.");
        }
    
        // Hasta la 2.2.0, Save(false) pasaba por WithChangeTracker con el bool como usuario: con una entidad auditada,
        // EF lanzaba al meter un bool en una propiedad string. El fallo es pasar por el ChangeTracker; se dice así.
        private static void NoDebeLanzar(Action save)
        {
            try
            {
                save();
            }
            catch (Exception e)
            {
                Assert.Fail($"Save(useChangeTracker: false) pasa por el ChangeTracker y lanza {e.GetType().Name}.");
            }
        }

        private static async Task NoDebeLanzarAsync(Func<Task> save)
        {
            try
            {
                await save();
            }
            catch (Exception e)
            {
                Assert.Fail($"SaveAsync(useChangeTracker: false) pasa por el ChangeTracker y lanza {e.GetType().Name}.");
            }
        }
    }
}
