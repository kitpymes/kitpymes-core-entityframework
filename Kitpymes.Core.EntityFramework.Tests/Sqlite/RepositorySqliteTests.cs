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
        public void Get_SinCoincidencias_DevuelveNull()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            var repository = new EntityFrameworkRepository<StaticEntity>(context);

            Assert.IsNull(repository.Get(x => x.Name == "nadie"));
            Assert.IsNull(repository.Get(x => x.Name == "nadie", []));
        }

        [TestMethod]
        public async Task UpdatePartialAsync_CambiaSoloLoQueTrae()
        {
            using var db = new SqliteDatabase();
            long id;
            using (var seed = db.NewContext())
            {
                var entity = new StaticEntity { Name = "antes" };
                seed.Add(entity);
                seed.SaveChanges();
                id = entity.Id;
            }

            using (var context = db.NewContext())
            {
                await new EntityFrameworkRepository<StaticEntity>(context).UpdatePartialAsync(id, new { Name = "después" });
                context.SaveChanges();
            }

            using var other = db.NewContext();
            Assert.AreEqual("después", other.Set<StaticEntity>().Single(x => x.Id == id).Name);
        }

        [TestMethod]
        public async Task GetAllPagedAsync_OrdenaYPagina()
        {
            using var db = new SqliteDatabase();
            using (var seed = db.NewContext())
            {
                seed.AddRange(new StaticEntity { Name = "c" }, new StaticEntity { Name = "a" }, new StaticEntity { Name = "b" });
                seed.SaveChanges();
            }

            using var context = db.NewContext();
            var repository = new EntityFrameworkRepository<StaticEntity>(context);

            var page = await repository.GetAllPagedAsync(options =>
            {
                options.Properties = nameof(StaticEntity.Name);
                options.Ascending = true;
                options.Size = 2;
            });

            CollectionAssert.AreEqual(new[] { "a", "b" }, page.Select(x => x.Name).ToArray());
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
