using System;
using Kitpymes.Core.Entities;
using Kitpymes.Core.Entities.ShadowProperties;
using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>Entidad con todas las propiedades de sombra que gestiona la librería.</summary>
    public class AuditedEntity : EntityBase<long>, IAuditedFull, IActive, IDelete, IRowVersion, ITenant, IDefault, INotVisible
    {
        public AuditedEntity()
        {
        }

        public AuditedEntity(string name) => Name = name;

        public string Name { get; set; } = string.Empty;
    }

    /// <summary>Entidad estática: no se puede borrar.</summary>
    public class StaticEntity : EntityBase<long>, IStatic, IDelete
    {
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>Entidad que la librería no debe tocar (INotMapped), aunque tenga auditoría.</summary>
    public class NotMappedEntity : EntityBase<long>, INotMapped, IAuditedCreation, IActive
    {
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>Contexto sobre SQLite en memoria, con lo que monta la librería. EF guarda el modelo por tipo de contexto:
    /// con filtros globales y sin ellos son dos tipos.</summary>
    public abstract class SqliteContextBase : EntityFrameworkDbContext
    {
        protected SqliteContextBase(DbContextOptions options)
            : base(options)
        {
        }

        public object? UserId { get; set; } = "usuario-1";

        public object? TenantId { get; set; } = "t1";

        protected abstract bool Filters { get; }

        protected override object? CurrentUserId => UserId;

        protected override object? CurrentTenantId => TenantId;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<AuditedEntity>(b =>
            {
                b.HasKey(x => x.Id);
                b.Property(x => x.Id).ValueGeneratedOnAdd();
                b.HasIndex(x => x.Name).IsUnique();
                b.Ignore(x => x.DomainEvents);
            });
            modelBuilder.Entity<StaticEntity>(b =>
            {
                b.HasKey(x => x.Id);
                b.HasIndex(x => x.Name).IsUnique();
                b.Ignore(x => x.DomainEvents);
            });
            modelBuilder.Entity<NotMappedEntity>(b =>
            {
                b.HasKey(x => x.Id);
                b.Ignore(x => x.DomainEvents);
                b.Property<DateTimeOffset?>(IAuditedCreation.CreatedDate);
                b.Property<string?>(IAuditedCreation.CreatedUserId);
                b.Property<bool>(IActive.IsActive);
            });

            modelBuilder.WithShadowProperties<AuditedEntity, string>();
            modelBuilder.WithTenantShadowProperty<AuditedEntity, string>();
            modelBuilder.WithActiveFilter(Filters);
            modelBuilder.WithDeleteFilter(Filters);
        }
    }

    public sealed class SqliteContext(DbContextOptions<SqliteContext> options) : SqliteContextBase(options)
    {
        protected override bool Filters => false;
    }

    public sealed class FilteredSqliteContext(DbContextOptions<FilteredSqliteContext> options) : SqliteContextBase(options)
    {
        protected override bool Filters => true;
    }

    /// <summary>Una base de datos SQLite en memoria: vive mientras viva la conexión.</summary>
    public sealed class SqliteDatabase : IDisposable
    {
        private readonly SqliteConnection connection = new("DataSource=:memory:");

        public SqliteDatabase()
        {
            connection.Open();
            using var context = NewContext();
            context.Database.EnsureCreated();
        }

        public SqliteContext NewContext()
            => new(new DbContextOptionsBuilder<SqliteContext>().UseSqlite(connection).WithoutModelCache().Options);

        public FilteredSqliteContext NewFilteredContext()
            => new(new DbContextOptionsBuilder<FilteredSqliteContext>().UseSqlite(connection).WithoutModelCache().Options);

        public void Dispose() => connection.Dispose();
    }

    /// <summary>
    /// SQLite en un fichero temporal, con una conexión que abre y cierra el propio contexto (la de memoria la mantiene
    /// abierta el test y el contexto nunca la cierra).
    /// </summary>
    public sealed class SqliteFileDatabase : IDisposable
    {
        public SqliteFileDatabase(bool create = true)
        {
            if (create)
            {
                using var context = NewContext();
                context.Database.EnsureCreated();
            }
        }

        public string ConnectionString { get; } = $"Data Source={Path.Combine(Path.GetTempPath(), $"kpy-ef-{Guid.NewGuid():N}.db")};Pooling=False";

        public SqliteContext NewContext(params Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] interceptors)
            => new(new DbContextOptionsBuilder<SqliteContext>().UseSqlite(ConnectionString).WithoutModelCache().AddInterceptors(interceptors).Options);

        public long Tables(string name)
        {
            using var connection = new SqliteConnection(ConnectionString);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name";
            command.Parameters.AddWithValue("$name", name);
            return (long)command.ExecuteScalar()!;
        }

        public void Dispose()
        {
            var path = new SqliteConnectionStringBuilder(ConnectionString).DataSource;

            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    /// <summary>
    /// Sin caché de modelo: cada contexto construye el suyo. EF guarda el modelo por tipo de contexto, y la prueba de
    /// mutación sólo atribuye OnModelCreating al primer test que lo construye: con la caché, un mutante en las
    /// propiedades de sombra o en los filtros sólo lo vería ese test.
    /// </summary>
    public static class ModelCacheExtensions
    {
        public static DbContextOptionsBuilder<T> WithoutModelCache<T>(this DbContextOptionsBuilder<T> builder)
            where T : DbContext
        {
            builder.ReplaceService<IModelCacheKeyFactory, NoModelCacheKeyFactory>();
            return builder;
        }

        private sealed class NoModelCacheKeyFactory : IModelCacheKeyFactory
        {
            public object Create(DbContext context, bool designTime) => new object();
        }
    }

    public sealed class SqliteUnitOfWork(SqliteContext context) : EntityFrameworkUnitOfWork<SqliteContext>(context)
    {
    }
}
