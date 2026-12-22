// -----------------------------------------------------------------------
// <copyright file="ModelRulesConvention.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System;
using System.Linq;
using Kitpymes.Core.Entities.ShadowProperties;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

/// <summary>
/// Comprueba el modelo al terminarlo: lo que aquí no cuadra no se ve al guardar, o se ve cuando ya se ha perdido algo.
/// </summary>
internal sealed class ModelRulesConvention : IModelFinalizingConvention
{
    /// <summary>
    /// La anotación del modelo que activa las comprobaciones de inquilino.
    /// </summary>
    internal const string TenantAnnotation = "Kitpymes:Tenant";

    /// <inheritdoc/>
    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        var entities = modelBuilder.Metadata.GetEntityTypes().Where(x => !x.IsOwned() && !typeof(INotMapped).IsAssignableFrom(x.ClrType)).ToList();

        if (modelBuilder.Metadata.FindAnnotation(TenantAnnotation) is not null)
        {
            var missing = entities.FirstOrDefault(x => typeof(ITenant).IsAssignableFrom(x.ClrType) && x.FindProperty(ITenant.TenantId) is null);

            if (missing is not null)
            {
                throw new InvalidOperationException($"{missing.ClrType.Name} es ITenant y no tiene la propiedad {ITenant.TenantId}: llama a WithTenantShadowProperty después de configurar todas las entidades.");
            }
        }

        // La base borraría en cascada las filas de borrado lógico, cargadas o no, y no quedaría ni la marca.
        var cascade = entities
            .Where(x => DeletionRules.IsLogical(x.ClrType))
            .SelectMany(x => x.GetForeignKeys())
            .FirstOrDefault(x => x.DeleteBehavior is DeleteBehavior.Cascade or DeleteBehavior.ClientCascade && !DeletionRules.IsLogical(x.PrincipalEntityType.ClrType));

        if (cascade is not null)
        {
            var dependent = cascade.DeclaringEntityType.ClrType.Name;
            var principal = cascade.PrincipalEntityType.ClrType.Name;

            throw new InvalidOperationException($"{dependent} se borra con una marca y {principal}, de verdad: con la clave en cascada, borrar un {principal} borraría también sus {dependent}, de todos los inquilinos. Configura la clave de {dependent} a {principal} con OnDelete(DeleteBehavior.{nameof(DeleteBehavior.Restrict)}).");
        }
    }
}
