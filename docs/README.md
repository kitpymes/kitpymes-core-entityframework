# <img src="https://github.com/kitpymes/kitpymes-core-entityframework/raw/master/docs/images/logo.png" height="30px"> Kitpymes.Core.EntityFramework

**Librería para utilizar Entity Framework para el acceso a datos**

[![Build Status](https://github.com/kitpymes/kitpymes-core-entityframework/actions/workflows/ci.yml/badge.svg)](https://github.com/kitpymes/kitpymes-core-entityframework/actions/workflows/ci.yml)
[![NuGet Status](https://img.shields.io/nuget/v/Kitpymes.Core.EntityFramework)](https://www.nuget.org/packages/Kitpymes.Core.EntityFramework/)
[![NuGet Download](https://img.shields.io/nuget/dt/Kitpymes.Core.EntityFramework)](https://www.nuget.org/stats/packages/Kitpymes.Core.EntityFramework?groupby=Version)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](https://github.com/kitpymes/kitpymes-core-entityframework/blob/master/docs/LICENSE.txt)
[![Size Repo](https://img.shields.io/github/repo-size/kitpymes/kitpymes-core-entityframework)](https://github.com/kitpymes/kitpymes-core-entityframework/)
[![Last Commit](https://img.shields.io/github/last-commit/kitpymes/kitpymes-core-entityframework)](https://github.com/kitpymes/kitpymes-core-entityframework/)

## 📋 Requerimientos 

* Visual Studio 2026 o superior

* NET TargetFramework = net10.0

* SDK de .NET = 10.0.x

* C# = 12

* Conocimientos sobre Inyección de Dependencias

## 🔧 Instalación 

_Se puede instalar usando el administrador de paquetes Nuget o CLI dotnet._

_Nuget_

```
Install-Package Kitpymes.Core.EntityFramework
```

_CLI dotnet_

```
dotnet add package Kitpymes.Core.EntityFramework
```

## ⌨️ Código

### Extensions

```cs
public static class DependencyInjection
{
    public static IServiceCollection LoadDatabase<TDbContext>(this IServiceCollection services)
            where TDbContext : EntityFrameworkDbContext
    {}

    public static IServiceCollection LoadDatabase<TIDbContext, TDbContext>(
            this IServiceCollection services)
          where TIDbContext : class
          where TDbContext : EntityFrameworkDbContext, TIDbContext
    {}

    public static TDbContext LoadSqlServer<TDbContext>(
        this IServiceCollection services,
        SqlServerSettings? sqlServerSettings)
            where TDbContext : EntityFrameworkDbContext
    {}

    public static TDbContext LoadSqlServer<TDbContext>(
        this IServiceCollection services,
        Action<SqlServerOptions> sqlServerOptions)
            where TDbContext : EntityFrameworkDbContext
    {}

     public static TDbContext LoadSqlServer<TDbContext, TUnitOfWork>(
        this IServiceCollection services,
        Action<SqlServerOptions> sqlServerOptions)
            where TDbContext : EntityFrameworkDbContext
            where TUnitOfWork : EntityFrameworkUnitOfWork<TDbContext>
    {}

    public static TDbContext LoadSqlServer<TDbContext, TUnitOfWork>(
        this IServiceCollection services,
        SqlServerSettings sqlServerSettings)
            where TDbContext : EntityFrameworkDbContext
            where TUnitOfWork : EntityFrameworkUnitOfWork<TDbContext>
    {}

    public static TDbContext LoadInMemoryDatabase<TDbContext>(
        this IServiceCollection services,
        Action<InMemoryDbContextOptionsBuilder>? inMemoryDbContextOptions = null,
        string? databaseName = null)
            where TDbContext : DbContext
    {}

     public static TDbContext LoadContext<TDbContext>(
        this IServiceCollection services,
        Action<EntityFrameworkOptions> entityFrameworkOptions)
            where TDbContext : DbContext
    {}

     public static TDbContext LoadContext<TDbContext>(
        this IServiceCollection services,
        EntityFrameworkSettings entityFrameworkSettings)
            where TDbContext : DbContext
    {}
}
```

```cs
public static class ConfigurationsExtensions
{
    public static ModelBuilder WithEntitiesConfigurations(this ModelBuilder modelBuilder, Assembly assembly, bool enabled = true) {}
}
```

```cs
public static class GetEntityTypesExtensions
{
    public static IEnumerable<Type> GetEntityTypes(
        this ModelBuilder modelBuilder,
        Func<IMutableEntityType, bool> predicate) {}
    
    public static IEnumerable<Type> GetEntityTypes<TType>(this ModelBuilder modelBuilder) {}
}
```

```cs
public static class GlobalFiltersExtensions
{
    public static ModelBuilder WithTenantFilter(this ModelBuilder modelBuilder, bool enabled = true) {}

    public static ModelBuilder WithActiveFilter(this ModelBuilder modelBuilder, bool enabled = true) {}

    public static ModelBuilder WithDeleteFilter(this ModelBuilder modelBuilder, bool enabled = true) {}

    public static void WithFilter<TInterface>(this ModelBuilder modelBuilder, Expression<Func<TInterface, bool>> expression) {}
}
```

```cs
public static class LoggerExtensions
{
    public static DbContext WithLogSaveChanges(this DbContext context, bool enabled = true) {}

    internal static DbContextOptionsBuilder WithLogger(
            this DbContextOptionsBuilder options,
            IServiceCollection services,
            bool enabled = true) {}
}
```

```cs
public static class OptimizedContextExtensions
{
    public static DbContext WithOptimizedContext(this DbContext context, bool enabled = true) {}
}
```

```cs
public static class QueryableExtensions
{
    public static IQueryable<T> ToQueryable<T>(this DbContext context)
        where T : class
    {}

    public static IQueryable<T> ToInclude<T>(this IQueryable<T> queryable, Expression<Func<T, object>>[] includes)
        where T : class
    {}
}
```

```cs
public static class ShadowPropertiesExtensions
{
    public static ModelBuilder WithShadowProperties<TUser, TUserId>(this ModelBuilder modelBuilder, bool enabled = true)
        where TUser : IEntityBase {}

    // Activa las comprobaciones de inquilino al guardar. Después de configurar todas las entidades.
    public static ModelBuilder WithTenantShadowProperty<TTenant, TTenantId>(this ModelBuilder modelBuilder, bool enabled = true)
        where TTenant : IEntityBase {}
}
```

### Helpers


```cs
public abstract class EntityFrameworkConverter
{
    public static ValueConverter<TEnum, string> ToEnumName<TEnum, TValue>() {}

    public static ValueConverter<TEnum, TValue> ToEnumValue<TEnum, TValue>() {}

    public static ValueConverter<StatusEnum, string> ToStatus() {}

    public static ValueConverter<Email, string> ToEmail() {}

    public static ValueConverter<Name, string> ToName() {}

    public static ValueConverter<Subdomain, string> ToSubdomain() {}

    // Al leer usa FromStored: una fila guardada con una regla anterior se lee aunque hoy no se pudiera crear.
    public static ValueConverter<TValueObject, TValue> ToValueObject<TValueObject, TValue>() {}
}
```

### Settings

```cs
public class DatabaseSettings
{
    public string? DbProvider { get; set; }

    public SqlServerSettings? SqlServerSettings { get; set; }
}
```

```cs
public class EntityFrameworkOptions
{
    public EntityFrameworkSettings EntityFrameworkSettings { get; private set; } = new EntityFrameworkSettings();

    public virtual EntityFrameworkOptions WithOptions(Action<DbContextOptionsBuilder> dbContextOptionsBuilder) {}

    public virtual EntityFrameworkOptions WithCreate(bool enabled = true) {}

    public virtual EntityFrameworkOptions WithMigrate(bool enabled = true) {}

    public virtual EntityFrameworkOptions WithDelete(bool enabled = true) {}

    public EntityFrameworkOptions WithLogErrors(bool enabled = false) {}

    // Permisos: sólo desde código. Borrar exige el suyo también en Development.
    public EntityFrameworkOptions WithAllowDelete(bool enabled = true) {}

    public EntityFrameworkOptions WithAllowDeleteOutsideDevelopment(bool enabled = true) {}

    public EntityFrameworkOptions WithAllowCreateOrMigrateOutsideDevelopment(bool enabled = true) {}

    public EntityFrameworkOptions WithMigrationsHistory(string table, string? schema = null) {}

    public EntityFrameworkOptions WithDomainEventsMaxRounds(int rounds) {}
}
```

```cs
public class EntityFrameworkSettings
{
    public bool? Enabled { get; set; }

    public bool? Create { get; set; }

    public bool? Migrate { get; set; }

    public bool? Delete { get; set; }

    public bool? LogErrors { get; set; }

    [JsonIgnore]
    public Action<DbContextOptionsBuilder>? DbContextOptions { get; set; }
}
```

```cs
public class SqlServerOptions : EntityFrameworkOptions
{
    public SqlServerSettings SqlServerSettings { get; private set; } = new SqlServerSettings();

    #region EntityFrameworkOptions

        public virtual EntityFrameworkOptions WithOptions(Action<DbContextOptionsBuilder> dbContextOptionsBuilder) {}

    #region EntityFrameworkOptions

    public SqlServerOptions WithConnectionString(string connectionString) {}

    public SqlServerOptions WithSqlServerDbContextOptions(Action<SqlServerDbContextOptionsBuilder> sqlServerDbContextOptions) {}

    public new SqlServerOptions WithCreate(bool enabled = true) {}

    public new SqlServerOptions WithMigrate(bool enabled = true) {}

    public new SqlServerOptions WithDelete(bool enabled = true) {}

    public new SqlServerOptions WithLogErrors(bool enabled = SqlServerSettings.DefaultLogErrors) {}
}
```

```cs
public class SqlServerSettings : EntityFrameworkSettings
{
    #region EntityFrameworkSettings

        public bool? Enabled { get; set; }

        public bool? Create { get; set; }

        public bool? Migrate { get; set; }

        public bool? Delete { get; set; }
    
        [JsonIgnore]
        public bool? LogErrors { get; set; }

        [JsonIgnore]
        public Action<DbContextOptionsBuilder>? DbContextOptions { get; set; }

    #endregion EntityFrameworkSettings

    public string? Connection { get; set; }

    [JsonIgnore]
    public Action<SqlServerDbContextOptionsBuilder>? SqlServerOptions { get; set; }
}
```

### UnitOfWork

```cs
public interface IEntityFrameworkUnitOfWork
{
    IDbContextTransaction Transaction { get; }

    void OpenTransaction(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted);

    Task OpenTransactionAsync(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted);

    void Save();

    void Save(SaveOptions options);

    Task SaveAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(SaveOptions options, CancellationToken cancellationToken);
}
```

```cs
public abstract class EntityFrameworkUnitOfWork<TDbContext> : IEntityFrameworkUnitOfWork
    where TDbContext : EntityFrameworkDbContext
{
    public EntityFrameworkUnitOfWork(TDbContext context) {}

    public IDbContextTransaction Transaction { get; }

    public virtual void OpenTransaction(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted) {}

    public virtual async Task OpenTransactionAsync(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted) {}

    public virtual void Save() {}

    public virtual void Save(SaveOptions options) {}

    public virtual Task SaveAsync(CancellationToken cancellationToken = default) {}

    public virtual async Task SaveAsync(SaveOptions options, CancellationToken cancellationToken) {}
}
```

### DbContext

```cs
public interface IEntityFrameworkDbContext
{
    EntityEntry<TEntity> Entry<TEntity>(TEntity entity)
            where TEntity : class;

    void SaveChanges();

    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    void SaveChangesWithTransaction(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted);

    Task SaveChangesWithTransactionAsync(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted, CancellationToken cancellationToken = default);
}
```

Cada guardado tiene además una sobrecarga que recibe `SaveOptions`.

#### Qué hace cada guardado

Todos los guardados de `EntityFrameworkDbContext`, también los heredados de `DbContext`, pasan por el mismo camino:
eventos de dominio, borrado lógico, inquilino, auditoría y versión. La aplicación sobrescribe lo suyo:

```cs
public class AppDbContext(DbContextOptions<AppDbContext> options, ISession session, IPublisher publisher)
    : EntityFrameworkDbContext(options)
{
    // Del mismo tipo que la columna.
    protected override object? CurrentUserId => session.UserId;

    protected override object? CurrentTenantId => session.TenantId;

    // Tiene que lanzar si la publicación falla. Sin sobrescribirla, guardar con eventos lanza.
    protected override Task PublishDomainEventAsync(INotification domainEvent, CancellationToken cancellationToken)
        => publisher.PublishOrThrowAsync(domainEvent, cancellationToken);

    // null deja la excepción de EF Core como está.
    protected override Exception? TranslateException(DbUpdateException exception)
        => IsDuplicate(exception) ? new DuplicateException() : null;
}
```

También se pueden sobrescribir `OnSavingAsync` (antes de cada guardado asíncrono), `TenantIdOf` (el inquilino de una
entidad que no es `ITenant`) e `IsActiveOnCreate` (entidades que nacen inactivas).

- **Borrado:** es lógico si la entidad es `IDelete` o `IAuditedDeletion`; si no, se borra la fila. Los tipos propios y los
  dependientes de una entidad marcada como borrada se conservan. La cascada se hace al guardar, no en `Remove`. Un dependiente de borrado lógico se marca con su
  principal sólo si está cargado.
  Lo que cuelgue en cascada de una entidad que se borra de verdad se borra con ella (si es de borrado lógico, el modelo no
  se construye). Lo cargado pasa por las comprobaciones; lo no cargado lo borra la base sin aviso, sea del inquilino que sea: si no debe pasar, `OnDelete(DeleteBehavior.Restrict)`.
- **Inquilino:** sólo se escribe en el de la sesión. Para escribir en otro, `SaveOptions.ForTenants(id)` en ese guardado.
  Lo que devuelva `TenantIdOf` para una entidad que no es `ITenant` tiene que salir de algo que no cambie, como su clave.
- **Concurrencia:** en las entidades `IRowVersion`, guardar con una versión que ya no es la de la base lanza
  `DbUpdateConcurrencyException`. Carga con `AsTracking()` y modifica; si la versión viene del cliente, asígnala a
  `Entry(entity).Property("RowVersion").OriginalValue`.
- **Eventos:** se publican de uno en uno antes de guardar y se quitan de su entidad cuando lo guardado queda confirmado. El
  guardado síncrono no los publica: con eventos pendientes, lanza.
- **Reintentar en el mismo contexto** sólo vale si falló la base en un guardado simple o con transacción propia. Si lo que
  lanza es una comprobación, repite el mismo guardado o descarta el contexto: no deshagas sólo una parte. Para
  deshacer un borrado lógico, `State = EntityState.Unchanged` y, después, los cambios que quieras. Si falla un
  manejador de eventos, o con una unidad de trabajo o una transacción externa, descarta el contexto.
- `ExecuteUpdate` y `ExecuteDelete` van directos a la base: no pasan por nada de esto.
- Un `SaveChangesInterceptor` va después de todo esto: lo que cambie no se comprueba ni se firma.
- `OnConfiguring` y `ConfigureConventions` se pueden sobrescribir, llamando a `base`.
- No se admite el pool de contextos (`AddDbContextPool`): lanza al crear el contexto.

### Repository

```cs
public class EntityFrameworkRepository<T> : IRelationalRepository<T>
        where T : class
{
    public EntityFrameworkRepository(DbContext context) {}

    public IQueryable<T> Query  {}

    public T GetOne(Expression<Func<T, bool>> where) {}

    public async Task<T> GetOneAsync(Expression<Func<T, bool>> where) {}

    public T GetOne(Expression<Func<T, bool>> where, params Expression<Func<T, object>>[] includes) {}

    public async Task<T> GetOneAsync(Expression<Func<T, bool>> where, params Expression<Func<T, object>>[] includes) {}

    public TResult GetOne<TResult>(
        Expression<Func<T, TResult>> select,
        Expression<Func<T, bool>>? where = null,
        params Expression<Func<T, object>>[] includes) {}

    public async Task<TResult> GetOneAsync<TResult>(
        Expression<Func<T, TResult>> select,
        Expression<Func<T, bool>>? where = null,
        params Expression<Func<T, object>>[] includes) {}

    public IEnumerable<T> GetAll() {}

    public async Task<IEnumerable<T>> GetAllAsync() {}

    public IEnumerable<T> GetAll(Expression<Func<T, bool>> where) {}

    public async Task<IEnumerable<T>> GetAllAsync(Expression<Func<T, bool>> where) {}

    public IEnumerable<T> GetAll(
        Expression<Func<T, bool>> where,
        params Expression<Func<T, object>>[] includes) {}

    public async Task<IEnumerable<T>> GetAllAsync(
        Expression<Func<T, bool>> where,
        params Expression<Func<T, object>>[] includes) {}

    public IEnumerable<TResult> GetAll<TResult>(
        Expression<Func<T, TResult>> select,
        Expression<Func<T, bool>>? where = null,
        params Expression<Func<T, object>>[] includes) {}

    public async Task<IEnumerable<TResult>> GetAllAsync<TResult>(
        Expression<Func<T, TResult>> select,
        Expression<Func<T, bool>>? where = null,
        params Expression<Func<T, object>>[] includes) {}

    public IEnumerable<T> GetPaged(string property, Action<PagedOptions> options) {}

    public Task<IEnumerable<T>> GetPagedAsync(string property, Action<PagedOptions> options) {}

    public IEnumerable<T> GetPaged(
        string property,
        Action<PagedOptions>? options = null,
        Expression<Func<T, bool>>? where = null,
        params Expression<Func<T, object>>[] includes) {}

    public async Task<IEnumerable<T>> GetPagedAsync(
        string property,
        Action<PagedOptions>? options = null,
        Expression<Func<T, bool>>? where = null,
        params Expression<Func<T, object>>[] includes) {}

    public IEnumerable<TResult> GetPaged<TResult>(
        string property,
        Expression<Func<T, TResult>> select,
        Action<PagedOptions>? options = null,
        Expression<Func<T, bool>>? where = null,
        params Expression<Func<T, object>>[] includes) {}

    public async Task<IEnumerable<TResult>> GetPagedAsync<TResult>(
        string property,
        Expression<Func<T, TResult>> select,
        Action<PagedOptions>? options = null,
        Expression<Func<T, bool>>? where = null,
        params Expression<Func<T, object>>[] includes) {}

    public T Find(object key) {}

    public async Task<T> FindAsync(object key) {}

    public void Add(T item) {}

    public async Task AddAsync(T item) {}

    public void AddRange(IEnumerable<T> items) {}

    public Task AddRangeAsync(IEnumerable<T> items) {}

    public void Update(object key, T item) {}

    public Task UpdateAsync(object key, T item) {}

    public void UpdatePartial(object key, object item) {}

    public Task UpdatePartialAsync(object key, object item) {}

    public void Delete(object key) {}

    public void Delete(Expression<Func<T, bool>> where) {}

    public Task DeleteAsync(object key) {}

    public Task DeleteAsync(Expression<Func<T, bool>> where) {}

    public bool Any() {}

    public bool Any(Expression<Func<T, bool>> where) {}

    public Task<bool> AnyAsync() {}

    public Task<bool> AnyAsync(Expression<Func<T, bool>> where) {}

    public long Count() {}

    public long Count(Expression<Func<T, bool>> where) {}

    public Task<long> CountAsync() {}

    public Task<long> CountAsync(Expression<Func<T, bool>> where) {}
}
```

## ⚙️ Pruebas Unitarias

_Cada proyecto tiene su respectivo test, se ejecutan desde el "Explorador de pruebas"_

![Tests](images/screenshot/resultados_testing.png)


## 🛠️ Construido con 

* [NET Core](https://dotnet.microsoft.com/download) - Framework de trabajo
* [C#](https://docs.microsoft.com/es-es/dotnet/csharp/) - Lenguaje de programación
* [Inserción de dependencias](https://docs.microsoft.com/es-es/aspnet/core/fundamentals/dependency-injection?view=aspnetcore-3.0) - Patrón de diseño de software
* [MSTest](https://docs.microsoft.com/es-es/dotnet/core/testing/unit-testing-with-mstest) - Pruebas unitarias
* [Nuget](https://www.nuget.org/) - Manejador de dependencias
* [Visual Studio](https://visualstudio.microsoft.com/) - Entorno de programacion


## ✒️ Autores 

* **Sebastian R Ferrari** - *Trabajo Inicial* - [kitpymes](https://kitpymes.com)


## 📄 Licencia 

* Este proyecto está bajo la Licencia [LICENSE](LICENSE.txt)


## 🎁 Gratitud 

* Este proyecto fue diseñado para compartir, creemos que es la mejor forma de ayudar 📢
* Cada persona que contribuya sera invitada a tomar una 🍺 
* Gracias a todos! 🤓

---
[Kitpymes](https://github.com/kitpymes) 😊