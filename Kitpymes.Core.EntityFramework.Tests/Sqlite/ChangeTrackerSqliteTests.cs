using System;
using System.Linq;
using Kitpymes.Core.Entities.ShadowProperties;
using Kitpymes.Core.Shared.Util;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.EntityFramework.Tests.Sqlite
{
    /// <summary>
    /// Lo que hacen al guardar WithChangeTracker y WithTenantChangeTracker (auditoría, borrado lógico, estáticas,
    /// inquilino), lo que monta WithShadowProperties en el modelo y los filtros globales, contra SQLite.
    /// </summary>
    [TestClass]
    public class ChangeTrackerSqliteTests
    {
        #region Añadir

        [TestMethod]
        public void WithChangeTracker_Added_RellenaAuditoriaActivoNoBorradoYVersion()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            var entity = new AuditedEntity("ana");
            context.Add(entity);
            var antes = DateTimeOffset.UtcNow;

            context.WithChangeTracker("usuario-1");

            var entry = context.Entry(entity);
            var creada = (DateTimeOffset)entry.Property(IAuditedCreation.CreatedDate).CurrentValue!;
            Assert.IsTrue(creada >= antes && creada <= DateTimeOffset.UtcNow, $"CreatedDate fuera de rango: {creada:O}");
            Assert.AreEqual("usuario-1", entry.Property(IAuditedCreation.CreatedUserId).CurrentValue);
            Assert.AreEqual(true, entry.Property(IActive.IsActive).CurrentValue);
            Assert.AreEqual(false, entry.Property(IDelete.IsDelete).CurrentValue);
            var version = (long)entry.Property(IRowVersion.RowVersion).CurrentValue!;
            Assert.IsTrue(version >= antes.ToUnixTimeMilliseconds(), $"RowVersion no es la hora: {version}");
            Assert.IsNull(entry.Property(IAuditedModification.ModifiedUserId).CurrentValue);
            Assert.IsNull(entry.Property(IAuditedDeletion.DeletedUserId).CurrentValue);

            context.SaveChanges();
            using var other = db.NewContext();
            Assert.AreEqual(1, other.Set<AuditedEntity>().Count());
        }

        [TestMethod]
        public void WithChangeTracker_Added_PonActivoYNoBorradoAunqueVinieranAlReves()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            var entity = new AuditedEntity("ana");
            context.Add(entity);
            context.Entry(entity).Property(IActive.IsActive).CurrentValue = false;
            context.Entry(entity).Property(IDelete.IsDelete).CurrentValue = true;

            context.WithChangeTracker("usuario-1");

            Assert.AreEqual(true, context.Entry(entity).Property(IActive.IsActive).CurrentValue);
            Assert.AreEqual(false, context.Entry(entity).Property(IDelete.IsDelete).CurrentValue);
        }

        [TestMethod]
        public void WithChangeTracker_Added_SinUsuario_Lanza()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            context.Add(new AuditedEntity("ana"));

            Assert.ThrowsExactly<SharedException>(() => context.WithChangeTracker<string?>(null));
        }

        [TestMethod]
        public void WithChangeTracker_Desactivado_NoTocaNada()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            var entity = new AuditedEntity("ana");
            context.Add(entity);

            var result = context.WithChangeTracker("usuario-1", enabled: false);

            Assert.AreSame(context, result);
            Assert.IsNull(context.Entry(entity).Property(IAuditedCreation.CreatedUserId).CurrentValue);
            Assert.AreEqual(0L, context.Entry(entity).Property(IRowVersion.RowVersion).CurrentValue);
        }

        [TestMethod]
        public void WithChangeTracker_ContextoNulo_LanzaSoloSiEstaActivado()
        {
            DbContext context = null!;

            Assert.ThrowsExactly<SharedException>(() => context.WithChangeTracker("usuario-1"));
            Assert.IsNull(context.WithChangeTracker("usuario-1", enabled: false));
            Assert.ThrowsExactly<SharedException>(() => context.WithTenantChangeTracker("t1"));
            Assert.IsNull(context.WithTenantChangeTracker("t1", enabled: false));
        }

        [TestMethod]
        public void WithChangeTracker_SinCambios_DevuelveElContexto()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();

            Assert.AreSame(context, context.WithChangeTracker<string?>(null));
            Assert.AreSame(context, context.WithTenantChangeTracker<string?>(null));
        }

        [TestMethod]
        public void WithChangeTracker_NotMapped_NoLaToca()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            var entity = new NotMappedEntity { Name = "fuera" };
            context.Add(entity);

            context.WithChangeTracker("usuario-1");

            Assert.IsNull(context.Entry(entity).Property(IAuditedCreation.CreatedUserId).CurrentValue);
            Assert.IsNull(context.Entry(entity).Property(IAuditedCreation.CreatedDate).CurrentValue);
            Assert.AreEqual(false, context.Entry(entity).Property(IActive.IsActive).CurrentValue);
        }

        #endregion Añadir

        #region Borrar

        [TestMethod]
        public void WithChangeTracker_Deleted_BorradoLogico()
        {
            using var db = new SqliteDatabase();
            var id = Guardar(db, new AuditedEntity("ana"));
            using (var context = db.NewContext())
            {
                var entity = context.Set<AuditedEntity>().Single(x => x.Id == id);
                context.Remove(entity);
                var antes = DateTimeOffset.UtcNow;

                context.WithChangeTracker("usuario-2");

                var entry = context.Entry(entity);
                Assert.AreEqual(EntityState.Modified, entry.State);
                Assert.AreEqual("usuario-2", entry.Property(IAuditedDeletion.DeletedUserId).CurrentValue);
                var borrada = (DateTimeOffset)entry.Property(IAuditedDeletion.DeletedDate).CurrentValue!;
                Assert.IsTrue(borrada >= antes && borrada <= DateTimeOffset.UtcNow);
                Assert.AreEqual(true, entry.Property(IDelete.IsDelete).CurrentValue);
                Assert.AreEqual(false, entry.Property(IActive.IsActive).CurrentValue);
                context.SaveChanges();
            }

            using var other = db.NewContext();
            var guardada = other.Set<AuditedEntity>().Single(x => x.Id == id);
            Assert.AreEqual(true, other.Entry(guardada).Property(IDelete.IsDelete).CurrentValue, "El borrado no es lógico.");
            Assert.AreEqual("usuario-2", other.Entry(guardada).Property(IAuditedDeletion.DeletedUserId).CurrentValue);
        }

        [TestMethod]
        public void WithChangeTracker_Deleted_SinUsuario_Lanza()
        {
            using var db = new SqliteDatabase();
            var id = Guardar(db, new AuditedEntity("ana"));
            using var context = db.NewContext();
            context.Remove(context.Set<AuditedEntity>().Single(x => x.Id == id));

            Assert.ThrowsExactly<SharedException>(() => context.WithChangeTracker<string?>(null));
        }

        [TestMethod]
        public void WithChangeTracker_DeletedEstatica_LanzaYNoBorra()
        {
            using var db = new SqliteDatabase();
            long id;
            using (var context = db.NewContext())
            {
                var entity = new StaticEntity { Name = "fija" };
                context.Add(entity);
                context.Entry(entity).Property(IStatic.IsStatic).CurrentValue = true;
                context.SaveChanges();
                id = entity.Id;
            }

            using (var context = db.NewContext())
            {
                context.Remove(context.Set<StaticEntity>().Single(x => x.Id == id));

                var exception = Assert.ThrowsExactly<DbUpdateException>(() => context.WithChangeTracker("usuario-1"));
                StringAssert.Contains(exception.Message, "estática");
            }

            using var other = db.NewContext();
            Assert.AreEqual(false, other.Entry(other.Set<StaticEntity>().Single()).Property(IDelete.IsDelete).CurrentValue);
        }

        [TestMethod]
        public void WithChangeTracker_DeletedNoEstatica_BorradoLogico()
        {
            using var db = new SqliteDatabase();
            long id;
            using (var context = db.NewContext())
            {
                var entity = new StaticEntity { Name = "normal" };
                context.Add(entity);
                context.SaveChanges();
                id = entity.Id;
            }

            using (var context = db.NewContext())
            {
                context.Remove(context.Set<StaticEntity>().Single(x => x.Id == id));
                context.WithChangeTracker("usuario-1");
                context.SaveChanges();
            }

            using var other = db.NewContext();
            Assert.AreEqual(true, other.Entry(other.Set<StaticEntity>().Single()).Property(IDelete.IsDelete).CurrentValue);
        }

        #endregion Borrar

        #region Inquilino

        [TestMethod]
        public void WithTenantChangeTracker_Added_PoneElInquilino()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            var sinInquilino = new AuditedEntity("a");
            var otroInquilino = new AuditedEntity("b");
            var mismoInquilino = new AuditedEntity("c");
            context.AddRange(sinInquilino, otroInquilino, mismoInquilino);
            context.Entry(otroInquilino).Property(ITenant.TenantId).CurrentValue = "t0";
            context.Entry(mismoInquilino).Property(ITenant.TenantId).CurrentValue = "t1";

            var result = context.WithTenantChangeTracker("t1");

            Assert.AreSame(context, result);
            Assert.AreEqual("t1", context.Entry(sinInquilino).Property(ITenant.TenantId).CurrentValue);
            Assert.AreEqual("t1", context.Entry(otroInquilino).Property(ITenant.TenantId).CurrentValue);
            Assert.AreEqual("t1", context.Entry(mismoInquilino).Property(ITenant.TenantId).CurrentValue);
        }

        [TestMethod]
        public void WithTenantChangeTracker_SoloLasAnadidas()
        {
            using var db = new SqliteDatabase();
            var id = Guardar(db, new AuditedEntity("ana"));
            using var context = db.NewContext();
            var entity = context.Set<AuditedEntity>().Single(x => x.Id == id);
            entity.Name = "otra";

            context.WithTenantChangeTracker("t1");

            Assert.IsNull(context.Entry(entity).Property(ITenant.TenantId).CurrentValue, "Cambia el inquilino de una entidad que no es nueva.");
        }

        [TestMethod]
        public void WithTenantChangeTracker_SinInquilino_LanzaSoloSiHayAnadidasConInquilino()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            context.Add(new StaticEntity { Name = "sin inquilino" });

            Assert.AreSame(context, context.WithTenantChangeTracker<string?>(null));

            context.Add(new AuditedEntity("con inquilino"));
            Assert.ThrowsExactly<SharedException>(() => context.WithTenantChangeTracker<string?>(null));
        }

        [TestMethod]
        public void WithTenantChangeTracker_Desactivado_NoTocaNada()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            var entity = new AuditedEntity("a");
            context.Add(entity);

            context.WithTenantChangeTracker("t1", enabled: false);

            Assert.IsNull(context.Entry(entity).Property(ITenant.TenantId).CurrentValue);
        }

        [TestMethod]
        public void WithTenantChangeTracker_NotMapped_NoLaToca()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            context.Add(new NotMappedEntity { Name = "fuera" });

            // NotMappedEntity no es ITenant ni se mira: con inquilino nulo no lanza.
            Assert.AreSame(context, context.WithTenantChangeTracker<string?>(null));
        }

        #endregion Inquilino

        #region Filtros

        [TestMethod]
        public void Filtros_Borrado_QuitaLasBorradas()
        {
            using var db = new SqliteDatabase();
            using (var context = db.NewContext())
            {
                context.Add(new StaticEntity { Name = "viva" });
                var borrada = new StaticEntity { Name = "borrada" };
                context.Add(borrada);
                context.Entry(borrada).Property(IDelete.IsDelete).CurrentValue = true;
                context.SaveChanges();
            }

            using var filtered = db.NewFilteredContext();
            CollectionAssert.AreEqual(new[] { "viva" }, filtered.Set<StaticEntity>().Select(x => x.Name).ToArray());

            using var unfiltered = db.NewContext();
            Assert.AreEqual(2, unfiltered.Set<StaticEntity>().Count());
        }

        [TestMethod]
        public void Filtros_ActivoYBorrado_QuitaLasInactivasYLasBorradas()
        {
            using var db = new SqliteDatabase();
            Guardar(db, new AuditedEntity("viva"));
            var inactiva = Guardar(db, new AuditedEntity("inactiva"));
            var borrada = Guardar(db, new AuditedEntity("borrada"));
            using (var context = db.NewContext())
            {
                context.Entry(context.Set<AuditedEntity>().Single(x => x.Id == inactiva)).Property(IActive.IsActive).CurrentValue = false;
                context.Entry(context.Set<AuditedEntity>().Single(x => x.Id == borrada)).Property(IDelete.IsDelete).CurrentValue = true;
                context.SaveChanges();
            }

            using var filtered = db.NewFilteredContext();

            CollectionAssert.AreEqual(new[] { "viva" }, filtered.Set<AuditedEntity>().OrderBy(x => x.Id).Select(x => x.Name).ToArray(), "Un filtro global pisa al otro");
        }

        [TestMethod]
        public void Filtros_SoloEnLasEntidadesConLaInterfaz()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewFilteredContext();

            Assert.IsNotNull(context.Model.FindEntityType(typeof(AuditedEntity))!.GetQueryFilter());
            Assert.IsNotNull(context.Model.FindEntityType(typeof(StaticEntity))!.GetQueryFilter(), "StaticEntity es IDelete.");
            Assert.IsNull(context.Model.FindEntityType(typeof(NotMappedEntity))!.GetQueryFilter(), "Filtra una entidad INotMapped.");
            using var unfiltered = db.NewContext();
            Assert.IsNull(unfiltered.Model.FindEntityType(typeof(AuditedEntity))!.GetQueryFilter(), "Filtra con los filtros desactivados.");
        }

        #endregion Filtros

        #region Modelo

        [TestMethod]
        public void WithShadowProperties_PoneLasPropiedadesDeCadaInterfaz()
        {
            using var db = new SqliteDatabase();
            using var context = db.NewContext();
            var audited = context.Model.FindEntityType(typeof(AuditedEntity))!;

            Assert.IsFalse(audited.FindProperty(IAuditedCreation.CreatedDate)!.IsNullable);
            Assert.AreEqual(typeof(DateTimeOffset), audited.FindProperty(IAuditedCreation.CreatedDate)!.ClrType);
            Assert.IsFalse(audited.FindProperty(IAuditedCreation.CreatedUserId)!.IsNullable);
            Assert.AreEqual(typeof(string), audited.FindProperty(IAuditedCreation.CreatedUserId)!.ClrType);
            Assert.AreEqual(typeof(DateTimeOffset?), audited.FindProperty(IAuditedModification.ModifiedDate)!.ClrType);
            Assert.AreEqual(typeof(string), audited.FindProperty(IAuditedModification.ModifiedUserId)!.ClrType);
            Assert.AreEqual(typeof(DateTimeOffset?), audited.FindProperty(IAuditedDeletion.DeletedDate)!.ClrType);
            Assert.AreEqual(typeof(string), audited.FindProperty(IAuditedDeletion.DeletedUserId)!.ClrType);
            Assert.AreEqual(true, audited.FindProperty(IActive.IsActive)!.GetDefaultValue());
            Assert.IsFalse(audited.FindProperty(IActive.IsActive)!.IsNullable);
            Assert.AreEqual(false, audited.FindProperty(IDefault.IsDefault)!.GetDefaultValue());
            Assert.IsFalse(audited.FindProperty(IDefault.IsDefault)!.IsNullable);
            Assert.IsFalse(audited.FindProperty(IDelete.IsDelete)!.IsNullable);
            Assert.IsFalse(audited.FindProperty(INotVisible.IsNotVisible)!.IsNullable);
            Assert.AreEqual(typeof(long), audited.FindProperty(IRowVersion.RowVersion)!.ClrType);
            Assert.IsFalse(audited.FindProperty(IRowVersion.RowVersion)!.IsNullable);
            Assert.AreEqual(typeof(string), audited.FindProperty(ITenant.TenantId)!.ClrType);

            var fija = context.Model.FindEntityType(typeof(StaticEntity))!;
            Assert.IsFalse(fija.FindProperty(IStatic.IsStatic)!.IsNullable);
            Assert.IsNull(fija.FindProperty(IAuditedCreation.CreatedDate), "Pone auditoría a una entidad que no la tiene.");
            Assert.IsNull(fija.FindProperty(ITenant.TenantId));
            Assert.IsNull(fija.FindProperty(IDefault.IsDefault), "Pone IsDefault a una entidad que no es IDefault.");
            Assert.IsNull(fija.FindProperty(INotVisible.IsNotVisible), "Pone IsNotVisible a una entidad que no es INotVisible.");
            Assert.IsNull(audited.FindProperty(IStatic.IsStatic), "Pone IsStatic a una entidad que no es IStatic.");

            var fuera = context.Model.FindEntityType(typeof(NotMappedEntity))!;
            Assert.IsNull(fuera.FindProperty(IRowVersion.RowVersion));
            Assert.IsNull(fuera.FindProperty(IAuditedCreation.CreatedDate)!.GetDefaultValue());
        }

        [TestMethod]
        public void WithShadowProperties_Desactivado_NoPoneNada()
        {
            var builder = new ModelBuilder();
            builder.Entity<AuditedEntity>().Ignore(x => x.DomainEvents);

            Assert.AreSame(builder, builder.WithShadowProperties<AuditedEntity, string>(enabled: false));
            Assert.AreSame(builder, builder.WithTenantShadowProperty<AuditedEntity, string>(enabled: false));
            Assert.AreSame(builder, builder.WithActiveFilter(enabled: false));
            Assert.AreSame(builder, builder.WithDeleteFilter(enabled: false));

            var entity = builder.Model.FindEntityType(typeof(AuditedEntity))!;
            Assert.IsNull(entity.FindProperty(IAuditedCreation.CreatedDate));
            Assert.IsNull(entity.FindProperty(ITenant.TenantId));
            Assert.IsNull(entity.GetQueryFilter());
        }

        [TestMethod]
        public void WithShadowProperties_ModelBuilderNulo_LanzaSoloSiEstaActivado()
        {
            ModelBuilder? builder = null;

            Assert.ThrowsExactly<SharedException>(() => builder.WithShadowProperties<AuditedEntity, string>());
            Assert.ThrowsExactly<SharedException>(() => builder.WithTenantShadowProperty<AuditedEntity, string>());
            Assert.IsNull(builder.WithShadowProperties<AuditedEntity, string>(enabled: false));
            Assert.IsNull(builder.WithTenantShadowProperty<AuditedEntity, string>(enabled: false));
        }

        [TestMethod]
        public void WithShadowProperties_SinEntidades_NoHaceNada()
        {
            var builder = new ModelBuilder();

            Assert.AreSame(builder, builder.WithShadowProperties<AuditedEntity, string>());
            Assert.AreSame(builder, builder.WithTenantShadowProperty<AuditedEntity, string>());
            builder.WithFilter<IActive>(x => EF.Property<bool>(x, IActive.IsActive));
            Assert.AreEqual(0, builder.Model.GetEntityTypes().Count());
        }

        #endregion Modelo

        internal static long Guardar(SqliteDatabase db, AuditedEntity entity)
        {
            using var context = db.NewContext();
            context.Add(entity);
            context.WithChangeTracker("usuario-1");
            context.SaveChanges();
            return entity.Id;
        }
    }
}
