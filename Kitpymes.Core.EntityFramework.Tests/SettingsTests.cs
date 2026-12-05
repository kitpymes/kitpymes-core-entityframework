using Kitpymes.Core.Shared.Util;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests
{
    /// <summary>
    /// Ajustes y opciones: por defecto todo desactivado, un null no borra lo que ya había y cada With pone su valor.
    /// </summary>
    [TestClass]
    public class SettingsTests
    {
        [TestMethod]
        public void EntityFrameworkSettings_PorDefecto_TodoDesactivado()
        {
            var settings = new EntityFrameworkSettings();

            Assert.IsFalse(settings.Enabled);
            Assert.IsFalse(settings.Create);
            Assert.IsFalse(settings.Migrate);
            Assert.IsFalse(settings.Delete);
            Assert.IsFalse(settings.LogErrors);
        }

        [TestMethod]
        public void EntityFrameworkSettings_Null_ConservaElValor()
        {
            var settings = new EntityFrameworkSettings { Enabled = true, Create = true, Migrate = true, Delete = true, LogErrors = true };

            settings.Enabled = null;
            settings.Create = null;
            settings.Migrate = null;
            settings.Delete = null;
            settings.LogErrors = null;

            Assert.IsTrue(settings.Enabled, "Un null borra Enabled.");
            Assert.IsTrue(settings.Create, "Un null borra Create.");
            Assert.IsTrue(settings.Migrate, "Un null borra Migrate.");
            Assert.IsTrue(settings.Delete, "Un null borra Delete.");
            Assert.IsTrue(settings.LogErrors, "Un null borra LogErrors.");
        }

        [TestMethod]
        public void EntityFrameworkOptions_WithDeleteYLogErrors()
        {
            var settings = new EntityFrameworkOptions().WithDelete().WithLogErrors(true).EntityFrameworkSettings;

            Assert.IsTrue(settings.Delete);
            Assert.IsTrue(settings.LogErrors);

            settings = new EntityFrameworkOptions().WithDelete(false).WithLogErrors().EntityFrameworkSettings;

            Assert.IsFalse(settings.Delete);
            Assert.IsFalse(settings.LogErrors);
        }

        [TestMethod]
        public void SqlServerOptions_CadaWithPoneSuValor()
        {
            void Configure(Microsoft.EntityFrameworkCore.Infrastructure.SqlServerDbContextOptionsBuilder builder)
            {
            }

            var options = new SqlServerOptions()
                .WithConnectionString("cadena")
                .WithSqlServerDbContextOptions(Configure)
                .WithCreate()
                .WithDelete()
                .WithLogErrors(true);

            Assert.AreEqual("cadena", options.SqlServerSettings.Connection);
            Assert.AreEqual((System.Action<Microsoft.EntityFrameworkCore.Infrastructure.SqlServerDbContextOptionsBuilder>)Configure, options.SqlServerSettings.SqlServerOptions);

            // LoadSqlServer usa SqlServerSettings: lo que no llegue ahí se pierde.
            Assert.IsTrue(options.SqlServerSettings.Create, "WithCreate no llega a SqlServerSettings.");
            Assert.IsTrue(options.SqlServerSettings.Delete, "WithDelete no llega a SqlServerSettings.");
            Assert.IsTrue(options.SqlServerSettings.LogErrors, "WithLogErrors no llega a SqlServerSettings.");

            options.WithMigrate();

            Assert.IsTrue(options.SqlServerSettings.Migrate, "WithMigrate no llega a SqlServerSettings.");
            Assert.IsFalse(options.SqlServerSettings.Create, "WithMigrate no llega a SqlServerSettings.");
        }

        [TestMethod]
        public void EntityFrameworkOptions_DerivadaSinAjustes_Lanza()
        {
            Assert.ThrowsExactly<SharedException>(() => new DerivedOptions(null!));
        }

        [TestMethod]
        public void EntityFrameworkOptions_Derivada_EscribeEnSusAjustes()
        {
            var settings = new SqlServerSettings();

            new DerivedOptions(settings).WithCreate().WithDelete().WithLogErrors(true);

            Assert.IsTrue(settings.Create);
            Assert.IsTrue(settings.Delete);
            Assert.IsTrue(settings.LogErrors);
        }

        [TestMethod]
        public void DatabaseSettings_IsMemoryDbProvider()
        {
            Assert.IsTrue(new DatabaseSettings { DbProvider = "Memory" }.IsMemoryDbProvider);
            Assert.IsFalse(new DatabaseSettings { DbProvider = "SqlServer" }.IsMemoryDbProvider);
        }

        private sealed class DerivedOptions(EntityFrameworkSettings settings) : EntityFrameworkOptions(settings)
        {
        }
    }
}
