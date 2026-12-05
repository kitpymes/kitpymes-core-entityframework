using System;
using Kitpymes.Core.Entities;
using Kitpymes.Core.Entities.ShadowProperties;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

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

        protected abstract bool Filters { get; }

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
            => new(new DbContextOptionsBuilder<SqliteContext>().UseSqlite(connection).Options);

        public FilteredSqliteContext NewFilteredContext()
            => new(new DbContextOptionsBuilder<FilteredSqliteContext>().UseSqlite(connection).Options);

        public void Dispose() => connection.Dispose();
    }

    public sealed class SqliteUnitOfWork(SqliteContext context) : EntityFrameworkUnitOfWork<SqliteContext>(context)
    {
    }
}
