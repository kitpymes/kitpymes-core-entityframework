// -----------------------------------------------------------------------
// <copyright file="ChangePreparer.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kitpymes.Core.Entities.ShadowProperties;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

/// <summary>
/// Prepara lo que se va a guardar, en este orden: marca como borradas las entidades de borrado lógico, deja que EF Core haga
/// la cascada de las que se borran de verdad, comprueba y, por último, firma. Si algo lanza por el camino, repetir el mismo
/// guardado hace lo que habría hecho el primero.
/// </summary>
internal sealed class ChangePreparer
{
    private readonly DbContext _context;
    private readonly ChangeHooks _hooks;

    // Las marcadas como borradas en un guardado que no terminó: para EF son modificaciones, y no lo son.
    private readonly HashSet<object> _logicallyDeleted = new (ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Inicializa una nueva instancia de la clase <see cref="ChangePreparer"/>.
    /// </summary>
    /// <param name="context">El contexto.</param>
    /// <param name="hooks">Lo que decide la aplicación.</param>
    internal ChangePreparer(DbContext context, ChangeHooks hooks)
    {
        _context = context;
        _hooks = hooks;
    }

    /// <summary>
    /// Prepara las entradas antes de un guardado síncrono.
    /// </summary>
    /// <param name="options">Las opciones del guardado.</param>
    internal void Prepare(SaveOptions options)
    {
        var changes = Delete();

        foreach (var entry in StaticCandidates(changes))
        {
            ThrowIfStatic(entry, entry.GetDatabaseValues());
        }

        Finish(changes, options);
    }

    /// <summary>
    /// Prepara las entradas antes de un guardado asíncrono.
    /// </summary>
    /// <param name="options">Las opciones del guardado.</param>
    /// <param name="cancellationToken">Para cancelar la lectura de las entidades estáticas.</param>
    /// <returns>Task.</returns>
    internal async Task PrepareAsync(SaveOptions options, CancellationToken cancellationToken)
    {
        var changes = Delete();

        foreach (var entry in StaticCandidates(changes))
        {
            ThrowIfStatic(entry, await entry.GetDatabaseValuesAsync(cancellationToken).ConfigureAwait(false));
        }

        Finish(changes, options);
    }

    /// <summary>
    /// Olvida lo que quedaba de un intento anterior: los cambios se han aceptado.
    /// </summary>
    internal void Accept() => _logicallyDeleted.Clear();

    private static bool IsLogicallyDeletable(EntityEntry entry) => !entry.Metadata.IsOwned() && DeletionRules.IsLogical(entry.Metadata.ClrType);

    // Por el valor y no por el estado: vale para la que ya lo estaba en la base y para la marcada en un intento anterior.
    private static bool IsMarkedAsDeleted(EntityEntry entry)
        => entry.Entity is IDelete ? Property(entry, IDelete.IsDelete).CurrentValue is true : Property(entry, IAuditedDeletion.DeletedDate).CurrentValue is not null;

    // Un dependiente de borrado lógico se borra con su principal, a cualquier nivel. Sólo los cargados: los demás no se ven.
    // El que ya estaba borrado conserva quién lo borró y cuándo.
    private static HashSet<EntityEntry> WithDependents(IEnumerable<EntityEntry> deleted, EntryIndex index)
    {
        var all = new HashSet<EntityEntry>(deleted);
        var pending = new Queue<EntityEntry>(all);

        while (pending.TryDequeue(out var principal))
        {
            var dependents = principal.Metadata.GetReferencingForeignKeys()
                .Where(foreignKey => !foreignKey.IsOwnership && foreignKey.DeleteBehavior is DeleteBehavior.Cascade or DeleteBehavior.ClientCascade)
                .SelectMany(foreignKey => index.FindDependents(principal, foreignKey))
                .Where(entry => entry.State is EntityState.Unchanged or EntityState.Modified && IsLogicallyDeletable(entry) && !IsMarkedAsDeleted(entry));

            foreach (var dependent in dependents.Where(all.Add))
            {
                pending.Enqueue(dependent);
            }
        }

        return all;
    }

    // Vuelve a "sin cambios" una entrada marcada como borrada, sin perder lo que se hubiera cambiado antes: EF da por
    // buenos los valores actuales al cambiar el estado, también la versión original que puso quien guarda.
    private static void Undelete(EntityEntry entry)
    {
        var original = entry.OriginalValues.Clone();

        entry.State = EntityState.Unchanged;

        foreach (var property in entry.Properties.Where(property => !property.Metadata.IsPrimaryKey()))
        {
            if (!property.Metadata.GetValueComparer().Equals(original[property.Metadata], property.CurrentValue))
            {
                property.OriginalValue = original[property.Metadata];
                property.IsModified = true;
            }
        }
    }

    // Lo que dice que está borrada. Quién la borró se firma al final, cuando ya se ha comprobado todo.
    private static IEnumerable<(PropertyEntry Property, object Value)> DeletionMarks(EntityEntry entry)
    {
        if (entry.Entity is IDelete)
        {
            yield return (Property(entry, IDelete.IsDelete), true);
        }

        if (entry.Entity is IAuditedDeletion)
        {
            yield return (Property(entry, IAuditedDeletion.DeletedDate), DateTimeOffset.UtcNow);
        }

        if (entry.Entity is IActive)
        {
            yield return (Property(entry, IActive.IsActive), false);
        }
    }

    // Una marca se escribe siempre: en una entidad sin seguimiento la sombra ya vale "falso" aunque la fila no lo valga.
    private static void Mark(PropertyEntry property, object value)
    {
        property.CurrentValue = value;
        property.IsModified = true;
    }

    // La aplicación ha deshecho el borrado después de un intento fallido: fuera también el resto de las marcas.
    private static void Unmark(EntityEntry entry)
    {
        if (entry.Entity is IAuditedDeletion)
        {
            var userId = Property(entry, IAuditedDeletion.DeletedUserId);

            userId.CurrentValue = userId.OriginalValue;
            userId.IsModified = false;
        }

        foreach (var (property, value) in DeletionMarks(entry).Where(mark => mark.Property.IsModified && mark.Value.GetType() == mark.Property.CurrentValue?.GetType()))
        {
            if (value is DateTimeOffset || Equals(value, property.CurrentValue))
            {
                property.CurrentValue = property.OriginalValue;
                property.IsModified = false;
            }
        }
    }

    // Las estáticas que se van a borrar. Sin seguimiento, su IsStatic es una sombra que vale falso: se lee de la base.
    private static IEnumerable<EntityEntry> StaticCandidates(Changes changes)
    {
        foreach (var entry in changes.Entries.Where(entry => entry.Entity is IStatic and not INotMapped && (entry.State == EntityState.Deleted || changes.Logical.Contains(entry.Entity))))
        {
            if (Property(entry, IStatic.IsStatic).CurrentValue is true)
            {
                throw StaticException(entry);
            }

            yield return entry;
        }
    }

    private static void ThrowIfStatic(EntityEntry entry, PropertyValues? stored)
    {
        if (stored?[IStatic.IsStatic] is true)
        {
            throw StaticException(entry);
        }
    }

    private static DbUpdateException StaticException(EntityEntry entry)
        => new ($"No se puede eliminar la entidad porque es estática ({Name(entry)}).", new List<EntityEntry> { entry });

    private static void SetVersion(EntityEntry entry)
    {
        if (entry.Entity is IRowVersion)
        {
            var version = Property(entry, IRowVersion.RowVersion);
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            // Dos guardados en el mismo milisegundo darían la misma versión, y el segundo no vería al primero.
            version.CurrentValue = entry.State == EntityState.Added ? now : Math.Max(now, (long)version.OriginalValue! + 1);
        }
    }

    private static PropertyEntry Property(EntityEntry entry, string name)
        => entry.Metadata.FindProperty(name) is null
            ? throw new InvalidOperationException($"{Name(entry)} no tiene la propiedad {name} en el modelo: llama a WithShadowProperties (o a WithTenantShadowProperty) después de configurar todas las entidades.")
            : entry.Property(name);

    private static void Sign(EntityEntry entry, string name, Lazy<object?> userId)
    {
        var property = Property(entry, name);

        if (userId.Value is not { } value || (value is string text && string.IsNullOrWhiteSpace(text)))
        {
            throw new InvalidOperationException($"{Name(entry)} lleva auditoría y falta el usuario: sobrescribe CurrentUserId en el contexto o pasa SaveOptions.UserId.");
        }

        ThrowIfOtherType(entry, property.Metadata, value, "El usuario");
        Mark(property, value);
    }

    private static void ThrowIfOtherType(EntityEntry entry, IProperty property, object value, string what)
    {
        var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;

        if (!type.IsInstanceOfType(value))
        {
            throw new InvalidOperationException($"{what} es {value.GetType().Name} y {Name(entry)}.{property.Name} es {type.Name}: conviértelo antes de guardar.");
        }
    }

    private static void ThrowIfOtherTenant(EntityEntry entry, object? tenantId, IReadOnlyCollection<object> allowed)
    {
        if (TenantId.IsEmpty(tenantId))
        {
            throw new InvalidOperationException(entry.State == EntityState.Added
                ? $"{Name(entry)} no tiene inquilino: con SaveOptions.ForTenants no se rellena, asígnalo al crearla."
                : $"{Name(entry)} no trae su inquilino: o se cargó sin seguimiento (cárgala con AsTracking antes de cambiarla o borrarla) o la fila no lo tiene, y una fila sin inquilino no se cambia por el contexto.");
        }

        if (!allowed.Any(id => id.GetType() == tenantId!.GetType()))
        {
            throw new InvalidOperationException($"El inquilino de la sesión o de las opciones es {allowed.First().GetType().Name} y el de {Name(entry)} es {tenantId!.GetType().Name}: conviértelo antes de guardar.");
        }

        if (!allowed.Contains(tenantId!))
        {
            throw new InvalidOperationException($"{Name(entry)} es de otro inquilino.");
        }
    }

    private static string Name(EntityEntry entry) => entry.Metadata.ClrType.Name;

    // Si sólo cambia un tipo propio, EF deja a su dueño sin cambios: sin esto no pasaría ninguna comprobación.
    private static HashSet<EntityEntry> OwnersOfChanged(EntryIndex index)
    {
        var owners = new HashSet<EntityEntry>();

        foreach (var entry in index.Entries.Where(entry => entry.Metadata.IsOwned() && entry.State != EntityState.Unchanged))
        {
            var owner = entry;

            while (owner?.Metadata.FindOwnership() is { } ownership)
            {
                owner = index.FindPrincipal(owner, ownership);
            }

            if (owner is { State: EntityState.Unchanged, Entity: not INotMapped })
            {
                owners.Add(owner);
            }
        }

        return owners;
    }

    // Lo que se borra. Es lo único que se cambia antes de comprobar, y repetirlo da lo mismo.
    private Changes Delete()
    {
        if (_context.ChangeTracker.CascadeDeleteTiming != CascadeTiming.OnSaveChanges)
        {
            throw new InvalidOperationException($"{_context.GetType().Name} necesita la cascada al guardar (CascadeTiming.OnSaveChanges) para no perder lo que cuelga de un borrado lógico: si sobrescribe OnConfiguring, tiene que llamar a base.");
        }

        var logical = new HashSet<object>(ReferenceEqualityComparer.Instance);

        if (Entries() is var before && before.Any(entry => entry.State == EntityState.Deleted))
        {
            foreach (var entry in WithDependents(before.Where(entry => entry.State == EntityState.Deleted && IsLogicallyDeletable(entry)), new EntryIndex(before)))
            {
                // Si falta alguna sombra, lanza aquí: antes de tocar la entrada.
                var marks = DeletionMarks(entry).ToList();

                if (entry.State == EntityState.Deleted)
                {
                    Undelete(entry);
                }

                marks.ForEach(mark => Mark(mark.Property, mark.Value));
                _logicallyDeleted.Add(entry.Entity);
            }

            // La cascada de las que se borran de verdad: así pasa también por las comprobaciones.
            _context.ChangeTracker.CascadeChanges();
            before = Entries();
        }

        // También las de un intento anterior, mientras su marca siga puesta y sin guardar.
        foreach (var entry in before.Where(entry => entry.State == EntityState.Modified && _logicallyDeleted.Contains(entry.Entity)))
        {
            if (IsMarkedAsDeleted(entry) && DeletionMarks(entry).First().Property.IsModified)
            {
                logical.Add(entry.Entity);
            }
            else
            {
                Unmark(entry);
            }
        }

        return new Changes(before, logical, OwnersOfChanged(new EntryIndex(before)));
    }

    private List<EntityEntry> Entries()
    {
        _context.ChangeTracker.DetectChanges();

        return _context.ChangeTracker.Entries().ToList();
    }

    private void Finish(Changes changes, SaveOptions options)
    {
        var entries = changes.Entries
            .Where(entry => !entry.Metadata.IsOwned() && entry.Entity is not INotMapped && (entry.State != EntityState.Unchanged || changes.Owners.Contains(entry)))
            .ToList();

        CheckTenants(entries, options);

        var userId = new Lazy<object?>(() => options.UserId ?? _hooks.CurrentUserId());

        foreach (var entry in entries.Where(entry => entry.State != EntityState.Deleted))
        {
            if (entry.State == EntityState.Added)
            {
                Create(entry, userId);
            }
            else if (!changes.Logical.Contains(entry.Entity))
            {
                Modify(entry, userId);
            }
            else if (entry.Entity is IAuditedDeletion)
            {
                Sign(entry, IAuditedDeletion.DeletedUserId, userId);
            }

            SetVersion(entry);
        }
    }

    private void Create(EntityEntry entry, Lazy<object?> userId)
    {
        if (entry.Entity is IAuditedCreation)
        {
            Property(entry, IAuditedCreation.CreatedDate).CurrentValue = DateTimeOffset.UtcNow;
            Sign(entry, IAuditedCreation.CreatedUserId, userId);
        }

        // Con false no se pone a falso: se queda lo que puso quien creó la entidad.
        if (entry.Entity is IActive && _hooks.IsActiveOnCreate(entry))
        {
            Property(entry, IActive.IsActive).CurrentValue = true;
        }

        if (entry.Entity is IDelete)
        {
            Property(entry, IDelete.IsDelete).CurrentValue = false;
        }
    }

    private void Modify(EntityEntry entry, Lazy<object?> userId)
    {
        if (entry.Entity is IAuditedModification)
        {
            Property(entry, IAuditedModification.ModifiedDate).CurrentValue = DateTimeOffset.UtcNow;
            Sign(entry, IAuditedModification.ModifiedUserId, userId);
        }
    }

    private void CheckTenants(IEnumerable<EntityEntry> entries, SaveOptions options)
    {
        if (_context.Model.FindAnnotation(ModelRulesConvention.TenantAnnotation) is null)
        {
            return;
        }

        var sessionTenant = new Lazy<object?>(_hooks.CurrentTenantId);

        foreach (var entry in entries)
        {
            CheckTenant(entry, options.TenantIds, sessionTenant);
        }
    }

    private void CheckTenant(EntityEntry entry, IReadOnlyCollection<object>? allowed, Lazy<object?> sessionTenant)
    {
        var tenantId = _hooks.TenantIdOf(entry);
        var column = entry.Entity is ITenant ? Property(entry, ITenant.TenantId) : null;

        if (column is null && tenantId is null)
        {
            return;
        }

        if (allowed is null)
        {
            if (TenantId.IsEmpty(sessionTenant.Value))
            {
                throw new InvalidOperationException($"{Name(entry)} es de un inquilino y la sesión no tiene ninguno: sobrescribe CurrentTenantId en el contexto o, si el guardado es de otro inquilino, usa SaveOptions.ForTenants.");
            }

            allowed = new[] { sessionTenant.Value! };

            if (column is not null && entry.State == EntityState.Added && TenantId.IsEmpty(column.CurrentValue))
            {
                ThrowIfOtherType(entry, column.Metadata, sessionTenant.Value!, "El inquilino de la sesión");
                column.CurrentValue = sessionTenant.Value;
                tenantId = _hooks.TenantIdOf(entry);
            }
        }

        // Lo que diga la sobrescritura no exime a la columna de una ITenant.
        if (column is not null)
        {
            ThrowIfOtherTenant(entry, column.CurrentValue, allowed);

            if (entry.State != EntityState.Added)
            {
                ThrowIfOtherTenant(entry, column.OriginalValue, allowed);
            }
        }

        if (tenantId is not null)
        {
            ThrowIfOtherTenant(entry, tenantId, allowed);
        }
    }

    // Logical: las que se marcan como borradas en vez de borrarse. Owners: las que sólo cambian en un tipo propio.
    private sealed class Changes
    {
        internal Changes(IReadOnlyList<EntityEntry> entries, HashSet<object> logical, HashSet<EntityEntry> owners)
        {
            Entries = entries;
            Logical = logical;
            Owners = owners;
        }

        internal IReadOnlyList<EntityEntry> Entries { get; }

        internal HashSet<object> Logical { get; }

        internal HashSet<EntityEntry> Owners { get; }
    }
}
