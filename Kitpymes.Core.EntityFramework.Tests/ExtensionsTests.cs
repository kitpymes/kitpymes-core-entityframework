using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Kitpymes.Core.Entities.ShadowProperties;
using Kitpymes.Core.Entities.ValueObjects;
using Kitpymes.Core.EntityFramework.Tests.Sqlite;
using Kitpymes.Core.Shared.Util;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests
{
    /// <summary>
    /// Extensiones sueltas: registro de cambios, contexto optimizado, configuraciones por ensamblado, conversores con
    /// valores vacíos y filtros de consulta por propiedad de sombra.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class ExtensionsTests
    {
        [TestMethod]
        public void WithLogSaveChanges_ConCambios_LosEscribe()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            context.Add(new StaticEntity { Name = "para-el-registro" });

            var consola = Consola(() => context.WithLogSaveChanges());

            StringAssert.Contains(consola, "Added");
            Assert.IsFalse(consola.Contains("para-el-registro", StringComparison.Ordinal), "Vuelca los valores de las propiedades.");
        }

        [TestMethod]
        public void WithLogSaveChanges_SinCambiosODesactivado_NoEscribe()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();

            Assert.AreEqual(string.Empty, Consola(() => context.WithLogSaveChanges()), "Escribe sin cambios.");

            context.Add(new StaticEntity { Name = "para-el-registro" });

            Assert.AreEqual(string.Empty, Consola(() => context.WithLogSaveChanges(enabled: false)), "Escribe desactivado.");
        }

        [TestMethod]
        public void WithLogSaveChanges_SinContexto_Lanza()
        {
            Assert.ThrowsExactly<SharedException>(() => ((DbContext)null!).WithLogSaveChanges());
        }

        [TestMethod]
        public void WithOptimized_SinSeguimientoNiCargaDiferida()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();

            context.WithOptimized();

            Assert.AreEqual(QueryTrackingBehavior.NoTracking, context.ChangeTracker.QueryTrackingBehavior);
            Assert.IsFalse(context.ChangeTracker.LazyLoadingEnabled);
        }

        [TestMethod]
        public void WithOptimized_Desactivado_NoTocaNada()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();

            context.WithOptimized(enabled: false);

            Assert.AreEqual(QueryTrackingBehavior.TrackAll, context.ChangeTracker.QueryTrackingBehavior);
            Assert.IsTrue(context.ChangeTracker.LazyLoadingEnabled);
        }

        [TestMethod]
        public void WithOptimized_SinContexto_Lanza()
        {
            Assert.ThrowsExactly<SharedException>(() => ((DbContext)null!).WithOptimized());
        }

        [TestMethod]
        public void WithEntitiesConfigurations_AplicaLasDelEnsamblado()
        {
            var modelBuilder = new ModelBuilder();

            modelBuilder.WithEntitiesConfigurations(Assembly.GetExecutingAssembly());

            Assert.IsNotNull(modelBuilder.Model.FindEntityType(typeof(FakeEntity)));
        }

        [TestMethod]
        public void WithEntitiesConfigurations_Desactivado_NoAplicaNada()
        {
            var modelBuilder = new ModelBuilder();

            modelBuilder.WithEntitiesConfigurations(Assembly.GetExecutingAssembly(), enabled: false);

            Assert.IsNull(modelBuilder.Model.FindEntityType(typeof(FakeEntity)));
        }

        [TestMethod]
        public void WithEntitiesConfigurations_SinModelBuilder_Lanza()
        {
            Assert.ThrowsExactly<SharedException>(() => ((ModelBuilder)null!).WithEntitiesConfigurations(Assembly.GetExecutingAssembly()));
        }

        [TestMethod]
        public void Converters_ValorVacio_GuardaCadenaVacia()
        {
            Assert.AreEqual(string.Empty, EntityFrameworkConverter.ToEmail().ConvertToProvider(Email.Null));
            Assert.AreEqual(string.Empty, EntityFrameworkConverter.ToName().ConvertToProvider(Name.Null));
            Assert.AreEqual(string.Empty, EntityFrameworkConverter.ToSubdomain().ConvertToProvider(Subdomain.Null));
        }

        [TestMethod]
        public void Converters_IdaYVuelta()
        {
            Assert.AreEqual("ana@kitpymes.com", EntityFrameworkConverter.ToEmail().ConvertToProvider(Email.Create("ana@kitpymes.com")));
            Assert.AreEqual("ana@kitpymes.com", ((Email)EntityFrameworkConverter.ToEmail().ConvertFromProvider("ana@kitpymes.com")!).Value);
            Assert.AreEqual("Ana", ((Name)EntityFrameworkConverter.ToName().ConvertFromProvider("Ana")!).Value);
            Assert.AreEqual("demo", ((Subdomain)EntityFrameworkConverter.ToSubdomain().ConvertFromProvider("demo")!).Value);
        }

        [TestMethod]
        public void FiltrosDeConsulta_PorPropiedadDeSombra()
        {
            using var db = new SqliteDatabase();
            foreach (var name in new[] { "normal", "inactiva", "defecto", "borrada", "oculta" })
            {
                ChangeTrackerSqliteTests.Guardar(db, new AuditedEntity(name));
            }

            // Se marcan después de insertar: IsActive tiene true por defecto en la base, y un false al insertar no llega.
            using (var context = db.NewContext())
            {
                Marcar(context, "inactiva", IActive.IsActive, false);
                Marcar(context, "defecto", IDefault.IsDefault, true);
                Marcar(context, "borrada", IDelete.IsDelete, true);
                Marcar(context, "oculta", INotVisible.IsNotVisible, true);
                context.SaveChanges();
            }

            using var query = db.NewContext();
            var audited = query.Set<AuditedEntity>();

            CollectionAssert.AreEquivalent(new[] { "inactiva" }, audited.ToActiveFilter(false).Select(x => x.Name).ToArray());
            Assert.AreEqual(4, audited.ToActiveFilter().Count());
            CollectionAssert.AreEquivalent(new[] { "defecto" }, audited.ToDefaultFilter().Select(x => x.Name).ToArray());
            Assert.AreEqual(4, audited.ToDefaultFilter(false).Count());
            CollectionAssert.AreEquivalent(new[] { "borrada" }, audited.ToDeleteFilter().Select(x => x.Name).ToArray());
            Assert.AreEqual(4, audited.ToDeleteFilter(false).Count());
            CollectionAssert.AreEquivalent(new[] { "oculta" }, audited.ToNotVisibleFilter().Select(x => x.Name).ToArray());
            Assert.AreEqual(4, audited.ToNotVisibleFilter(false).Count());
        }

        [TestMethod]
        public void FiltroEstatico_PorPropiedadDeSombra()
        {
            using var db = new SqliteDatabase();
            using (var context = db.NewContext())
            {
                var estatica = new StaticEntity { Name = "estatica" };
                context.Add(estatica);
                context.Entry(estatica).Property(IStatic.IsStatic).CurrentValue = true;
                context.Add(new StaticEntity { Name = "normal" });
                context.SaveChanges();
            }

            using var query = db.NewContext();

            CollectionAssert.AreEquivalent(new[] { "estatica" }, query.Set<StaticEntity>().ToStaticFilter().Select(x => x.Name).ToArray());
            CollectionAssert.AreEquivalent(new[] { "normal" }, query.Set<StaticEntity>().ToStaticFilter(false).Select(x => x.Name).ToArray());
        }

        private static void Marcar(SqliteContext context, string name, string property, bool value)
            => context.Entry(context.Set<AuditedEntity>().Single(x => x.Name == name)).Property(property).CurrentValue = value;

        private static string Consola(Action action)
        {
            var original = Console.Out;
            using var writer = new StringWriter();
            Console.SetOut(writer);

            try
            {
                action();
            }
            finally
            {
                Console.SetOut(original);
            }

            return writer.ToString();
        }
    }
}
