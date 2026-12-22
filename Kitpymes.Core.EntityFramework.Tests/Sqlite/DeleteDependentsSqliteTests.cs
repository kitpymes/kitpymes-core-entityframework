using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kitpymes.Core.Entities;
using Kitpymes.Core.Entities.ShadowProperties;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    public class Client : EntityBase<Guid>, IDelete, IActive, IRowVersion, IAuditedFull
    {
        public Client(Guid id)
            : base(id)
        {
        }

        private Client()
        {
        }

        public string Name { get; set; } = "ana";

        public Place Place { get; set; } = new();

        public Guid? ParentId { get; set; }

        public List<Order> Orders { get; } = new();

        public List<Course> Courses { get; } = new();

        public List<Invoice> Invoices { get; } = new();
    }

    public class Place
    {
        public string City { get; set; } = "Busot";
    }

    public class Order : EntityBase<Guid>, ITenant, IRowVersion, IAuditedModification
    {
        public Order(string text)
            : base(Guid.NewGuid()) => Text = text;

        private Order()
        {
        }

        public string Text { get; set; } = string.Empty;

        public Guid ClientId { get; set; }
    }

    /// <summary>Dependiente de borrado lógico.</summary>
    public class Invoice : EntityBase<Guid>, IDelete, IAuditedDeletion
    {
        public Invoice(string text)
            : base(Guid.NewGuid()) => Text = text;

        private Invoice()
        {
        }

        public string Text { get; set; } = string.Empty;

        public Guid ClientId { get; set; }

        public List<InvoiceLine> Lines { get; } = new();
    }

    /// <summary>Dependiente de borrado lógico de otro que también lo es.</summary>
    public class InvoiceLine : EntityBase<Guid>, IDelete
    {
        public InvoiceLine(string text)
            : base(Guid.NewGuid()) => Text = text;

        private InvoiceLine()
        {
        }

        public string Text { get; set; } = string.Empty;

        public Guid InvoiceId { get; set; }
    }

    public class Course : EntityBase<Guid>
    {
        public Course(Guid id)
            : base(id)
        {
        }

        private Course()
        {
        }

        public List<Client> Clients { get; } = new();
    }

    public sealed class ClientContext(DbContextOptions<ClientContext> options) : EntityFrameworkDbContext(options)
    {
        public Guid Tenant { get; set; } = SaveDatabase.TenantA;

        protected override object? CurrentUserId => SaveDatabase.UserId;

        protected override object? CurrentTenantId => Tenant;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Client>(b =>
            {
                b.Ignore(x => x.DomainEvents);
                b.ComplexProperty(x => x.Place);
                b.HasOne<Client>().WithMany().HasForeignKey(x => x.ParentId);
                b.HasMany(x => x.Orders).WithOne().HasForeignKey(x => x.ClientId);
                b.HasMany(x => x.Courses).WithMany(x => x.Clients);
            });
            modelBuilder.Entity<Order>().Ignore(x => x.DomainEvents);
            modelBuilder.Entity<Course>().Ignore(x => x.DomainEvents);
            modelBuilder.Entity<Invoice>(b =>
            {
                b.Ignore(x => x.DomainEvents);
                b.HasOne<Client>().WithMany(x => x.Invoices).HasForeignKey(x => x.ClientId);
                b.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.InvoiceId);
            });
            modelBuilder.Entity<InvoiceLine>().Ignore(x => x.DomainEvents);
            modelBuilder.WithShadowProperties<Client, Guid>();
            modelBuilder.WithTenantShadowProperty<Client, Guid>();
        }
    }

    /// <summary>
    /// Lo que se cambia, se mueve, se quita o se añade en el mismo guardado que un borrado lógico no se pierde ni se salta
    /// ninguna comprobación, y repetir un guardado que falló hace lo mismo.
    /// </summary>
    [TestClass]
    public class DeleteDependentsSqliteTests
    {
        private static readonly Guid A = SaveDatabase.TenantA;
        private static readonly Guid B = SaveDatabase.TenantB;

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void DependienteMovidoAlQueSeBorra_NoSePierde(bool opcional)
        {
            using var db = new SaveDatabase();
            var a = new Account("a@k.com");
            a.Memberships.Add(new Membership(new Group("g")));
            a.Logs.Add(new AccountLog("l"));
            var b = new Account("b@k.com");
            db.Seed(a);
            db.Seed(b);
            using (var context = db.NewContext())
            {
                context.Set<Account>().Include(x => x.Memberships).Include(x => x.Logs).Load();
                if (opcional)
                {
                    context.Set<AccountLog>().Local.Single().AccountId = b.Id;
                }
                else
                {
                    context.Set<Membership>().Local.Single().AccountId = b.Id;
                }

                context.ChangeTracker.DetectChanges();
                context.Remove(context.Set<Account>().Local.Single(x => x.Id == b.Id));
                context.SaveChanges();
            }

            Assert.AreEqual("m=1 sinDueno=0", db.Scalar("SELECT 'm=' || (SELECT COUNT(*) FROM Membership) || ' sinDueno=' || (SELECT COUNT(*) FROM AccountLog WHERE AccountId IS NULL)"));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void RegistroAnadidoYBorrarLaCuenta_NoQuedaSinDueno(bool detectar)
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("a@k.com"));
            using (var context = db.NewContext())
            {
                var account = context.Set<Account>().Single();
                var log = new AccountLog("borrada") { AccountId = account.Id };
                if (detectar)
                {
                    context.Add(log);
                }
                else
                {
                    account.Logs.Add(log);
                    context.Entry(log).State = EntityState.Added;
                }

                context.Remove(account);
                context.SaveChanges();
            }

            Assert.AreEqual("total=1 sinDueno=0", db.Scalar("SELECT 'total=' || (SELECT COUNT(*) FROM AccountLog) || ' sinDueno=' || (SELECT COUNT(*) FROM AccountLog WHERE AccountId IS NULL)"));
        }

        [TestMethod]
        public void FaltaElUsuario_ReintentarSiBorra()
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("a@k.com"));
            db.Seed(new Account("b@k.com"));
            using (var context = db.NewContext())
            {
                context.RemoveRange(context.Set<Account>().ToList());
                context.UserId = null;
                Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChanges());
                context.SaveChanges(new SaveOptions { UserId = SaveDatabase.UserId });
            }

            Assert.AreEqual("borradas=2 modificadas=0", db.Scalar("SELECT 'borradas=' || SUM(IsDelete) || ' modificadas=' || COUNT(ModifiedDate) FROM Account"));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void QuitarElDependienteAPropositoYBorrar_SeQuita(bool antes)
        {
            using var db = new SaveDatabase();
            var a = new Account("a@k.com");
            a.Memberships.Add(new Membership(new Group("g")));
            db.Seed(a);
            using (var context = db.NewContext())
            {
                var account = context.Set<Account>().Include(x => x.Memberships).Single();
                var membership = account.Memberships.Single();
                if (antes)
                {
                    context.Remove(membership);
                    context.Remove(account);
                }
                else
                {
                    context.Remove(account);
                    context.Remove(membership);
                }

                context.SaveChanges();
            }

            Assert.AreEqual(0L, db.Scalar("SELECT COUNT(*) FROM Membership"));
        }

        [TestMethod]
        [DataRow("nombre", false)]
        [DataRow("nombre", true)]
        [DataRow("contacto", false)]
        [DataRow("contacto", true)]
        public void SustituirElTipoPropioYBorrar_GuardaElNuevo(string cual, bool detectar)
        {
            using var db = new SaveDatabase();
            db.Seed(SaveDatabase.FullAccount());
            using (var context = db.NewContext())
            {
                var account = context.Set<Account>().Single();
                if (cual == "nombre")
                {
                    account.Name = new FullName { First = "Eva" };
                }
                else
                {
                    account.Contact = new Contact { Phone = "700" };
                }

                if (detectar)
                {
                    context.ChangeTracker.DetectChanges();
                }

                context.Remove(account);
                context.SaveChanges();
            }

            Assert.AreEqual(cual == "nombre" ? "Eva 600 1" : "Ana 700 1", db.Scalar("SELECT ifnull(Name_First, 'nada') || ' ' || ifnull((SELECT Phone FROM Contacts), 'nada') || ' ' || IsDelete FROM Account"));
        }

        [TestMethod]
        public void RestauradaDeOtroInquilinoConCambios_Lanza()
        {
            using var db = new ClientDatabase();
            var id = db.Client(B);
            using var context = db.New();
            var client = context.Set<Client>().Include(x => x.Orders).Single(x => x.Id == id);
            client.Orders.Single().Text = "escrito desde A";
            context.Remove(client);
            string caso;
            try
            {
                context.SaveChanges();
                caso = "guarda";
            }
            catch (InvalidOperationException)
            {
                caso = "lanza";
            }

            Assert.AreEqual("lanza pedido", caso + " " + db.Scalar("SELECT Text FROM 'Order'"));
        }

        [TestMethod]
        public void RestauradaConCambios_LlevaVersionYAuditoria()
        {
            using var db = new ClientDatabase();
            db.Client(A);
            db.Execute("UPDATE 'Order' SET RowVersion = 5");
            using (var context = db.New())
            {
                var client = context.Set<Client>().Include(x => x.Orders).Single();
                client.Orders.Single().Text = "cambiado";
                context.Remove(client);
                context.SaveChanges();
            }

            Assert.AreEqual("cambiado sube=1 firmado=1", db.Scalar("SELECT Text || ' sube=' || (RowVersion > 5) || ' firmado=' || (ModifiedDate IS NOT NULL) FROM 'Order'"));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void CambioEnUnTipoComplejoYBorrar_NoSePierde(bool detectar)
        {
            using var db = new ClientDatabase();
            db.Client(A);
            using (var context = db.New())
            {
                var client = context.Set<Client>().Single();
                client.Place.City = "Alicante";
                if (detectar)
                {
                    context.ChangeTracker.DetectChanges();
                }

                context.Remove(client);
                context.SaveChanges();
            }

            Assert.AreEqual("Alicante 1", db.Scalar("SELECT Place_City || ' ' || IsDelete FROM Client"));
        }

        [TestMethod]
        public void UnionImplicitaYAutorreferencia_SeConservan()
        {
            using var db = new ClientDatabase();
            var padre = db.Client(A);
            using (var context = db.New())
            {
                var client = context.Set<Client>().Single();
                var course = new Course(Guid.NewGuid());
                context.Add(course);
                client.Courses.Add(course);
                context.Add(new Client(Guid.NewGuid()) { ParentId = padre });
                context.ChangeTracker.DetectChanges();
                context.SaveChanges();
            }

            using (var context = db.New())
            {
                context.Set<Client>().Include(x => x.Courses).Load();
                context.Remove(context.Set<Client>().Local.Single(x => x.Id == padre));
                context.SaveChanges();
            }

            Assert.AreEqual("union=1 hijos=1 borrados=1", db.Scalar("SELECT 'union=' || (SELECT COUNT(*) FROM ClientCourse) || ' hijos=' || (SELECT COUNT(*) FROM Client WHERE ParentId IS NOT NULL) || ' borrados=' || (SELECT SUM(IsDelete) FROM Client)"));
        }

        [TestMethod]
        public void SinSeguimientoConElInquilinoPuestoAMano_NoEscribeEnOtro()
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("a@k.com"), B);
            using var context = db.NewContext();
            var account = context.Set<Account>().AsNoTracking().Single();
            var version = db.Scalar("SELECT RowVersion FROM Account");
            account.Email = "escrito@k.com";
            var entry = context.Entry(account);
            entry.Property(ITenant.TenantId).CurrentValue = A;
            entry.Property(IRowVersion.RowVersion).CurrentValue = version;
            entry.State = EntityState.Modified;
            string caso;
            try
            {
                context.SaveChanges();
                caso = "guarda";
            }
            catch (Exception exception)
            {
                caso = "lanza " + exception.GetType().Name;
            }

            Assert.AreEqual("a@k.com", db.Scalar("SELECT Email FROM Account"), caso);
        }

        [TestMethod]
        public async Task TransaccionDeLaUnidadDeshechaAMano_LosEventosSiguientesSeQuitan()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            context.Publish = _ => Task.CompletedTask;
            var unit = new SaveUnitOfWork(context);
            await unit.OpenTransactionAsync();
            await unit.Transaction.RollbackAsync();
            var plan = new Plan("p");
            plan.AddDomainEvent(new SomethingHappened("x"));
            context.Add(plan);
            await context.SaveChangesAsync();

            Assert.AreEqual(0, plan.DomainEvents.Count);
        }

        [TestMethod]
        public void SinAceptarYAceptarAMano_LaModificacionSiguienteSeFirma()
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("a@k.com"));
            using var context = db.NewContext();
            var account = context.Set<Account>().Single();
            context.Remove(account);
            context.SaveChanges(false);
            context.ChangeTracker.AcceptAllChanges();
            account.Email = "b@k.com";
            context.SaveChanges();

            Assert.IsNotNull(db.Scalar("SELECT ModifiedDate FROM Account"));
        }

        [TestMethod]
        public void BorrarMuchasConDependientes_NoCreceConElCuadrado()
        {
            using var db = new SaveDatabase();
            TimeToDelete(db, 100);
            var small = TimeToDelete(db, 500);
            var large = TimeToDelete(db, 4000);

            // Ocho veces más filas: con un coste cuadrático se acercaría a 64 veces más tiempo. La primera es para calentar.
            Assert.IsTrue(large < small * 16, $"500: {small:F0} ms; 4000: {large:F0} ms.");
        }

        [TestMethod]
        public void SinLaCascadaAlGuardar_LoDice()
        {
            using var db = new SaveDatabase();
            using var context = db.NewContext();
            context.ChangeTracker.CascadeDeleteTiming = CascadeTiming.Immediate;

            StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChanges()).Message, "OnConfiguring");
        }

        [TestMethod]
        public void DependienteDeBorradoLogico_SeMarcaConSuPrincipalSoloSiEstaCargado()
        {
            using var db = new ClientDatabase();
            var id = db.Client(A);
            db.Execute("UPDATE Client SET RowVersion = 5");
            using (var context = db.New())
            {
                context.AddRange(new Invoice("cargada") { ClientId = id }, new Invoice("sin cargar") { ClientId = id });
                context.SaveChanges();
            }

            using (var context = db.New())
            {
                context.Set<Invoice>().Single(x => x.Text == "cargada");
                context.Remove(context.Set<Client>().Single());
                context.SaveChanges();
            }

            Assert.AreEqual("cargada", db.Scalar("SELECT group_concat(Text) FROM Invoice WHERE IsDelete = 1"));
            Assert.AreEqual(2L, db.Scalar("SELECT COUNT(*) FROM Invoice"));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void TrasUnFallo_SeDeshaceElBorrado(bool estado)
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("a@k.com"));
            using (var context = db.NewContext())
            {
                var account = context.Set<Account>().Single();
                context.Remove(account);
                context.UserId = null;
                Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChanges());
                context.UserId = SaveDatabase.UserId;
                if (estado)
                {
                    context.Entry(account).State = EntityState.Unchanged;
                }
                else
                {
                    context.Entry(account).Property(IDelete.IsDelete).CurrentValue = false;
                }

                account.Email = "b@k.com";
                context.SaveChanges();
            }

            Assert.AreEqual("b@k.com borrada=0 fechaBorrado=0 modificada=1", db.Scalar("SELECT Email || ' borrada=' || IsDelete || ' fechaBorrado=' || (DeletedDate IS NOT NULL) || ' modificada=' || (ModifiedDate IS NOT NULL) FROM Account"));
        }

        [TestMethod]
        public void TrasUnFallo_ClearYVolverACargar()
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("a@k.com"));
            using (var context = db.NewContext())
            {
                var account = context.Set<Account>().Single();
                context.Remove(account);
                context.UserId = null;
                Assert.ThrowsExactly<InvalidOperationException>(() => context.SaveChanges());
                context.UserId = SaveDatabase.UserId;
                context.ChangeTracker.Clear();
                context.Set<Account>().Single().Email = "b@k.com";
                context.SaveChanges();
            }

            Assert.AreEqual("0 1 1", db.Scalar("SELECT IsDelete || ' ' || IsActive || ' ' || (ModifiedDate IS NOT NULL) FROM Account"));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void DependienteDeBorradoLogicoQuitadoDeSuPrincipal_SeMarca(bool conPrincipal)
        {
            using var db = new ClientDatabase();
            var id = db.Client(A);
            using (var context = db.New())
            {
                context.AddRange(new Invoice("una") { ClientId = id }, new Invoice("dos") { ClientId = id });
                context.SaveChanges();
            }

            using (var context = db.New())
            {
                var client = context.Set<Client>().Include(x => x.Invoices).Single();
                client.Invoices.RemoveAll(x => x.Text == "una");

                if (conPrincipal)
                {
                    context.Remove(client);
                }

                context.SaveChanges();
            }

            Assert.AreEqual(conPrincipal ? "filas=2 marcadas=2" : "filas=2 marcadas=1", db.Scalar("SELECT 'filas=' || COUNT(*) || ' marcadas=' || SUM(IsDelete) FROM Invoice"));
        }

        [TestMethod]
        public void TrasUnFalloDeLaBase_DeshacerElBorrado_QuitaTambienQuienLoBorro()
        {
            using var db = new SaveDatabase();
            db.Seed(new Account("repetida@k.com"));
            db.Seed(new Account("a@k.com"));
            using (var context = db.NewContext())
            {
                var account = context.Set<Account>().Single(x => x.Email == "a@k.com");
                var repeated = new Account("repetida@k.com");
                context.Add(repeated);
                context.Remove(account);
                Assert.ThrowsExactly<DbUpdateException>(() => context.SaveChanges());

                repeated.Email = "nueva@k.com";
                context.Entry(account).Property(IDelete.IsDelete).CurrentValue = false;
                context.SaveChanges();
            }

            using var check = db.NewContext();
            var stored = check.Entry(check.Set<Account>().Single(x => x.Email == "a@k.com"));
            Assert.AreEqual(false, stored.Property(IDelete.IsDelete).CurrentValue);
            Assert.AreEqual(true, stored.Property(IActive.IsActive).CurrentValue);
            Assert.IsNull(stored.Property(IAuditedDeletion.DeletedDate).CurrentValue);
            Assert.AreNotEqual(SaveDatabase.UserId, stored.Property(IAuditedDeletion.DeletedUserId).CurrentValue);
        }

        [TestMethod]
        public void DependienteYaBorrado_ConservaCuandoYQuien()
        {
            using var db = new ClientDatabase();
            var id = db.Client(A);
            using (var context = db.New())
            {
                context.AddRange(new Invoice("vieja") { ClientId = id }, new Invoice("nueva") { ClientId = id });
                context.SaveChanges();
            }

            db.Execute("UPDATE Invoice SET IsDelete = 1, DeletedDate = '2020-01-01 00:00:00+00:00', DeletedUserId = '22222222-2222-2222-2222-222222222222' WHERE Text = 'vieja'");
            using (var context = db.New())
            {
                context.Remove(context.Set<Client>().Include(x => x.Invoices).Single());
                context.SaveChanges();
            }

            Assert.AreEqual("2020 22222222", db.Scalar("SELECT substr(DeletedDate, 1, 4) || ' ' || substr(DeletedUserId, 1, 8) FROM Invoice WHERE Text = 'vieja'"));
            Assert.AreEqual(1L, db.Scalar("SELECT IsDelete FROM Invoice WHERE Text = 'nueva' AND DeletedDate > '2021'"));
        }

        [TestMethod]
        public void BorradoLogico_LlegaAlDependienteDelDependiente()
        {
            using var db = new ClientDatabase();
            var id = db.Client(A);
            using (var context = db.New())
            {
                var invoice = new Invoice("factura") { ClientId = id };
                invoice.Lines.Add(new InvoiceLine("línea"));
                context.Add(invoice);
                context.SaveChanges();
            }

            using (var context = db.New())
            {
                context.Remove(context.Set<Client>().Include(x => x.Invoices).ThenInclude(x => x.Lines).Single());
                context.SaveChanges();
            }

            Assert.AreEqual(1L, db.Scalar("SELECT COUNT(*) FROM Invoice WHERE IsDelete = 1"));
            Assert.AreEqual(1L, db.Scalar("SELECT COUNT(*) FROM InvoiceLine WHERE IsDelete = 1"));
        }

        private static double TimeToDelete(SaveDatabase db, int count)
        {
            using (var seed = db.NewContext())
            {
                for (var i = 0; i < count; i++)
                {
                    var account = new Account($"{count}-{i}@k.com");
                    account.Logs.Add(new AccountLog("l"));
                    seed.Add(account);
                }

                seed.SaveChanges();
            }

            using var context = db.NewContext();
            context.RemoveRange(context.Set<Account>().Include(x => x.Logs).Where(x => x.Email.StartsWith(count + "-")).ToList());
            var watch = System.Diagnostics.Stopwatch.StartNew();
            context.SaveChanges();
            return watch.Elapsed.TotalMilliseconds;
        }

        private sealed class ClientDatabase : IDisposable
        {
            private readonly SqliteConnection connection = new("DataSource=:memory:");

            public ClientDatabase()
            {
                connection.Open();
                using var context = New();
                context.Database.EnsureCreated();
            }

            public ClientContext New() => new(new DbContextOptionsBuilder<ClientContext>().UseSqlite(connection).Options);

            public Guid Client(Guid tenant)
            {
                using var context = New();
                context.Tenant = tenant;
                var client = new Client(Guid.NewGuid());
                client.Orders.Add(new Order("pedido"));
                context.Add(client);
                context.SaveChanges();
                return client.Id;
            }

            public object? Scalar(string sql)
            {
                using var command = connection.CreateCommand();
                command.CommandText = sql;
                return command.ExecuteScalar();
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
}
