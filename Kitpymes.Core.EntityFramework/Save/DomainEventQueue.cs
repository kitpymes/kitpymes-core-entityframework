// -----------------------------------------------------------------------
// <copyright file="DomainEventQueue.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Kitpymes.Core.Entities;
using Kitpymes.Core.Entities.ShadowProperties;
using Kitpymes.Core.Mediator.Abstractions;
using Microsoft.EntityFrameworkCore.ChangeTracking;

/// <summary>
/// Los eventos de dominio de las entidades seguidas: cuáles quedan por publicar y cuáles se han publicado ya. Se quitan de
/// su entidad cuando el guardado se confirma, no antes: un reintento no los pierde ni los publica dos veces.
/// </summary>
internal sealed class DomainEventQueue
{
    private readonly HashSet<(IEntityBase Entity, INotification DomainEvent)> _published = new (new ByReference());

    /// <summary>
    /// Obtiene los eventos sin publicar.
    /// </summary>
    /// <param name="changeTracker">El rastreo de cambios del contexto.</param>
    /// <returns>Los pares de entidad y evento, en orden.</returns>
    internal List<(IEntityBase Entity, INotification DomainEvent)> GetPending(ChangeTracker changeTracker)
        => changeTracker.Entries()
            .Select(entry => entry.Entity)
            .OfType<IEntityBase>()
            .Where(entity => entity is not INotMapped)
            .SelectMany(entity => entity.DomainEvents.Select(domainEvent => (entity, domainEvent)))
            .Where(pair => !_published.Contains(pair))
            .ToList();

    /// <summary>
    /// Marca un evento como publicado.
    /// </summary>
    /// <param name="pair">La entidad y su evento.</param>
    internal void MarkAsPublished((IEntityBase Entity, INotification DomainEvent) pair) => _published.Add(pair);

    /// <summary>
    /// Quita de sus entidades los eventos publicados. Por la referencia guardada y no por las entidades seguidas: una
    /// entidad borrada ya no lo está.
    /// </summary>
    internal void Confirm()
    {
        foreach (var (entity, domainEvent) in _published)
        {
            entity.RemoveDomainEvent(domainEvent);
        }

        _published.Clear();
    }

    // La misma entidad y el mismo evento, no iguales: los eventos suelen ser records, y dos iguales son dos eventos.
    private sealed class ByReference : IEqualityComparer<(IEntityBase Entity, INotification DomainEvent)>
    {
        public bool Equals((IEntityBase Entity, INotification DomainEvent) x, (IEntityBase Entity, INotification DomainEvent) y)
            => ReferenceEquals(x.Entity, y.Entity) && ReferenceEquals(x.DomainEvent, y.DomainEvent);

        public int GetHashCode((IEntityBase Entity, INotification DomainEvent) obj)
            => System.HashCode.Combine(RuntimeHelpers.GetHashCode(obj.Entity), RuntimeHelpers.GetHashCode(obj.DomainEvent));
    }
}
