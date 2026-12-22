// -----------------------------------------------------------------------
// <copyright file="EntryIndex.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

/// <summary>
/// Las entradas seguidas y a qué principal apunta cada una. Por la clave ajena y no por la navegación: un objeto quitado de
/// su dueño ya no aparece en ella.
/// </summary>
internal sealed class EntryIndex
{
    private readonly Dictionary<IKey, Dictionary<object, EntityEntry>> _principals = new ();
    private readonly Dictionary<IForeignKey, Dictionary<object, List<EntityEntry>>> _dependents = new ();

    /// <summary>
    /// Inicializa una nueva instancia de la clase <see cref="EntryIndex"/>.
    /// </summary>
    /// <param name="entries">Las entradas seguidas.</param>
    internal EntryIndex(IReadOnlyList<EntityEntry> entries) => Entries = entries;

    /// <summary>
    /// Obtiene las entradas.
    /// </summary>
    internal IReadOnlyList<EntityEntry> Entries { get; }

    /// <summary>
    /// Busca el principal de una entrada por una de sus claves ajenas.
    /// </summary>
    /// <param name="dependent">La entrada.</param>
    /// <param name="foreignKey">La clave ajena.</param>
    /// <returns>La entrada del principal, o <c>null</c> si no se sigue.</returns>
    internal EntityEntry? FindPrincipal(EntityEntry dependent, IForeignKey foreignKey)
    {
        var key = foreignKey.PrincipalKey;

        if (!_principals.TryGetValue(key, out var index))
        {
            index = new Dictionary<object, EntityEntry>(new ByValues());

            // Al sustituir un tipo propio, el que se quita y el nuevo tienen la misma clave: vale el nuevo.
            foreach (var entry in Entries.Where(entry => key.DeclaringEntityType.IsAssignableFrom(entry.Metadata)).OrderBy(entry => entry.State != EntityState.Deleted))
            {
                index[Values(entry, key.Properties)] = entry;
            }

            _principals.Add(key, index);
        }

        return index.GetValueOrDefault(Values(dependent, foreignKey.Properties));
    }

    /// <summary>
    /// Busca las entradas que apuntan a un principal por una clave ajena.
    /// </summary>
    /// <param name="principal">El principal.</param>
    /// <param name="foreignKey">La clave ajena.</param>
    /// <returns>Las entradas.</returns>
    internal IReadOnlyList<EntityEntry> FindDependents(EntityEntry principal, IForeignKey foreignKey)
    {
        if (!_dependents.TryGetValue(foreignKey, out var index))
        {
            index = new Dictionary<object, List<EntityEntry>>(new ByValues());

            foreach (var entry in Entries.Where(entry => foreignKey.DeclaringEntityType.IsAssignableFrom(entry.Metadata)))
            {
                var values = Values(entry, foreignKey.Properties);

                if (!index.TryGetValue(values, out var entries))
                {
                    entries = new List<EntityEntry>();
                    index.Add(values, entries);
                }

                entries.Add(entry);
            }

            _dependents.Add(foreignKey, index);
        }

        return index.GetValueOrDefault(Values(principal, foreignKey.PrincipalKey.Properties)) ?? new List<EntityEntry>();
    }

    private static object Values(EntityEntry entry, IReadOnlyList<IProperty> properties)
        => properties.Select(property => entry.Property(property.Name).CurrentValue).ToArray();

    private sealed class ByValues : IEqualityComparer<object>
    {
        public new bool Equals(object? x, object? y) => StructuralComparisons.StructuralEqualityComparer.Equals(x, y);

        public int GetHashCode(object obj) => StructuralComparisons.StructuralEqualityComparer.GetHashCode(obj);
    }
}
