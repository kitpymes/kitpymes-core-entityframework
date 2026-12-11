// -----------------------------------------------------------------------
// <copyright file="GlobalFiltersExtensions.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.EntityFramework;

using System;
using System.Linq;
using System.Linq.Expressions;
using Kitpymes.Core.Entities.ShadowProperties;
using Kitpymes.Core.Shared.Extensions;
using Microsoft.EntityFrameworkCore;
using Remotion.Linq.Parsing.ExpressionVisitors;

/*
   Clase de extensión GlobalFiltersExtensions
   Contiene las extensiones para aplicar filtros globales
*/

/// <summary>
/// Clase de extensión <c>GlobalFiltersExtensions</c>.
/// Contiene las extensiones para aplicar filtros globales.
/// </summary>
/// <remarks>
/// <para>En esta clase se pueden agregar todas las extensiones para aplicar filtros en las entidades.</para>
/// </remarks>
public static class GlobalFiltersExtensions
{
    /// <summary>
    /// Para filtrar por el id del inquilino.
    /// </summary>
    /// <typeparam name="TTenantId">Tipo de dato del id de tenant.</typeparam>
    /// <param name="modelBuilder">Modelo de entidades.</param>
    /// <param name="tenantId">Id del tenant.</param>
    /// <param name="enabled">Si se habilita la configuración.</param>
    /// <returns>ModelBuilder | ArgumentException: 'tenantId' es nulo o vacío.</returns>
    [Obsolete("No funciona porque cuando se crea el modelo TenantId es nulo...")]
    public static ModelBuilder WithTenantFilter<TTenantId>(this ModelBuilder modelBuilder, TTenantId tenantId, bool enabled = true)
    {
        // tenantId.ToThrowIfNullOrEmpty();

        // if (enabled)
        // {
        //    modelBuilder.WithFilter<ITenant>(property => EF.Property<TTenantId>(property, ITenant.TenantId) !.Equals(tenantId));
        // }
        return modelBuilder;
    }

    /// <summary>
    /// Para filtrar por los objetos activos.
    /// </summary>
    /// <param name="modelBuilder">Modelo de entidades.</param>
    /// <param name="enabled">Si se habilita la configuración.</param>
    /// <returns>ModelBuilder.</returns>
    public static ModelBuilder WithActiveFilter(this ModelBuilder modelBuilder, bool enabled = true)
    {
        if (enabled)
        {
            modelBuilder.WithFilter<IActive>(property => EF.Property<bool>(property, IActive.IsActive) == true);
        }

        return modelBuilder;
    }

    /// <summary>
    /// Para filtrar por los objetos no eliminados.
    /// </summary>
    /// <param name="modelBuilder">Modelo de entidades.</param>
    /// <param name="enabled">Si se habilita la configuración.</param>
    /// <returns>ModelBuilder.</returns>
    public static ModelBuilder WithDeleteFilter(this ModelBuilder modelBuilder, bool enabled = true)
    {
        if (enabled)
        {
            modelBuilder.WithFilter<IDelete>(property => EF.Property<bool>(property, IDelete.IsDelete) == false);
        }

        return modelBuilder;
    }

    /// <summary>
    /// Agrega un filtro global.
    /// </summary>
    /// <typeparam name="TInterface">Tipo de interface.</typeparam>
    /// <param name="modelBuilder">Modelo de entidades.</param>
    /// <param name="expression">Expresión a validar.</param>
    public static void WithFilter<TInterface>(this ModelBuilder modelBuilder, Expression<Func<TInterface, bool>> expression)
    {
        var entities = modelBuilder.GetEntityTypes<TInterface>();

        if (entities is not null && entities.Any())
        {
            foreach (var entity in entities)
            {
                var newParam = Expression.Parameter(entity);

                var newbody = ReplacingExpressionVisitor.Replace(expression?.Parameters.Single(), newParam, expression?.Body);

                var entityBuilder = modelBuilder!.Entity(entity);

                // HasQueryFilter sustituye el filtro anterior: se combina con él para que convivan.
                if (entityBuilder.Metadata.GetQueryFilter() is LambdaExpression previous)
                {
                    var previousBody = ReplacingExpressionVisitor.Replace(previous.Parameters.Single(), newParam, previous.Body);

                    newbody = Expression.AndAlso(previousBody, newbody);
                }

                entityBuilder.HasQueryFilter(Expression.Lambda(newbody, newParam));
            }
        }
    }
}
