// -----------------------------------------------------------------------
// <copyright file="ChangeHooks.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System;
using Microsoft.EntityFrameworkCore.ChangeTracking;

/// <summary>
/// Lo que el contexto de la aplicación decide sobre un guardado.
/// </summary>
internal sealed class ChangeHooks
{
    /// <summary>
    /// Obtiene el usuario de la sesión.
    /// </summary>
    required internal Func<object?> CurrentUserId { get; init; }

    /// <summary>
    /// Obtiene el inquilino de la sesión.
    /// </summary>
    required internal Func<object?> CurrentTenantId { get; init; }

    /// <summary>
    /// Obtiene el inquilino de una entrada.
    /// </summary>
    required internal Func<EntityEntry, object?> TenantIdOf { get; init; }

    /// <summary>
    /// Obtiene si una entidad nace activa.
    /// </summary>
    required internal Func<EntityEntry, bool> IsActiveOnCreate { get; init; }
}
