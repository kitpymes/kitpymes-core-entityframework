// -----------------------------------------------------------------------
// <copyright file="EntityFrameworkDependencyInjection.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System;
using System.Linq;
using Kitpymes.Core.Shared.Extensions;
using Kitpymes.Core.Shared.Util;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

/*
    Clase de extensión EntityFrameworkDependencyInjection
    Contiene las extensiones de los servicios de entity framework
*/

/// <summary>
/// Clase de extensión <c>EntityFrameworkDependencyInjection</c>.
/// Contiene las extensiones de los servicios de entity framework.
/// </summary>
/// <remarks>
/// <para>En esta clase se pueden agregar todas las extensiones de los servicios para entity framework.</para>
/// </remarks>
public static class EntityFrameworkDependencyInjection
{
    /// <summary>
    /// Carga la configuración de la base de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static IServiceCollection LoadDatabase<TDbContext>(this IServiceCollection services)
        where TDbContext : EntityFrameworkDbContext
        => services.LoadDatabase<TDbContext>(_ => { });

    /// <summary>
    /// Carga la configuración de la base de datos, con las opciones de este contexto.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="options">Lo de este contexto: permisos, historial de migraciones, tope de los eventos. Gana a la configuración. El proveedor sale de ella: <c>WithOptions</c> no se usa.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static IServiceCollection LoadDatabase<TDbContext>(this IServiceCollection services, Action<EntityFrameworkOptions> options)
        where TDbContext : EntityFrameworkDbContext
    {
        ArgumentNullException.ThrowIfNull(options);

        var databaseSettings = services.ToSettings<DatabaseSettings>().ToThrowIfNullOrEmpty();

        var dbProvider = databaseSettings.DbProvider.ToEnum<DbProvider>();

        switch (dbProvider)
        {
            case DbProvider.Memory:
                var memoryOptions = new EntityFrameworkOptions();
                options(memoryOptions);
                services.LoadContext<TDbContext>(memoryOptions.EntityFrameworkSettings.WithInMemoryDatabase(typeof(TDbContext).Name, null));
                break;
            case DbProvider.SqlServer:
                var sqlServerOptions = databaseSettings.SqlServerSettings.ToThrowIfNullOrEmpty().ToOptions();
                options(sqlServerOptions);
                services.LoadSqlServer<TDbContext>(sqlServerOptions.SqlServerSettings);
                break;
            case DbProvider.SQLite:
            default:
                Verify.ToThrowIf($"Unsupported database provider: {databaseSettings.DbProvider}", () => true);
                break;
        }

        return services;
    }

    /// <summary>
    /// Carga la configuración de la base de datos.
    /// </summary>
    /// <typeparam name="TIDbContext">Tipo de interfaz del contexto.</typeparam>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static IServiceCollection LoadDatabase<TIDbContext, TDbContext>(
        this IServiceCollection services)
      where TIDbContext : class
      where TDbContext : EntityFrameworkDbContext, TIDbContext
        => services.LoadDatabase<TIDbContext, TDbContext>(_ => { });

    /// <summary>
    /// Carga la configuración de la base de datos, con las opciones de este contexto.
    /// </summary>
    /// <typeparam name="TIDbContext">Tipo de interfaz del contexto.</typeparam>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="options">Lo de este contexto: permisos, historial de migraciones, tope de los eventos. Gana a la configuración. El proveedor sale de ella: <c>WithOptions</c> no se usa.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static IServiceCollection LoadDatabase<TIDbContext, TDbContext>(
        this IServiceCollection services,
        Action<EntityFrameworkOptions> options)
      where TIDbContext : class
      where TDbContext : EntityFrameworkDbContext, TIDbContext
    {
        services.AddScoped<TIDbContext, TDbContext>();

        return services.LoadDatabase<TDbContext>(options);
    }

    #region SqlServer

    /// <summary>
    /// Carga un contexto de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="sqlServerSettings">Configuración de sql server y entity framework.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static TDbContext LoadSqlServer<TDbContext>(
       this IServiceCollection services,
       SqlServerSettings? sqlServerSettings)
    where TDbContext : EntityFrameworkDbContext
    {
        var settings = sqlServerSettings.ToThrowIfNullOrEmpty();

        return services.LoadContext<TDbContext>(services.WithSqlServer(settings));
    }

    /// <summary>
    /// Carga un contexto de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="sqlServerOptions">Configuración de sql server y entity framework.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static TDbContext LoadSqlServer<TDbContext>(
        this IServiceCollection services,
        Action<SqlServerOptions> sqlServerOptions)
            where TDbContext : EntityFrameworkDbContext
    {
        var settings = sqlServerOptions.ToConfigureOrDefault().SqlServerSettings;

        return services.LoadSqlServer<TDbContext>(settings);
    }

    #endregion SqlServer

    #region SqlServerWithUnitOfWork

    /// <summary>
    /// Carga un contexto de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <typeparam name="TUnitOfWork">Tipo de unidad de trabajo.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="sqlServerOptions">Configuración de sql server y entity framework.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static TDbContext LoadSqlServer<TDbContext, TUnitOfWork>(
        this IServiceCollection services,
        Action<SqlServerOptions> sqlServerOptions)
            where TDbContext : EntityFrameworkDbContext
            where TUnitOfWork : EntityFrameworkUnitOfWork<TDbContext>
    {
        var settings = sqlServerOptions.ToConfigureOrDefault().SqlServerSettings;

        return services.LoadSqlServer<TDbContext, TUnitOfWork>(settings);
    }

    /// <summary>
    /// Carga un contexto de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <typeparam name="TUnitOfWork">Tipo de unidad de trabajo.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="sqlServerSettings">Configuración de sql server y entity framework.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static TDbContext LoadSqlServer<TDbContext, TUnitOfWork>(
        this IServiceCollection services,
        SqlServerSettings sqlServerSettings)
            where TDbContext : EntityFrameworkDbContext
            where TUnitOfWork : EntityFrameworkUnitOfWork<TDbContext>
    {
        var settings = sqlServerSettings.ToThrowIfNullOrEmpty();

        services
            .AddScoped<EntityFrameworkDbContext, TDbContext>()
            .AddScoped<IEntityFrameworkUnitOfWork, TUnitOfWork>();

        return services.LoadContext<TDbContext>(services.WithSqlServer(settings));
    }

    #endregion SqlServerWithUnitOfWork

    #region Inmemory

    /// <summary>
    /// Carga un contexto de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="inMemoryDbContextOptions">Configuración del contexto.</param>
    /// <param name="databaseName">Nombre de la base de datos.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static TDbContext LoadInMemoryDatabase<TDbContext>(
        this IServiceCollection services,
        Action<InMemoryDbContextOptionsBuilder>? inMemoryDbContextOptions = null,
        string? databaseName = null)
            where TDbContext : DbContext
        => services.LoadContext<TDbContext>(new EntityFrameworkSettings().WithInMemoryDatabase(databaseName ?? typeof(TDbContext).Name, inMemoryDbContextOptions));

    #endregion Inmemory

    #region DbContext

    /// <summary>
    /// Carga un contexto de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="entityFrameworkOptions">Configuración de entity framework.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static TDbContext LoadContext<TDbContext>(
        this IServiceCollection services,
        Action<EntityFrameworkOptions> entityFrameworkOptions)
            where TDbContext : DbContext
    {
        var settings = entityFrameworkOptions.ToConfigureOrDefault().EntityFrameworkSettings;

        return services.LoadContext<TDbContext>(settings);
    }

    /// <summary>
    /// Carga un contexto de datos.
    /// </summary>
    /// <typeparam name="TDbContext">Tipo de contexto.</typeparam>
    /// <param name="services">Collección de servicios.</param>
    /// <param name="entityFrameworkSettings">Configuración de entity framework.</param>
    /// <returns>TDbContext | ApplicationException.</returns>
    public static TDbContext LoadContext<TDbContext>(
       this IServiceCollection services,
       EntityFrameworkSettings entityFrameworkSettings)
           where TDbContext : DbContext
    {
        var settings = entityFrameworkSettings.ToThrowIfNullOrEmpty();

        services.ToThrowIfUnsafe(settings);

        var context = services
            .AddDbContextFactory<TDbContext>(options => options.WithContextOptions(settings), ServiceLifetime.Scoped)
                .ToService<TDbContext>()
                    .ToThrowIfNullOrEmpty();

        // Construye el modelo ya: lo que no cuadra falla al arrancar y no en el primer uso.
        _ = context.Model;

        if (settings.Delete == true || settings.Create == true || settings.Migrate == true)
        {
            services.ToPreparedDatabases().Prepare(context, settings);
        }

        return context;
    }

    #endregion DbContext

    #region Private

    // Borrar exige siempre un permiso dado desde código, también en Development: un "Delete": true olvidado en la
    // configuración no puede vaciar una base. Crear y migrar, sólo en Development salvo permiso. Antes de tocar la base y
    // por cualquier camino, porque todos acaban en LoadContext.
    private static void ToThrowIfUnsafe(this IServiceCollection services, EntityFrameworkSettings settings)
    {
        var delete = settings.Delete == true && !settings.AllowDeleteOutsideDevelopment;
        var createOrMigrate = (settings.Create == true || settings.Migrate == true) && !settings.AllowCreateOrMigrateOutsideDevelopment;

        if (!delete && !createOrMigrate)
        {
            return;
        }

        var environment = services.ToEnvironmentName();
        var development = IsDevelopment(environment);

        Verify.ToThrowIf(
            "Delete borra la base en cada arranque y no hay permiso: no se ejecuta. El permiso se da desde código, con WithAllowDelete(), y vale sólo en Development.",
            () => delete && development && !settings.AllowDelete);

        Verify.ToThrowIf(
            $"Delete borra la base en cada arranque y el entorno es '{environment}', no Development: no se ejecuta. Si de verdad hay que borrarla fuera de Development, WithAllowDeleteOutsideDevelopment().",
            () => delete && !development);

        Verify.ToThrowIf(
            $"Create o Migrate cambian la base al arrancar y el entorno es '{environment}', no Development: no se ejecutan. Para permitirlo fuera de Development, WithAllowCreateOrMigrateOutsideDevelopment().",
            () => createOrMigrate && !development);
    }

    private static bool IsDevelopment(string environment) => string.Equals(environment, Environments.Development, StringComparison.OrdinalIgnoreCase);

    // Las opciones de la aplicación, más las que la librería lleva hasta el contexto.
    private static void WithContextOptions(this DbContextOptionsBuilder options, EntityFrameworkSettings settings)
    {
        settings.DbContextOptions?.Invoke(options);

        var infrastructure = (IDbContextOptionsBuilderInfrastructure)options;

        infrastructure.AddOrUpdateExtension(new ContextOptionsExtension(settings.DomainEventsMaxRounds));

        // Con la base en memoria no hay extensión relacional ni migraciones.
        if (settings.MigrationsHistoryTable is not null && options.Options.Extensions.OfType<RelationalOptionsExtension>().SingleOrDefault() is { } relational)
        {
            infrastructure.AddOrUpdateExtension(relational
                .WithMigrationsHistoryTableName(settings.MigrationsHistoryTable)
                .WithMigrationsHistoryTableSchema(settings.MigrationsHistorySchema));
        }
    }

    // Los valores de los parámetros (datos personales) sólo salen en el registro en Development.
    private static EntityFrameworkSettings WithSqlServer(this IServiceCollection services, SqlServerSettings settings)
    {
        var logErrors = settings.LogErrors == true;
        var sensitiveData = logErrors && IsDevelopment(services.ToEnvironmentName());

        settings.DbContextOptions = options => options
            .UseSqlServer(settings.Connection, settings.SqlServerOptions)
            .WithLogError(logErrors, sensitiveData);

        return settings;
    }

    private static EntityFrameworkSettings WithInMemoryDatabase(this EntityFrameworkSettings settings, string databaseName, Action<InMemoryDbContextOptionsBuilder>? inMemoryDbContextOptions)
    {
        settings.DbContextOptions = options => options
            .UseInMemoryDatabase(databaseName, inMemoryDbContextOptions)
            .WithLogError(sensitiveData: false);

        return settings;
    }

    // Una copia: lo que pide un contexto no pasa al siguiente, que lee la misma configuración.
    private static SqlServerOptions ToOptions(this SqlServerSettings settings)
    {
        var options = new SqlServerOptions();

        options.SqlServerSettings.Connection = settings.Connection;
        options.SqlServerSettings.SqlServerOptions = settings.SqlServerOptions;
        options.SqlServerSettings.Enabled = settings.Enabled;
        options.SqlServerSettings.Create = settings.Create;
        options.SqlServerSettings.Migrate = settings.Migrate;
        options.SqlServerSettings.Delete = settings.Delete;
        options.SqlServerSettings.LogErrors = settings.LogErrors;
        options.SqlServerSettings.AllowDelete = settings.AllowDelete;
        options.SqlServerSettings.AllowDeleteOutsideDevelopment = settings.AllowDeleteOutsideDevelopment;
        options.SqlServerSettings.AllowCreateOrMigrateOutsideDevelopment = settings.AllowCreateOrMigrateOutsideDevelopment;

        return options;
    }

    private static PreparedDatabases ToPreparedDatabases(this IServiceCollection services)
    {
        if (services.FirstOrDefault(x => x.ServiceType == typeof(PreparedDatabases) && !x.IsKeyedService)?.ImplementationInstance is PreparedDatabases prepared)
        {
            return prepared;
        }

        prepared = new PreparedDatabases();
        services.AddSingleton(prepared);

        return prepared;
    }

    // El entorno de la aplicación: el IHostEnvironment registrado (el que registran WebApplication y el host de .NET)
    // y, si no hay ninguno, ASPNETCORE_ENVIRONMENT o DOTNET_ENVIRONMENT. Sin nada, Production, como el host de .NET.
    private static string ToEnvironmentName(this IServiceCollection services)
    {
        var descriptor = services.LastOrDefault(x => x.ServiceType == typeof(IHostEnvironment) && !x.IsKeyedService);

        var registered = descriptor?.ImplementationInstance as IHostEnvironment
            ?? (descriptor is null ? null : services.ToService<IHostEnvironment>());

        var environment = registered is not null
            ? registered.EnvironmentName
            : System.Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
                ?? System.Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");

        return string.IsNullOrWhiteSpace(environment) ? Environments.Production : environment;
    }

    #endregion Private
}
