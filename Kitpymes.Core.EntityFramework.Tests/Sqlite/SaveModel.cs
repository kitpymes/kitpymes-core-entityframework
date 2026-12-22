using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kitpymes.Core.Entities;
using Kitpymes.Core.Entities.ShadowProperties;
using Kitpymes.Core.Mediator.Abstractions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>Cuenta: borrado lógico, con tipos propios a varios niveles y registros con clave opcional.</summary>
    public class Account : EntityBase<Guid>, ITenant, IDelete, IActive, IRowVersion, IAuditedFull
    {
        public Account(string email)
            : base(Guid.NewGuid()) => Email = email;

        private Account()
        {
        }

        public string Email { get; set; } = string.Empty;

        public FullName? Name { get; set; }

        public Contact? Contact { get; set; }

        public List<Tag> Tags { get; } = new();

        public List<AccountLog> Logs { get; } = new();

        public List<Membership> Memberships { get; } = new();
    }

    public class FullName
    {
        public string First { get; set; } = string.Empty;

        public Initials? Initials { get; set; }
    }

    public class Initials
    {
        public string Value { get; set; } = string.Empty;
    }

    /// <summary>Tipo propio en su propia tabla.</summary>
    public class Contact
    {
        public string Phone { get; set; } = string.Empty;
    }

    public class Tag
    {
        public string Text { get; set; } = string.Empty;
    }

    /// <summary>Sin ninguna marca de borrado y con la clave opcional.</summary>
    public class AccountLog : EntityBase<Guid>
    {
        public AccountLog(string text)
            : base(Guid.NewGuid()) => Text = text;

        private AccountLog()
        {
        }

        public string Text { get; set; } = string.Empty;

        public Guid? AccountId { get; set; }

        public Account? Account { get; set; }
    }

    /// <summary>Grupo: borrado físico.</summary>
    public class Group : EntityBase<Guid>
    {
        public Group(string name)
            : base(Guid.NewGuid()) => Name = name;

        private Group()
        {
        }

        public string Name { get; set; } = string.Empty;
    }

    /// <summary>Fila de unión entre una cuenta (lógica) y un grupo (físico), sin marca de borrado.</summary>
    public class Membership : EntityBase<Guid>, IActive
    {
        public Membership(Group group)
            : base(Guid.NewGuid()) => Group = group;

        private Membership()
        {
        }

        public Group Group { get; set; } = null!;

        public Guid GroupId { get; set; }

        public Guid AccountId { get; set; }

        public List<MembershipNote> Notes { get; } = new();
    }

    /// <summary>Dependiente de un dependiente.</summary>
    public class MembershipNote : EntityBase<Guid>
    {
        public MembershipNote(string text)
            : base(Guid.NewGuid()) => Text = text;

        private MembershipNote()
        {
        }

        public string Text { get; set; } = string.Empty;

        public Guid MembershipId { get; set; }
    }

    /// <summary>Plan: sin marca de borrado, así que se borra de verdad.</summary>
    public class Plan : EntityBase<Guid>, IStatic
    {
        public Plan(string name)
            : base(Guid.NewGuid()) => Name = name;

        private Plan()
        {
        }

        public string Name { get; set; } = string.Empty;
    }

    /// <summary>Suscripción de un inquilino a un plan: borrado lógico sin IDelete.</summary>
    public class Subscription : EntityBase<Guid>, ITenant, IAuditedDeletion, IActive
    {
        public Subscription(Plan plan)
            : base(Guid.NewGuid()) => Plan = plan;

        private Subscription()
        {
        }

        public Plan Plan { get; set; } = null!;

        public Guid PlanId { get; set; }
    }

    /// <summary>El propio inquilino: no es ITenant, su Id es el inquilino.</summary>
    public class Company : EntityBase<Guid>, IActive
    {
        public Company(Guid id)
            : base(id)
        {
        }

        private Company()
        {
        }
    }

    /// <summary>Con igualdad por valor: dos eventos iguales son dos eventos.</summary>
    public sealed record SomethingHappened(string What) : INotification;

    public abstract class SaveContextBase(DbContextOptions options) : EntityFrameworkDbContext(options)
    {
        protected virtual DeleteBehavior PlanDeleteBehavior => DeleteBehavior.Restrict;

        protected virtual bool IsMultitenancy => true;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Account>(b =>
            {
                b.Ignore(x => x.DomainEvents);
                b.HasIndex(x => x.Email).IsUnique();
                b.OwnsOne(x => x.Name, n => n.OwnsOne(y => y.Initials));
                b.OwnsOne(x => x.Contact, c => c.ToTable("Contacts"));
                b.OwnsMany(x => x.Tags, t =>
                {
                    t.Property<int>("Id");
                    t.HasKey("Id");
                });
                b.HasMany(x => x.Logs).WithOne(x => x.Account).HasForeignKey(x => x.AccountId);
                b.HasMany(x => x.Memberships).WithOne().HasForeignKey(x => x.AccountId);
            });
            modelBuilder.Entity<AccountLog>().Ignore(x => x.DomainEvents);
            modelBuilder.Entity<Group>().Ignore(x => x.DomainEvents);
            modelBuilder.Entity<Membership>(b =>
            {
                b.Ignore(x => x.DomainEvents);
                b.HasOne(x => x.Group).WithMany().HasForeignKey(x => x.GroupId);
                b.HasMany(x => x.Notes).WithOne().HasForeignKey(x => x.MembershipId);
            });
            modelBuilder.Entity<MembershipNote>().Ignore(x => x.DomainEvents);
            modelBuilder.Entity<Plan>().Ignore(x => x.DomainEvents);
            modelBuilder.Entity<Company>().Ignore(x => x.DomainEvents);
            modelBuilder.Entity<Subscription>(b =>
            {
                b.Ignore(x => x.DomainEvents);
                b.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId).OnDelete(PlanDeleteBehavior);
            });

            modelBuilder.WithShadowProperties<Account, Guid>();
            modelBuilder.WithTenantShadowProperty<Account, Guid>(IsMultitenancy);
        }
    }

    public sealed class CascadeContext(DbContextOptions<CascadeContext> options, DeleteBehavior behavior) : SaveContextBase(options)
    {
        protected override DeleteBehavior PlanDeleteBehavior => behavior;
    }

    public sealed class SaveContextPooled(DbContextOptions<SaveContextPooled> options) : SaveContextBase(options)
    {
    }

    /// <summary>El inquilino está activado y una entidad se configuró después.</summary>
    public sealed class LateEntityContext(DbContextOptions<LateEntityContext> options) : EntityFrameworkDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Account>(b =>
            {
                b.Ignore(x => x.DomainEvents);
                b.Ignore(x => x.Name);
                b.Ignore(x => x.Contact);
                b.Ignore(x => x.Tags);
                b.Ignore(x => x.Logs);
                b.Ignore(x => x.Memberships);
            });
            modelBuilder.WithShadowProperties<Account, Guid>();
            modelBuilder.WithTenantShadowProperty<Account, Guid>();
            modelBuilder.Entity<Subscription>(b =>
            {
                b.Ignore(x => x.DomainEvents);
                b.Ignore(x => x.Plan);
            });
        }
    }

    public sealed class SaveContext(DbContextOptions<SaveContext> options, bool multitenancy = true) : SaveContextBase(options)
    {
        public object? UserId { get; set; } = SaveDatabase.UserId;

        public object? TenantId { get; set; } = SaveDatabase.TenantA;

        public Func<EntityEntry, bool>? StartsActive { get; set; }

        public Func<INotification, Task>? Publish { get; set; }

        public Func<Task>? Saving { get; set; }

        public Func<DbUpdateException, Exception?>? Translate { get; set; }

        /// <summary>Las entidades por cuyo inquilino ha preguntado la librería.</summary>
        public List<object> TenantQuestions { get; } = new();

        protected override bool IsMultitenancy => multitenancy;

        protected override object? CurrentUserId => UserId;

        protected override object? CurrentTenantId => TenantId;

        protected override bool IsActiveOnCreate(EntityEntry entry) => StartsActive is null ? base.IsActiveOnCreate(entry) : StartsActive(entry);

        protected override Task PublishDomainEventAsync(INotification domainEvent, CancellationToken cancellationToken)
            => Publish is null ? base.PublishDomainEventAsync(domainEvent, cancellationToken) : Publish(domainEvent);

        protected override Task OnSavingAsync(CancellationToken cancellationToken) => Saving is null ? base.OnSavingAsync(cancellationToken) : Saving();

        protected override Exception? TranslateException(DbUpdateException exception) => Translate is null ? base.TranslateException(exception) : Translate(exception);

        protected override object? TenantIdOf(EntityEntry entry)
        {
            TenantQuestions.Add(entry.Entity);
            return entry.Entity is Company company ? company.Id : base.TenantIdOf(entry);
        }
    }

    /// <summary>Sin WithShadowProperties: a las entidades les faltan sus sombras.</summary>
    public sealed class NoShadowContext(DbContextOptions<NoShadowContext> options) : EntityFrameworkDbContext(options)
    {
        protected override object? CurrentUserId => SaveDatabase.UserId;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Subscription>().Ignore(x => x.DomainEvents).Ignore(x => x.Plan);
    }

    public sealed class SaveUnitOfWork(SaveContext context) : EntityFrameworkUnitOfWork<SaveContext>(context)
    {
    }

    public sealed class SaveDatabase : IDisposable
    {
        public static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        public static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

        public static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        private readonly SqliteConnection connection = new("DataSource=:memory:");
        private readonly bool multitenancy;

        public SaveDatabase(bool multitenancy = true)
        {
            this.multitenancy = multitenancy;
            connection.Open();
            using var context = NewContext();
            context.Database.EnsureCreated();
        }

        public static Account FullAccount(string email = "ana@kitpymes.com")
        {
            var account = new Account(email)
            {
                Name = new FullName { First = "Ana", Initials = new Initials { Value = "A" } },
                Contact = new Contact { Phone = "600" },
            };
            account.Tags.Add(new Tag { Text = "uno" });
            account.Tags.Add(new Tag { Text = "dos" });
            return account;
        }

        public SaveContext NewContext(params Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] interceptors)
            => new(new DbContextOptionsBuilder<SaveContext>().UseSqlite(connection).WithoutModelCache().AddInterceptors(interceptors).Options, multitenancy);

        public T Seed<T>(T entity, Guid? tenantId = null)
            where T : class
        {
            using var context = NewContext();
            context.TenantId = tenantId ?? TenantA;
            context.Add(entity);
            context.SaveChanges();
            return entity;
        }

        /// <summary>Lo que hay en la base, sin pasar por el modelo.</summary>
        public object? Scalar(string sql)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            var value = command.ExecuteScalar();
            return value is DBNull ? null : value;
        }

        public void Execute(string sql)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }

        public void Dispose() => connection.Dispose();
    }
}
