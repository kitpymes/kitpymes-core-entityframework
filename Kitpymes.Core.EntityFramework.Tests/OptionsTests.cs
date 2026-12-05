using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests
{
    /// <summary>
    /// Opciones de Entity Framework: cada With pone su valor, y crear y migrar se excluyen entre sí.
    /// </summary>
    [TestClass]
    public class OptionsTests
    {
        [TestMethod]
        public void WithMigrate_ActivaMigrarYDesactivaCrear()
        {
            var settings = new EntityFrameworkOptions().WithMigrate().EntityFrameworkSettings;

            Assert.IsTrue(settings.Migrate, "WithMigrate no activa Migrate.");
            Assert.IsFalse(settings.Create, "WithMigrate activa Create.");
        }

        [TestMethod]
        public void WithMigrate_False_SoloDesactivaMigrar()
        {
            var settings = new EntityFrameworkOptions().WithMigrate(false).EntityFrameworkSettings;

            Assert.IsFalse(settings.Migrate, "WithMigrate(false) activa Migrate.");
            Assert.IsFalse(settings.Create, "WithMigrate(false) activa Create.");

            settings = new EntityFrameworkOptions().WithCreate().WithMigrate(false).EntityFrameworkSettings;

            Assert.IsTrue(settings.Create, "WithMigrate(false) desactiva un Create anterior.");
        }

        [TestMethod]
        public void SqlServerOptions_WithMigrate_ActivaMigrarYDesactivaCrear()
        {
            var options = new SqlServerOptions().WithMigrate();

            Assert.IsTrue(options.EntityFrameworkSettings.Migrate, "WithMigrate no activa Migrate.");
            Assert.IsFalse(options.EntityFrameworkSettings.Create, "WithMigrate activa Create.");
        }

        [TestMethod]
        public void WithCreate_ActivaCrearYDesactivaMigrar()
        {
            var settings = new EntityFrameworkOptions().WithCreate().EntityFrameworkSettings;

            Assert.IsTrue(settings.Create);
            Assert.IsFalse(settings.Migrate);

            settings = new EntityFrameworkOptions().WithCreate(false).EntityFrameworkSettings;

            Assert.IsFalse(settings.Create, "WithCreate(false) activa Create.");
            Assert.IsFalse(settings.Migrate, "WithCreate(false) activa Migrate.");

            settings = new EntityFrameworkOptions().WithMigrate().WithCreate(false).EntityFrameworkSettings;

            Assert.IsTrue(settings.Migrate, "WithCreate(false) desactiva un Migrate anterior.");
        }
    }
}
