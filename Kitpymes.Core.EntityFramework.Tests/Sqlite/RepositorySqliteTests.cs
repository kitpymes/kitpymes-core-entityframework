using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>
    /// Repositorio contra SQLite: lo que no existe devuelve null, y añadir no cambia cómo consulta el contexto.
    /// </summary>
    [TestClass]
    public class RepositorySqliteTests
    {
        [TestMethod]
        public void GetSelect_SinCoincidencias_DevuelveNull()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            var repository = new EntityFrameworkRepository<StaticEntity>(context);

            try
            {
                Assert.IsNull(repository.Get<string>(x => x.Name, x => x.Name == "nadie"));
            }
            catch (InvalidOperationException)
            {
                Assert.Fail("Get<TResult> sin coincidencias lanza en vez de devolver null, como GetAsync<TResult>.");
            }
        }

        [TestMethod]
        public async Task AddRangeAsync_NoCambiaElSeguimientoDelContexto()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            var repository = new EntityFrameworkRepository<StaticEntity>(context);

            await repository.AddRangeAsync([new StaticEntity { Name = "uno" }, new StaticEntity { Name = "dos" }]);

            Assert.AreEqual(QueryTrackingBehavior.TrackAll, context.ChangeTracker.QueryTrackingBehavior, "AddRangeAsync deja el contexto sin seguimiento.");
            Assert.IsTrue(context.ChangeTracker.LazyLoadingEnabled, "AddRangeAsync desactiva la carga diferida del contexto.");
            Assert.AreEqual(2, context.ChangeTracker.Entries<StaticEntity>().Count(x => x.State == EntityState.Added));
        }
    }
}
