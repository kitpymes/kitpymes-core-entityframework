using System;
using System.Linq;
using Kitpymes.Core.EntityFramework.Tests.Sqlite;
using Kitpymes.Core.Shared.Util;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests
{
    /// <summary>
    /// Registro de Entity Framework: proveedor, nombre de la base en memoria, crear, borrar y migrar, y el registro de
    /// errores.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class DependencyInjectionTests
    {
        private const string SqlServerConnection = "Server=localhost;Database=kpy;Trusted_Connection=True;TrustServerCertificate=True";

        [TestMethod]
        public void LoadInMemoryDatabase_ConNombre_UsaEsaBase()
        {
            var nombre = Guid.NewGuid().ToString();
            using (var context = new ServiceCollection().LoadInMemoryDatabase<SqliteContext>(databaseName: nombre))
            {
                context.Add(new StaticEntity { Name = "uno" });
                context.SaveChanges();
            }

            using var misma = new ServiceCollection().LoadInMemoryDatabase<SqliteContext>(databaseName: nombre);
            using var otra = new ServiceCollection().LoadInMemoryDatabase<SqliteContext>(databaseName: Guid.NewGuid().ToString());

            Assert.AreEqual(1, misma.Set<StaticEntity>().Count());
            Assert.AreEqual(0, otra.Set<StaticEntity>().Count(), "No usa el nombre de base que se le da.");
        }

        [TestMethod]
        public void LoadInMemoryDatabase_RegistraErrores()
        {
            using var context = new ServiceCollection().LoadInMemoryDatabase<SqliteContext>(databaseName: Guid.NewGuid().ToString());

            Assert.IsTrue(CoreOptions(context).IsSensitiveDataLoggingEnabled);
            Assert.IsTrue(CoreOptions(context).DetailedErrorsEnabled);
        }

        [TestMethod]
        public void LoadContext_SinCrearNiMigrar_NoCreaLasTablas()
        {
            using var db = new SqliteFileDatabase(create: false);

            using var context = new ServiceCollection().LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)));

            Assert.AreEqual(0, db.Tables(nameof(StaticEntity)));
        }

        [TestMethod]
        public void LoadContext_ConCreate_CreaLasTablas()
        {
            using var db = new SqliteFileDatabase(create: false);

            using var context = Services(Environments.Development).LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithCreate());

            Assert.AreEqual(1, db.Tables(nameof(StaticEntity)), "WithCreate no crea la base.");
            Assert.AreEqual(0, db.Tables("__EFMigrationsHistory"), "WithCreate migra.");
        }

        [TestMethod]
        public void LoadContext_ConMigrate_Migra()
        {
            using var db = new SqliteFileDatabase(create: false);

            using var context = Services(Environments.Development).LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithMigrate());

            Assert.AreEqual(1, db.Tables("__EFMigrationsHistory"), "WithMigrate no migra.");
        }

        [TestMethod]
        public void LoadContext_ConDeleteYCreate_EmpiezaDeCero()
        {
            using var db = new SqliteFileDatabase();
            using (var seed = db.NewContext())
            {
                seed.Add(new StaticEntity { Name = "vieja" });
                seed.SaveChanges();
            }

            using var context = Services(Environments.Development).LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithDelete().WithCreate());

            Assert.AreEqual(0, context.Set<StaticEntity>().Count(), "WithDelete no borra la base.");
        }

        [TestMethod]
        public void LoadContext_SinDelete_ConservaLosDatos()
        {
            using var db = new SqliteFileDatabase();
            using (var seed = db.NewContext())
            {
                seed.Add(new StaticEntity { Name = "vieja" });
                seed.SaveChanges();
            }

            using var context = Services(Environments.Development).LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithCreate());

            Assert.AreEqual(1, context.Set<StaticEntity>().Count());
        }

        [TestMethod]
        public void LoadContext_SinOpciones_Lanza()
        {
            Assert.ThrowsExactly<SharedException>(() => new ServiceCollection().LoadContext<SqliteContext>((EntityFrameworkSettings)null!));
        }

        [TestMethod]
        public void LoadDatabase_Memory_RegistraElContexto()
        {
            var services = new ServiceCollection();
            services.AddSingleton(new DatabaseSettings { DbProvider = "Memory" });

            services.LoadDatabase<SqliteContext>();

            using var scope = services.BuildServiceProvider().CreateScope();
            Assert.IsFalse(scope.ServiceProvider.GetRequiredService<SqliteContext>().Database.IsRelational());
        }

        [TestMethod]
        public void LoadDatabase_SqlServer_RegistraElContexto()
        {
            var services = new ServiceCollection();
            services.AddSingleton(new DatabaseSettings { DbProvider = "SqlServer", SqlServerSettings = new SqlServerSettings { Connection = SqlServerConnection } });

            services.LoadDatabase<SqliteContext>();

            using var scope = services.BuildServiceProvider().CreateScope();
            Assert.AreEqual("Microsoft.EntityFrameworkCore.SqlServer", scope.ServiceProvider.GetRequiredService<SqliteContext>().Database.ProviderName);
        }

        [TestMethod]
        public void LoadDatabase_ProveedorNoSoportado_Lanza()
        {
            var services = new ServiceCollection();
            services.AddSingleton(new DatabaseSettings { DbProvider = "SQLite" });

            var exception = Assert.ThrowsExactly<SharedException>(() => services.LoadDatabase<SqliteContext>());

            StringAssert.Contains(exception.Message, "Unsupported database provider: SQLite");
        }

        [TestMethod]
        public void LoadDatabase_ConInterfaz_RegistraLaInterfaz()
        {
            var services = new ServiceCollection();
            services.AddSingleton(new DatabaseSettings { DbProvider = "Memory" });

            services.LoadDatabase<IEntityFrameworkDbContext, SqliteContext>();

            Assert.IsTrue(services.Any(x => x.ServiceType == typeof(IEntityFrameworkDbContext) && x.ImplementationType == typeof(SqliteContext)));
        }

        [TestMethod]
        [DataRow("Production")]
        [DataRow("Staging")]
        public void LoadContext_ConDelete_FueraDeDevelopment_LanzaYNoBorra(string environment)
        {
            using var db = new SqliteFileDatabase();
            using (var seed = db.NewContext())
            {
                seed.Add(new StaticEntity { Name = "vieja" });
                seed.SaveChanges();
            }

            var exception = Assert.ThrowsExactly<SharedException>(() => Services(environment).LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithDelete().WithCreate()));

            StringAssert.Contains(exception.Message, environment);
            using var other = db.NewContext();
            Assert.AreEqual(1, other.Set<StaticEntity>().Count(), "Borra la base fuera de Development.");
        }

        [TestMethod]
        public void LoadContext_ConDelete_SinEntorno_EsProduccionYLanza()
        {
            using var db = new SqliteFileDatabase();

            WithoutEnvironmentVariables(() =>
                Assert.ThrowsExactly<SharedException>(() => new ServiceCollection().LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithDelete())));
        }

        [TestMethod]
        public void LoadContext_ConCreate_FueraDeDevelopment_LanzaYNoCrea()
        {
            using var db = new SqliteFileDatabase(create: false);

            Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithCreate()));

            Assert.AreEqual(0, db.Tables(nameof(StaticEntity)), "Crea la base fuera de Development.");
        }

        [TestMethod]
        public void LoadContext_ConMigrate_FueraDeDevelopment_LanzaYNoMigra()
        {
            using var db = new SqliteFileDatabase(create: false);

            Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithMigrate()));

            Assert.AreEqual(0, db.Tables("__EFMigrationsHistory"), "Migra fuera de Development.");
        }

        [TestMethod]
        public void LoadSqlServer_ConDelete_FueraDeDevelopment_LanzaSinConectar()
        {
            var exception = Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadSqlServer<SqliteContext>(options => options.WithConnectionString(SqlServerConnection).WithDelete()));

            StringAssert.Contains(exception.Message, "Production");
        }

        [TestMethod]
        public void LoadContext_SinCrearNiMigrar_FueraDeDevelopment_NoLanza()
        {
            using var db = new SqliteFileDatabase();

            using var context = Services(Environments.Production).LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)));

            Assert.AreEqual(0, context.Set<StaticEntity>().Count());
        }

        [TestMethod]
        public void LoadContext_ConDelete_FueraDeDevelopment_PermitidoDesdeCodigo_Borra()
        {
            using var db = new SqliteFileDatabase();
            using (var seed = db.NewContext())
            {
                seed.Add(new StaticEntity { Name = "vieja" });
                seed.SaveChanges();
            }

            using var context = Services(Environments.Production).LoadContext<SqliteContext>(options => options
                .WithOptions(o => o.UseSqlite(db.ConnectionString))
                .WithDelete()
                .WithCreate()
                .WithAllowDeleteOutsideDevelopment()
                .WithAllowCreateOrMigrateOutsideDevelopment());

            Assert.AreEqual(0, context.Set<StaticEntity>().Count());
        }

        [TestMethod]
        public void LoadContext_ConDelete_PermitidoSoloBorrar_CrearSigueLanzando()
        {
            using var db = new SqliteFileDatabase();

            var exception = Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadContext<SqliteContext>(options => options
                .WithOptions(o => o.UseSqlite(db.ConnectionString))
                .WithDelete()
                .WithCreate()
                .WithAllowDeleteOutsideDevelopment()));

            StringAssert.Contains(exception.Message, "WithAllowCreateOrMigrateOutsideDevelopment");
            Assert.AreEqual(1, db.Tables(nameof(StaticEntity)), "Borra antes de comprobar que puede crear.");
        }

        [TestMethod]
        public void LoadContext_ConMigrate_FueraDeDevelopment_PermitidoDesdeCodigo_Migra()
        {
            using var db = new SqliteFileDatabase(create: false);

            using var context = Services(Environments.Production).LoadContext<SqliteContext>(options => options
                .WithOptions(o => o.UseSqlite(db.ConnectionString))
                .WithMigrate()
                .WithAllowCreateOrMigrateOutsideDevelopment());

            Assert.AreEqual(1, db.Tables("__EFMigrationsHistory"));
        }

        [TestMethod]
        public void LoadContext_SinIHostEnvironment_UsaLaVariableDeEntorno()
        {
            using var db = new SqliteFileDatabase(create: false);

            WithoutEnvironmentVariables(() =>
            {
                System.Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
                using var context = new ServiceCollection().LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithCreate());
            });

            Assert.AreEqual(1, db.Tables(nameof(StaticEntity)));

            WithoutEnvironmentVariables(() =>
            {
                System.Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Production");
                Assert.ThrowsExactly<SharedException>(() => new ServiceCollection().LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithDelete()));
            });
        }

        [TestMethod]
        public void LoadContext_DevelopmentSinDistinguirMayusculas()
        {
            using var db = new SqliteFileDatabase(create: false);

            using var context = Services("development").LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithCreate());

            Assert.AreEqual(1, db.Tables(nameof(StaticEntity)));
        }

        [TestMethod]
        public void LoadSqlServer_PermisosLleganASqlServerSettings()
        {
            var options = new SqlServerOptions().WithAllowDeleteOutsideDevelopment().WithAllowCreateOrMigrateOutsideDevelopment();

            Assert.IsTrue(options.SqlServerSettings.AllowDeleteOutsideDevelopment);
            Assert.IsTrue(options.SqlServerSettings.AllowCreateOrMigrateOutsideDevelopment);
        }

        [TestMethod]
        public void Permisos_NoSeActivanDesdeLaConfiguracion()
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new System.Collections.Generic.Dictionary<string, string?>
                {
                    ["SqlServerSettings:Delete"] = "true",
                    ["SqlServerSettings:AllowDeleteOutsideDevelopment"] = "true",
                    ["SqlServerSettings:AllowCreateOrMigrateOutsideDevelopment"] = "true",
                })
                .Build();
            var settings = new SqlServerSettings();
            configuration.GetSection("SqlServerSettings").Bind(settings);

            Assert.IsTrue(settings.Delete);
            Assert.IsFalse(settings.AllowDeleteOutsideDevelopment, "La configuración permite borrar fuera de Development.");
            Assert.IsFalse(settings.AllowCreateOrMigrateOutsideDevelopment, "La configuración permite crear o migrar fuera de Development.");
        }

        [TestMethod]
        public void LoadSqlServer_SinAjustes_Lanza()
        {
            Assert.ThrowsExactly<SharedException>(() => new ServiceCollection().LoadSqlServer<SqliteContext>((SqlServerSettings?)null));
        }

        [TestMethod]
        public void LoadSqlServer_LogErrors_DecideElRegistroDeErrores()
        {
            using var con = new ServiceCollection().LoadSqlServer<SqliteContext>(options => options.WithConnectionString(SqlServerConnection).WithLogErrors(true));
            using var sin = new ServiceCollection().LoadSqlServer<SqliteContext>(options => options.WithConnectionString(SqlServerConnection).WithLogErrors(false));

            Assert.IsTrue(CoreOptions(con).IsSensitiveDataLoggingEnabled, "LogErrors no registra los errores.");
            Assert.IsFalse(CoreOptions(sin).IsSensitiveDataLoggingEnabled, "Registra los errores sin LogErrors.");
        }

        [TestMethod]
        public void LoadSqlServer_ConUnidadDeTrabajo_RegistraContextoYUnidad()
        {
            var services = new ServiceCollection();

            using var context = services.LoadSqlServer<SqliteContext, SqliteUnitOfWork>(options => options.WithConnectionString(SqlServerConnection).WithLogErrors(true));

            Assert.IsTrue(services.Any(x => x.ServiceType == typeof(EntityFrameworkDbContext) && x.ImplementationType == typeof(SqliteContext)));
            Assert.IsTrue(services.Any(x => x.ServiceType == typeof(IEntityFrameworkUnitOfWork) && x.ImplementationType == typeof(SqliteUnitOfWork)));
            Assert.AreEqual("Microsoft.EntityFrameworkCore.SqlServer", context.Database.ProviderName);
            Assert.IsTrue(CoreOptions(context).IsSensitiveDataLoggingEnabled, "LogErrors no registra los errores.");

            using var sin = new ServiceCollection().LoadSqlServer<SqliteContext, SqliteUnitOfWork>(options => options.WithConnectionString(SqlServerConnection));
            Assert.IsFalse(CoreOptions(sin).IsSensitiveDataLoggingEnabled, "Registra los errores sin LogErrors.");
        }

        private static ServiceCollection Services(string environment)
        {
            var services = new ServiceCollection();
            services.AddSingleton<IHostEnvironment>(new TestHostEnvironment(environment));
            return services;
        }

        // El entorno sale del proceso si no hay IHostEnvironment: sin variables, es producción.
        private static void WithoutEnvironmentVariables(Action action)
        {
            var aspnet = System.Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
            var dotnet = System.Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
            System.Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", null);
            System.Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", null);

            try
            {
                action();
            }
            finally
            {
                System.Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", aspnet);
                System.Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", dotnet);
            }
        }

        private static CoreOptionsExtension CoreOptions(DbContext context)
            => context.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()!;

        private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
        {
            public string EnvironmentName { get; set; } = environmentName;

            public string ApplicationName { get; set; } = "Tests";

            public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }
    }
}
