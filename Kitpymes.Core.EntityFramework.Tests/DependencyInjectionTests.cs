using System;
using System.Linq;
using Kitpymes.Core.EntityFramework.Tests.Sqlite;
using Kitpymes.Core.Shared.Extensions;
using Kitpymes.Core.Shared.Util;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.SqlClient;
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

        // Un puerto cerrado: llegar a la base falla enseguida con SqlException.
        private const string ClosedSqlServer = "Server=tcp:127.0.0.1,1;Database=kpy;Connect Timeout=2;TrustServerCertificate=True";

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

            Assert.IsFalse(CoreOptions(context).IsSensitiveDataLoggingEnabled, "Vuelca los valores de los parámetros sin que nadie lo pida.");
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

            using var context = Services(Environments.Development).LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithDelete().WithAllowDelete().WithCreate());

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

        // Con una conexión a un puerto cerrado, pasar la protección se ve como un fallo de conexión (SqlException).
        [TestMethod]
        [DataRow("Production")]
        [DataRow("Staging")]
        [DataRow("Dev")]
        public void LoadSqlServer_ConDelete_FueraDeDevelopment_LanzaSinConectar(string environment)
        {
            var exception = Assert.ThrowsExactly<SharedException>(() => Services(environment).LoadSqlServer<SqliteContext>(options => options.WithConnectionString(ClosedSqlServer).WithDelete()));

            StringAssert.Contains(exception.Message, $"'{environment}'");
            StringAssert.Contains(exception.Message, "WithAllowDeleteOutsideDevelopment");
        }

        [TestMethod]
        public void LoadSqlServer_ConCreateOMigrate_FueraDeDevelopment_LanzaSinConectar()
        {
            var create = Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadSqlServer<SqliteContext>(options => options.WithConnectionString(ClosedSqlServer).WithCreate()));
            var migrate = Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadSqlServer<SqliteContext, SqliteUnitOfWork>(options => options.WithConnectionString(ClosedSqlServer).WithMigrate()));

            StringAssert.Contains(create.Message, "WithAllowCreateOrMigrateOutsideDevelopment");
            StringAssert.Contains(migrate.Message, "WithAllowCreateOrMigrateOutsideDevelopment");
        }

        [TestMethod]
        public void LoadSqlServer_ConUnidadDeTrabajo_ConDelete_FueraDeDevelopment_Lanza()
        {
            Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadSqlServer<SqliteContext, SqliteUnitOfWork>(options => options.WithConnectionString(ClosedSqlServer).WithDelete()));
        }

        [TestMethod]
        public void LoadSqlServer_ConDelete_PermitidoSoloBorrar_CrearSigueLanzando()
        {
            var exception = Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadSqlServer<SqliteContext>(options => options
                .WithConnectionString(ClosedSqlServer)
                .WithDelete()
                .WithCreate()
                .WithAllowDeleteOutsideDevelopment()));

            StringAssert.Contains(exception.Message, "WithAllowCreateOrMigrateOutsideDevelopment");
        }

        [TestMethod]
        public void LoadSqlServer_FueraDeDevelopment_ConPermiso_LlegaALaBase()
        {
            Assert.ThrowsExactly<SqlException>(() => Services(Environments.Production).LoadSqlServer<SqliteContext>(options => options
                .WithConnectionString(ClosedSqlServer)
                .WithDelete()
                .WithCreate()
                .WithAllowDeleteOutsideDevelopment()
                .WithAllowCreateOrMigrateOutsideDevelopment()));
        }

        [TestMethod]
        public void LoadSqlServer_EnDevelopment_LlegaALaBase()
        {
            Assert.ThrowsExactly<SqlException>(() => Services("development").LoadSqlServer<SqliteContext>(options => options.WithConnectionString(ClosedSqlServer).WithDelete().WithAllowDelete().WithCreate()));
        }

        [TestMethod]
        public void LoadSqlServer_SinCrearMigrarNiBorrar_FueraDeDevelopment_NoLanza()
        {
            using var context = Services(Environments.Production).LoadSqlServer<SqliteContext>(options => options.WithConnectionString(ClosedSqlServer).WithLogErrors(true));

            Assert.AreEqual("Microsoft.EntityFrameworkCore.SqlServer", context.Database.ProviderName);
        }

        [TestMethod]
        public void LoadSqlServer_SinIHostEnvironment_SinVariables_EsProduccion()
        {
            WithoutEnvironmentVariables(() =>
            {
                var exception = Assert.ThrowsExactly<SharedException>(() => new ServiceCollection().LoadSqlServer<SqliteContext>(options => options.WithConnectionString(ClosedSqlServer).WithDelete()));
                StringAssert.Contains(exception.Message, "'Production'");
            });
        }

        [TestMethod]
        public void LoadSqlServer_SinIHostEnvironment_UsaLasVariablesDeEntorno()
        {
            WithoutEnvironmentVariables(() =>
            {
                System.Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
                Assert.ThrowsExactly<SqlException>(() => new ServiceCollection().LoadSqlServer<SqliteContext>(options => options.WithConnectionString(ClosedSqlServer).WithDelete().WithAllowDelete()));
            });

            WithoutEnvironmentVariables(() =>
            {
                System.Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Production");
                Assert.ThrowsExactly<SharedException>(() => new ServiceCollection().LoadSqlServer<SqliteContext>(options => options.WithConnectionString(ClosedSqlServer).WithDelete()));
            });
        }

        [TestMethod]
        public void LoadSqlServer_IHostEnvironmentPorFactoria_GanaALaVariable()
        {
            WithoutEnvironmentVariables(() =>
            {
                System.Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
                var services = new ServiceCollection();
                services.AddSingleton<IHostEnvironment>(_ => new TestHostEnvironment(Environments.Production));

                Assert.ThrowsExactly<SharedException>(() => services.LoadSqlServer<SqliteContext>(options => options.WithConnectionString(ClosedSqlServer).WithDelete()));
            });
        }

        // El host real de ASP.NET (WebApplication) y el de .NET registran su IHostEnvironment: el entorno sale de ahí,
        // aunque las variables del proceso digan otra cosa.
        [TestMethod]
        public void LoadSqlServer_ConWebApplication_LeeSuEntorno()
        {
            WithoutEnvironmentVariables(() =>
            {
                System.Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
                var production = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
                var exception = Assert.ThrowsExactly<SharedException>(() => production.Services.LoadSqlServer<SqliteContext>(options => options.WithConnectionString(ClosedSqlServer).WithDelete()));
                StringAssert.Contains(exception.Message, "'Production'");

                System.Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Production");
                var development = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
                Assert.ThrowsExactly<SqlException>(() => development.Services.LoadSqlServer<SqliteContext>(options => options.WithConnectionString(ClosedSqlServer).WithDelete().WithAllowDelete()));
            });
        }

        [TestMethod]
        public void LoadSqlServer_ConHostDeNet_LeeSuEntorno()
        {
            WithoutEnvironmentVariables(() =>
            {
                System.Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Development");
                var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Staging });

                var exception = Assert.ThrowsExactly<SharedException>(() => builder.Services.LoadSqlServer<SqliteContext>(options => options.WithConnectionString(ClosedSqlServer).WithMigrate()));
                StringAssert.Contains(exception.Message, "'Staging'");
            });
        }

        // Borrar exige un permiso dado desde código también en Development, y ese permiso no vale fuera.
        [TestMethod]
        public void LoadContext_ConDelete_SinPermiso_LanzaTambienEnDevelopment()
        {
            using var db = ConDatos();

            var development = Assert.ThrowsExactly<SharedException>(() => Services(Environments.Development).LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithDelete().WithCreate()));
            var production = Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithDelete().WithAllowDelete()));

            StringAssert.Contains(development.Message, "WithAllowDelete()");
            StringAssert.Contains(production.Message, "WithAllowDeleteOutsideDevelopment()");
            using var context = db.NewContext();
            Assert.AreEqual(1, context.Set<StaticEntity>().Count(), "Ha borrado la base.");
        }

        [TestMethod]
        public void LoadContext_ConDelete_ConPermisoParaTodos_BorraFueraDeDevelopment()
        {
            using var db = ConDatos();

            using var context = Services(Environments.Production).LoadContext<SqliteContext>(options => options
                .WithOptions(o => o.UseSqlite(db.ConnectionString))
                .WithDelete()
                .WithCreate()
                .WithAllowDeleteOutsideDevelopment()
                .WithAllowCreateOrMigrateOutsideDevelopment());

            Assert.AreEqual(0, context.Set<StaticEntity>().Count());
        }

        [TestMethod]
        public void LoadContext_ConCreateOMigrate_FueraDeDevelopment_Lanza()
        {
            using var db = new SqliteFileDatabase(create: false);

            Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithCreate()));
            Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithMigrate()));

            Assert.AreEqual(0, db.Tables(nameof(StaticEntity)));
        }

        // Con dos contextos en la misma base, el segundo borraba lo del primero y no creaba lo suyo.
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void LoadContext_DosContextosEnLaMismaBase_CreaLasTablasDeLosDos(bool delete)
        {
            using var db = new SqliteFileDatabase(create: false);
            var services = Services(Environments.Development);
            void Options(EntityFrameworkOptions options) => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithCreate().WithDelete(delete).WithAllowDelete();

            using var first = services.LoadContext<SqliteContext>(Options);
            first.Add(new StaticEntity { Name = "del primero" });
            first.SaveChanges();
            using var second = services.LoadContext<SaveContextPooled>(Options);
            using var again = services.LoadContext<SaveContextPooled>(Options);

            Assert.AreEqual(1, first.Set<StaticEntity>().Count(), "El segundo contexto ha borrado lo del primero.");
            Assert.AreEqual(1, db.Tables(nameof(Plan)), "El segundo contexto no tiene sus tablas.");
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void LoadContext_ElSegundoContextoPideBorrar_LanzaYNoBorraLoDelPrimero(bool create)
        {
            using var db = create ? new SqliteFileDatabase(create: false) : ConDatos();
            var services = Services(Environments.Development);
            using var first = services.LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithCreate());

            var exception = Assert.ThrowsExactly<InvalidOperationException>(() => services.LoadContext<SaveContextPooled>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithCreate().WithDelete().WithAllowDelete()));

            StringAssert.Contains(exception.Message, nameof(SaveContextPooled));
            Assert.AreEqual(1, db.Tables(nameof(StaticEntity)), "Ha borrado lo del primero.");
        }

        [TestMethod]
        public void LoadContext_ElPrimeroMigraYElSegundoCrea_Lanza()
        {
            using var db = new SqliteFileDatabase(create: false);
            var services = Services(Environments.Development);
            using var first = services.LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithMigrate());

            Assert.ThrowsExactly<InvalidOperationException>(() => services.LoadContext<SaveContextPooled>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithCreate()));
        }

        [TestMethod]
        public void LoadContext_EnMemoria_ConDelete_EmpiezaDeCero()
        {
            var name = Guid.NewGuid().ToString();
            void Options(EntityFrameworkOptions options) => options.WithOptions(o => o.UseInMemoryDatabase(name));
            using (var seed = new ServiceCollection().LoadContext<SqliteContext>(Options))
            {
                seed.Add(new StaticEntity { Name = "vieja" });
                seed.SaveChanges();
            }

            using var context = Services(Environments.Development).LoadContext<SqliteContext>(options =>
            {
                Options(options);
                options.WithDelete().WithAllowDelete().WithCreate();
            });

            Assert.AreEqual(0, context.Set<StaticEntity>().Count());
        }

        [TestMethod]
        public void LoadSqlServer_ConOpcionesPropias_LleganAlContexto()
        {
            using var context = Services(Environments.Production).LoadSqlServer<SqliteContext>(options => options.WithConnectionString(SqlServerConnection).WithMigrationsHistory("__Historial", "identity").WithDomainEventsMaxRounds(7));

            Assert.AreEqual("__Historial", Relational(context).MigrationsHistoryTableName);
            Assert.IsTrue(context.GetService<IDbContextOptions>().Extensions.Any(x => x.Info.LogFragment.Contains("DomainEventsMaxRounds=7", StringComparison.Ordinal)));
        }

        [TestMethod]
        public void LoadContext_ElModeloQueNoCuadra_FallaAlArrancar()
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => new ServiceCollection().LoadContext<LateEntityContext>(options => options.WithOptions(o => o.UseSqlite("DataSource=:memory:"))));
        }

        [TestMethod]
        public void LoadContext_ConHistorialDeMigraciones_UsaSuTabla()
        {
            using var db = new SqliteFileDatabase(create: false);

            using var context = new ServiceCollection().LoadContext<SqliteContext>(options => options.WithOptions(o => o.UseSqlite(db.ConnectionString)).WithMigrationsHistory("__Historial", "identity"));

            var relational = Relational(context);
            Assert.AreEqual("__Historial", relational.MigrationsHistoryTableName);
            Assert.AreEqual("identity", relational.MigrationsHistoryTableSchema);
            Assert.ThrowsExactly<SharedException>(() => new EntityFrameworkOptions().WithMigrationsHistory(string.Empty));
        }

        [TestMethod]
        public void LoadDatabase_LasOpcionesDeUnContextoNoPasanAlSiguiente()
        {
            var services = Services(Environments.Production);
            services.AddSingleton(new DatabaseSettings { DbProvider = "SqlServer", SqlServerSettings = new SqlServerSettings { Connection = SqlServerConnection } });

            services.LoadDatabase<IEntityFrameworkDbContext, SqliteContext>(options => options.WithMigrationsHistory("__Historial", "identity"));
            services.LoadDatabase<SaveContextPooled>();

            using var scope = services.BuildServiceProvider().CreateScope();
            Assert.AreEqual("identity", Relational(scope.ServiceProvider.GetRequiredService<SqliteContext>()).MigrationsHistoryTableSchema);
            Assert.IsNull(Relational(scope.ServiceProvider.GetRequiredService<SaveContextPooled>()).MigrationsHistoryTableSchema);
        }

        [TestMethod]
        public void LoadDatabase_ConDeleteEnLaConfiguracion_LanzaSinConectar()
        {
            var services = Services(Environments.Development);
            services.AddSingleton(new DatabaseSettings { DbProvider = "SqlServer", SqlServerSettings = new SqlServerSettings { Connection = ClosedSqlServer, Delete = true, Create = true } });

            Assert.ThrowsExactly<SharedException>(() => services.LoadDatabase<SqliteContext>());
            Assert.ThrowsExactly<SqlException>(() => services.LoadDatabase<SqliteContext>(options => options.WithAllowDelete()));
            Assert.ThrowsExactly<SharedException>(() => services.LoadDatabase<SqliteContext>(), "El permiso de un contexto vale para el siguiente.");
        }

        [TestMethod]
        public void LoadDatabase_Memory_AdmiteOpciones()
        {
            var services = new ServiceCollection();
            services.AddSingleton(new DatabaseSettings { DbProvider = "Memory" });

            services.LoadDatabase<SqliteContext>(options => options.WithMigrationsHistory("__Historial").WithDomainEventsMaxRounds(7));

            using var scope = services.BuildServiceProvider().CreateScope();
            var extension = scope.ServiceProvider.GetRequiredService<SqliteContext>().GetService<IDbContextOptions>().Extensions.Single(x => x.GetType().Namespace == "Kitpymes.Core.EntityFramework");
            var debugInfo = new System.Collections.Generic.Dictionary<string, string>();
            extension.Info.PopulateDebugInfo(debugInfo);
            StringAssert.Contains(extension.Info.LogFragment, "DomainEventsMaxRounds=7");
            Assert.AreEqual("7", debugInfo["Kitpymes:DomainEventsMaxRounds"]);
            Assert.IsFalse(extension.Info.IsDatabaseProvider);
            Assert.AreSame(extension.Info, extension.Info);
            Assert.ThrowsExactly<ArgumentNullException>(() => services.LoadDatabase<SqliteContext>(null!));
        }

        [TestMethod]
        public void LoadSqlServer_OpcionesFueraDeLaLambda_FueraDeDevelopment_Lanza()
        {
            var options = new SqlServerOptions().WithConnectionString(ClosedSqlServer).WithDelete();

            Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadSqlServer<SqliteContext>(options.SqlServerSettings));
            Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadSqlServer<SqliteContext, SqliteUnitOfWork>(options.SqlServerSettings));

            var migrate = new SqlServerOptions().WithConnectionString(ClosedSqlServer).WithMigrate();

            Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadSqlServer<SqliteContext>(migrate.SqlServerSettings));
        }

        // Por cualquier camino: la propiedad asignada a mano y SqlServerSettings creado a mano.
        [TestMethod]
        public void LoadSqlServer_AjustesAMano_FueraDeDevelopment_Lanza()
        {
            Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadSqlServer<SqliteContext>(options =>
            {
                options.WithConnectionString(ClosedSqlServer);
                options.SqlServerSettings.Migrate = true;
            }));

            Assert.ThrowsExactly<SharedException>(() => Services(Environments.Production).LoadSqlServer<SqliteContext>(new SqlServerSettings { Connection = ClosedSqlServer, Delete = true }));
        }

        // WithLogErrors de SqlServerOptions antes no hacía nada: fuera de Development registra los errores sin los
        // valores de los parámetros (datos personales).
        [TestMethod]
        public void LoadSqlServer_WithLogErrors_FueraDeDevelopment_SinDatosSensibles()
        {
            using var production = Services(Environments.Production).LoadSqlServer<SqliteContext>(options => options.WithConnectionString(ClosedSqlServer).WithLogErrors(true));
            using var development = Services(Environments.Development).LoadSqlServer<SqliteContext>(options => options.WithConnectionString(ClosedSqlServer).WithLogErrors(true));

            Assert.IsFalse(CoreOptions(production).IsSensitiveDataLoggingEnabled, "Vuelca los valores de los parámetros fuera de Development.");
            Assert.IsTrue(CoreOptions(production).DetailedErrorsEnabled);
            Assert.IsTrue(CoreOptions(development).IsSensitiveDataLoggingEnabled);
        }

        [TestMethod]
        public void LoadSqlServer_LogErrorsDeLaConfiguracion_FueraDeDevelopment_SinDatosSensibles()
        {
            using var context = Services(Environments.Production).LoadSqlServer<SqliteContext>(new SqlServerSettings { Connection = ClosedSqlServer, LogErrors = true });

            Assert.IsFalse(CoreOptions(context).IsSensitiveDataLoggingEnabled);
            Assert.IsTrue(CoreOptions(context).DetailedErrorsEnabled);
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
                    ["DatabaseSettings:DbProvider"] = "SqlServer",
                    ["DatabaseSettings:SqlServerSettings:Delete"] = "true",
                    ["DatabaseSettings:SqlServerSettings:AllowDeleteOutsideDevelopment"] = "true",
                    ["DatabaseSettings:SqlServerSettings:AllowCreateOrMigrateOutsideDevelopment"] = "true",
                })
                .Build();
            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(configuration);

            // El mismo camino que LoadDatabase: ToSettings de Kitpymes.Core.Shared.
            var settings = services.ToSettings<DatabaseSettings>().SqlServerSettings!;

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
            using var con = Services(Environments.Development).LoadSqlServer<SqliteContext>(options => options.WithConnectionString(SqlServerConnection).WithLogErrors(true));
            using var sin = new ServiceCollection().LoadSqlServer<SqliteContext>(options => options.WithConnectionString(SqlServerConnection).WithLogErrors(false));

            Assert.IsTrue(CoreOptions(con).IsSensitiveDataLoggingEnabled, "LogErrors no registra los errores.");
            Assert.IsFalse(CoreOptions(sin).IsSensitiveDataLoggingEnabled, "Registra los errores sin LogErrors.");
        }

        [TestMethod]
        public void LoadSqlServer_ConUnidadDeTrabajo_RegistraContextoYUnidad()
        {
            var services = new ServiceCollection();

            services.AddSingleton<IHostEnvironment>(new TestHostEnvironment(Environments.Development));
            using var context = services.LoadSqlServer<SqliteContext, SqliteUnitOfWork>(options => options.WithConnectionString(SqlServerConnection).WithLogErrors(true));

            Assert.IsTrue(services.Any(x => x.ServiceType == typeof(EntityFrameworkDbContext) && x.ImplementationType == typeof(SqliteContext)));
            Assert.IsTrue(services.Any(x => x.ServiceType == typeof(IEntityFrameworkUnitOfWork) && x.ImplementationType == typeof(SqliteUnitOfWork)));
            Assert.AreEqual("Microsoft.EntityFrameworkCore.SqlServer", context.Database.ProviderName);
            Assert.IsTrue(CoreOptions(context).IsSensitiveDataLoggingEnabled, "LogErrors no registra los errores.");

            using var sin = new ServiceCollection().LoadSqlServer<SqliteContext, SqliteUnitOfWork>(options => options.WithConnectionString(SqlServerConnection));
            Assert.IsFalse(CoreOptions(sin).IsSensitiveDataLoggingEnabled, "Registra los errores sin LogErrors.");
        }

        // Una base con una fila, para ver si se borra.
        private static SqliteFileDatabase ConDatos()
        {
            var db = new SqliteFileDatabase();
            using var seed = db.NewContext();
            seed.Add(new StaticEntity { Name = "vieja" });
            seed.SaveChanges();
            return db;
        }

        private static RelationalOptionsExtension Relational(DbContext context)
            => context.GetService<IDbContextOptions>().Extensions.OfType<RelationalOptionsExtension>().Single();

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
